using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using Godot;
using Terrace.Core;

/// <summary>A composed cell retains the face of the visible layer, even on an old receipt.</summary>
public readonly record struct StandLetter(char Value, StandTypeface Typeface)
{
    internal static StandLetter? At(DesignElement cut, int row, int column) =>
        StandDesignGeometry.Letter(cut, row, column) is char mark ? new(mark, cut.Typeface) : null;

    // Capture only when the native review runner requests it. Compare the
    // colour grid, glyph, position and face at each rendering boundary.
    private static readonly bool TracePrint = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--qa-draw") >= 0;
    internal static void RecordProof(Control surface, IReadOnlyList<string> pattern, System.Func<int, int, StandLetter?> letter)
    {
        if (!TracePrint) return;
        var print = new System.Text.StringBuilder();
        for (int row = 0; row < pattern.Count; row++)
        {
            print.Append(pattern[row]).Append('|');
            for (int col = 0; col < pattern[row].Length; col++)
            {
                if (letter?.Invoke(row, col) is not { } glyph) continue;
                print.Append(col).Append(':').Append((int)glyph.Value).Append(':').Append((int)glyph.Typeface).Append(',');
            }
            print.AppendLine();
        }
        surface.SetMeta("qa_print", print.ToString());
    }

    // Fixed IDs only. Neither campaign files nor stand imports can supply a font path.
    private static readonly Dictionary<StandTypeface, Font> Fonts = new();
    // Check the face's own character map before drawing. OS fallback varies from PC to PC.
    private static readonly ConditionalWeakTable<Font, HashSet<char>> Coverage = new();
    private static bool Includes(Font face, char value) =>
        Coverage.GetValue(face, static f => new HashSet<char>(f.GetSupportedChars())).Contains(value);

    private static readonly StandTypeface[] Order =
        [StandTypeface.RobotoCondensed, StandTypeface.IBMPlexSans, StandTypeface.PTSerif, StandTypeface.PTSans];

    private static Font Load(StandTypeface face)
    {
        if (Fonts.TryGetValue(face, out var cached)) return cached;
        var file = face switch
        {
            StandTypeface.RobotoCondensed => "RobotoCondensed.ttf",
            StandTypeface.IBMPlexSans => "IBMPlexSans.ttf",
            StandTypeface.PTSerif => "PT_Serif-Web-Regular.ttf",
            StandTypeface.PTSans => "PT_Sans-Web-Regular.ttf",
            _ => null
        };
        if (file == null) return null;
        if (Fonts.Count == 0 && Engine.GetMainLoop() is SceneTree tree)
            tree.Root.TreeExiting += Fonts.Clear;
        var path = "res://fonts/" + file;
        return Fonts[face] = ResourceLoader.Exists(path) ? GD.Load<Font>(path) : null;
    }

    internal static Font Face(StandTypeface style, Font campaign) =>
        style == StandTypeface.Campaign ? campaign ?? ThemeDB.FallbackFont : Load(style);

    // Render one mark per existing print cell. Never alter the original text to fit the proof.
    internal (Font Font, string Text, bool Supported, bool Substituted) Resolve(Font campaign)
    {
        var wanted = Face(Typeface, campaign);
        if (!char.IsSurrogate(Value) && !char.IsControl(Value) && char.GetUnicodeCategory(Value) is not
            (UnicodeCategory.Format or UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark
            or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))
        {
            if (wanted != null && Includes(wanted, Value)) return (wanted, Value.ToString(), true, false);
            foreach (var style in Order)
                if (style != Typeface && Load(style) is { } font && Includes(font, Value))
                    return (font, Value.ToString(), true, true);
        }
        return (wanted ?? Load(Order[0]) ?? campaign ?? ThemeDB.FallbackFont, "?", false, false);
    }
}
