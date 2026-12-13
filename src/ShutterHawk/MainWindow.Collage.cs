using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using ShutterHawk.Library;
using ShutterHawk.Services;
using ShutterHawk.Views;

namespace ShutterHawk;

/// <summary>
/// The viewer's collage: up to 10 photos and videos on the screen at once. Drag the borders between them to make one
/// bigger, change any of them to another photo (⇄ on the photo), or open one on its own (⤢). Videos play muted.
/// Arrows move on by a whole screenful; slideshows show collages too.
/// </summary>
public partial class MainWindow
{
    private int _atOnce = 1;
    private List<Photo> _page = new();
    private CollageShape _shape;
    private readonly List<MediaElement> _collageVideos = new();
    private readonly List<FrameworkElement> _tiles = new();
    private const double CollageGap = 6, CollagePad = 14;

    public int PhotosAtOnce => _atOnce;
    public IReadOnlyList<Photo> CollagePage => _page;
    public CollageShape CollageLayout => _shape;
    private bool Collage => _atOnce > 1;

    /// <summary>Shows several photos at once (2 to 10), or one at a time (1). Remembered for next time.</summary>
    public void SetPhotosAtOnce(int n)
    {
        n = Math.Clamp(n, 1, CollageShape.Max);
        _atOnce = n;
        if (S.PhotosAtOnce != n) { S.PhotosAtOnce = n; SettingsService.Save(); }
        if (ViewerOpen && _viewList.Count > 0)
        {
            if (n > 1) _viewIndex = Math.Min(_viewIndex, Math.Max(0, _viewList.Count - 1));
            ShowViewerPhoto(false);
        }
    }

    /// <summary>Opens these photos (2 to 10) together as a collage.</summary>
    public void OpenCollage(List<Photo> photos)
    {
        photos = photos.Where(p => !p.Unreadable).Take(CollageShape.Max).ToList();
        if (photos.Count == 0) return;
        _atOnce = Math.Max(1, photos.Count);
        OpenViewer(photos[0], photos, keepAtOnce: true);
    }

    private CollageShape ShapeFor(int n)
    {
        S.CollageSizes.TryGetValue(n.ToString(), out var saved);
        return CollageShape.Load(saved, n);
    }

    private void SaveShape()
    {
        if (_shape == null) return;
        S.CollageSizes[_shape.Count.ToString()] = _shape.Save();
        SettingsService.Save();
    }

    public void ResetCollageSizes()
    {
        if (_shape == null) return;
        S.CollageSizes.Remove(_shape.Count.ToString());
        SettingsService.Save();
        _shape = CollageShape.Default(_shape.Count);
        LayoutCollage();
    }

    /// <summary>The photos on this screenful, starting at <see cref="_viewIndex"/>.</summary>
    private List<Photo> PageAt(int start) => _viewList.Skip(start).Take(_atOnce).ToList();

