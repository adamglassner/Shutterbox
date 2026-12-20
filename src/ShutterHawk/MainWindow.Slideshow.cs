using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Input;
using ShutterHawk.Library;
using ShutterHawk.Services;
using ShutterHawk.Views;

namespace ShutterHawk;

/// <summary>
/// Slideshows: choose what to show and how (<see cref="SlideshowDialog"/>), then while it plays: arrows step, Space
/// pauses, hold Shift or the mouse button to stay on one, + and − change the speed, F favorite, R rotate, I info,
/// Esc stops. Videos can be left out, played for their first seconds or played through. The screen stays awake.
/// </summary>
public partial class MainWindow
{
    private bool _slidePaused, _holding, _infoPinned;
    private DateTime _pageStart;
    private TimeSpan _pageLength;
    private static readonly int[] Speeds = { 2, 3, 4, 5, 6, 8, 10, 12, 15, 20, 30, 45, 60 };

    public bool SlideshowPaused => _slidePaused;
    public bool SlideshowHolding => _holding;

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);
    private const uint EsContinuous = 0x80000000, EsSystemRequired = 0x1, EsDisplayRequired = 0x2;

    private void InitSlideshow()
    {
        ViewerStage.PreviewMouseLeftButtonDown += (_, e) => { if (_slideshow && e.ClickCount == 1) BeginHold(); };
        ViewerStage.PreviewMouseLeftButtonUp += (_, _) => EndHold();
        ViewerStage.MouseLeave += (_, _) => EndHold();
        PreviewKeyUp += (_, e) => { if (e.Key is Key.LeftShift or Key.RightShift) EndHold(); };
        Deactivated += (_, _) => EndHold();
    }

    // ------------------------------------------------------------------ what to show

    /// <summary>The choices for "Show" in the slideshow dialog.</summary>
    private List<SlideshowSource> SlideshowSources()
    {
        var list = new List<SlideshowSource>();
        int Count(string key) => SlideshowItems(key).Count;
        if (_view is not (LibraryView.Albums or LibraryView.Settings or LibraryView.Places or LibraryView.People))
            list.Add(new("view", $"What's on screen now ({TitleText.Text})", Count("view")));
        if (_selected.Count > 1) list.Add(new("selected", $"The {_selected.Count:N0} you selected", _selected.Count));
        list.Add(new("all", "All photos and videos", Count("all")));
        list.Add(new("favorites", "Favorites", Count("favorites")));
        if (Vault.IsUnlocked) list.Add(new("locked", "Locked album", Count("locked")));
        foreach (var a in Lib.Albums.OrderBy(a => a.Name)) list.Add(new("album:" + a.Id, a.Name, Lib.PhotosIn(a).Count(), "An album"));
        foreach (var g in Lib.Photos.Where(p => !p.IsTrashed).GroupBy(p => IOPath.GetDirectoryName(p.Path) ?? "", StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key).Take(400))
            list.Add(new("folder:" + g.Key, IOPath.GetFileName(g.Key.TrimEnd('\\')) is { Length: > 0 } n ? $"{n}   ({g.Key})" : g.Key, g.Count(), "A folder"));
        var people = PeopleStore.Current?.People(id => Lib.Get(id) is Photo p && !p.IsTrashed) ?? new();
        foreach (var v in people.Where(v => !string.IsNullOrEmpty(v.Person.Name)))
            list.Add(new("person:" + v.Person.Id, v.Person.Name, v.PhotoIds.Count, "A person"));
        return list;
    }

    /// <summary>Everything a slideshow source has, before videos are left out and it's put in order.</summary>
    public List<Photo> SlideshowItems(string key)
    {
        IEnumerable<Photo> live = Lib.Photos.Where(p => !p.IsTrashed);
        if (key == "view") return _flat.Select(i => i.Photo).ToList();
        if (key == "selected") return SelectedPhotos;
        if (key == "all") return live.ToList();
        if (key == "favorites") return live.Where(p => p.Favorite).ToList();
        if (key == "locked") return Vault.IsUnlocked ? Vault.Photos.ToList() : new List<Photo>();
        if (key.StartsWith("album:")) return Lib.GetAlbum(key[6..]) is Album a ? Lib.PhotosIn(a).ToList() : new List<Photo>();
        if (key.StartsWith("folder:"))
        {
            var dir = key[7..];
            return live.Where(p => string.Equals(IOPath.GetDirectoryName(p.Path), dir, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (key.StartsWith("person:"))
        {
            var ids = PeopleStore.Current?.PhotosOf(key[7..]) ?? new List<string>();
            return ids.Select(Lib.Get).Where(p => p != null && !p.IsTrashed).ToList();
        }
        return new List<Photo>();
    }

    /// <summary>Asks what to show and how, then starts. <paramref name="preferred"/> is the choice to start on.</summary>
    public void ShowSlideshowDialog(string preferred = null)
    {
        var sources = SlideshowSources();
        preferred ??= _selected.Count > 1 ? "selected" : sources.Any(s => s.Key == S.SlideshowSource) ? S.SlideshowSource : "view";
        var key = SlideshowDialog.Ask(this, sources, preferred, k => SlideshowItems(k).Count);
        if (key == null) return;
        StartSlideshow(SlideshowItems(key));
    }

    /// <summary>Puts a slideshow's photos in order and leaves out what shouldn't be in it.</summary>
    public static List<Photo> PrepareSlideshow(IEnumerable<Photo> photos, string order, string videos)
    {
        var list = photos.Where(p => !p.Unreadable && (videos != "none" || !p.IsVideo)).Distinct().ToList();
        return order switch
        {
            "newest" => list.OrderByDescending(p => p.Taken).ToList(),
            "shuffle" => list.OrderBy(_ => Random.Shared.Next()).ToList(),
            _ => list.OrderBy(p => p.Taken).ToList(),
        };
    }

    /// <summary>Plays these photos (or what's on screen) with the slideshow settings, from the start.</summary>
    public void StartSlideshow(List<Photo> photos = null)
    {
        if (photos == null && _selected.Count > 1) photos = SelectedPhotos;
        var list = PrepareSlideshow(photos ?? _flat.Select(i => i.Photo), S.SlideshowOrder, S.SlideshowVideos);
        if (list.Count == 0) { ShowToast(S.SlideshowVideos == "none" ? "There are no photos to show (videos are left out)." : "There's nothing to show."); return; }
        OpenViewer(list[0], list);
        StartSlideshowHere();
    }

    // ------------------------------------------------------------------ full screen

    private bool _fullScreen, _fullScreenForSlideshow;
    private WindowState _windowedState;
    private WindowStyle _windowedStyle;
    private ResizeMode _windowedResize;

    public bool IsFullScreen => _fullScreen;

    /// <summary>Fills the whole screen with the viewer (no title bar or taskbar), or goes back to the window it was.</summary>
    public void SetFullScreen(bool on)
    {
        _fullScreenForSlideshow = false;
        if (on == _fullScreen) return;
        _fullScreen = on;
        if (on)
        {
            _windowedState = WindowState == WindowState.Minimized ? WindowState.Normal : WindowState;
            _windowedStyle = WindowStyle;
            _windowedResize = ResizeMode;
            // a window that's already maximized has to come down first, or it keeps out of the taskbar's way
            if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowStyle = _windowedStyle;
            ResizeMode = _windowedResize;
            WindowState = WindowState.Normal;
            if (_windowedState == WindowState.Maximized) WindowState = WindowState.Maximized;
        }
        ViewerFullBtn.Content = on ? "\uE73F" : "\uE740";
        ViewerFullBtn.ToolTip = on ? "Leave full screen (F11)" : "Full screen (F11)";
    }

    private void ViewerFull_Click(object sender, RoutedEventArgs e) => SetFullScreen(!_fullScreen);

    // ------------------------------------------------------------------ playing

    private void StartSlideshowHere()
    {
        if (_viewList.Count == 0) return;
        _slideshow = true;
        _slidePaused = _holding = false;
        if (S.SlideshowFullScreen && !_fullScreen) { SetFullScreen(true); _fullScreenForSlideshow = true; }
        ResetZoom();
        SetThreadExecutionState(EsContinuous | EsDisplayRequired | EsSystemRequired); // keep the screen on
        ViewerPlayBtn.Content = "";
        ViewerPlayBtn.ToolTip = "Pause (Space)";
        ViewerPrevBtn.Visibility = Visibility.Hidden;
        ViewerNextBtn.Visibility = Visibility.Hidden;
        ScheduleSlide();
        UpdateCounter();
        Restart(_hideUiTimer);
    }

    public void StopSlideshow()
    {
        if (!_slideshow) return;
        _slideshow = false;
        _slidePaused = _holding = false;
        _slideTimer.Stop();
        _hideUiTimer.Stop();
        SetThreadExecutionState(EsContinuous); // the screen can sleep again
        if (_fullScreenForSlideshow) SetFullScreen(false);
        ViewerPlayBtn.Content = "";
        ViewerPlayBtn.ToolTip = "Slideshow (Space)";
        ShowViewerChrome();
        if (ViewerOpen && _viewList.Count > 0) ShowViewerPhoto(false);
    }

    /// <summary>How long this screenful stays up. <see cref="TimeSpan.MaxValue"/>: until the video ends.</summary>
    private TimeSpan PageLength()
    {
        var seconds = TimeSpan.FromSeconds(S.SlideshowSeconds);
        if (_viewPhoto?.IsVideo == true)
            return S.SlideshowVideos == "whole" ? TimeSpan.MaxValue : TimeSpan.FromSeconds(AppSettings.ClipSeconds);
        return seconds;
    }

    private void ScheduleSlide()
    {
        _slideTimer.Stop();
        if (!_slideshow || _slidePaused || _holding || !ViewerOpen) return;
        _pageStart = DateTime.Now;
        _pageLength = PageLength();
        if (_pageLength == TimeSpan.MaxValue) return; // the video's end moves it on
        _slideTimer.Interval = _pageLength;
        _slideTimer.Start();
    }

    private void SlideshowTick()
    {
        if (!_slideshow || !ViewerOpen) { _slideTimer.Stop(); return; }
        ViewerStep(1);
    }

    /// <summary>A video shown on its own finished.</summary>
    private void SlideshowVideoFinished()
    {
        if (_slideshow && !_slidePaused && !_holding) ViewerStep(1);
    }

    public void ToggleSlideshowPause()
    {
        if (!_slideshow) return;
        _slidePaused = !_slidePaused;
        if (_slidePaused) _slideTimer.Stop(); else ScheduleSlide();
        ViewerPlayBtn.Content = _slidePaused ? "" : "";
        ViewerPlayBtn.ToolTip = _slidePaused ? "Play (Space)" : "Pause (Space)";
        UpdateCounter();
        ShowViewerChrome();
    }

    /// <summary>Hold Shift or the mouse button to stay on this one; let go and it carries on (with a full turn).</summary>
    public void BeginHold()
    {
        if (!_slideshow || _holding) return;
        _holding = true;
        _slideTimer.Stop();
        UpdateCounter();
    }

    public void EndHold()
    {
        if (!_holding) return;
        _holding = false;
        UpdateCounter();
        ScheduleSlide();
    }

    /// <summary>+ (faster) or − (slower).</summary>
    public void ChangeSlideSpeed(int faster)
    {
        int i = Array.FindIndex(Speeds, s => s >= S.SlideshowSeconds);
        if (i < 0) i = Speeds.Length - 1;
        i = Math.Clamp(i - faster, 0, Speeds.Length - 1);
        S.SlideshowSeconds = Speeds[i];
        SettingsService.Save();
        ShowToast(S.SlideshowSeconds >= 60 ? "Each one for a minute" : $"Each one for {S.SlideshowSeconds} seconds");
        ScheduleSlide();
    }

    /// <summary>I: keep the name, date and buttons on screen during a slideshow (or let them fade again).</summary>
    public void ToggleViewerInfo()
    {
        _infoPinned = !_infoPinned;
        ShowViewerChrome();
        if (_slideshow && !_infoPinned) Restart(_hideUiTimer);
        if (_slideshow && _infoPinned) _hideUiTimer.Stop();
    }

    private void UpdateCounter()
    {
        if (_viewList.Count == 0) return;
        string text = $"{_viewIndex + 1:N0} of {_viewList.Count:N0}";
        if (_slideshow && _holding) text += "   ·   Holding";
        else if (_slideshow && _slidePaused) text += "   ·   Paused";
        ViewerCounter.Text = text;
    }
}
