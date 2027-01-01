using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace IdeasBoard;

/// One line of a list in the music panel: a song, or a playlist. Head: only words over the lines below.
public sealed record TrackLine(string Title, string Sub = "", string Right = "", string? Cover = null, List<string>? Pictures = null, object? Of = null, bool Head = false, string Icon = "music", string Key = "");

/// The lists in the music panel. Only the lines that can be seen are drawn, so that there may be thousands.
public sealed class TrackRows : Control
{
    public const double Row = 52, HeadRow = 34; const double Side = 8;
    IReadOnlyList<TrackLine> _all = []; double[] _tops = [0]; int _over = -1, _chosen = -1, _part; public string? Playing; public bool Still;
    /// What the button beside the dots does: close takes a line out, plus puts it in the queue.
    public string Extra = "plus"; public bool CanMove;
    public IReadOnlyList<TrackLine> All
    {
        get => _all; set { bool same = value.Count == _all.Count; _all = value; if (!same) { _over = -1; _chosen = -1; } _carried = -1; _tops = new double[value.Count + 1]; for (int i = 0; i < value.Count; i++) _tops[i + 1] = _tops[i] + (value[i].Head ? HeadRow : Row); Height = _tops[^1] + 6; InvalidateVisual(); }
    }
    double _from, _high = 900; public void See(double from, double high) { (_from, _high) = (from, high); InvalidateVisual(); }
    /// Plays: its cover was clicked. Opens: the line itself, twice where a click only chooses it.
    public event Action<int>? Plays, Opens, Extras; public event Action<int, Point>? More; public event Action<int, int>? Moves; public bool OpensAtOnce;

