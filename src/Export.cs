using System.Text.Json;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Skia.Helpers;
using SkiaSharp;

namespace IdeasBoard;

/// A board on paper: as one picture, or as a PDF with sharp words at any size.
public sealed partial class BoardView
{
    public enum Paper { Picture, Page, Book }
    sealed record Sheet(Note Board, Rect Part);
    Sheet? _paper;

    /// Writes a project, an album or the whole main board to a file. Works on a copy, so nothing on the screen changes.
    /// Null when it went well, otherwise what to tell the person.
    public static async Task<string?> Export(Note board, Paper how, string path, Action<int, int>? step = null)
    {
        var top = board; while (top.Parent != null) top = top.Parent;
        var root = JsonSerializer.Deserialize(JsonSerializer.Serialize(top, Compact.Note), Compact.Note)!; root.Link(); Note.CountVersion++;
        var view = new BoardView(new BoardFile { Root = root, Shape = Settings.Now.Shape }); var start = root.Find(board.Id)!;
        try
        {
            var sheets = new List<Sheet>(); view.Sheets(start, how == Paper.Book, how == Paper.Picture, sheets);
            if (sheets.Count == 0) return "There is nothing on this board to export yet.";
            // Written beside it first, so that a file that is there is only replaced by a finished one.
            var tmp = path + ".part";
            try
            {
                if (how == Paper.Picture)
                {
                    var part = sheets[0].Part; double s = Math.Min(3, Math.Min(Math.Sqrt(48e6 / (part.Width * part.Height)), 12000 / Math.Max(part.Width, part.Height)));
                    if (start.Album != null && s < 0.4) return "This album is too long for one picture. A PDF puts it on pages.";
                    using var map = new SKBitmap(new SKImageInfo((int)Math.Ceiling(part.Width * s), (int)Math.Ceiling(part.Height * s), SKColorType.Bgra8888, SKAlphaType.Premul));
                    using (var c = new SKCanvas(map)) await view.Print(c, sheets[0], s);
                    await Task.Run(() => { using var to = System.IO.File.Create(tmp); using var image = SKImage.FromBitmap(map); using var data = image.Encode(SKEncodedImageFormat.Png, 100); data.SaveTo(to); });
                }
                else
                {
                    using var to = System.IO.File.Create(tmp);
                    using var pdf = SKDocument.CreatePdf(to, new SKDocumentPdfMetadata { Title = Search.TitleOf(start), Creator = "Ideas Board", Creation = DateTime.Now, Modified = DateTime.Now, RasterDpi = 200, EncodingQuality = 88 });
                    for (int i = 0; i < sheets.Count; i++)
                    {
                        var p = sheets[i].Part; double f = Math.Min(1, 14000 / Math.Max(p.Width, p.Height)) * 0.75;   // a unit of the board is one pixel on screen
                        var c = pdf.BeginPage((float)(p.Width * f), (float)(p.Height * f)); c.Scale((float)(f / 2)); await view.Print(c, sheets[i], 2); pdf.EndPage();
                        step?.Invoke(i + 1, sheets.Count); if (i % 4 == 3) await Task.Delay(1);
                    }
                    pdf.Close();
                }
                System.IO.File.Move(tmp, path, true); return null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "The file could not be written: " + e.Message; }
            finally { try { System.IO.File.Delete(tmp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
        }
        finally { Pictures.Loaded -= view.Wake; }
    }

    /// What goes on each page. deep: also a page for every project and album inside.
    void Sheets(Note n, bool deep, bool one, List<Sheet> all)
    {
        if (all.Count >= 500 || n.Children.Count == 0) return;
        if (n.Album is { } a)
        {
            a.Open = a.Whole = true; foreach (var g in AlbumGroups(n)) a.Wide.Add(g.Key); Lay(n);
            double high = a.Panel.Height / n.K, tall = AlbumWide * 1.42;
            if (one || high <= tall * 1.25) all.Add(new Sheet(n, new Rect(0, 0, AlbumWide, high)));
            else
            {   // Pages end between two rows of covers.
                var starts = a.Rows.SelectMany(r => r.Items.Select((c, i) => c.Y <= r.Top + 1 ? r.Label - 10 : c.Y - 14)).Distinct().Order().ToList(); double from = 0;
                while (from < high - 1) { double to = high <= from + tall ? high : starts.LastOrDefault(y => y > from + 1 && y <= from + tall, from + tall); all.Add(new Sheet(n, new Rect(0, from, AlbumWide, to - from))); from = to; }
            }
            a.Open = false;
        }
        else
        {
            var b = n.ContentBounds()!.Value; var part = new Rect(new Point(b.x0, b.y0), new Point(b.x1, b.y1));
            if (n.Parent != null) part = new Rect(part.X, part.Y - PaperName, Math.Max(360, part.Width), part.Height + PaperName);
            all.Add(new Sheet(n, part.Inflate(n.Parent == null ? 70 : 56)));
        }
        if (deep) foreach (var c in n.Children.Where(c => c.IsProject).OrderBy(c => Math.Floor(c.Y / 300)).ThenBy(c => c.X)) Sheets(c, true, one, all);
    }

    async Task Print(SKCanvas c, Sheet sheet, double s)
    {
        _paper = sheet; var size = new Size(sheet.Part.Width * s, sheet.Part.Height * s); _cam = new Camera(sheet.Board, s, -sheet.Part.X * s, -sheet.Part.Y * s);
        if (sheet.Board.Album is { } a) { a.Open = true; _opens.Add(sheet.Board); }
        _placed = true; Measure(size); Arrange(new Rect(size)); _cam = new Camera(sheet.Board, s, -sheet.Part.X * s, -sheet.Part.Y * s);
        Task Once(SKCanvas on) { Dots.Scale = s; try { return DrawingContextHelper.RenderAsync(on, this, new Rect(size), new Vector(96, 96)); } finally { Dots.Scale = 1; } }
        // Once to have the pictures read, and again when they are there.
        using (var nothing = new SKNoDrawCanvas((int)size.Width + 1, (int)size.Height + 1)) for (int i = 0; i < 400; i++) { if (i > 0) await Task.Delay(25); if (Pictures.Reading) continue; await Once(nothing); if (!Pictures.Reading) break; }
        await Once(c);
        if (sheet.Board.Album is { } b) { b.Open = false; _opens.Remove(sheet.Board); }
        _paper = null;
    }

    const double PaperName = 90;
    void DrawPaper(DrawingContext g)
    {
        var view = new Rect(0, 0, VW, VH); var n = _cam.Board;
        if (n.Album is { } a)
        {
            if (Look.Glass) Ground(g, n, view, 1); else g.FillRectangle(B(Palette.Mix(Palette.Board(n), Palette.Panel, 0.62)), view); if (!Look.Glass) g.Custom(Dots.Build(view, _cam.TX, _cam.TY, _cam.S, [], 0.5, _glow, 0));
            DrawRows(g, n, _cam, view, view, view, 1); return;
        }
        Ground(g, n, view, 1); DrawInside(g, _cam, view, 1, 0);
        if (n.Parent == null || _paper is not { } sheet) return;
        // The name of the project stands at the top of its page.
        using (g.PushTransform(Matrix.CreateScale(_cam.S, _cam.S)))
        {
            double w = Math.Max(20, sheet.Part.Width - 112); using var name = new TextLayout(Search.TitleOf(n), ProjectFace, Look.ProjectSize(36), B(Palette.Ink), TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: w, maxLines: 1, lineHeight: 42); name.Draw(g, new Point(56, 50));
            if (!string.IsNullOrWhiteSpace(n.Body)) using (var about = new TextLayout(Rich.Plain(n.Body).Split('\n')[0], TextFace, 17, B(Palette.SoftInk), TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: w, maxLines: 1, lineHeight: 22)) about.Draw(g, new Point(56, 94));
        }
    }
}
