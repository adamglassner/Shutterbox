using System.Windows.Controls;
using System.Windows.Input;
using ShutterHawk.Services;

namespace ShutterHawk.Views;

/// <summary>A choice of what a slideshow can show: a key ("all", "album:id"…), what to call it and how many it has.</summary>
public sealed record SlideshowSource(string Key, string Label, int Count, string Group = null);

/// <summary>
/// Before a slideshow: what to show (what's on screen, the selection, all photos, favorites, an album, a folder or a
/// person), in what order, how long each stays up, how many at once, videos, and whether to start again at the end.
/// Remembers every choice for next time.
/// </summary>
public sealed class SlideshowDialog : Window
{
    private readonly ComboBox _what = new() { MinWidth = 300 };
    private readonly ComboBox _which = new() { MinWidth = 300, Margin = new Thickness(0, 8, 0, 0) };
    private readonly ComboBox _order = Combo(("oldest", "Oldest first"), ("newest", "Newest first"), ("shuffle", "Shuffle"));
    private readonly ComboBox _seconds = Combo(("2", "2 seconds"), ("3", "3 seconds"), ("5", "5 seconds"), ("8", "8 seconds"), ("12", "12 seconds"), ("20", "20 seconds"), ("30", "30 seconds"), ("60", "1 minute"));
    private readonly ComboBox _atOnce = Combo(Enumerable.Range(1, 10).Select(n => (n.ToString(), n == 1 ? "One at a time" : $"{n} at once (a collage)")).ToArray());
    private readonly ComboBox _videos = Combo(("none", "Leave them out"), ("clip", $"Play the first {AppSettings.ClipSeconds} seconds"), ("whole", "Play them all the way through"));
    private readonly CheckBox _loop = new() { Content = "Start again at the end", Margin = new Thickness(0, 14, 0, 0) };
    private readonly TextBlock _count = new() { Margin = new Thickness(0, 6, 0, 0) };
    private readonly List<SlideshowSource> _sources;
    private readonly Func<string, int> _countFor;

    public string ChosenSource { get; private set; }

    private static ComboBox Combo(params (string tag, string text)[] items)
    {
        var c = new ComboBox { MinWidth = 220 };
        foreach (var (tag, text) in items) c.Items.Add(new ComboBoxItem { Content = text, Tag = tag });
        c.SelectedIndex = 0;
        return c;
    }

