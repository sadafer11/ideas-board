using System.Text.Json.Serialization;
using Avalonia;
using Avalonia.Media.TextFormatting;

namespace IdeasBoard;

public enum MarkKind { Arrow, Line, Box, Round, Sticky, Pen }

/// Something drawn on a board. X and Y are on the board, or from the middle of the note it sticks to.
/// An arrow or a line ends at X + W, Y + H; everything else fills that room.
public sealed class Mark
{
    public MarkKind Kind { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double W { get; set; }
    public double H { get; set; }
    public double Thick { get; set; } = 3;
    public int Color { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Text { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<double>? Path { get; set; }   // of the pen: x and y in turn, 0 to 1 within its room
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Loose { get; set; }       // stays on the board, whatever lies under it

    [JsonIgnore] public bool IsLine => Kind is MarkKind.Arrow or MarkKind.Line;
    [JsonIgnore] public bool HasText => Kind is MarkKind.Sticky or MarkKind.Box or MarkKind.Round;
    [JsonIgnore] public Rect Room => new(Math.Min(X, X + W), Math.Min(Y, Y + H), Math.Abs(W), Math.Abs(H));
    [JsonIgnore] public TextLayout? Words; [JsonIgnore] public (string, double, double, int, int) Key;
}
