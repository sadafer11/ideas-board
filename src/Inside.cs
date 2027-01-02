using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace IdeasBoard;

/// The words inside a document: PDF, Word, Excel, PowerPoint, OpenDocument, e-books, web pages and plain text. Files are only read.
public static partial class Inside
{
    const int MostWords = 1_500_000; const long MostBytes = 80_000_000;
    static readonly HashSet<string> Plain = new(StringComparer.OrdinalIgnoreCase) { ".txt", ".md", ".markdown", ".csv", ".tsv", ".log", ".json", ".xml", ".yaml", ".yml", ".ini", ".srt", ".vtt", ".tex", ".js", ".ts", ".cs", ".py", ".css", ".sql", ".sh", ".bat", ".ps1" };
    static readonly HashSet<string> Packed = new(StringComparer.OrdinalIgnoreCase) { ".docx", ".docm", ".dotx", ".xlsx", ".xlsm", ".pptx", ".pptm", ".odt", ".ods", ".odp", ".epub" };
    public static bool Knows(string path) => System.IO.Path.GetExtension(path) is var e && (e.ToLowerInvariant() is ".pdf" or ".rtf" or ".html" or ".htm" || Plain.Contains(e) || Packed.Contains(e));
    /// Reading a file that is only online would download it, so those are left alone.
    public static bool IsHere(FileInfo f) => ((int)f.Attributes & (0x1000 | 0x40000 | 0x400000)) == 0;

