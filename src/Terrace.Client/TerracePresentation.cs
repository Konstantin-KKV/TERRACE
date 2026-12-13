using System;
using System.Collections.Generic;
using Godot;
using Terrace.Core;

internal static class TerracePresentation
{
    internal static readonly Color Graphite = TerraceDesign.Base;
    internal static readonly Color Panel = TerraceDesign.Panel;
    internal static readonly Color Hover = TerraceDesign.PanelHover;
    internal static readonly Color Text = TerraceDesign.Text;
    internal static readonly Color QuietText = TerraceDesign.Muted;
    internal static readonly Color Rule = TerraceDesign.Rule;
    internal static readonly Color Focus = TerraceDesign.Focus;
    internal static readonly Color NeutralAccent = new("AAB8C0");

    // Kit 3 field inks mark bindings and garment trims. In-frame lettering uses
    // lighter club inks below so both text and keyboard focus stay legible.
    private static readonly (string Key, string Ink)[] FieldInks =
    {
        ("red", "b54438"), ("blue", "497bb7"), ("black_white", "c3c4bd"),
        ("green", "49865b"), ("yellow", "c5a344"), ("burgundy", "92516b")
    };

    internal static void RegisterInks(Theme theme)
    {
        foreach (var (key, ink) in FieldInks)
        {
            var pigment = new Color(ink);
            theme.SetColor(key, "TerraceClub", pigment);
            theme.SetColor(key, "TerraceClubText", TerraceDesign.EnsureContrast(pigment, TerraceDesign.Panel));
        }
        theme.SetColor("success", "TerraceState", new Color("75ad83"));
        theme.SetColor("warning", "TerraceState", new Color("e2b95f"));
        theme.SetColor("error", "TerraceState", new Color("ef8177"));
        theme.SetColor("information", "TerraceState", NeutralAccent);
        theme.SetColor("disabled", "TerraceState", QuietText);
    }

    internal static string FieldInkFor(ClubId id) => id.Value.ToString("D") switch
    {
        "10000000-0000-0000-0000-000000000001" => "red",
        "10000000-0000-0000-0000-000000000003" or
        "10000000-0000-0000-0000-000000000005" or
        "10000000-0000-0000-0000-000000000009" or
        "10000000-0000-0002-0000-000000000002" => "blue",
        "10000000-0000-0001-0000-000000000001" or
        "10000000-0000-0001-0000-000000000003" => "green",
        "10000000-0000-0000-0000-000000000008" or
        "10000000-0000-0001-0000-000000000004" => "yellow",
        "10000000-0000-0000-0000-00000000000a" or
        "10000000-0000-0002-0000-000000000001" => "burgundy",
        "10000000-0000-0003-0000-000000000001" => "blue",
        "10000000-0000-0003-0000-000000000002" => "green",
        "10000000-0000-0003-0000-000000000003" => "yellow",
        "10000000-0000-0003-0000-000000000004" => "red",
        "10000000-0000-0003-0000-000000000011" => "black_white",
        "10000000-0000-0003-0000-000000000012" => "burgundy",
        "10000000-0000-0003-0000-000000000013" => "blue",
        "10000000-0000-0003-0000-000000000014" => "green",
        "10000000-0000-0003-0000-000000000021" => "green",
        "10000000-0000-0003-0000-000000000022" => "red",
        "10000000-0000-0003-0000-000000000023" => "blue",
        "10000000-0000-0003-0000-000000000024" => "yellow",
        _ => "black_white"
    };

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
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000001"))] = new("8EBDE6"), // Puerto Calandra Athletic
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000002"))] = new("8EC4B5"), // Santa Oriela Sporting
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000003"))] = new("E3B66A"), // Montejaro Railway
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000004"))] = new("E17C77"), // Villa Quillara United
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000011"))] = new("C9CED3"), // Coraine Athletic
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000012"))] = new("D29EAD"), // Belvarre Wanderers
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000013"))] = new("81AEC3"), // Ostrelle Sporting
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000014"))] = new("C0CA85"), // Maudrion Town
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000021"))] = new("AEC1AD"), // Aliso Molino
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000022"))] = new("E17C77"), // Paso Teja Unión
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000023"))] = new("81AEC3"), // Remanso Ferroviario
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000024"))] = new("E3B66A"), // Alto Cobre Atlético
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
