using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Shapes;
using ShutterHawk.Library;
using ShutterHawk.Services;

namespace ShutterHawk.Views;

/// <summary>
/// Makes a collage the way you want it: drag photos anywhere on the page, resize them from their corners (or with
/// the mouse wheel), turn them with the round handle, put one on top of another, change or remove any of them, add
/// more. Tidy up puts them in an even grid again. Every change is saved as you go; Ctrl+Z undoes.
/// </summary>
public sealed class CollageEditor : Window
{
    private readonly MainWindow _main;
    private readonly CollageStore _store;
    private CollageDoc _doc;
    private readonly Stack<CollageDoc> _undo = new(), _redo = new();
    private readonly Grid _stage = new() { ClipToBounds = true, Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x0E, 0x10)) };
    private readonly Border _page = new() { ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly Canvas _board = new();
    private readonly Canvas _overlay = new() { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly TextBox _name = new() { MinWidth = 200, FontSize = 15, VerticalContentAlignment = VerticalAlignment.Center };
    private readonly TextBlock _hint = new() { FontSize = 12.5, Opacity = 0.75, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Dictionary<CollagePiece, FrameworkElement> _views = new();
    private readonly List<MediaElement> _videos = new();
    private readonly DispatcherTimer _saveTimer;
    private CollagePiece _selected;
    private double _pw = 1, _ph = 1;

    public CollageDoc Doc => _doc;
    public CollagePiece Selected => _selected;
    public FrameworkElement PageElement => _page;

    public CollageEditor(MainWindow main, CollageStore store, string id)
    {
        _main = main;
        _store = store;
        _doc = store.Get(id)?.Copy() ?? new CollageDoc();
        Title = _doc.Name + " · ShutterHawk";
        Width = 1280;
        Height = 820;
        WindowState = WindowState.Maximized;
        ThemeManager.Attach(this);
        SetResourceReference(BackgroundProperty, "WindowBg");
        try { Icon = main.Icon; } catch { }
        _saveTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(400), DispatcherPriority.Background, (_, _) => { _saveTimer.Stop(); _store.Put(_doc); }, Dispatcher);
        _saveTimer.Stop();

        var root = new DockPanel();
        var bar = Toolbar();
        DockPanel.SetDock(bar, Dock.Top);
        root.Children.Add(bar);
        _page.Child = _board;
        _stage.Children.Add(_page);
        _stage.Children.Add(_overlay);
        _stage.SizeChanged += (_, _) => Layout();
        _stage.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource == _stage || e.OriginalSource == _board || e.OriginalSource == _page) Select(null); };
        root.Children.Add(_stage);
        Content = root;

        PreviewKeyDown += OnKey;
        Closed += (_, _) =>
        {
            StopVideos();
            if (_saveTimer.IsEnabled) { _saveTimer.Stop(); _store.Put(_doc); }
        };
        Loaded += (_, _) => { Build(); UpdateHint(); };
    }

    // ------------------------------------------------------------------ toolbar

    private FrameworkElement Toolbar()
    {
        var border = new Border { Padding = new Thickness(12, 8, 12, 8), BorderThickness = new Thickness(0, 0, 0, 1) };
        border.SetResourceReference(Border.BackgroundProperty, "PanelBg");
        border.SetResourceReference(Border.BorderBrushProperty, "Divider");
        var dock = new DockPanel();
        Button B(string glyph, string text, string tip, Action a, bool accent = false)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)FindResource("IconFont"), FontSize = 15, VerticalAlignment = VerticalAlignment.Center });
            if (text != null) sp.Children.Add(new TextBlock { Text = text, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            var b = new Button { Content = sp, ToolTip = tip, Margin = new Thickness(0, 2, 6, 2), Height = 34, Padding = new Thickness(10, 0, 12, 0) };
            if (accent) b.Style = (Style)FindResource("AccentButton");
            b.Click += (_, _) => a();
            return b;
        }
        var left = new WrapPanel();
        left.Children.Add(B("", null, "Back to ShutterHawk (Esc)", Close));
        _name.Text = _doc.Name;
        _name.Margin = new Thickness(6, 2, 12, 2);
        _name.Height = 36;
        _name.FontSize = 14;
        _name.Padding = new Thickness(8, 0, 8, 0);
        _name.ToolTip = "The collage's name";
        _name.LostFocus += (_, _) => Rename();
        _name.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Rename(); Keyboard.Focus(_stage); } };
        left.Children.Add(_name);
        left.Children.Add(B("", "Add photos", "Add photos or videos to the collage", AddPhotos, true));
        left.Children.Add(B("", "Tidy up", "Put everything in an even grid", Tidy));
        Button shape = null;
        shape = B("", "Shape", "The page's shape", () => ShapeMenu(shape));
        left.Children.Add(shape);
        Button bg = null;
        bg = B("", "Background", "The page's colour and the gaps around photos", () => BackgroundMenu(bg));
        left.Children.Add(bg);
        left.Children.Add(B("", null, "Undo (Ctrl+Z)", Undo));
        left.Children.Add(B("", null, "Redo (Ctrl+Y)", Redo));
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        right.Children.Add(B("", "Save as picture", "Save the collage as a PNG picture", SaveAsPicture));
        right.Children.Add(B("", null, "Delete this collage", DeleteCollage));
        DockPanel.SetDock(right, Dock.Right);
        dock.Children.Add(right);
        dock.Children.Add(left);
        _hint.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        border.Child = dock;
        // the hint line sits under the toolbar
        var hintBar = new Border { Padding = new Thickness(16, 6, 16, 6), Child = _hint };
        hintBar.SetResourceReference(Border.BackgroundProperty, "WindowBg");
        var stack = new StackPanel();
        stack.Children.Add(border);
        stack.Children.Add(hintBar);
        return stack;
    }

    private void UpdateHint()
    {
        _hint.Text = _doc.Pieces.Count == 0
            ? "Add photos to start. Then drag them anywhere, and drag a corner to resize."
            : _selected == null
                ? "Click a photo to move it, resize it from a corner (or with the mouse wheel), or turn it with the round handle. It goes on top of the others."
                : "Drag to move · corners to resize · round handle to turn · Delete removes · [ and ] send back or bring forward · arrows nudge";
    }

    private void Rename()
    {
        var n = _name.Text.Trim();
        if (n.Length == 0 || n == _doc.Name) { _name.Text = _doc.Name; return; }
        Change(() => _doc.Name = n);
        Title = n + " · ShutterHawk";
    }

    private void ShapeMenu(FrameworkElement target)
    {
        var menu = new ContextMenu { PlacementTarget = target, Placement = PlacementMode.Bottom };
        foreach (var (name, aspect) in CollageDoc.Shapes)
        {
            var mi = new MenuItem { Header = name, IsCheckable = true, IsChecked = Math.Abs(_doc.Aspect - aspect) < 0.01 };
            mi.Click += (_, _) => Change(() =>
            {
                double old = _doc.Aspect;
                _doc.Aspect = aspect;
                // keep each photo's shape: its height on the page changes with the page's
                foreach (var p in _doc.Pieces) { p.H = p.H * aspect / old; _doc.Clamp(p); }
            }, rebuild: true);
            menu.Items.Add(mi);
        }
        menu.IsOpen = true;
    }

    private void BackgroundMenu(FrameworkElement target)
    {
        var menu = new ContextMenu { PlacementTarget = target, Placement = PlacementMode.Bottom };
        foreach (var (name, color) in CollageDoc.Backgrounds)
        {
            var sw = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = Brushes.Gray, Background = Brush(color) };
            var mi = new MenuItem { Header = name, Icon = sw, IsCheckable = true, IsChecked = string.Equals(_doc.Background, color, StringComparison.OrdinalIgnoreCase) };
            mi.Click += (_, _) => Change(() => _doc.Background = color, rebuild: true);
            menu.Items.Add(mi);
        }
        menu.Items.Add(new Separator());
        foreach (var (name, gap) in new[] { ("No gaps", 0.0), ("Thin gaps", 0.006), ("Wide gaps", 0.014) })
        {
            var mi = new MenuItem { Header = name, IsCheckable = true, IsChecked = Math.Abs(_doc.Border - gap) < 0.0001 };
            mi.Click += (_, _) => Change(() => _doc.Border = gap, rebuild: true);
            menu.Items.Add(mi);
        }
        menu.IsOpen = true;
    }

    private static SolidColorBrush Brush(string hex)
    {
        try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }
        catch { return new SolidColorBrush(Colors.Black); }
    }

    // ------------------------------------------------------------------ changes, undo, saving

    /// <summary>Makes a change you can undo, and saves it shortly after.</summary>
    public void Change(Action a, bool rebuild = false)
    {
        _undo.Push(_doc.Copy());
        if (_undo.Count > 100) { var keep = _undo.Take(100).Reverse().ToList(); _undo.Clear(); foreach (var d in keep) _undo.Push(d); }
        _redo.Clear();
        a();
        Changed(rebuild);
    }

    private void Changed(bool rebuild)
    {
        if (rebuild) Build(); else Layout();
        _saveTimer.Stop();
        _saveTimer.Start();
        UpdateHint();
    }

    public void Undo()
    {
        if (_undo.Count == 0) return;
        _redo.Push(_doc.Copy());
        _doc = _undo.Pop();
        _selected = null;
        _name.Text = _doc.Name;
        Changed(true);
    }

    public void Redo()
    {
        if (_redo.Count == 0) return;
        _undo.Push(_doc.Copy());
        _doc = _redo.Pop();
        _selected = null;
        _name.Text = _doc.Name;
        Changed(true);
    }

    /// <summary>Saves now (rather than shortly).</summary>
    public void SaveNow()
    {
        _saveTimer.Stop();
        _store.Put(_doc);
    }

    // ------------------------------------------------------------------ the page and its photos

    private double AspectOf(string photoId)
    {
        var p = LibraryStore.Current?.Get(photoId);
        if (p == null || p.DisplayWidth <= 0 || p.DisplayHeight <= 0) return 4.0 / 3;
        return (double)p.DisplayWidth / p.DisplayHeight;
    }

    private void Build()
    {
        StopVideos();
        _board.Children.Clear();
        _views.Clear();
        _page.Background = Brush(_doc.Background);
        foreach (var piece in _doc.Pieces)
        {
            var v = MakePiece(piece);
            _views[piece] = v;
            _board.Children.Add(v);
        }
        if (_selected != null && !_doc.Pieces.Contains(_selected)) _selected = null;
        Layout();
    }

    private FrameworkElement MakePiece(CollagePiece piece)
    {
        var photo = LibraryStore.Current?.Get(piece.Photo);
        var frame = new Border { Tag = piece, Cursor = Cursors.SizeAll, RenderTransformOrigin = new Point(0.5, 0.5), BorderBrush = Brush(_doc.Background) };
        frame.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 2, Opacity = 0.35 };
        var fill = new Grid { Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2E)), ClipToBounds = true };
        frame.Child = fill;
        if (photo == null || photo.IsTrashed)
        {
            fill.Children.Add(new TextBlock { Text = "This photo isn't in your library any more", Foreground = Brushes.White, Opacity = 0.7, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Center });
        }
        else
        {
            void Apply(BitmapSource img) { if (img != null) fill.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill }; }
            var thumb = Thumbnails.Get(photo, Apply);
            if (thumb != null) Apply(thumb);
            if (photo.IsVideo && !photo.IsLocked && File.Exists(photo.Path))
            {
                var m = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, IsMuted = true, Stretch = Stretch.UniformToFill, Source = new Uri(photo.Path) };
                m.MediaEnded += (_, _) => { m.Position = TimeSpan.Zero; m.Play(); };
                m.MediaFailed += (_, _) => m.Visibility = Visibility.Collapsed;
                fill.Children.Add(m);
                _videos.Add(m);
                m.Play();
            }
            else if (!photo.IsVideo) _ = Sharpen(photo, fill);
        }
        frame.MouseLeftButtonDown += (_, e) => { StartMove(piece, e); e.Handled = true; };
        frame.MouseWheel += (_, e) =>
        {
            if (_selected != piece) return;
            double f = e.Delta > 0 ? 1.06 : 1 / 1.06;
            Change(() => ScaleAboutCentre(piece, f));
            e.Handled = true;
        };
        frame.ToolTip = photo?.FileName;
        return frame;
    }

    private async Task Sharpen(Photo p, Grid fill)
    {
        try
        {
            var img = await Thumbnails.LoadAsync(p, 1600, 3200, CancellationToken.None);
            if (img != null) fill.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill };
        }
        catch { }
    }

    private void StopVideos()
    {
        foreach (var m in _videos) { try { m.Stop(); m.Close(); m.Source = null; } catch { } }
        _videos.Clear();
    }

    /// <summary>Fits the page in the window (keeping its shape) and puts every photo in place.</summary>
    private void Layout()
    {
        double sw = _stage.ActualWidth, sh = _stage.ActualHeight;
        if (sw <= 0 || sh <= 0) return;
        const double margin = 40;
        double w = sw - 2 * margin, h = sh - 2 * margin;
        if (w / h > _doc.Aspect) w = h * _doc.Aspect; else h = w / _doc.Aspect;
        _pw = Math.Max(10, w);
        _ph = Math.Max(10, h);
        _page.Width = _pw;
        _page.Height = _ph;
        var at = new Thickness((sw - _pw) / 2, (sh - _ph) / 2, 0, 0);
        _page.Margin = at;
        _overlay.Margin = at;
        _overlay.Width = _pw;
        _overlay.Height = _ph;
        foreach (var piece in _doc.Pieces)
        {
            if (!_views.TryGetValue(piece, out var v)) continue;
            Canvas.SetLeft(v, piece.X * _pw);
            Canvas.SetTop(v, piece.Y * _ph);
            v.Width = Math.Max(4, piece.W * _pw);
            v.Height = Math.Max(4, piece.H * _ph);
            v.RenderTransform = new RotateTransform(piece.Angle);
            ((Border)v).BorderThickness = new Thickness(_doc.Border * _pw);
            Panel.SetZIndex(v, _doc.Pieces.IndexOf(piece));
        }
        DrawSelection();
    }

    // ------------------------------------------------------------------ selecting, moving, resizing, turning

    public void Select(CollagePiece piece)
    {
        _selected = piece;
        DrawSelection();
        UpdateHint();
    }

    private Point Centre(CollagePiece p) => new((p.X + p.W / 2) * _pw, (p.Y + p.H / 2) * _ph);

    private static Point Rotate(Vector v, double degrees)
    {
        double r = degrees * Math.PI / 180, c = Math.Cos(r), s = Math.Sin(r);
        return new Point(v.X * c - v.Y * s, v.X * s + v.Y * c);
    }

    private void DrawSelection()
    {
        _overlay.Children.Clear();
        var p = _selected;
        if (p == null) return;
        double w = p.W * _pw, h = p.H * _ph;
        var c = Centre(p);
        var accent = (Brush)FindResource("Accent");

        var outline = new Rectangle { Width = w + 4, Height = h + 4, Stroke = accent, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 4, 3 }, IsHitTestVisible = false, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(p.Angle) };
        Canvas.SetLeft(outline, c.X - w / 2 - 2);
        Canvas.SetTop(outline, c.Y - h / 2 - 2);
        _overlay.Children.Add(outline);

        // corners: drag to resize, the opposite corner stays put
        foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
        {
            var pt = Rotate(new Vector(sx * w / 2, sy * h / 2), p.Angle);
            var handle = new Ellipse { Width = 16, Height = 16, Fill = Brushes.White, Stroke = accent, StrokeThickness = 2.5, Cursor = (sx == sy) ? Cursors.SizeNWSE : Cursors.SizeNESW, ToolTip = "Drag to resize" };
            Canvas.SetLeft(handle, c.X + pt.X - 8);
            Canvas.SetTop(handle, c.Y + pt.Y - 8);
            int csx = sx, csy = sy;
            handle.MouseLeftButtonDown += (_, e) => { StartResize(p, csx, csy, handle, e); e.Handled = true; };
            _overlay.Children.Add(handle);
        }

        // the round handle above: drag to turn
        var up = Rotate(new Vector(0, -h / 2 - 30), p.Angle);
        var stem = new Line { X1 = c.X + Rotate(new Vector(0, -h / 2), p.Angle).X, Y1 = c.Y + Rotate(new Vector(0, -h / 2), p.Angle).Y, X2 = c.X + up.X, Y2 = c.Y + up.Y, Stroke = accent, StrokeThickness = 2, IsHitTestVisible = false };
        _overlay.Children.Add(stem);
        var turn = new Ellipse { Width = 18, Height = 18, Fill = accent, Stroke = Brushes.White, StrokeThickness = 2, Cursor = Cursors.Hand, ToolTip = "Drag to turn (it snaps straight)" };
        Canvas.SetLeft(turn, c.X + up.X - 9);
        Canvas.SetTop(turn, c.Y + up.Y - 9);
        turn.MouseLeftButtonDown += (_, e) => { StartTurn(p, turn, e); e.Handled = true; };
        _overlay.Children.Add(turn);

        // a small toolbar under the photo
        var tools = new StackPanel { Orientation = Orientation.Horizontal };
        Button T(string glyph, string tip, Action a)
        {
            var b = new Button { Content = glyph, ToolTip = tip, FontFamily = (FontFamily)FindResource("IconFont"), Width = 34, Height = 32, Margin = new Thickness(2, 0, 2, 0), Padding = new Thickness(0) };
            b.Click += (_, _) => a();
            return b;
        }
        tools.Children.Add(T("", "Show a different photo here", () => ChangePhoto(p)));
        tools.Children.Add(T("\uE74A", "Bring forward (])", () => Change(() => _doc.ToFront(p))));
        tools.Children.Add(T("\uE74B", "Send back ([)", () => Change(() => _doc.ToBack(p))));
        if (Math.Abs(p.Angle) > 0.01) tools.Children.Add(T("", "Straighten", () => Change(() => p.Angle = 0)));
        tools.Children.Add(T("", "Make it fill the page", () => Change(() => Fill(p))));
        tools.Children.Add(T("", "Remove from the collage (Delete)", () => Remove(p)));
        var card = new Border { Child = tools, CornerRadius = new CornerRadius(8), Padding = new Thickness(4), BorderThickness = new Thickness(1) };
        card.SetResourceReference(Border.BackgroundProperty, "PanelBg");
        card.SetResourceReference(Border.BorderBrushProperty, "Divider");
        card.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 10, ShadowDepth = 1, Opacity = 0.3 };
        card.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double bottom = new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }.Max(k => Rotate(new Vector(k.Item1 * w / 2, k.Item2 * h / 2), p.Angle).Y);
        double top = c.Y + bottom + 14;
        if (top + card.DesiredSize.Height > _ph + 30) top = c.Y - bottom - 14 - card.DesiredSize.Height - 30; // no room below: above the turn handle
        Canvas.SetLeft(card, Math.Clamp(c.X - card.DesiredSize.Width / 2, -30, Math.Max(-30, _pw - card.DesiredSize.Width + 30)));
        Canvas.SetTop(card, top);
        _overlay.Children.Add(card);
    }

    private void StartMove(CollagePiece p, MouseButtonEventArgs e)
    {
        Select(p);
        Keyboard.Focus(_stage);
        var before = _doc.Copy();
        if (_doc.Pieces.Last() != p) _doc.ToFront(p); // clicking a photo puts it on top
        Layout();
        var start = e.GetPosition(_page);
        double x0 = p.X, y0 = p.Y;
        bool moved = false;
        var el = _views[p];
        void Move(object s, MouseEventArgs m)
        {
            var now = m.GetPosition(_page);
            p.X = x0 + (now.X - start.X) / _pw;
            p.Y = y0 + (now.Y - start.Y) / _ph;
            _doc.Clamp(p);
            moved = true;
            Layout();
        }
        void Up(object s, MouseButtonEventArgs m)
        {
            el.MouseMove -= Move;
            el.MouseLeftButtonUp -= Up;
            el.ReleaseMouseCapture();
            if (moved || before.Pieces.Last().Photo != p.Photo) { _undo.Push(before); _redo.Clear(); Changed(false); }
        }
        el.MouseMove += Move;
        el.MouseLeftButtonUp += Up;
        el.CaptureMouse();
    }

    private void StartResize(CollagePiece p, int sx, int sy, FrameworkElement handle, MouseButtonEventArgs e)
    {
        var before = _doc.Copy();
        double w = p.W * _pw, h = p.H * _ph;
        var c = Centre(p);
        // the opposite corner stays where it is
        var o = Rotate(new Vector(-sx * w / 2, -sy * h / 2), p.Angle);
        var anchor = new Point(c.X + o.X, c.Y + o.Y);
        var diag = new Vector(sx * w, sy * h);
        bool moved = false;
        void Move(object s, MouseEventArgs m)
        {
            var now = m.GetPosition(_overlay);
            var d = Rotate(now - anchor, -p.Angle);
            double k = (d.X * diag.X + d.Y * diag.Y) / (diag.X * diag.X + diag.Y * diag.Y);
            k = Math.Max(k, CollageDoc.MinSize * _pw / Math.Max(1, w));
            double nw = w * k, nh = h * k;
            var half = Rotate(new Vector(sx * nw / 2, sy * nh / 2), p.Angle);
            var nc = new Point(anchor.X + half.X, anchor.Y + half.Y);
            p.W = nw / _pw;
            p.H = nh / _ph;
            p.X = (nc.X - nw / 2) / _pw;
            p.Y = (nc.Y - nh / 2) / _ph;
            _doc.Clamp(p);
            moved = true;
            Layout();
        }
        void Up(object s, MouseButtonEventArgs m)
        {
            handle.MouseMove -= Move;
            handle.MouseLeftButtonUp -= Up;
            handle.ReleaseMouseCapture();
            if (moved) { _undo.Push(before); _redo.Clear(); Changed(false); }
        }
        handle.MouseMove += Move;
        handle.MouseLeftButtonUp += Up;
        handle.CaptureMouse();
    }

    private void StartTurn(CollagePiece p, FrameworkElement handle, MouseButtonEventArgs e)
    {
        var before = _doc.Copy();
        var c = Centre(p);
        bool moved = false;
        void Move(object s, MouseEventArgs m)
        {
            var v = m.GetPosition(_overlay) - c;
            double a = Math.Atan2(v.Y, v.X) * 180 / Math.PI + 90;
            if (a > 180) a -= 360;
            if (Math.Abs(a) < 4) a = 0; // snaps straight
            p.Angle = Math.Clamp(a, -45, 45);
            moved = true;
            Layout();
        }
        void Up(object s, MouseButtonEventArgs m)
        {
            handle.MouseMove -= Move;
            handle.MouseLeftButtonUp -= Up;
            handle.ReleaseMouseCapture();
            if (moved) { _undo.Push(before); _redo.Clear(); Changed(false); }
        }
        handle.MouseMove += Move;
        handle.MouseLeftButtonUp += Up;
        handle.CaptureMouse();
    }

    public void ScaleAboutCentre(CollagePiece p, double f)
    {
        double cx = p.X + p.W / 2, cy = p.Y + p.H / 2;
        double nw = Math.Max(CollageDoc.MinSize, p.W * f);
        double k = nw / p.W;
        p.W = nw;
        p.H *= k;
        p.X = cx - p.W / 2;
        p.Y = cy - p.H / 2;
        _doc.Clamp(p);
    }

    /// <summary>As big as fits on the page, in the middle.</summary>
    private void Fill(CollagePiece p)
    {
        double a = AspectOf(p.Photo);
        double w = Math.Min(1, a / _doc.Aspect), h = _doc.HeightFor(w, a);
        p.W = w; p.H = h; p.X = (1 - w) / 2; p.Y = (1 - h) / 2; p.Angle = 0;
    }

    public void Remove(CollagePiece p)
    {
        Change(() => _doc.Pieces.Remove(p), rebuild: true);
        Select(null);
    }

    public void Nudge(double dx, double dy)
    {
        if (_selected == null) return;
        var p = _selected;
        Change(() => { p.X += dx; p.Y += dy; _doc.Clamp(p); });
    }

    // ------------------------------------------------------------------ adding and changing photos

    private List<Photo> Choosable() => LibraryStore.Current.Photos.Where(p => !p.IsTrashed && !p.IsLocked && !p.Unreadable).OrderByDescending(p => p.Taken).ToList();

    private void AddPhotos()
    {
        if (_doc.Pieces.Count >= CollageDoc.MaxPieces) { MessageBox.Show(this, $"A collage can have up to {CollageDoc.MaxPieces} photos.", "Collage"); return; }
        var picked = PhotoPicker.Pick(this, Choosable(), null, "Add a photo to the collage");
        if (picked == null) return;
        AddPhoto(picked);
    }

    public CollagePiece AddPhoto(Photo photo)
    {
        CollagePiece added = null;
        Change(() => added = _doc.Add(photo.Id, AspectOf(photo.Id)), rebuild: true);
        Select(added);
        return added;
    }

    private void ChangePhoto(CollagePiece p)
    {
        var current = LibraryStore.Current.Get(p.Photo);
        var picked = PhotoPicker.Pick(this, Choosable(), current, "Show a different photo here");
        if (picked != null) SetPhoto(p, picked);
    }

    /// <summary>Puts a different photo in a piece's place: the same width and middle, its own shape.</summary>
    public void SetPhoto(CollagePiece p, Photo photo)
    {
        Change(() =>
        {
            double cx = p.X + p.W / 2, cy = p.Y + p.H / 2;
            p.Photo = photo.Id;
            p.H = _doc.HeightFor(p.W, AspectOf(photo.Id));
            p.X = cx - p.W / 2;
            p.Y = cy - p.H / 2;
            _doc.Clamp(p);
        }, rebuild: true);
        Select(p);
    }

    public void Tidy()
    {
        if (_doc.Pieces.Count == 0) return;
        Change(() => _doc.Tidy(AspectOf));
    }

    // ------------------------------------------------------------------ saving as a picture, deleting

    /// <summary>The collage as a picture <paramref name="width"/> pixels wide (no selection marks).</summary>
    public BitmapSource Render(int width = 3200)
    {
        var sel = _selected;
        _overlay.Visibility = Visibility.Hidden;
        double scale = width / _pw;
        var rtb = new RenderTargetBitmap((int)Math.Round(_pw * scale), (int)Math.Round(_ph * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        var vb = new VisualBrush(_page);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen()) dc.DrawRectangle(vb, null, new Rect(0, 0, _pw, _ph));
        rtb.Render(dv);
        rtb.Freeze();
        _overlay.Visibility = Visibility.Visible;
        _selected = sel;
        return rtb;
    }

    private void SaveAsPicture()
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save the collage as a picture",
            FileName = string.Join("_", _doc.Name.Split(IOPath.GetInvalidFileNameChars())) + ".png",
            Filter = "PNG picture (*.png)|*.png|JPEG picture (*.jpg)|*.jpg",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            SavePicture(dlg.FileName);
            _main.ShowToast($"Saved {IOPath.GetFileName(dlg.FileName)}.");
        }
        catch (Exception ex) { MessageBox.Show(this, "The picture couldn't be saved: " + ex.Message, "Collage"); }
    }

    public void SavePicture(string path, int width = 3200)
    {
        var img = Render(width);
        BitmapEncoder enc = path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
            ? new JpegBitmapEncoder { QualityLevel = 92 } : new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(img));
        using var f = File.Create(path);
        enc.Save(f);
    }

    private void DeleteCollage()
    {
        if (!_main.Confirm($"Delete the collage “{_doc.Name}”?\n\nOnly the collage goes; the photos in it stay where they are.", "Delete collage")) return;
        _saveTimer.Stop();
        _store.Delete(_doc.Id);
        StopVideos();
        _deleted = true;
        Close();
    }

    private bool _deleted;

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (_deleted) _saveTimer.Stop();
        base.OnClosing(e);
    }

    // ------------------------------------------------------------------ keys

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox) { if (e.Key == Key.Escape) { _name.Text = _doc.Name; Keyboard.Focus(_stage); e.Handled = true; } return; }
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control), shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        double step = shift ? 0.02 : 0.004;
        switch (e.Key)
        {
            case Key.Z when ctrl && shift: Redo(); break;
            case Key.Z when ctrl: Undo(); break;
            case Key.Y when ctrl: Redo(); break;
            case Key.Delete or Key.Back when _selected != null: Remove(_selected); break;
            case Key.Left when _selected != null: Nudge(-step, 0); break;
            case Key.Right when _selected != null: Nudge(step, 0); break;
            case Key.Up when _selected != null: Nudge(0, -step); break;
            case Key.Down when _selected != null: Nudge(0, step); break;
            case Key.OemCloseBrackets when _selected != null: { var p = _selected; Change(() => _doc.ToFront(p)); break; }
            case Key.OemOpenBrackets when _selected != null: { var p = _selected; Change(() => _doc.ToBack(p)); break; }
            case Key.Add or Key.OemPlus when _selected != null: { var p = _selected; Change(() => ScaleAboutCentre(p, 1.08)); break; }
            case Key.Subtract or Key.OemMinus when _selected != null: { var p = _selected; Change(() => ScaleAboutCentre(p, 1 / 1.08)); break; }
            case Key.Escape:
                if (_selected != null) Select(null); else Close();
                break;
            default: return;
        }
        e.Handled = true;
    }

    /// <summary>The collage editors open now (a panic lock closes them).</summary>
    public static IEnumerable<CollageEditor> Open => Application.Current.Windows.OfType<CollageEditor>().ToList();
}
