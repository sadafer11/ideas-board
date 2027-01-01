namespace IdeasBoard;

/// Maps the inside units of one note (Board) to screen pixels:
/// screen = S * unit + T. It is always held relative to the board being looked at,
/// so accuracy does not drop however deep the nesting goes.
public readonly record struct Camera(Note Board, double S, double TX, double TY)
{
    public Camera ToParent()
    {
        var n = Board; var a = n.Area; double s = S / n.VK;
        return new(n.Parent!, s, TX + S * n.VIX - s * a.X, TY + S * n.VIY - s * a.Y);
    }

    public Camera ToChild(Note c)
    {
        var a = c.Area; double s = S * c.VK;
        return new(c, s, TX + S * a.X - s * c.VIX, TY + S * a.Y - s * c.VIY);
    }

    /// The same view, expressed relative to another board in the same tree.
    public Camera RelativeTo(Note target)
    {
        var path = new List<Note>();
        for (Note? n = target; n != null; n = n.Parent) path.Add(n);
        var cam = this; int i;
        while ((i = path.IndexOf(cam.Board)) < 0) cam = cam.ToParent();
        while (--i >= 0) cam = cam.ToChild(path[i]);
        return cam;
    }

    public Camera ZoomAt(double px, double py, double f) => this with { S = S * f, TX = px + (TX - px) * f, TY = py + (TY - py) * f };

    /// Both cameras must be relative to the same board. The scale changes at an even
    /// rate around the one point that is shared by both views, so a flight looks
    /// exactly like zooming by hand.
    public static Camera Between(Camera a, Camera b, double t)
    {
        double ratio = b.S / a.S;
        if (Math.Abs(Math.Log(ratio)) < 0.02)
            return a with { S = a.S + (b.S - a.S) * t, TX = a.TX + (b.TX - a.TX) * t, TY = a.TY + (b.TY - a.TY) * t };
        double f = Math.Pow(ratio, t), k = (f - 1) / (ratio - 1);
        return a with { S = a.S * f, TX = a.TX + (b.TX - a.TX) * k, TY = a.TY + (b.TY - a.TY) * k };
    }
}
