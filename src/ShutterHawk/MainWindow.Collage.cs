using ShutterHawk.Library;
using ShutterHawk.Services;
using ShutterHawk.Views;

namespace ShutterHawk;

/// <summary>
/// Collages: photos placed freely on a page, made in their own window (<see cref="CollageEditor"/>) and listed under
/// Collages in the sidebar. Start one from a selection (right-click → Make a collage), from the viewer (C), or with
/// New collage.
/// </summary>
public partial class MainWindow
{
    private CollagesPage _collagesPage;

    private void InitCollages()
    {
        var store = CollageStore.Current;
        if (store == null) return;
        store.Changed += () =>
        {
            RefreshCollageCount();
            if (_view == LibraryView.Collages) { _collagesPage?.Refresh(); UpdateHeader(); }
        };
        RefreshCollageCount();
    }

    private void RefreshCollageCount()
    {
        var n = CollageStore.Current?.All.Count ?? 0;
        CountCollages.Text = n > 0 ? n.ToString("N0") : "";
    }

    private void ShowCollagesHost(bool show)
    {
        if (show)
        {
            _collagesPage ??= new CollagesPage(this);
            CollagesHost.Content = _collagesPage;
            CollagesHost.Visibility = Visibility.Visible;
        }
        else CollagesHost.Visibility = Visibility.Collapsed;
    }

    private (string title, string sub) CollagesHeader()
    {
        int n = CollageStore.Current?.All.Count ?? 0;
        return ("Collages", n == 0 ? "Photos placed however you like on a page" : n == 1 ? "1 collage" : $"{n:N0} collages");
    }

    /// <summary>Starts a collage with these photos (tidied into a grid to begin with) and opens it.</summary>
    public CollageEditor NewCollage(List<Photo> photos)
    {
        var store = CollageStore.Current;
        if (store == null) return null;
        var usable = photos.Where(p => !p.IsLocked && !p.IsTrashed && !p.Unreadable).Take(CollageDoc.MaxPieces).ToList();
        if (photos.Any(p => p.IsLocked)) ShowToast("Locked album items can't go in a collage, so they were left out.");
        var doc = new CollageDoc { Name = store.NewName() };
        double AspectOf(string id) => Lib.Get(id) is Photo p && p.DisplayWidth > 0 && p.DisplayHeight > 0 ? (double)p.DisplayWidth / p.DisplayHeight : 4.0 / 3;
        foreach (var p in usable) doc.Add(p.Id, AspectOf(p.Id));
        doc.Tidy(AspectOf);
        store.Put(doc);
        return OpenCollageEditor(doc.Id);
    }

    public CollageEditor OpenCollageEditor(string id)
    {
        var open = CollageEditor.Open.FirstOrDefault(e => e.Doc.Id == id);
        if (open != null) { open.Activate(); return open; }
        var editor = new CollageEditor(this, CollageStore.Current, id);
        editor.Show();
        return editor;
    }

    /// <summary>C in the viewer: a collage of the selected photos, or of this photo and the next three.</summary>
    private void CollageFromViewer()
    {
        if (_viewList.Count == 0) return;
        var photos = _selected.Count > 1 ? SelectedPhotos : _viewList.Skip(_viewIndex).Take(4).ToList();
        NewCollage(photos);
    }

    private void ViewerCollage_Click(object sender, RoutedEventArgs e) => CollageFromViewer();
}