    private void ShowCollage(bool fade, CancellationToken ct)
    {
        StopCollageVideos();
        _page = PageAt(_viewIndex);
        _shape = ShapeFor(_page.Count);
        ViewerImage.Source = null;
        ViewerFade.Source = null;
        ViewerMessage.Visibility = Visibility.Collapsed;
        ViewerCollage.Visibility = Visibility.Visible;
        BuildTiles(ct);
        if (fade) ViewerCollage.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(500)));
        else { ViewerCollage.BeginAnimation(OpacityProperty, null); ViewerCollage.Opacity = 1; }
    }

    private void HideCollage()
    {
        StopCollageVideos();
        ViewerCollage.Children.Clear();
        _tiles.Clear();
        ViewerCollage.Visibility = Visibility.Collapsed;
        _page = new();
    }

    private void StopCollageVideos()
    {
        foreach (var m in _collageVideos)
        {
            try { m.Stop(); m.Close(); m.Source = null; } catch { }
        }
        _collageVideos.Clear();
    }

    private void BuildTiles(CancellationToken ct)
    {
        ViewerCollage.Children.Clear();
        _tiles.Clear();
        for (int i = 0; i < _page.Count; i++) _tiles.Add(MakeTile(i, ct));
        foreach (var t in _tiles) ViewerCollage.Children.Add(t);
        LayoutCollage();
    }

    private FrameworkElement MakeTile(int index, CancellationToken ct)
    {
        var p = _page[index];
        var frame = new Border { CornerRadius = new CornerRadius(6), ClipToBounds = true, Tag = p };
        frame.SetResourceReference(Border.BackgroundProperty, "TileBg");
        var grid = new Grid();
        frame.Child = grid;
        void Apply(BitmapSource img)
        {
            if (img != null && _page.Contains(p)) frame.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill };
        }
        var thumb = Thumbnails.Get(p, Apply);
        if (thumb != null) Apply(thumb);
        if (p.IsVideo && !p.IsLocked && File.Exists(p.Path))
        {
            var m = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, Stretch = Stretch.UniformToFill, IsMuted = true, Source = new Uri(p.Path) };
            m.MediaEnded += (_, _) => CollageVideoEnded(m);
            m.MediaFailed += (_, _) => m.Visibility = Visibility.Collapsed;
            m.MediaOpened += (_, _) => CollageVideoOpened(m);
            grid.Children.Add(m);
            _collageVideos.Add(m);
            m.Play();
        }
        else if (p.Unreadable)
        {
            grid.Children.Add(new TextBlock { Text = "\uE783", FontFamily = (FontFamily)FindResource("IconFont"), FontSize = 28, Foreground = Brushes.White, Opacity = 0.6, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ToolTip = $"Windows can't show {p.FileName}" });
        }
        if (p.IsVideo && (p.IsLocked || !File.Exists(p.Path)))
        {
            grid.Children.Add(new TextBlock { Text = "", FontFamily = (FontFamily)FindResource("IconFont"), FontSize = 30, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.85 });
        }
        if (!p.IsVideo) _ = SharpenTile(p, frame, ct);

        // ⇄ change this photo, ⤢ open it on its own (not while a slideshow plays)
        var tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(6), Visibility = Visibility.Collapsed };
        Button Tool(string glyph, string tip, Action a)
        {
            var b = new Button { Content = glyph, ToolTip = tip, Style = (Style)FindResource("ViewerButton"), Background = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)), Margin = new Thickness(4, 0, 0, 0) };
            b.Click += (_, e) => { e.Handled = true; a(); };
            return b;
        }
        tools.Children.Add(Tool("", "Show a different photo here", () => ChooseTilePhoto(index)));
        tools.Children.Add(Tool("", "Open this one on its own", () => OpenTile(index)));
        grid.Children.Add(tools);
        frame.MouseEnter += (_, _) => { if (!_slideshow) tools.Visibility = Visibility.Visible; };
        frame.MouseLeave += (_, _) => tools.Visibility = Visibility.Collapsed;
        frame.MouseLeftButtonDown += (_, e) =>
        {
            if (_slideshow) return;
            if (e.ClickCount == 2) { OpenTile(index); e.Handled = true; }
        };
        frame.ToolTip = p.FileName;
        return frame;
    }

    /// <summary>The thumbnail shows first; then a picture big enough for the tile.</summary>
    private async Task SharpenTile(Photo p, Border frame, CancellationToken ct)
    {
        try
        {
            var px = (int)Math.Max(320, ScreenPixels() * 0.6);
            var img = await Thumbnails.LoadAsync(p, px, px * 2, ct);
            if (img != null && !ct.IsCancellationRequested && frame.Tag == p && _page.Contains(p))
                frame.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill };
        }
        catch { }
    }

    private void LayoutCollage()
    {
        if (_shape == null || _tiles.Count == 0) return;
        double w = Math.Max(10, ViewerStage.ActualWidth - 2 * CollagePad), h = Math.Max(10, ViewerStage.ActualHeight - 2 * CollagePad);
        var rects = _shape.Rects(w, h);
        for (int i = 0; i < _tiles.Count && i < rects.Count; i++)
        {
            var r = rects[i];
            var t = _tiles[i];
            t.Width = Math.Max(1, r.Width * w - CollageGap);
            t.Height = Math.Max(1, r.Height * h - CollageGap);
            Canvas.SetLeft(t, CollagePad + r.X * w + CollageGap / 2);
            Canvas.SetTop(t, CollagePad + r.Y * h + CollageGap / 2);
        }
        foreach (var old in ViewerCollage.Children.OfType<FrameworkElement>().Where(c => "handle".Equals(c.Tag)).ToList()) ViewerCollage.Children.Remove(old);
        if (!_slideshow) AddHandles(w, h, rects);
    }

    /// <summary>Grab bars on the borders: drag one to make the photos either side bigger or smaller.</summary>
    private void AddHandles(double w, double h, List<Rect> rects)
    {
        bool rows = _shape.RowsOn(w, h);
        int first = 0;
        double lineTotal = _shape.Lines.Sum(), at = 0;
        for (int l = 0; l < _shape.Lines.Count; l++)
        {
            double size = _shape.Lines[l] / lineTotal;
            int count = _shape.Cells[l].Count;
            // borders between cells in this line
            for (int c = 0; c < count - 1; c++)
            {
                var r = rects[first + c];
                int line = l, cell = c;
                if (rows) Handle(CollagePad + (r.X + r.Width) * w, CollagePad + at * h, false, size * h, d => _shape.MoveCellBorder(line, cell, d / w));
                else Handle(CollagePad + at * w, CollagePad + (r.Y + r.Height) * h, true, size * w, d => _shape.MoveCellBorder(line, cell, d / h));
            }
            first += count;
            at += size;
            // the border after this line
            if (l < _shape.Lines.Count - 1)
            {
                int line = l;
                if (rows) Handle(CollagePad, CollagePad + at * h, true, w, d => _shape.MoveLineBorder(line, d / h));
                else Handle(CollagePad + at * w, CollagePad, false, h, d => _shape.MoveLineBorder(line, d / w));
            }
        }
    }

    /// <summary>A bar centred on (x, y): across (horizontal, dragged up and down) or upright (dragged sideways).</summary>
    private void Handle(double x, double y, bool across, double length, Action<double> move)
    {
        const double thick = 12;
        var bar = new Border { Tag = "handle", Background = Brushes.Transparent, Cursor = across ? Cursors.SizeNS : Cursors.SizeWE, ToolTip = "Drag to resize" };
        var grip = new Border { CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Color.FromArgb(0, 255, 255, 255)), Width = across ? 44 : 4, Height = across ? 4 : 44, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        bar.Child = grip;
        if (across) { bar.Width = length; bar.Height = thick; Canvas.SetLeft(bar, x); Canvas.SetTop(bar, y - thick / 2); }
        else { bar.Width = thick; bar.Height = length; Canvas.SetLeft(bar, x - thick / 2); Canvas.SetTop(bar, y); }
        bar.MouseEnter += (_, _) => grip.Background = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255));
        bar.MouseLeave += (_, _) => { if (!bar.IsMouseCaptured) grip.Background = new SolidColorBrush(Color.FromArgb(0, 255, 255, 255)); };
        Point? last = null;
        bar.MouseLeftButtonDown += (_, e) => { last = e.GetPosition(ViewerCollage); bar.CaptureMouse(); e.Handled = true; };
        bar.MouseMove += (_, e) =>
        {
            if (last is not Point l || !bar.IsMouseCaptured) return;
            var p = e.GetPosition(ViewerCollage);
            move(across ? p.Y - l.Y : p.X - l.X);
            last = p;
            LayoutTilesOnly();
            var pos = across ? new Point(Canvas.GetLeft(bar), p.Y - thick / 2) : new Point(p.X - thick / 2, Canvas.GetTop(bar));
            if (across) Canvas.SetTop(bar, pos.Y); else Canvas.SetLeft(bar, pos.X);
        };
        bar.MouseLeftButtonUp += (_, e) =>
        {
            if (!bar.IsMouseCaptured) return;
            bar.ReleaseMouseCapture();
            last = null;
            e.Handled = true;
            SaveShape();
            LayoutCollage(); // put every bar back on its border
        };
        ViewerCollage.Children.Add(bar);
    }

    /// <summary>Moves the tiles without rebuilding the grab bars (while one is being dragged).</summary>
    private void LayoutTilesOnly()
    {
        double w = Math.Max(10, ViewerStage.ActualWidth - 2 * CollagePad), h = Math.Max(10, ViewerStage.ActualHeight - 2 * CollagePad);
        var rects = _shape.Rects(w, h);
        for (int i = 0; i < _tiles.Count && i < rects.Count; i++)
        {
            var r = rects[i];
            _tiles[i].Width = Math.Max(1, r.Width * w - CollageGap);
            _tiles[i].Height = Math.Max(1, r.Height * h - CollageGap);
            Canvas.SetLeft(_tiles[i], CollagePad + r.X * w + CollageGap / 2);
            Canvas.SetTop(_tiles[i], CollagePad + r.Y * h + CollageGap / 2);
        }
    }

    /// <summary>Puts a different photo (from the ones you're looking through) in tile <paramref name="index"/>.</summary>
    public void ChooseTilePhoto(int index)
    {
        if (index < 0 || index >= _page.Count) return;
        var chosen = PhotoPicker.Pick(this, _viewList, _page[index], "Show a different photo here");
        if (chosen != null) SetTilePhoto(index, chosen);
    }

    public void SetTilePhoto(int index, Photo p)
    {
        if (index < 0 || index >= _page.Count || p == null) return;
        StopCollageVideos();
        _page[index] = p;
        var ct = _viewCts?.Token ?? CancellationToken.None;
        BuildTiles(ct);
        // videos on the other tiles start again
        UpdateViewerHeader();
    }

    private void OpenTile(int index)
    {
        if (index < 0 || index >= _page.Count) return;
        var p = _page[index];
        var i = _viewList.IndexOf(p);
        if (i < 0) return;
        _atOnce = 1;
        _viewIndex = i;
        ShowViewerPhoto(false);
        ShowToast("Showing one photo. Choose how many to show at once with the collage button at the top.");
    }

    // ------------------------------------------------------------------ the "photos at once" button

    private void ViewerLayout_Click(object sender, RoutedEventArgs e) => ShowLayoutMenu((FrameworkElement)sender);

    private void ShowLayoutMenu(FrameworkElement target)
    {
        var menu = new ContextMenu { PlacementTarget = target, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        for (int n = 1; n <= CollageShape.Max; n++)
        {
            int k = n;
            var mi = new MenuItem { Header = n == 1 ? "One at a time" : $"{n} at once", IsCheckable = true, IsChecked = _atOnce == n, InputGestureText = n == 10 ? "Ctrl+0" : $"Ctrl+{n}" };
            mi.Click += (_, _) => SetPhotosAtOnce(k);
            menu.Items.Add(mi);
        }
        if (Collage)
        {
            menu.Items.Add(new Separator());
            var reset = new MenuItem { Header = "Make them all the same size again" };
            reset.Click += (_, _) => ResetCollageSizes();
            menu.Items.Add(reset);
        }
        menu.IsOpen = true;
    }

    private void CollageVideoOpened(MediaElement m) => SlideVideoOpened(m);

    private void CollageVideoEnded(MediaElement m)
    {
        if (_slideshow && S.SlideshowVideos == "whole") { SlideVideoEnded(m); return; }
        m.Position = TimeSpan.Zero;
        m.Play();
    }
}
