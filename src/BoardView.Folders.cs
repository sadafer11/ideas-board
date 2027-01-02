using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;

namespace IdeasBoard;

/// Folders of this PC as albums: every folder in one is an album of its own, read when it is opened.
public sealed partial class BoardView
{
    const double TileShape = 0.72;
    /// An album of a folder was opened, so what is in it should be read.
    public event Action<Note>? FolderOpened;
    /// The person wants to see it in the file manager.
    public event Action<Note>? FolderRequested;
    /// The person wants to choose files for it.
    public event Action<Note>? FilesRequested;
    /// These cards were put into a folder, so their files are to be copied there. The cards stay where they are.
    public event Action<IReadOnlyList<Note>, Note>? FilesDropped;
    /// Files were hidden here only, and are wanted back.
    public event Action<Note>? HiddenRequested;
    /// The folder one has open, the innermost one.
    public Note? OpenFolder => _opens.Count > 0 && IsFolder(_opens[^1]) ? _opens[^1] : null;
    /// The folder that files from outside are held over.
    public Note? Aimed { get; private set; }
    public void Aim(Note? n) { if (Aimed == n) return; Aimed = n; Redraw(); }

    /// The folder that files at a point of the window would go into: one that is open there, or a closed one under it.
    public Note? FolderAt(Point p)
    {
        if (UnderMouse(p) is { } n) return IsFolder(n) ? n : IsFolder(Current) && PanelAt(p) == n.Parent ? n.Parent : n.Parent is { } there && IsFolder(there) ? there : null;
        return PanelAt(p) is { } open && IsFolder(open) ? open : null;
    }
    /// The file on this PC that a card stands for, and what it should be called.
    public static (string Path, string Name)? FileOf(Note n)
    {
        if (n.Kind == ElementKind.File && n.FilePath is { } f) return (f, System.IO.Path.GetFileName(f));
        if (n.Kind != ElementKind.Image || n.Media is not { } m) return null; var type = System.IO.Path.GetExtension(m); var name = n.FileName is { Length: > 0 } was ? was : n.Title is { Length: > 0 } t ? t : "Picture";
        if (Pictures.IsPicture(name)) name = System.IO.Path.GetFileNameWithoutExtension(name); return (System.IO.Path.Combine(Store.Media, m), name + type);
    }
    /// Whether this card is a file or folder that really lies in the folder it is shown in.
    public static bool IsReal(Note n) => n.Parent is { } p && IsFolder(p) && n.Thing?.Of == Sets.Folder;

    public int HiddenIn(Note a) { var here = a.Children.Where(c => c.Thing != null).Select(c => c.Thing!.Id).ToHashSet(); return a.Shelf?.Had.Count(k => !here.Contains(k)) ?? 0; }
    /// Files that were put out of sight here come back.
    public void ShowHidden(Note a)
    {
        if (Busy || !IsFolder(a)) return; var here = a.Children.Where(c => c.Thing != null).Select(c => c.Thing!.Id).ToHashSet(); Push(Snapshot()); a.Shelf!.Had.RemoveAll(k => !here.Contains(k)); Changed(a); HiddenRequested?.Invoke(a);
    }
    /// New files of a folder are shown even when one of that name was hidden before.
    public void Expect(Note a, IEnumerable<string> paths) { if (a.Shelf is { } s) { var new_ = paths.ToHashSet(StringComparer.OrdinalIgnoreCase); var here = a.Children.Where(c => c.Thing != null).Select(c => c.Thing!.Id).ToHashSet(); s.Had.RemoveAll(k => new_.Contains(k) && !here.Contains(k)); } }
    /// Selects what was just added to an open folder, and rolls to it.
    public void ShowNew(Note a, IReadOnlyList<string> paths)
    {
        if (Busy || _opens.Count == 0 || _opens[^1] != a) return; var all = a.Children.Where(c => c.Thing is { } t && paths.Contains(t.Id, StringComparer.OrdinalIgnoreCase)).ToList(); if (all.Count == 0) return;
        if (Current == a.Parent) _cam = _cam.ToChild(a); if (Current == a) { PickAll(all); BringIntoView(); }
    }
    /// The files behind these cards are gone from the folder, so the cards go as well.
    public void Gone(IReadOnlyList<Note> list)
    {
        if (list.Count == 0) return; var home = list[0].Parent;
        foreach (var n in list) { if (n.Parent is not { } p) continue; if (_opens.Contains(n)) CloseAlbum(n, false); _shown.Remove(n); p.Shelf?.Had.Remove(n.Thing?.Id ?? ""); Activity.Add("deleted", n); Leave(p, n); }
        Selected = null; _hover = null; if (home != null) Changed(home);
    }
    /// Something is being moved, so nothing may be added right now. A view that is moving is fine.
    public bool Handling => _lift != null || _resizing != null || _slide != null;

