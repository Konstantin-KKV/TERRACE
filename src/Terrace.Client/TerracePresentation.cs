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
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000001"))] = new("E17C77"), // Red Stars
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000002"))] = new("C9CED3"), // White Borough
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000003"))] = new("8EBDE6"), // Volga Rovers
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000004"))] = new("E3A079"), // Ural Foundry
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000005"))] = new("81AEC3"), // Northport Athletic
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000008"))] = new("E3B66A"), // Lamplighters Town
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000009"))] = new("81B6CF"), // Drawbridge Mariners
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-00000000000a"))] = new("D29EAD"), // Kettle Hill Rangers
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-00000000000b"))] = new("B5A7D1"), // Anvil Wanderers
        [new ClubId(Guid.Parse("10000000-0000-0001-0000-000000000001"))] = new("8EC4B5"), // Breakwater
        [new ClubId(Guid.Parse("10000000-0000-0001-0000-000000000002"))] = new("DBBC93"), // Stellbridge United
        [new ClubId(Guid.Parse("10000000-0000-0001-0000-000000000003"))] = new("AEC1AD"), // Greyfell Rovers
        [new ClubId(Guid.Parse("10000000-0000-0001-0000-000000000004"))] = new("C0CA85"), // Oxholme Town
        [new ClubId(Guid.Parse("10000000-0000-0002-0000-000000000001"))] = new("B5A0C7"), // Stonehaven Rovers
        [new ClubId(Guid.Parse("10000000-0000-0002-0000-000000000002"))] = new("A2C0D4"), // Lark Sound Athletic
        [new ClubId(Guid.Parse("10000000-0000-0002-0000-000000000003"))] = new("DBA67A"), // Narrow Vale Town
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
