namespace IdeasBoard;

/// Ready-made sizes, so that things can match each other.
public sealed partial class BoardView
{
    public static readonly string[] Sizes = ["Small", "Medium", "Large", "Extra large"];
    static readonly double[] Notes_ = [180, 260, 360, 500], Pictures_ = [150, 260, 400, 600], Projects_ = [240, 340, 460, 640], Marks_ = [100, 160, 240, 360];
    const double NoteTall = 0.62, ProjectTall = 0.64, BoxTall = 0.65;

    static bool Even(Note n) => n.IsProject && n.Form is Shape.Circle or Shape.Square or Shape.Hexagon;
    static double High(Note n, double w) => n.Kind == ElementKind.Image ? 0 : !n.IsProject ? w * NoteTall : n.Form switch { Shape.Circle or Shape.Square => w, Shape.Hexagon => w * 0.87, Shape.Pill => w * 0.5, _ => w * ProjectTall };
    static bool CanSize(Note n) => n.Album == null && n.Parent?.Album == null;
    static double WidthOf(Note n, int size) => (n.Kind == ElementKind.Image ? Pictures_ : n.IsProject ? Projects_ : Notes_)[size];

    /// Which ready-made size it has, or -1.
    public static int SizeOf(Note n)
    {
        for (int i = 0; i < Sizes.Length; i++) { double w = WidthOf(n, i); if (Math.Abs(n.W - w) < 0.5 && (n.Kind == ElementKind.Image || Math.Abs((n.IsProject ? n.H : n.Least) - High(n, w)) < 0.5)) return i; }
        return -1;
    }
    public static int SizeOf(Mark m) => m.HasText ? Array.FindIndex(Marks_, w => Math.Abs(m.W - w) < 0.5 && Math.Abs(m.H - (m.Kind == MarkKind.Box ? w * BoxTall : w)) < 0.5) : -1;

    /// Around its middle. A note is never lower than its words need.
    static void Put(Note n, double w, double h)
    {
        var c = n.Box.Center;
        if (n.IsProject) { n.SetBox(new(c.X - w / 2, c.Y - h / 2, w, h)); return; }
        n.W = w; if (n.Kind == ElementKind.Image) n.H = n.IsRoundPicture || n.MediaW <= 0 ? w : w * n.MediaH / n.MediaW; else { n.Least = h; Measure(n); }
        n.X = c.X - n.W / 2; n.Y = c.Y - n.H / 2;
    }
    void Resized(IReadOnlyList<Note> list, Action<Note> how, bool level = false)
    {
        list = list.Where(CanSize).ToList(); if (Busy || list.Count == 0) return; Push(Snapshot());
        foreach (var n in list) how(n);
        // Where one needs more room for its words, the others of its kind get as much.
        if (level) foreach (var alike in list.Where(n => !n.IsProject && n.Kind != ElementKind.Image && n.Film == null && n.Book == null).GroupBy(n => n.W)) { double most = alike.Max(n => n.H); foreach (var n in alike) if (n.H < most - 0.5) Put(n, n.W, most); }
        foreach (var n in list) { Activity.Add("edited", n); Changed(n); } Current.Refit(); Wake(); ViewChanged?.Invoke();
    }
    public void SetSize(IReadOnlyList<Note> list, int size) => Resized(list, n => { double w = WidthOf(n, size); Put(n, w, High(n, w)); }, true);
    /// All as large as the largest of them. Round and square ones and pictures keep their form and take the width.
    public void SameSize(IReadOnlyList<Note> list)
    {
        list = list.Where(CanSize).ToList(); if (list.Count < 2) return; double w = list.Max(n => n.W); var flat = list.Where(n => n.Kind != ElementKind.Image && !Even(n)).ToList(); double h = flat.Count == 0 ? 0 : flat.Max(n => n.H);
        Resized(list, n => Put(n, w, Even(n) ? High(n, w) : h), true);
    }
    public void FitWords(IReadOnlyList<Note> list) => Resized(list.Where(n => n.Least > 0).ToList(), n => { double y = n.Y; n.Least = 0; Measure(n); n.Y = y; });
    public void SetSize(Mark m, int size) => ChangeMark(m, x => { double w = Marks_[size], h = x.Kind == MarkKind.Box ? w * BoxTall : w; x.X += (x.W - w) / 2; x.Y += (x.H - h) / 2; x.W = w; x.H = h; });
    /// A picture alone on the board, or things that lie in an album, have their size from elsewhere.
    public bool Sizable(IReadOnlyList<Note> list) => list.Any(CanSize);
}