    /// The board that albums inside each other lie on.
    static Note Under(Note n) { while (n.Album != null && n.Parent != null) n = n.Parent; return n; }
    static Camera Around(Camera c) { while (c.Board.Album != null && c.Board.Parent != null) c = c.ToParent(); return c; }
    internal static bool IsFolder(Note n) => Sets.FolderOf(n) != null;
    /// Its color as the menus show it.
    internal static Color DotOf(Note n) => IsFolder(n) ? Palette.Folder(n).Front : Palette.Card(n);
    internal static bool IsTile(Note n) => n.Kind == ElementKind.File && n.Thing?.Of == Sets.Folder;

    /// Makes an album of a card that stands for a folder.
    static void Unfold(Note n, string path)
    {
        n.Kind = ElementKind.Text; n.Body = ""; n.FileName = n.FilePath = n.Media = null; n.MediaW = n.MediaH = n.CoverShape = 0; if (n.Color == 0 && n.CustomHue == null) n.Color = 1;
        n.Shelf = new ShelfInfo { Of = Sets.Mark + Sets.Folder + ":" + path }; MakeAlbum(n, "");
    }
    public void AsFolder(Note n, string path) { if (Busy) return; Push(Snapshot()); Unfold(n, path); Measure(n); n.MakeRoom(); Changed(n); }

    /// Brings every album of this folder up to date. Cards that were taken out by hand stay away.
    public int FillFolder(ThingSet s)
    {
        int added = 0; var now = s.Things.DistinctBy(t => t.Info.Id).ToDictionary(t => t.Info.Id, t => t.Info);
        foreach (var a in Everything().Where(n => n.Album != null && n.Shelf?.Of == s.Shelf).ToList())
        {
            if (s.Whole)
            {
                foreach (var c in a.Children.Where(c => c.Thing != null && !now.ContainsKey(c.Thing.Id)).ToList())
                {   // Someone may be looking in a folder that is gone.
                    if (_opens.Contains(c)) CloseAlbum(c, false); _shown.Remove(c); if (Selected == c) Selected = null; Leave(a, c);
                }
                a.Shelf!.Had.RemoveAll(k => !now.ContainsKey(k));
            }
            foreach (var c in a.Children)
            {
                if (c.Thing is not { } i || !now.TryGetValue(i.Id, out var info)) continue;
                if (c.Kind == ElementKind.File && info.Fact == "Folder") { Unfold(c, i.Id); c.Thing = info; Measure(c); continue; }
                if (c.Kind == ElementKind.File && c.CoverShape != TileShape) { c.W = CardWide; c.CoverShape = TileShape; Forget(c); }
                if (!i.Same(info)) { c.Thing = info; if (c.Kind == ElementKind.File) { c.Body = info.Fact ?? ""; c.Media = null; c.MediaW = c.MediaH = 0; } Forget(c); }
                Measure(c);
            }
            var had = a.Shelf!.Had.ToHashSet(); var fresh = s.Things.Where(t => had.Add(t.Info.Id)).ToList();
            foreach (var t in fresh) { var c = Sets.Card(t); c.Parent = a; c.VK = c.K; Measure(c); c.Appear = 0.6; a.Children.Add(c); a.Shelf.Had.Add(t.Info.Id); }
            added += fresh.Count; a.Album!.Read = true;
        }
        Note.CountVersion++; _hover = null; LayOpen(); ContentChanged?.Invoke(); ViewChanged?.Invoke(); Wake(); return added;
    }

    // ---------- drawing ----------

