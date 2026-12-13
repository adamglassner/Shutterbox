namespace ShutterHawk.Library;

/// <summary>
/// How a collage of up to 10 photos is laid out: lines (rows, or columns) of cells, each with a size you can change by
/// dragging the borders between them. The default for each count is a few even rows (3 is one big photo and two small).
/// A tall screen gets the same layout turned on its side. The Android app uses the same model (lib/screens/collage.dart).
/// </summary>
public sealed class CollageShape
{
    public const int Max = 10;
    public const double MinShare = 0.12;

    /// <summary>True when the lines are columns (side by side) rather than rows, on a wide screen.</summary>
    public bool Columns { get; set; }
    /// <summary>How much of the height (or width) each line gets.</summary>
    public List<double> Lines { get; set; } = new();
    /// <summary>For each line, how much of it each cell gets.</summary>
    public List<List<double>> Cells { get; set; } = new();

    // cells in each line, for a wide screen
    private static readonly int[][] Defaults =
    {
        new[] { 1 }, new[] { 2 }, new[] { 1, 2 }, new[] { 2, 2 }, new[] { 2, 3 },
        new[] { 3, 3 }, new[] { 3, 4 }, new[] { 4, 4 }, new[] { 3, 3, 3 }, new[] { 3, 4, 3 },
    };

    public int Count => Cells.Sum(c => c.Count);

    public static CollageShape Default(int count)
    {
        int n = Math.Clamp(count, 1, Max);
        var lines = Defaults[n - 1];
        return new CollageShape
        {
            Columns = n == 3, // one big photo on the left, two stacked beside it
            Lines = lines.Select(_ => 1.0).ToList(),
            Cells = lines.Select(k => Enumerable.Repeat(1.0, k).ToList()).ToList(),
        };
    }

    /// <summary>A copy that's safe to use: the right count, no tiny or broken sizes.</summary>
    public static CollageShape Valid(CollageShape s, int count)
    {
        if (s == null || s.Count != Math.Clamp(count, 1, Max) || s.Lines.Count != s.Cells.Count || s.Cells.Any(c => c.Count == 0)
            || s.Lines.Concat(s.Cells.SelectMany(c => c)).Any(v => double.IsNaN(v) || v <= 0))
            return Default(count);
        return new CollageShape { Columns = s.Columns, Lines = s.Lines.ToList(), Cells = s.Cells.Select(c => c.ToList()).ToList() };
    }

    /// <summary>Whether the lines run across the screen as rows here (a tall screen swaps rows and columns).</summary>
    public bool RowsOn(double width, double height) => Columns == height > width;

    /// <summary>The cells, in order, as fractions (0 to 1) of a <paramref name="width"/> by <paramref name="height"/> area.</summary>
    public List<Rect> Rects(double width, double height)
    {
        bool rows = RowsOn(width, height);
        var list = new List<Rect>();
        double lineTotal = Lines.Sum(), at = 0;
        for (int l = 0; l < Lines.Count; l++)
        {
            double size = Lines[l] / lineTotal, total = Cells[l].Sum(), along = 0;
            foreach (var w in Cells[l])
            {
                double share = w / total;
                list.Add(rows ? new Rect(along, at, share, size) : new Rect(at, along, size, share));
                along += share;
            }
            at += size;
        }
        return list;
    }

    /// <summary>Moves the border after line <paramref name="line"/> by <paramref name="delta"/> (a fraction of the whole).</summary>
    public void MoveLineBorder(int line, double delta) => Move(Lines, line, delta);

    /// <summary>Moves the border after cell <paramref name="cell"/> of line <paramref name="line"/>.</summary>
    public void MoveCellBorder(int line, int cell, double delta) => Move(Cells[line], cell, delta);

    private static void Move(List<double> sizes, int i, double delta)
    {
        if (i < 0 || i + 1 >= sizes.Count) return;
        double total = sizes.Sum();
        double a = sizes[i] / total + delta, b = sizes[i + 1] / total - delta;
        double pair = sizes[i] / total + sizes[i + 1] / total;
        a = Math.Clamp(a, MinShare, pair - MinShare);
        b = pair - a;
        for (int k = 0; k < sizes.Count; k++) sizes[k] /= total;
        sizes[i] = a;
        sizes[i + 1] = b;
    }

    public string Save() => System.Text.Json.JsonSerializer.Serialize(this);

    public static CollageShape Load(string json, int count)
    {
        try { return Valid(System.Text.Json.JsonSerializer.Deserialize<CollageShape>(json ?? ""), count); }
        catch { return Default(count); }
    }
}