    /// null when it can't be read. The pages of a PDF are parted by a form feed.
    public static string? Read(string path)
    {
        try
        {
            var f = new FileInfo(path); if (!f.Exists || f.Length > MostBytes) return null; var kind = f.Extension.ToLowerInvariant(); using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); string text;
            if (kind == ".pdf") text = Pdf(file); else if (Packed.Contains(kind)) text = Zipped(file, kind);
            else { using var r = new StreamReader(file, Encoding.UTF8, true); var many = new char[Math.Min(MostWords, f.Length + 1)]; int n = r.ReadBlock(many, 0, many.Length); text = new string(many, 0, n); if (text.Contains('\uFFFD')) { file.Position = 0; using var old = new StreamReader(file, Encoding.Latin1, false); n = old.ReadBlock(many, 0, many.Length); text = new string(many, 0, n); } if (kind == ".rtf") text = Rtf(text); else if (kind is ".html" or ".htm") text = Html(text); }
            return Tidy(text);
        }
        // A broken document can fail in any way its reader did not think of; it is only one that is not found then.
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }
    static string Tidy(string s) { s = Blanks().Replace(s.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\u00AD", "").Replace("\0", ""), " "); s = Lines().Replace(Broken().Replace(s, ""), "\n"); return (s.Length > MostWords ? s[..MostWords] : s).Trim(' ', '\n'); }
    /// A word that was broken at the end of a line is one word again.
    [GeneratedRegex(@"(?<=\p{Ll})- ?\n ?(?=\p{Ll})")] private static partial Regex Broken();
    [GeneratedRegex(@"[ \t\u00A0]+")] private static partial Regex Blanks();
    [GeneratedRegex(@" ?\n[ \n]*")] private static partial Regex Lines();

    static string Pdf(Stream file)
    {
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(file, new UglyToad.PdfPig.ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true }); var all = new StringBuilder();
        foreach (var page in pdf.GetPages()) { if (all.Length > MostWords) break; if (page.Number > 1) all.Append('\f'); try { all.Append(UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor.ContentOrderTextExtractor.GetText(page)); } catch (Exception e) when (e is not OutOfMemoryException) { all.Append(page.Text); } }
        return all.ToString();
    }

    static string Zipped(Stream file, string kind)
    {
        using var zip = new ZipArchive(file, ZipArchiveMode.Read); var all = new StringBuilder();
        bool Wanted(string n) => kind switch { ".docx" or ".docm" or ".dotx" => n is "word/document.xml" or "word/footnotes.xml" or "word/endnotes.xml" or "word/comments.xml" || n.StartsWith("word/header") || n.StartsWith("word/footer"), ".xlsx" or ".xlsm" => n == "xl/sharedStrings.xml" || n == "xl/workbook.xml" || n.StartsWith("xl/worksheets/sheet"), ".pptx" or ".pptm" => n.StartsWith("ppt/slides/slide") || n.StartsWith("ppt/notesSlides/notesSlide"), ".epub" => n.EndsWith("html") || n.EndsWith(".htm"), _ => n == "content.xml" };
        static (int, string) Place(string n) { var d = Regex.Match(n, @"(\d+)\.xml$"); return (d.Success ? int.Parse(d.Groups[1].Value) : 0, n); }
        foreach (var e in zip.Entries.Where(e => Wanted(e.FullName) && e.Length < MostBytes).OrderBy(e => Place(e.FullName)))
        {
            if (all.Length > MostWords) break; using var s = e.Open(); if (all.Length > 0) all.Append('\n');
            if (kind == ".epub") { using var r = new StreamReader(s); all.Append(Html(r.ReadToEnd())); } else Xml(s, all, e.FullName.StartsWith("xl/"));
        }
        return all.ToString();
    }
    /// The words of an office document. A paragraph, a cell or a line ends one line.
    static void Xml(Stream s, StringBuilder all, bool sheet)
    {
        using var x = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, CheckCharacters = false }); string? cell = null;
        while (x.Read() && all.Length < MostWords)
            switch (x.NodeType)
            {
                case XmlNodeType.Element: if (x.LocalName is "tab" or "s" && !sheet) all.Append(' '); else if (x.LocalName is "br" or "line-break") all.Append('\n'); else if (sheet && x.LocalName == "sheet") all.Append(x.GetAttribute("name")).Append('\n'); else if (sheet && x.LocalName == "c") cell = x.GetAttribute("t"); else if (sheet && x.LocalName == "f") x.Skip(); break;
                // In a sheet the words lie elsewhere, and a cell only has their number.
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace: if (!(sheet && cell == "s")) all.Append(x.Value); break;
                case XmlNodeType.EndElement: if (x.LocalName is "p" or "h" or "si" or "c" or "table-cell") all.Append('\n'); if (sheet && x.LocalName == "c") cell = null; break;
            }
    }
    static string Html(string s) => System.Net.WebUtility.HtmlDecode(Tags_().Replace(Breaks().Replace(Hidden().Replace(s, " "), "\n"), " "));
    [GeneratedRegex(@"<(script|style|head)\b.*?</\1\s*>|<!--.*?-->", RegexOptions.Singleline | RegexOptions.IgnoreCase)] private static partial Regex Hidden();
    [GeneratedRegex(@"</?(p|div|br|li|h\d|tr|td|th|section|article)\b[^>]*>", RegexOptions.IgnoreCase)] private static partial Regex Breaks();
    [GeneratedRegex(@"<[^>]*>")] private static partial Regex Tags_();
    static string Rtf(string s)
    {
        s = Regex.Replace(s, @"\{\\(\*|fonttbl|colortbl|stylesheet|info|pict)(?:[^{}]|\{[^{}]*\})*\}", ""); s = Regex.Replace(s, @"\\'([0-9a-fA-F]{2})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString()); s = Regex.Replace(s, @"\\u(-?\d+) ?\??", m => ((char)(ushort)int.Parse(m.Groups[1].Value)).ToString());
        s = Regex.Replace(s, @"\\(par|line|cell|row)\b ?", "\n"); return Regex.Replace(Regex.Replace(s, @"\\[a-zA-Z]+-?\d* ?", ""), @"[{}]|\\(?=[{}\\])", "");
    }

    // ---------- kept, so that a document is only read once ----------

    static string Kept => Path.Combine(Store.Folder, "words");
    static string PlaceOf(string path) => Path.Combine(Kept, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToLowerInvariant())))[..32] + ".gz");
    /// The words of a file, from the last time it was read when it did not change since. Empty when there are none.
    public static string Words(FileInfo f)
    {
        var place = PlaceOf(f.FullName); string stamp = f.LastWriteTimeUtc.Ticks + " " + f.Length;
        try { if (File.Exists(place)) { using var r = new StreamReader(new GZipStream(File.OpenRead(place), CompressionMode.Decompress)); if (r.ReadLine() == stamp) return r.ReadToEnd(); } } catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { }
        var text = Read(f.FullName) ?? "";
        try { Directory.CreateDirectory(Kept); var tmp = place + "." + Environment.CurrentManagedThreadId + ".tmp"; using (var w = new StreamWriter(new GZipStream(File.Create(tmp), CompressionLevel.Fastest))) { w.WriteLine(stamp); w.Write(text); } File.Move(tmp, place, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return text;
    }
    /// The words of files that are no longer on any board do not stay for ever.
    public static void Thin() { try { if (Directory.Exists(Kept)) foreach (var f in new DirectoryInfo(Kept).EnumerateFiles()) if (f.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-120)) f.Delete(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
}

/// A word found inside a file, and the card to go to.
public sealed record DeepHit(Note Note, string File, string Snippet, int Page);

/// All documents on some boards with their words, read bit by bit beside everything else.
public sealed class DeepSearch
{
    readonly record struct Doc(Note Note, string File, string Text, string Folded, string Name);
    readonly List<Doc> _all = []; readonly CancellationTokenSource _stop = new(); public int Done { get; private set; } public int All { get; private set; } public int Online { get; private set; } public bool Ready { get; private set; }
    public void Stop() => _stop.Cancel();

    /// The documents of a board: its file cards, and what lies in the folders on it.
    static List<(Note Note, string Path)> FilesOf(IEnumerable<Note> roots)
    {
        var all = new List<(Note, string)>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var folders = new List<(Note, string)>();
        void Walk(Note n) { foreach (var c in n.Own) { if (Sets.FolderOf(c) is { } f) folders.Add((c, f)); else if (c.FilePath is { } p && Inside.Knows(p) && seen.Add(p)) all.Add((c, p)); Walk(c); } } foreach (var r in roots) Walk(r);
        foreach (var (n, path) in folders)
            try { foreach (var f in Directory.EnumerateFiles(path, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 6, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint }).Take(5000)) if (Inside.Knows(f) && seen.Add(f)) all.Add((n, f)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return all;
    }

    /// told: something more can be found now. It comes on the thread this was called on.
    public async Task Read(List<Note> roots, Action told)
    {
        // Which files there are is asked of the boards here, and the folders are looked through elsewhere.
        var files = await Task.Run(() => FilesOf(roots)); All = files.Count; if (_stop.IsCancellationRequested) return; told(); var since = Environment.TickCount64;
        foreach (var few in files.Chunk(Math.Clamp(Environment.ProcessorCount / 2, 1, 4)))
        {
            var got = await Task.WhenAll(few.Select(f => Task.Run(() => { try { var i = new FileInfo(f.Path); if (!i.Exists) return (Here: true, Doc: default(Doc?)); if (!Inside.IsHere(i)) return (false, null); var t = Inside.Words(i); return (true, t == "" ? null : new Doc(f.Note, f.Path, t, Search.Fold(t), Search.Fold(Path.GetFileName(f.Path)))); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return (true, null); } })));
            if (_stop.IsCancellationRequested) return; Done += few.Length; foreach (var (here, doc) in got) { if (!here) Online++; if (doc is { } d) _all.Add(d); }
            if (Environment.TickCount64 - since > 350) { since = Environment.TickCount64; told(); }
        }
        Ready = true; told(); _ = Task.Run(Inside.Thin);
    }

    /// Every word has to be in the file or its name, and at least one of them inside.
    public List<DeepHit> Find(string[] words, int most)
    {
        var list = new List<(int Score, DeepHit Hit)>(); if (words.Length == 0) return [];
        foreach (var d in _all)
        {
            int at = -1, score = 0; bool all = true; foreach (var w in words) { int i = d.Folded.IndexOf(w, StringComparison.Ordinal); if (i >= 0) { if (at < 0) at = i; score += i == 0 || !char.IsLetterOrDigit(d.Folded[i - 1]) ? 2 : 1; } else if (!d.Name.Contains(w, StringComparison.Ordinal)) { all = false; break; } } if (!all || at < 0) continue;
            // Best is the place where the words stand together.
            if (words.Length > 1 && d.Folded.IndexOf(string.Join(' ', words), StringComparison.Ordinal) is >= 0 and var together) { at = together; score += 10; }
            int pages = d.Text.AsSpan(0, at).Count('\f'); list.Add((score, new(d.Note, d.File, Search.Around(d.Text, at, words[0].Length), d.Text.Contains('\f') ? pages + 1 : 0)));
        }
        return list.OrderByDescending(h => h.Score).Take(most).Select(h => h.Hit).ToList();
    }
}
