using System.Text.Json;

namespace ShutterHawk.Library;

/// <summary>One photo or video on a collage: where it is and how big, as fractions of the page.</summary>
public sealed class CollagePiece
{
    public string Photo { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double W { get; set; }
    public double H { get; set; }
    /// <summary>Turned a little, in degrees (−45 to 45), for a scrapbook look.</summary>
    public double Angle { get; set; }

    public CollagePiece Copy() => (CollagePiece)MemberwiseClone();
}

/// <summary>
/// A collage you made: photos placed freely on a page (drag them anywhere, resize them, put one on top of another).
/// The pieces are drawn in order, so the last is on top. Kept in %APPDATA%\ShutterHawk\collages.json.
/// The Android app uses the same layout (lib/collages.dart).
/// </summary>
public sealed class CollageDoc
{
    public const int MaxPieces = 30;
    public const double MinSize = 0.04;

    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = "Collage";
    public DateTime Created { get; set; } = DateTime.Now;
    public DateTime Modified { get; set; } = DateTime.Now;
    /// <summary>The page's width divided by its height.</summary>
    public double Aspect { get; set; } = 16.0 / 9;
    /// <summary>The page's colour, as #RRGGBB.</summary>
    public string Background { get; set; } = "#161618";
    /// <summary>A gap of the page's colour around each photo, as a fraction of the page's width (0 for none).</summary>
    public double Border { get; set; } = 0.006;
    public List<CollagePiece> Pieces { get; set; } = new();

    public static readonly (string Name, double Aspect)[] Shapes =
    {
        ("Wide (16:9)", 16.0 / 9), ("Standard (4:3)", 4.0 / 3), ("Square", 1), ("Portrait (3:4)", 3.0 / 4), ("Tall (9:16)", 9.0 / 16),
    };

    public static readonly (string Name, string Color)[] Backgrounds =
    {
        ("Black", "#000000"), ("Charcoal", "#161618"), ("Slate", "#2B3440"), ("White", "#FFFFFF"), ("Cream", "#F4EEDF"), ("Blush", "#F2D8D5"), ("Sage", "#D3DDCB"),
    };

    public CollageDoc Copy() => new()
    {
        Id = Id, Name = Name, Created = Created, Modified = Modified, Aspect = Aspect, Background = Background, Border = Border,
        Pieces = Pieces.Select(p => p.Copy()).ToList(),
    };

    /// <summary>A piece's height for width <paramref name="w"/> on this page, keeping the photo's shape.</summary>
    public double HeightFor(double w, double photoAspect) => w * Aspect / Math.Max(0.05, photoAspect);

    /// <summary>Adds a photo near the middle, a little offset from the last one added, on top.</summary>
    public CollagePiece Add(string photoId, double photoAspect)
    {
        double w = Math.Min(0.34, 0.5 * Math.Min(1, photoAspect / Aspect) + 0.1);
        double h = HeightFor(w, photoAspect);
        if (h > 0.6) { h = 0.6; w = h * photoAspect / Aspect; }
        int n = Pieces.Count;
        double x = Math.Clamp(0.5 - w / 2 + (n % 5 - 2) * 0.05, 0, 1 - w), y = Math.Clamp(0.5 - h / 2 + (n % 3 - 1) * 0.06, 0, Math.Max(0, 1 - h));
        var p = new CollagePiece { Photo = photoId, X = x, Y = y, W = w, H = h };
        Pieces.Add(p);
        return p;
    }

    /// <summary>
    /// Tidies the pieces into an even grid (the same layouts as before for up to 10; more get more rows), each photo as
    /// big as fits in its cell. Angles go back to straight.
    /// </summary>
    public void Tidy(Func<string, double> aspectOf)
    {
        int n = Pieces.Count;
        if (n == 0) return;
        List<Rect> cells;
        if (n <= CollageShape.Max) cells = CollageShape.Default(n).Rects(Aspect, 1);
        else
        {
            int cols = (int)Math.Ceiling(Math.Sqrt(n * Aspect)), rows = (int)Math.Ceiling((double)n / cols);
            cells = Enumerable.Range(0, n).Select(i => new Rect((double)(i % cols) / cols, (double)(i / cols) / rows, 1.0 / cols, 1.0 / rows)).ToList();
        }
        const double margin = 0.02;
        for (int i = 0; i < n; i++)
        {
            var c = cells[i];
            var p = Pieces[i];
            double a = aspectOf(p.Photo);
            double cw = Math.Max(0.02, c.Width - margin / Aspect), ch = Math.Max(0.02, c.Height - margin);
            // largest W with H = W * Aspect / a fitting in the cell
            double w = Math.Min(cw, ch * a / Aspect), h = HeightFor(w, a);
            p.W = w;
            p.H = h;
            p.X = c.X + (c.Width - w) / 2;
            p.Y = c.Y + (c.Height - h) / 2;
            p.Angle = 0;
        }
    }

    /// <summary>Puts a piece on top of the others.</summary>
    public void ToFront(CollagePiece p) { if (Pieces.Remove(p)) Pieces.Add(p); }
    public void ToBack(CollagePiece p) { if (Pieces.Remove(p)) Pieces.Insert(0, p); }

    /// <summary>Keeps at least a corner of every piece on the page, and sizes sensible.</summary>
    public void Clamp(CollagePiece p)
    {
        p.W = Math.Clamp(p.W, MinSize, 3);
        p.H = Math.Clamp(p.H, MinSize, 3);
        p.X = Math.Clamp(p.X, -p.W + 0.05, 0.95);
        p.Y = Math.Clamp(p.Y, -p.H + 0.05, 0.95);
        p.Angle = Math.Clamp(p.Angle, -45, 45);
    }
}

/// <summary>Your collages, saved as you change them.</summary>
public sealed class CollageStore
{
    public static CollageStore Current { get; set; }
    public string FilePath { get; }
    private List<CollageDoc> _docs = new();
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    public event Action Changed;

    public CollageStore(string file) => FilePath = file;

    public IReadOnlyList<CollageDoc> All => _docs.OrderByDescending(d => d.Modified).ToList();

    public void Load()
    {
        try { if (File.Exists(FilePath)) _docs = JsonSerializer.Deserialize<List<CollageDoc>>(File.ReadAllText(FilePath), Json) ?? new(); }
        catch { try { File.Copy(FilePath, FilePath + ".bad", true); } catch { } _docs = new(); }
        foreach (var d in _docs) d.Pieces ??= new();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(IOPath.GetDirectoryName(FilePath));
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_docs, Json));
            File.Move(tmp, FilePath, true);
        }
        catch { }
    }

    public CollageDoc Get(string id) => _docs.FirstOrDefault(d => d.Id == id);

    /// <summary>Saves a copy of <paramref name="doc"/> (new or changed).</summary>
    public void Put(CollageDoc doc)
    {
        var copy = doc.Copy();
        copy.Modified = DateTime.Now;
        doc.Modified = copy.Modified;
        int i = _docs.FindIndex(d => d.Id == doc.Id);
        if (i >= 0) _docs[i] = copy; else _docs.Add(copy);
        Save();
        Changed?.Invoke();
    }

    public void Delete(string id)
    {
        _docs.RemoveAll(d => d.Id == id);
        Save();
        Changed?.Invoke();
    }

    /// <summary>A name not used yet: "Collage", "Collage 2"…</summary>
    public string NewName(string start = "Collage")
    {
        if (_docs.All(d => d.Name != start)) return start;
        for (int i = 2; ; i++) if (_docs.All(d => d.Name != $"{start} {i}")) return $"{start} {i}";
    }
}