    public TrackRows() { Focusable = true; ClipToBounds = true; AutomationProperties.SetName(this, "Music"); _pull.Tick += (_, _) => Pull(); }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Pictures.Loaded += InvalidateVisual; SongArt.Came += InvalidateVisual; }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Pictures.Loaded -= InvalidateVisual; SongArt.Came -= InvalidateVisual; _pull.Stop(); }

    static ImmutableSolidColorBrush B(Color c) => new(c);
    static TextLayout Say(string s, double size, Color c, double most, bool strong = false) => new(s, new Typeface(Look.Buttons, FontStyle.Normal, strong ? FontWeight.SemiBold : FontWeight.Normal), size, B(c), TextAlignment.Left, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, maxWidth: Math.Max(20, most), maxLines: 1);
    int First(double y) { int i = Array.BinarySearch(_tops, y); return Math.Clamp(i < 0 ? ~i - 1 : i, 0, Math.Max(0, _all.Count - 1)); }
    Rect MoreBox(int i) => new(Bounds.Width - Side - 34, _tops[i] + Row / 2 - 15, 30, 30); Rect ExtraBox(int i) => new(Bounds.Width - Side - 64, _tops[i] + Row / 2 - 15, 30, 30);

    public override void Render(DrawingContext g)
    {
        double w = Bounds.Width, scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1; g.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size)); if (_all.Count == 0) return; double round = Math.Min(14, Rounds.Value(Rounds.Field));
        for (int i = First(_from); i < _all.Count && _tops[i] < _from + _high; i++) if (i != _carried) Line(g, i, _tops[i], w, scale, round);
        if (_carried < 0) return; double gap = _tops[Math.Min(_into > _carried ? _into + 1 : _into, _all.Count)]; g.DrawRectangle(B(Palette.Accent), null, new RoundedRect(new Rect(Side + 4, Math.Clamp(gap - 1.5, 0, Bounds.Height - 3), w - 2 * Side - 8, 3), 1.5));
        double y = Math.Clamp(_hand - Row / 2, 0, Math.Max(0, Bounds.Height - Row)); g.DrawRectangle(B(Palette.Mix(Palette.Panel, Palette.Ink, 0.1)), new ImmutablePen(B(Palette.Fade(Palette.Ink, 0.2)), 1), new RoundedRect(new Rect(Side, y + 1, w - 2 * Side, Row - 2), round)); Line(g, _carried, y, w, scale, round, true);
    }
    void Line(DrawingContext g, int i, double y, double w, double scale, double round, bool held = false)
    {
        var p = _all[i]; double mid = y + Row / 2; if (p.Head) { using var h = Say(p.Title, 12.5, Palette.SoftInk, w - 40); h.Draw(g, new Point(Side + 8, y + HeadRow - h.Height - 7)); return; }
        bool over = i == _over && _carried < 0, now = Playing != null && p.Key == Playing, buttons = over || i == _chosen && _carried < 0; if (!held && (now || over || i == _chosen)) g.DrawRectangle(B(now ? Palette.Fade(Palette.Accent, over ? 0.2 : 0.14) : Palette.Fade(Palette.Ink, i == _chosen ? 0.11 : 0.06)), null, new RoundedRect(new Rect(Side, y + 1, w - 2 * Side, Row - 2), round));
        var box = new Rect(Side + 7, mid - 19, 38, 38); var file = p.Cover ?? (p.Pictures is { Count: > 0 } k ? SongArt.Of(k, scale) : null); var image = file == null ? null : Pictures.Get(file, 90, out _); var art = over || now ? 0.45 : 1;
        if (image != null) g.Custom(new PictureOperation(image, box, box, 5, 1, art)); else { g.DrawRectangle(B(Palette.Mix(Palette.Panel, Palette.Edge, 0.4)), null, new RoundedRect(box, 5)); if (!over && !now) DotIcon.Draw(g, p.Icon, box.Deflate(12), Palette.SoftInk, Palette.SoftInk); }
        if (over || now) DotIcon.Draw(g, now && !Still ? "pause" : "play", box.Deflate(11), over && _part == 1 ? Palette.Accent : Palette.Ink, over && _part == 1 ? Palette.Accent : Palette.Ink);
        double title = Side + 56, end = w - Side - 10; if (buttons) end -= 62; else if (p.Right.Length > 0) { using var r = Say(p.Right, 12.5, Palette.SoftInk, 70); r.Draw(g, new Point(end - r.WidthIncludingTrailingWhitespace, mid - r.Height / 2)); end -= r.WidthIncludingTrailingWhitespace + 12; }
        using (var t = Say(p.Title, 13.5, now ? Palette.Accent : Palette.Ink, end - title)) using (var who = Say(p.Sub, 12, Palette.SoftInk, end - title)) { bool two = p.Sub.Length > 0; double high = t.Height + (two ? who.Height + 1 : 0); t.Draw(g, new Point(title, mid - high / 2)); if (two) who.Draw(g, new Point(title, mid - high / 2 + t.Height + 1)); }
        if (!buttons) return; foreach (var (at, name, part) in new[] { (MoreBox(i), "more", 3), (ExtraBox(i), Extra, 2) }) { if (over && _part == part) g.DrawRectangle(B(Palette.Fade(Palette.Ink, 0.1)), null, new RoundedRect(at, Math.Min(15, Rounds.Value(Rounds.Item)))); DotIcon.Draw(g, name, at.Deflate(name == "more" ? 7 : 8.5), Palette.Ink, Palette.Ink); }
    }

    // ---------- the pointer and keys ----------

    Point _from2; int _pressed = -1, _carried = -1, _into; double _hand; readonly DispatcherTimer _pull = new() { Interval = TimeSpan.FromMilliseconds(16) };
    int LineAt(Point p) { if (p.Y < 0 || p.Y >= _tops[^1] || _all.Count == 0) return -1; int i = First(p.Y); return _all[i].Head ? -1 : i; }
    int PartAt(int i, Point p) => i < 0 ? 0 : p.X < Side + 50 ? 1 : ExtraBox(i).Contains(p) ? 2 : MoreBox(i).Contains(p) ? 3 : 0;
    static readonly string[] Tips = ["", "Play or pause", "", "More"];
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e); var p = e.GetPosition(this); if (CanMove && _pressed >= 0 && _carried < 0 && Math.Abs(p.Y - _from2.Y) > 6) { _carried = _into = _pressed; _pull.Start(); Cursor = new Cursor(StandardCursorType.SizeNorthSouth); }
        if (_carried >= 0) { _hand = p.Y; Aim(); return; }
        int i = LineAt(p), part = PartAt(i, p); if ((i, part) == (_over, _part)) return; (_over, _part) = (i, part); Cursor = new Cursor(part > 0 || i >= 0 && OpensAtOnce ? StandardCursorType.Hand : StandardCursorType.Arrow); ToolTip.SetTip(this, part == 2 ? Extra == "close" ? "Take it out of the queue" : "Add to the queue" : part > 0 ? Tips[part] : null); if (part == 0) ToolTip.SetIsOpen(this, false); InvalidateVisual();
    }
    void Aim() { _into = Math.Clamp(First(Math.Clamp(_hand, 0, _tops[^1] - 1)), 0, _all.Count - 1); InvalidateVisual(); }
    /// Near the edge of what can be seen, the list moves along.
    void Pull()
    {
        if (_carried < 0 || this.FindAncestorOfType<ScrollViewer>() is not { } s) return; double y = _hand - _from, by = y < 30 ? (y - 30) / 4 : y > _high - 30 ? (y - _high + 30) / 4 : 0; by = Math.Clamp(by, -14, 14); double was = s.Offset.Y; if (by == 0) return; s.Offset = new Vector(0, Math.Clamp(was + by, 0, Math.Max(0, s.Extent.Height - s.Viewport.Height))); _hand += s.Offset.Y - was; Aim();
    }
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); if (_carried >= 0) return; _over = -1; InvalidateVisual(); }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e); var k = e.GetCurrentPoint(this).Properties; var p = e.GetPosition(this); if (!k.IsLeftButtonPressed && !k.IsRightButtonPressed) return; Focus(); e.Handled = true; int i = LineAt(p); _chosen = i; InvalidateVisual(); if (i < 0) return; int part = PartAt(i, p);
        if (k.IsRightButtonPressed || part == 3) More?.Invoke(i, p); else if (part == 1) Plays?.Invoke(i); else if (part == 2) Extras?.Invoke(i); else if (OpensAtOnce ? e.ClickCount == 1 : e.ClickCount == 2) Opens?.Invoke(i); else { _from2 = p; _pressed = i; e.Pointer.Capture(this); }
    }
    void LetGo(bool keep) { int from = _carried, to = _into; _pressed = _carried = -1; _pull.Stop(); Cursor = new Cursor(StandardCursorType.Arrow); InvalidateVisual(); if (keep && from >= 0 && to != from) Moves?.Invoke(from, to); }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); LetGo(true); e.Pointer.Capture(null); }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { base.OnPointerCaptureLost(e); LetGo(false); }
    /// Arrow keys choose, Enter plays or opens, Delete takes out, and Alt with an arrow moves it.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e); if (_all.Count == 0) return; int was = _chosen;
        if (e.KeyModifiers == KeyModifiers.Alt && CanMove && e.Key is Key.Up or Key.Down && _chosen >= 0) { int to = _chosen + (e.Key == Key.Up ? -1 : 1); if (to >= 0 && to < _all.Count) { int from = _chosen; _chosen = to; Moves?.Invoke(from, to); } e.Handled = true; return; }
        switch (e.Key)
        {
            case Key.Enter when _chosen >= 0: Opens?.Invoke(_chosen); break; case Key.Delete when _chosen >= 0 && Extra == "close": Extras?.Invoke(_chosen); break;
            case Key.Down: _chosen++; break; case Key.Up: _chosen = Math.Max(0, _chosen - 1); break; case Key.PageDown: _chosen += 6; break; case Key.PageUp: _chosen = Math.Max(0, _chosen - 6); break; case Key.Home: _chosen = 0; break; case Key.End: _chosen = _all.Count - 1; break; default: return;
        }
        e.Handled = true; if (_chosen >= _all.Count) _chosen = _all.Count - 1; if (_chosen >= 0 && _all[_chosen].Head) _chosen = Math.Min(_all.Count - 1, _chosen + 1); if (_chosen != was && _chosen >= 0) { InvalidateVisual(); this.BringIntoView(new Rect(0, _tops[_chosen], 10, Row)); }
    }
}
