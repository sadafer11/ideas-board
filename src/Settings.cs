using System.Text.Json;
using System.Text.Json.Serialization;

namespace IdeasBoard;

public enum Mode { Light, Dark, System }

/// What the person can change about the app. Kept apart from the board, in settings.json.
public sealed class Settings
{
    public Mode Mode { get; set; } = Mode.Light;
    public Skin Style { get; set; } = Skin.Glass;   // the whole look; Glass is called Minimal in the app
    public int? Background { get; set; }            // what lies behind the board, in every look
    public int Accent { get; set; }
    public int Lettering { get; set; }
    // The glass look has choices of its own, so that going back and forth loses nothing.
    // Until version 0.18 each look had a background of its own; only read, to find the one in use.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Theme { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? GlassTheme { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? LiquidTheme { get; set; }
    public int GlassAccent { get; set; } = 5;
    public int GlassLettering { get; set; } = 6;
    public double GlassClear { get; set; } = 0.75;   // 0 nearly solid, 1 as clear as it gets
    public int LiquidAccent { get; set; } = 4;
    public int LiquidLettering { get; set; } = 6;
    public double LiquidClear { get; set; } = 0.7;
    [JsonIgnore] public int AccentNow { get => Style switch { Skin.Glass => GlassAccent, Skin.Liquid => LiquidAccent, _ => Accent }; set { if (Style == Skin.Glass) GlassAccent = value; else if (Style == Skin.Liquid) LiquidAccent = value; else Accent = value; } }
    [JsonIgnore] public int LetteringNow { get => Style switch { Skin.Glass => GlassLettering, Skin.Liquid => LiquidLettering, _ => Lettering }; set { if (Style == Skin.Glass) GlassLettering = value; else if (Style == Skin.Liquid) LiquidLettering = value; else Lettering = value; } }
    [JsonIgnore] public double ClearNow { get => Style == Skin.Liquid ? LiquidClear : GlassClear; set { if (Style == Skin.Liquid) LiquidClear = value; else GlassClear = value; } }
    /// Which picture lies behind the glass.
    [JsonIgnore] public int WallNow { get => Background is not { } b ? 0 : b == Wall.Own && Style == Skin.Liquid ? Wall.LiquidOwn : b; set => Background = value; }
    public int Corners { get; set; }               // 0 as round as they can be, 1 soft, 2 like the corners of a window, 3 sharp
    public int SeeThrough { get; set; }            // the desktop behind the board while the window is not maximized: 0 no, 1 clear, 2 out of focus
    public double SeeMuch { get; set; } = 0.5;
    public double Size { get; set; } = 1;            // of the buttons, the panels and the words of the app itself
    public static readonly double[] Sizes = [0.85, 1, 1.15, 1.3, 1.5];
    public double PlainHue { get; set; } = 210;      // a plain background in a color of one's own
    public double PlainStrength { get; set; } = 0.6;
    public double Bend { get; set; } = 0.45;       // how far the dots move aside: 0 none, 1 completely
    public double DotGap { get; set; } = 12.5;     // smallest distance between dots, in pixels
    public double React { get; set; } = 1;         // how strongly the dots answer to the pointer
    public double ZoomSeconds { get; set; } = 0.52;
    public Shape Shape { get; set; }               // the usual outline of projects on the main board
    public bool PicturesInColor { get; set; }
    public bool RoundPictures { get; set; } = true;
    public bool StartOnMain { get; set; }
    public bool LinkPreviews { get; set; } = true;
    public bool Guides { get; set; } = true;        // notes line up with each other while dragging
    public Reach CalendarBy { get; set; } = Reach.Week;
    public int DrawerBy { get; set; }               // 0 by date, 1 by type, 2 by name
    public int Map { get; set; }                    // 0 when useful, 1 always, 2 never

    /// The part of Windows that plays videos and music takes seconds to start. It starts a moment after the app, so that nobody waits for it.
    public bool PlayerReady { get; set; } = true;
    public bool Subtitles { get; set; }            // under videos of YouTube
    public int Sharp { get; set; }                // how many lines a video of YouTube should have; 0 when YouTube chooses
    public bool PlayInside { get; set; } = true;    // videos and PDFs open in a floating window, music in the panel at the right
    public Dictionary<string, double[]> Floats { get; set; } = [];   // where each kind of floating window was, and how large
    public Dictionary<string, double[]> Stops { get; set; } = [];   // where one stopped watching: the second, and when that was
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? SoundFolders { get; set; }   // where the songs of this PC are; null is the music folder of Windows
    public string SoundsBy { get; set; } = "by";   // the order of them
    public double Loud { get; set; } = 0.7;         // of the app's own players: how far up the slider is
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Volume { get; set; }   // up to version 0.29, when the slider was the loudness itself
    /// What one hears is not even: half of the strength is nearly as loud as all of it. So the slider goes up gently, and its lower part is really quiet.
    public static double Strength(double slider) => Math.Pow(Math.Clamp(slider, 0, 1), 3);
    public bool FromBrowser { get; set; }           // up to version 0.31: a button in the browser could send pages here

