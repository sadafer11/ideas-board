namespace IdeasBoard;

public enum Ink { Plain, Word, Text, Number, Note, Name, Mark }

/// What the app knows of a programming language: enough to give its words, texts and remarks a color each.
public sealed class Tongue
{
    string[] _line = ["//"]; (string From, string To)[] _block = [("/*", "*/")]; (string From, string To)[] _long = []; string _quotes = "\"'"; HashSet<string> _words = []; bool _tags, _loose, _keys;
    /// One letter between two small marks is no text there, such as the lifetimes of Rust.
    bool _shy; string _within = "_$";

    static HashSet<string> W(string all, bool loose = false) => new(all.Split(' ', StringSplitOptions.RemoveEmptyEntries), loose ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    const string C = "if else for while do switch case default break continue return goto sizeof typedef struct union enum static extern const volatile void int char short long float double signed unsigned bool true false NULL auto register inline ";
    const string Script = "if else for while do switch case default break continue return function var let const new delete typeof instanceof in of class extends super this null undefined true false import export from as async await yield try catch finally throw void static get set ";
    static readonly (string Types, Tongue Of)[] All =
    [
        (".cs .csx", new() { _long = [("\"\"\"", "\"\"\""), ("@\"", "\"")], _words = W(C + "abstract as base byte catch checked class decimal delegate event explicit finally fixed foreach get global implicit in init interface internal is lock namespace new null object operator out override params private protected public readonly record ref required sbyte sealed set stackalloc string this throw try typeof uint ulong unchecked unsafe ushort using var virtual when where with yield async await dynamic nameof not and or partial") }),
        (".java .kt .kts .scala .groovy .gradle .dart", new() { _long = [("\"\"\"", "\"\"\"")], _words = W(C + "abstract assert boolean byte catch class extends final finally implements import instanceof interface native new null package private protected public strictfp super synchronized this throw throws transient try var record sealed permits yield fun val when is in object companion data override open lateinit suspend by init internal def trait lazy with async await late required dynamic mixin") }),
        (".js .jsx .mjs .cjs .ts .tsx", new() { _long = [("`", "`")], _words = W(Script + "interface type enum implements private protected public readonly abstract declare namespace keyof infer never unknown any string number boolean object symbol satisfies is") }),
        (".c .h .cpp .hpp .cc .cxx .hh .ino .m .mm .glsl .hlsl .frag .vert .shader", new() { _words = W(C + "class namespace using template typename public private protected virtual override final new delete this throw try catch operator friend explicit constexpr nullptr noexcept static_cast dynamic_cast reinterpret_cast const_cast concept requires co_await co_return co_yield string size_t uint8_t uint16_t uint32_t uint64_t int8_t int16_t int32_t int64_t include define ifdef ifndef endif pragma undef elif vec2 vec3 vec4 mat3 mat4 uniform varying in out") }),
        (".go", new() { _long = [("`", "`")], _words = W("break case chan const continue default defer else fallthrough for func go goto if import interface map package range return select struct switch type var nil true false string int int8 int16 int32 int64 uint uint8 uint16 uint32 uint64 byte rune float32 float64 bool error any make new len cap append") }),
        (".rs", new() { _shy = true, _words = W("as async await break const continue crate dyn else enum extern false fn for if impl in let loop match mod move mut pub ref return self Self static struct super trait true type unsafe use where while i8 i16 i32 i64 u8 u16 u32 u64 f32 f64 usize isize bool char str String Vec Option Result Some None Ok Err Box") }),
        (".swift", new() { _long = [("\"\"\"", "\"\"\"")], _quotes = "\"", _words = W("as associatedtype async await break case catch class continue default defer deinit do else enum extension fallthrough false fileprivate for func guard if import in init inout internal is let nil open operator private protocol public repeat rethrows return self Self static struct subscript super switch throw throws true try typealias var weak where while Int Double Float String Bool Array some any") }),
        (".php", new() { _line = ["//", "#"], _words = W(Script + "echo print array abstract and as clone declare elseif endforeach endif endwhile extends final fn foreach global goto implements include include_once insteadof interface isset list match namespace or private protected public readonly require require_once trait unset use xor int string bool float self parent", true) }),
        (".py .pyw .gd", new() { _line = ["#"], _block = [], _long = [("\"\"\"", "\"\"\""), ("'''", "'''")], _words = W("and as assert async await break case class continue def del elif else except False finally for from global if import in is lambda match None nonlocal not or pass raise return True try while with yield self print len range func var const extends signal true false null") }),
        (".rb", new() { _line = ["#"], _block = [("=begin", "=end")], _words = W("alias and begin break case class def defined? do else elsif end ensure false for if in module next nil not or redo rescue retry return self super then true undef unless until when while yield require attr_accessor attr_reader puts") }),
        (".lua", new() { _line = ["--"], _block = [("--[[", "]]")], _long = [("[[", "]]")], _words = W("and break do else elseif end false for function goto if in local nil not or repeat return then true until while") }),
        (".sh .bash .zsh .fish", new() { _line = ["#"], _block = [], _words = W("if then else elif fi for while until do done case esac in function return exit export local readonly set unset source echo cd test read shift trap eval exec") }),
        (".ps1 .psm1 .psd1", new() { _line = ["#"], _block = [("<#", "#>")], _long = [("@\"", "\"@"), ("@'", "'@")], _words = W("begin break catch class continue data do dynamicparam else elseif end enum exit filter finally for foreach from function if in param process return switch throw trap try until using while", true) }),
        (".bat .cmd", new() { _line = ["::", "rem ", "REM ", "@rem ", "@REM "], _block = [], _quotes = "\"", _words = W("echo set if else for in do goto call exit not exist defined errorlevel setlocal endlocal pause start shift cd copy del move mkdir rmdir off on", true) }),
        (".sql", new() { _line = ["--"], _words = W("select from where and or not in is null insert into values update set delete create table alter drop index view primary key foreign references join left right inner outer full on group by order having limit offset union all distinct as case when then else end exists between like default unique constraint begin commit rollback int integer varchar text date timestamp boolean decimal count sum avg min max with asc desc true false", true) }),
        (".r", new() { _line = ["#"], _block = [], _words = W("if else for while repeat function return break next in TRUE FALSE NULL NA Inf NaN library require") }),
        (".pl .pm", new() { _line = ["#"], _block = [], _words = W("my our local sub if elsif else unless for foreach while until return use package require last next redo print push shift and or not eq ne lt gt") }),
        (".json .jsonc .json5 .webmanifest", new() { _keys = true, _words = W("true false null") }),
        (".yaml .yml", new() { _line = ["#"], _block = [], _keys = true, _within = "_-.", _words = W("true false null yes no on off", true) }),
        (".toml .ini .cfg .conf .env .properties .editorconfig", new() { _line = ["#", ";"], _block = [], _keys = true, _within = "_-.", _words = W("true false null yes no on off", true) }),
        (".css .scss .sass .less", new() { _keys = true, _within = "_-", _words = W("important media import keyframes font-face supports include mixin extend from to auto none inherit initial unset") }),
        (".xml .xaml .axaml .csproj .props .targets .config .plist .resx .vue .svelte .gpx .kml .rss", new() { _tags = true, _line = [], _block = [("<!--", "-->"), ("<![CDATA[", "]]>")] }),
        (".tex .bib .sty", new() { _line = ["%"], _block = [], _quotes = "", _loose = true }),
    ];
    public static readonly string[] Types = All.SelectMany(a => a.Types.Split(' ')).ToArray();
    /// The name that stands above a piece of code in Markdown.
    public static Tongue? Called(string name) => Of("." + (name.Trim().Split(' ', ',', '{')[0].ToLowerInvariant() switch { "python" or "python3" => "py", "javascript" or "node" => "js", "typescript" => "ts", "csharp" or "c#" => "cs", "c++" => "cpp", "rust" => "rs", "ruby" => "rb", "kotlin" => "kt", "golang" => "go", "bash" or "shell" or "zsh" or "console" => "sh", "powershell" or "pwsh" => "ps1", "yml" => "yaml", "jsonc" => "json", "svg" or "html" => "xml", var n => n }));
    public static Avalonia.Media.Color Shade(Ink k) => (k, Palette.Dark) switch { (Ink.Word, true) => Avalonia.Media.Color.Parse("#8FB8F5"), (Ink.Word, _) => Avalonia.Media.Color.Parse("#2452A8"), (Ink.Text, true) => Avalonia.Media.Color.Parse("#A9D49A"), (Ink.Text, _) => Avalonia.Media.Color.Parse("#2F6B2F"), (Ink.Number, true) => Avalonia.Media.Color.Parse("#F0B88A"), (Ink.Number, _) => Avalonia.Media.Color.Parse("#9A4A10"), (Ink.Note, true) => Avalonia.Media.Color.Parse("#8C909A"), (Ink.Note, _) => Avalonia.Media.Color.Parse("#6A6E76"), (Ink.Name, true) => Avalonia.Media.Color.Parse("#D9C07E"), (Ink.Name, _) => Avalonia.Media.Color.Parse("#7A5A00"), (_, true) => Avalonia.Media.Color.Parse("#CBA6EE"), _ => Avalonia.Media.Color.Parse("#7A3FA8") };
    public static Tongue? Of(string type) { type = type.ToLowerInvariant(); foreach (var (types, t) in All) if (types.Split(' ').Contains(type)) return t; return null; }

    /// The colored parts of one line. state: what the line before was still in the middle of; 0 is nothing. It says the same for the next line.
    /// 1 and up: one of the long remarks, then the long texts. -1: inside of a tag.
    public List<(int At, int Long, Ink Ink)> Line(string s, ref int state)
    {
        var all = new List<(int, int, Ink)>(); int i = 0;
        void Put(int from, int to, Ink ink) { if (to > from) all.Add((from, to - from, ink)); }
        bool Is(int at, string what) => what.Length > 0 && string.CompareOrdinal(s, at, what, 0, what.Length) == 0;
        // To the end of something that goes over lines. False when it does not end here.
        bool Until(int from, int after, int which, ref int now) { var (ends, ink) = which <= _block.Length ? (_block[which - 1].To, Ink.Note) : (_long[which - 1 - _block.Length].To, Ink.Text); int e = after <= s.Length ? s.IndexOf(ends, after, StringComparison.Ordinal) : -1; i = e < 0 ? s.Length : e + ends.Length; now = e < 0 ? which : 0; Put(from, i, ink); return e >= 0; }
        int was = state; if (state > 0) { if (!Until(0, 0, state, ref state)) return all; was = state; }
        bool tag = was == -1; state = 0;
        while (i < s.Length)
        {
            char c = s[i]; bool found = false;
            for (int b = 0; b < _block.Length && !found; b++) if (Is(i, _block[b].From)) { found = true; if (!Until(i, i + _block[b].From.Length, b + 1, ref state)) return all; }
            if (found) continue;
            if (_line.Any(l => Is(i, l)) && (i == 0 || _line[0] != "#" && _line[0] != "::" || char.IsWhiteSpace(s[i - 1]))) { Put(i, s.Length, Ink.Note); return all; }
            for (int b = 0; b < _long.Length && !found; b++) if (Is(i, _long[b].From)) { found = true; if (!Until(i, i + _long[b].From.Length, _block.Length + b + 1, ref state)) return all; }
            if (found) continue;
            if (_tags)
            {
                if (!tag) { int next = s.IndexOf('<', i); if (next < 0) break; if (next > i) { i = next; continue; } int n = i + 1; while (n < s.Length && (char.IsLetterOrDigit(s[n]) || s[n] is '/' or '?' or '!' or ':' or '.' or '-' or '_')) n++; if (n == i + 1) { i++; continue; } Put(i, n, Ink.Word); i = n; tag = true; continue; }
                if (c == '>' || Is(i, "/>") || Is(i, "?>")) { int l = c == '>' ? 1 : 2; Put(i, i + l, Ink.Word); i += l; tag = false; continue; }
                if (c is '"' or '\'') { int e = s.IndexOf(c, i + 1); int to = e < 0 ? s.Length : e + 1; Put(i, to, Ink.Text); i = to; continue; }
                if (char.IsLetter(c)) { int n = i; while (n < s.Length && (char.IsLetterOrDigit(s[n]) || s[n] is ':' or '.' or '-' or '_')) n++; Put(i, n, Ink.Name); i = n; continue; }
                i++; continue;
            }
            if (_loose && c == '\\') { int n = i + 1; while (n < s.Length && char.IsLetter(s[n])) n++; n = Math.Max(n, Math.Min(s.Length, i + 2)); Put(i, n, Ink.Word); i = n; continue; }
            if (_quotes.Contains(c))
            {
                int n = i + 1; while (n < s.Length && s[n] != c) n += s[n] == '\\' ? 2 : 1; n = Math.Min(s.Length, n + 1);
                if (_shy && c == '\'' && (n - i > 4 && s[i + 1] != '\\' || s[n - 1] != '\'')) { i++; continue; }
                int after = n; while (after < s.Length && s[after] == ' ') after++; Put(i, n, _keys && after < s.Length && s[after] == ':' ? Ink.Name : Ink.Text); i = n; continue;
            }
            if (char.IsAsciiDigit(c) || c == '.' && i + 1 < s.Length && char.IsAsciiDigit(s[i + 1])) { int n = i + 1; while (n < s.Length && (char.IsAsciiLetterOrDigit(s[n]) || s[n] is '.' or '_' && n + 1 < s.Length && char.IsAsciiLetterOrDigit(s[n + 1]))) n++; Put(i, n, Ink.Number); i = n; continue; }
            if (char.IsLetter(c) || c is '_' or '$' or '@' or '#')
            {
                int n = i + 1; while (n < s.Length && (char.IsLetterOrDigit(s[n]) || _within.Contains(s[n]))) n++; var word = s[i..n].TrimStart('@', '#', '$'); int after = n; while (after < s.Length && s[after] == ' ') after++;
                bool key = _keys && after < s.Length && s[after] is ':' or '=' && _keys && s[..i].TrimStart(' ', '\t', '-') == "";
                Put(i, n, key ? Ink.Name : _words.Contains(word) ? Ink.Word : after == n && n < s.Length && s[n] == '(' ? Ink.Name : c is '@' or '#' or '$' ? Ink.Mark : Ink.Plain); i = n; continue;
            }
            i++;
        }
        state = tag ? -1 : 0; all.RemoveAll(a => a.Item3 == Ink.Plain); return all;
    }
}
