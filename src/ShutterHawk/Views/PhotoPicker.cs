using System.Windows.Controls;
using System.Windows.Input;
using ShutterHawk.Library;
using ShutterHawk.Services;

namespace ShutterHawk.Views;

/// <summary>Pick one photo or video from a list, as thumbnails (rows are made as you scroll, so big lists are fine).</summary>
public sealed class PhotoPicker : Window
{
    private const int PerRow = 6;
    private const double Size = 112;
    private Photo _picked;

    private PhotoPicker(List<Photo> photos, Photo current, string title)
    {
        Title = title;
        Style = (Style)Application.Current.FindResource("DialogWindow");
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ThemeManager.Attach(this);
        Width = PerRow * (Size + 8) + 64;
        Height = 620;
        var root = new DockPanel { Margin = new Thickness(20, 16, 20, 16) };
        var heading = new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
        heading.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
        DockPanel.SetDock(heading, Dock.Top);
        root.Children.Add(heading);
        var hint = new TextBlock { Text = "Click one to put it in its place.", Margin = new Thickness(0, 0, 0, 12) };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        DockPanel.SetDock(hint, Dock.Top);
        root.Children.Add(hint);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true });
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);

        var rows = new List<List<Photo>>();
        for (int i = 0; i < photos.Count; i += PerRow) rows.Add(photos.Skip(i).Take(PerRow).ToList());
        var list = new ListBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, ItemsSource = rows };
        VirtualizingPanel.SetIsVirtualizing(list, true);
        VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        list.ItemContainerStyle = new Style(typeof(ListBoxItem))
        {
            Setters =
            {
                new Setter(Control.TemplateProperty, new ControlTemplate(typeof(ListBoxItem)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) }),
                new Setter(FocusableProperty, false),
            },
        };
        var cell = new FrameworkElementFactory(typeof(ContentControl));
        cell.SetBinding(ContentControl.ContentProperty, new System.Windows.Data.Binding { Converter = new RowConverter(this, current) });
        list.ItemTemplate = new DataTemplate { VisualTree = cell };
        root.Children.Add(list);
        Content = root;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) DialogResult = false; };
        Loaded += (_, _) =>
        {
            int at = current == null ? -1 : photos.IndexOf(current) / PerRow;
            if (at >= 0) list.ScrollIntoView(rows[at]);
        };
    }

    private sealed class RowConverter : System.Windows.Data.IValueConverter
    {
        private readonly PhotoPicker _w;
        private readonly Photo _current;
        public RowConverter(PhotoPicker w, Photo current) { _w = w; _current = current; }
        public object Convert(object value, Type t, object p, System.Globalization.CultureInfo c) => value is List<Photo> row ? _w.Row(row, _current) : null;
        public object ConvertBack(object value, Type t, object p, System.Globalization.CultureInfo c) => throw new NotSupportedException();
    }

    private FrameworkElement Row(List<Photo> row, Photo current)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        foreach (var p in row)
        {
            var b = new Border { Width = Size, Height = Size, Margin = new Thickness(0, 0, 8, 0), CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, ToolTip = p.FileName, BorderThickness = new Thickness(p == current ? 3 : 0) };
            b.SetResourceReference(Border.BackgroundProperty, "TileBg");
            b.SetResourceReference(Border.BorderBrushProperty, "Accent");
            void Apply(BitmapSource img) { if (img != null) b.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill }; }
            var thumb = Thumbnails.Get(p, Apply);
            if (thumb != null) Apply(thumb);
            if (p.IsVideo)
                b.Child = new TextBlock { Text = "", FontFamily = (FontFamily)Application.Current.FindResource("IconFont"), Foreground = Brushes.White, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var photo = p;
            b.MouseLeftButtonUp += (_, _) => { _picked = photo; DialogResult = true; };
            panel.Children.Add(b);
        }
        return panel;
    }

    /// <summary>The photo picked, or null.</summary>
    public static Photo Pick(Window owner, List<Photo> photos, Photo current, string title)
    {
        var w = new PhotoPicker(photos, current, title) { Owner = owner };
        return w.ShowDialog() == true ? w._picked : null;
    }
}
