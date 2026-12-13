using System.Windows.Controls;
using System.Windows.Input;
using ShutterHawk.Library;
using ShutterHawk.Services;

namespace ShutterHawk.Views;

/// <summary>Your collages, as small previews, and a tile to start a new one.</summary>
public sealed class CollagesPage : ScrollViewer
{
    private readonly MainWindow _win;
    private readonly WrapPanel _wrap = new() { Margin = new Thickness(28, 8, 28, 28) };
    private const double TileW = 260;

    public CollagesPage(MainWindow win)
    {
        _win = win;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Focusable = false;
        Content = _wrap;
    }

    public void Refresh()
    {
        _wrap.Children.Clear();
        _wrap.Children.Add(NewTile());
        foreach (var d in CollageStore.Current?.All ?? Array.Empty<CollageDoc>()) _wrap.Children.Add(Tile(d));
    }

    private FrameworkElement NewTile()
    {
        var b = new Border { Width = TileW, Height = TileW * 9 / 16, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(2), Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 18, 18) };
        b.SetResourceReference(Border.BorderBrushProperty, "Divider");
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        var plus = new TextBlock { Text = "", FontFamily = (FontFamily)FindResource("IconFont"), FontSize = 26, HorizontalAlignment = HorizontalAlignment.Center };
        plus.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        sp.Children.Add(plus);
        var t = new TextBlock { Text = "New collage", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
        sp.Children.Add(t);
        var hint = new TextBlock { Text = "Or select photos and right-click → Make a collage", FontSize = 12, Margin = new Thickness(16, 4, 16, 0), HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
        sp.Children.Add(hint);
        b.Child = sp;
        var wrap = new StackPanel();
        wrap.Children.Add(b);
        b.MouseLeftButtonUp += (_, _) => _win.NewCollage(new List<Photo>());
        return wrap;
    }

    /// <summary>A small picture of the collage: its page, with each photo's thumbnail where it is.</summary>
    public static FrameworkElement Preview(CollageDoc d, double width)
    {
        double height = width / d.Aspect;
        var page = new Canvas { Width = width, Height = height, ClipToBounds = true };
        try { page.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(d.Background)); } catch { page.Background = Brushes.Black; }
        foreach (var piece in d.Pieces)
        {
            var photo = LibraryStore.Current?.Get(piece.Photo);
            var r = new Border { Width = Math.Max(2, piece.W * width), Height = Math.Max(2, piece.H * height), RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(piece.Angle), Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2E)), BorderThickness = new Thickness(d.Border * width), BorderBrush = page.Background };
            if (photo != null)
            {
                void Apply(BitmapSource img) { if (img != null) r.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill }; }
                var thumb = Thumbnails.Get(photo, Apply);
                if (thumb != null) Apply(thumb);
            }
            Canvas.SetLeft(r, piece.X * width);
            Canvas.SetTop(r, piece.Y * height);
            page.Children.Add(r);
        }
        return page;
    }

    private FrameworkElement Tile(CollageDoc d)
    {
        double h = TileW * 9 / 16;
        var frame = new Border { Width = TileW, Height = h, CornerRadius = new CornerRadius(10), ClipToBounds = true, Cursor = Cursors.Hand };
        frame.SetResourceReference(Border.BackgroundProperty, "TileBg");
        double pw = Math.Min(TileW, h * d.Aspect);
        var preview = Preview(d, pw);
        preview.HorizontalAlignment = HorizontalAlignment.Center;
        preview.VerticalAlignment = VerticalAlignment.Center;
        frame.Child = preview;
        var panel = new StackPanel { Margin = new Thickness(0, 0, 18, 18), Width = TileW, Cursor = Cursors.Hand, Background = Brushes.Transparent, Tag = d.Id };
        panel.Children.Add(frame);
        var name = new TextBlock { Text = d.Name, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 8, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        name.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        panel.Children.Add(name);
        var sub = new TextBlock { Text = $"{d.Pieces.Count} {(d.Pieces.Count == 1 ? "photo" : "photos")}  ·  changed {d.Modified.ToString("MMM d, h:mm tt", System.Globalization.CultureInfo.CurrentCulture)}", FontSize = 12, Margin = new Thickness(2, 2, 0, 0) };
        sub.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
        panel.Children.Add(sub);
        panel.MouseLeftButtonUp += (_, _) => _win.OpenCollageEditor(d.Id);
        panel.MouseRightButtonUp += (s, e) =>
        {
            e.Handled = true;
            var menu = new ContextMenu { PlacementTarget = (UIElement)s };
            void Item(string header, Action a) { var mi = new MenuItem { Header = header }; mi.Click += (_, _) => a(); menu.Items.Add(mi); }
            Item("Open", () => _win.OpenCollageEditor(d.Id));
            Item("Rename…", () =>
            {
                var n = InputDialog.Ask(_win, "Rename collage", "Name", null, d.Name);
                if (string.IsNullOrWhiteSpace(n)) return;
                var doc = CollageStore.Current.Get(d.Id).Copy();
                doc.Name = n.Trim();
                CollageStore.Current.Put(doc);
            });
            Item("Make a copy", () =>
            {
                var copy = CollageStore.Current.Get(d.Id).Copy();
                copy.Id = Guid.NewGuid().ToString("N")[..12];
                copy.Name = CollageStore.Current.NewName(d.Name + " copy");
                copy.Created = DateTime.Now;
                CollageStore.Current.Put(copy);
            });
            menu.Items.Add(new Separator());
            Item("Delete…", () =>
            {
                if (_win.Confirm($"Delete the collage “{d.Name}”?\n\nOnly the collage goes; the photos in it stay where they are.", "Delete collage")) CollageStore.Current.Delete(d.Id);
            });
            menu.IsOpen = true;
        };
        return panel;
    }
}