    private static void Select(ComboBox c, string tag) =>
        c.SelectedItem = c.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == tag) ?? c.Items[0];

    private static string Tag(ComboBox c) => (c.SelectedItem as ComboBoxItem)?.Tag as string;

    private SlideshowDialog(List<SlideshowSource> sources, string preferred, Func<string, int> countFor)
    {
        _sources = sources;
        _countFor = countFor;
        var S = SettingsService.Current;
        Title = "Slideshow";
        Style = (Style)Application.Current.FindResource("DialogWindow");
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ThemeManager.Attach(this);
        _count.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");

        var panel = new StackPanel { Margin = new Thickness(26, 22, 26, 22), Width = 440 };
        var heading = new TextBlock { Text = "Slideshow", FontSize = 20, FontWeight = FontWeights.SemiBold };
        heading.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
        panel.Children.Add(heading);
        var sub = new TextBlock { Text = "While it plays: ← → step, Space pauses, hold Shift (or the mouse button) to stay on one, + and − change the speed, F favorite, R rotate, I info, Esc stops.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 16), FontSize = 12.5 };
        sub.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        panel.Children.Add(sub);

        // what to show: the simple choices, then albums, folders and people in the second box
        foreach (var s in sources.Where(s => s.Group == null)) _what.Items.Add(new ComboBoxItem { Content = s.Label, Tag = s.Key });
        foreach (var g in sources.Where(s => s.Group != null).Select(s => s.Group).Distinct()) _what.Items.Add(new ComboBoxItem { Content = g, Tag = "group:" + g });
        panel.Children.Add(Row("Show", _what));
        panel.Children.Add(_which);
        panel.Children.Add(_count);
        _what.SelectionChanged += (_, _) => FillWhich();
        _which.SelectionChanged += (_, _) => UpdateCount();
        var start = sources.FirstOrDefault(s => s.Key == preferred) ?? sources[0];
        Select(_what, start.Group == null ? start.Key : "group:" + start.Group);
        FillWhich();
        if (start.Group != null) Select(_which, start.Key);

        Select(_order, S.SlideshowOrder);
        Select(_seconds, S.SlideshowSeconds.ToString());
        if (_seconds.SelectedItem is ComboBoxItem { Tag: string t } && t != S.SlideshowSeconds.ToString())
        {
            _seconds.Items.Add(new ComboBoxItem { Content = $"{S.SlideshowSeconds} seconds", Tag = S.SlideshowSeconds.ToString() });
            Select(_seconds, S.SlideshowSeconds.ToString());
        }
        Select(_atOnce, S.PhotosAtOnce.ToString());
        Select(_videos, S.SlideshowVideos);
        _loop.IsChecked = S.SlideshowLoop;
        _videos.SelectionChanged += (_, _) => UpdateCount();

        panel.Children.Add(Row("Order", _order, 18));
        panel.Children.Add(Row("Each for", _seconds));
        panel.Children.Add(Row("On screen", _atOnce));
        panel.Children.Add(Row("Videos", _videos));
        panel.Children.Add(_loop);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 0) };
        buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(0, 0, 8, 0) });
        var ok = new Button { Content = "Start", IsDefault = true, Style = (Style)Application.Current.FindResource("AccentButton"), MinWidth = 96 };
        ok.Click += (_, _) => Save();
        buttons.Children.Add(ok);
        panel.Children.Add(buttons);
        Content = panel;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) DialogResult = false; };
        Loaded += (_, _) => _what.Focus();
    }

    private static FrameworkElement Row(string label, Control control, double top = 8)
    {
        var d = new DockPanel { Margin = new Thickness(0, top, 0, 0) };
        var t = new TextBlock { Text = label, Width = 96, VerticalAlignment = VerticalAlignment.Center };
        t.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        DockPanel.SetDock(t, Dock.Left);
        d.Children.Add(t);
        d.Children.Add(control);
        return d;
    }

    private void FillWhich()
    {
        _which.Items.Clear();
        var tag = Tag(_what);
        if (tag?.StartsWith("group:") == true)
        {
            var g = tag[6..];
            foreach (var s in _sources.Where(s => s.Group == g)) _which.Items.Add(new ComboBoxItem { Content = $"{s.Label}  ·  {s.Count:N0}", Tag = s.Key });
            _which.SelectedIndex = 0;
            _which.Visibility = Visibility.Visible;
        }
        else _which.Visibility = Visibility.Collapsed;
        UpdateCount();
    }

    private string SourceKey => Tag(_what) is string t && t.StartsWith("group:") ? Tag(_which) : Tag(_what);

    private void UpdateCount()
    {
        var key = SourceKey;
        if (key == null) { _count.Text = ""; return; }
        int n = _countFor(key);
        _count.Text = n == 0 ? "Nothing to show there." : n == 1 ? "1 photo or video" : $"{n:N0} photos and videos";
    }

    private void Save()
    {
        var S = SettingsService.Current;
        ChosenSource = SourceKey ?? "view";
        S.SlideshowSource = ChosenSource;
        S.SlideshowOrder = Tag(_order);
        S.SlideshowSeconds = int.Parse(Tag(_seconds));
        S.PhotosAtOnce = int.Parse(Tag(_atOnce));
        S.SlideshowVideos = Tag(_videos);
        S.SlideshowLoop = _loop.IsChecked == true;
        SettingsService.Save();
        DialogResult = true;
    }

    /// <summary>The source chosen (settings are saved), or null if cancelled.</summary>
    public static string Ask(Window owner, List<SlideshowSource> sources, string preferred, Func<string, int> countFor)
    {
        var d = new SlideshowDialog(sources, preferred, countFor) { Owner = owner };
        return d.ShowDialog() == true ? d.ChosenSource : null;
    }
}