    static readonly string[] Pics = [".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".heic", ".heif", ".svg", ".psd", ".tif", ".tiff", ".ico"], Films_ = [".mp4", ".mov", ".mkv", ".avi", ".webm", ".wmv", ".m4v"], Sounds = [".mp3", ".wav", ".flac", ".m4a", ".ogg", ".aac"], Words_ = [".txt", ".md", ".markdown", ".docm", ".xlsm", ".tsv", ".pptm", ".doc", ".docx", ".pdf", ".rtf", ".odt", ".html", ".csv", ".xlsx", ".pptx"];
    internal static string SignOf(string name) { var e = System.IO.Path.GetExtension(name).ToLowerInvariant(); return Pics.Contains(e) ? "image" : Films_.Contains(e) ? "run" : Sounds.Contains(e) ? "music" : Playable.OfType(e) is { } kind && kind is Playable.Zip or Playable.Code or Playable.Solid ? kind == Playable.Zip ? "zip" : kind == Playable.Code ? "code" : "solid" : Words_.Contains(e) ? "page" : "file"; }
    internal static bool IsIcon(Note n) => n.Media?.StartsWith(Thumbnails.IconMark, StringComparison.Ordinal) == true;

    /// A file: what is in it when Windows can show that, or else its icon.
    void DrawTile(DrawingContext g, Note n, Rect box, double corner, double strength = 1)
    {
        bool missing = true, icon = IsIcon(n); var image = n.Media == null ? null : Pictures.Get(n.Media, Math.Max(box.Width, box.Height) * Scaling, out missing); if (missing) PosterWanted?.Invoke(n);
        var name = n.FilePath ?? n.Title; var sign = SignOf(name);
        if (image != null && !icon)
        {   // The top of a page says more than its middle.
            var full = FullPicture(n, box); if (sign != "image" && full.Height > box.Height) full = full.WithY(box.Y);
            g.Custom(new PictureOperation(image, full, box, corner, 1, strength)); return;
        }
        bool plain = n.Color == 0 && n.CustomHue == null; g.DrawRectangle(B(Look.Glass ? Palette.Fade(plain ? Palette.Ink : Palette.Led(n), 0.06) : Palette.Mix(Palette.Panel, plain ? Palette.Edge : Palette.Card(n), 0.4)), null, new RoundedRect(box, corner));
        double side = Math.Min(box.Width, box.Height) * (image != null ? 0.58 : 0.4); if (side < 3) return; var at = new Rect(box.Center.X - side / 2, box.Center.Y - side / 2, side, side);
        if (image != null) g.Custom(new PictureOperation(image, at, at, 0, 1, strength)); else DotIcon.Draw(g, sign, at, Palette.Mix(Palette.SoftInk, Palette.Ink, 0.3), Palette.Accent);
    }

    /// A folder among the files of another one: as large as they are, with its name and how much is in it.
    void FolderTile(DrawingContext g, Note n, Rect r, double s)
    {
        var box = new Rect(r.X + Pad * s, r.Y + Pad * s, r.Width - 2 * Pad * s, (r.Width - 2 * Pad * s) * TileShape); if (n == _hover && _lift == null || Aimed == n) g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.07)), null, new RoundedRect(r, Rounds.Value(Rounds.Panel) * s));
        using (g.PushOpacity(Smooth(0, 0.9, n.Appear)))
        {
            DrawFolder(g, n, box.Center - new Point(0, 4 * s), s * 0.66, n.Album!.Fan); if (s < 0.28) return;
            Line(g, Search.TitleOf(n), TitleFace, 16, Palette.Ink, box.X, box.Bottom + 8 * s, s, box.Width / s); Line(g, CountOf(n) is "Folder" ? "Folder" : "Folder  ·  " + CountOf(n), ButtonFace, 12, Palette.SoftInk, box.X, box.Bottom + 31 * s, s, box.Width / s);
        }
    }

    /// A folder with the first things in it looking out.
    void DrawFolder(DrawingContext g, Note n, Point mid, double s, double fan)
    {
        double w = 178 * s, h = 124 * s, tab = 15 * s, r = 13 * s; var all = new Rect(mid.X - w / 2, mid.Y - h / 2 + 14 * s, w, h);
        var (front, back) = Palette.Folder(n);
        g.DrawRectangle(B(back), null, new RoundedRect(new Rect(all.X, all.Y - tab, w * 0.42, tab * 2 + r), r * 0.8)); g.DrawRectangle(B(back), null, new RoundedRect(all, r));
        var inside = InAlbum(n).Where(c => c.Album == null).OrderByDescending(c => c.Media != null && !IsIcon(c) ? 2 : IsTile(c) && SignOf(c.Title) == "image" ? 1 : 0).Take(3).ToList(); double k = s * 0.6;
        for (int i = inside.Count - 1; i >= 0; i--)
        {
            double dx = inside.Count == 1 ? 0 : (i == 0 ? 0 : i == 1 ? 50 : -50) * s, up = (i == 0 ? 40 : 32) + 9 * fan, turn = i == 0 ? 0 : i == 1 ? 7 : -7;
            using (g.PushTransform(Matrix.CreateRotation(turn * Math.PI / 180) * Matrix.CreateTranslation(mid.X + dx, mid.Y + 14 * s - up * s))) DrawCover(g, inside[i], k, Palette.Mix(Palette.Panel, Palette.Edge, 0.15));
        }
        double lip = (inside.Count > 0 ? 34 : 20) * s; var face = new Rect(all.X, all.Y + lip, w, h - lip);
        g.DrawRectangle(B(front), new ImmutablePen(new ImmutableSolidColorBrush(Palette.Fade(Colors.White, 0.28)), Math.Max(0.5, 1.2 * s)), new RoundedRect(face, r));
    }
}
