using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;

namespace IdeasBoard;

/// One family of round corners for the whole app: what holds buttons has as much more as the room around them, so that the lines run side by side.
/// At first everything is as round as it can be. The other ones are less so, down to hardly round at all.
public static class Rounds
{
    public const string Thumb = "IbRoundThumb", Item = "IbRoundItem", Field = "IbRoundField", Panel = "IbRoundPanel", Big = "IbRoundBig", All_ = "IbRoundAll"; public static readonly string[] All = [Thumb, Item, Field, Panel, Big, All_];
    public static readonly string[] Names = ["Full", "Soft", "Like a window", "Sharp"];
    public static double Value(string key) => Settings.Now.Corners switch
    {
        1 => key switch { Thumb => 7, Item => 11, Field => 13, Panel => 16, All_ => 14, _ => 20 },
        2 => key switch { Thumb => 6, Item => 8, Field => 10, Panel => 12, All_ => 12, _ => 16 },
        3 => key switch { Thumb => 2, Item => 3, Field => 3, Panel => 4, All_ => 4, _ => 5 },
        _ => key switch { Thumb => 8, Item => 16, Field => 18, Panel => 22, All_ => 99, _ => 26 },
    };
    public static BindingBase Of(string key) => Application.Current!.GetResourceObservable(key).ToBinding();
}
