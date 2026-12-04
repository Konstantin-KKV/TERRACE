using System;
using System.Collections.Generic;
using Godot;
using Terrace.Core;

internal static class TerracePresentation
{
    internal static readonly Color Graphite = new("17191B");
    internal static readonly Color Panel = new("232629");
    internal static readonly Color Hover = new("33383C");
    internal static readonly Color Text = new("F0EDE7");
    internal static readonly Color QuietText = new("B2B4B5");
    internal static readonly Color Rule = new("414549");
    internal static readonly Color Focus = new("E3B66A");
    internal static readonly Color NeutralAccent = new("AAB8C0");

    // Presentation choices for fictional clubs. Missing or modded clubs use neutral ink.
    private static readonly IReadOnlyDictionary<ClubId, Color> Accents = new Dictionary<ClubId, Color>
    {
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000001"))] = new("E17C77"),
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000008"))] = new("E3B66A"),
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000009"))] = new("81B6CF"),
        [new ClubId(Guid.Parse("10000000-0000-0001-0000-000000000001"))] = new("8EC4B5")
    };

    // Godot retains its own reference after a theme takes ownership.
    internal static void UseStyle(Control control, string name, StyleBox style)
    {
        using (style) control.AddThemeStyleboxOverride(name, style);
    }

    internal static void UseStyle(Theme theme, string name, string type, StyleBox style)
    {
        using (style) theme.SetStylebox(name, type, style);
    }

    internal static Color AccentFor(ClubId club) => Accents.TryGetValue(club, out var accent) ? accent : NeutralAccent;
}