    public List<string> TurnedOff { get; set; } = [];   // apps the person does not want to see
    public string? BackupInto { get; set; }         // the folder a second copy of the backups goes to
    public bool StayAround { get; set; }            // closing the window leaves the app running next to the clock

    public bool Reminders { get; set; } = true;     // once a day, what is due
    public int RemindAt { get; set; } = 9;          // from this hour on
    public string? RemindedOn { get; set; }         // the last day something was said
    public bool RemindOnTime { get; set; } = true;  // at the moment something is due, when it has a time
    public string? RemindedTo { get; set; }         // up to when that was looked at
    public bool AllDays { get; set; }               // the calendar and the Today page show every board, not only the open one
    public bool SearchAll { get; set; }             // and the search
    public bool SearchDeep { get; set; }            // the search also looks inside documents
    public bool LookForUpdates { get; set; } = true;

    public static Settings Now = new();
    /// How the app looks at first: crystal and dark, over a soft mist, with much of the desktop showing through frosted glass, and white for what matters.
    /// Apart from the values above, so that someone who already has the app keeps the look they have.
    public static Settings First() { var s = new Settings(); s.MainLook(); return s; }
    public void MainLook() { Style = Skin.Liquid; Mode = Mode.Dark; Background = Wall.Mist; SeeThrough = 2; SeeMuch = 1; LiquidAccent = Palette.White; LiquidLettering = 6; LiquidClear = 0.7; Corners = 0; }
    [JsonIgnore] public bool IsMainLook => Style == Skin.Liquid && Mode == Mode.Dark && Background == Wall.Mist && SeeThrough == 2 && SeeMuch > 0.99 && LiquidAccent == Palette.White && LiquidLettering == 6 && LiquidClear == 0.7 && Corners == 0;
    static string FilePath => Path.Combine(Store.Folder, "settings.json");

    /// boardDark: up to version 0.3 the choice between light and dark was kept with the board.
    public static void Load(bool boardDark)
    {
        try
        {
            if (File.Exists(FilePath)) { Now = JsonSerializer.Deserialize(File.ReadAllText(FilePath), SettingsJson.Default.Settings) ?? new(); Now.Check(); return; }
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }
        Now = boardDark ? new Settings { Mode = Mode.Dark } : First();
    }

    void Check()
    {
        static double In(double v, double lo, double hi, double or) => double.IsFinite(v) ? Math.Clamp(v, lo, hi) : or;
        Accent = Math.Clamp(Accent, 0, Palette.Accents.Length - 1);
        Lettering = Math.Clamp(Lettering, 0, Look.Mixes.Length - 1);
        Bend = In(Bend, 0, 0.9, 0.45); DotGap = In(DotGap, 9, 22, 12.5); React = In(React, 0, 2, 1); ZoomSeconds = In(ZoomSeconds, 0.15, 1.2, 0.52);
        if (!Playable.Sharps.Contains(Sharp)) Sharp = 0; TurnedOff ??= []; Map = Math.Clamp(Map, 0, 2);
        if (!IdeasBoard.Reminders.Hours.Contains(RemindAt)) RemindAt = 9;
        if (!Enum.IsDefined(Shape)) Shape = Shape.Circle;
        if (!Enum.IsDefined(Mode)) Mode = Mode.Light; if (!Enum.IsDefined(Style)) Style = Skin.Glass;
        if (Volume is { } was) { Loud = Math.Min(0.7, Math.Cbrt(In(was, 0, 1, 1))); Volume = null; } Loud = In(Loud, 0, 1, 0.7);
        Background ??= Wall.FromBefore(Style, (Style switch { Skin.Glass => GlassTheme, Skin.Liquid => LiquidTheme, _ => Theme }) ?? 0); Theme = GlassTheme = LiquidTheme = null; if (!Wall.Exists(Background.Value)) Background = 0;
        if (Corners < 0 || Corners >= Rounds.Names.Length) Corners = 0; if (SeeThrough is < 0 or > 2) SeeThrough = 0; SeeMuch = In(SeeMuch, 0, 1, 0.5); Size = In(Size, Sizes[0], Sizes[^1], 1);
        PlainHue = In(PlainHue, 0, 360, 210); PlainStrength = In(PlainStrength, 0, 1, 0.6); GlassAccent = Math.Clamp(GlassAccent, 0, Palette.Accents.Length - 1); GlassLettering = Math.Clamp(GlassLettering, 0, Look.Mixes.Length - 1); GlassClear = In(GlassClear, 0, 1, 0.75);
        LiquidAccent = Math.Clamp(LiquidAccent, 0, Palette.Accents.Length - 1); LiquidLettering = Math.Clamp(LiquidLettering, 0, Look.Mixes.Length - 1); LiquidClear = In(LiquidClear, 0, 1, 0.7);
    }

    public void Save()
    {
        Directory.CreateDirectory(Store.Folder);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, SettingsJson.Default.Settings));
        File.Move(tmp, FilePath, true);
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(Settings))]
public partial class SettingsJson : JsonSerializerContext { }
