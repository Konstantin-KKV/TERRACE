using System;
using System.Collections.Generic;
using Godot;
using Terrace.Core;

/// <summary>
/// Centralized Phase 5 UI tokens, WCAG contrast helpers, bold condensed type helper,
/// and four-palette club theme mapping for the native campaign shell.
/// </summary>
internal static partial class TerraceDesign
{
    // ---- Phase 5 core UI tokens ----
    internal static readonly Color Base = new("101316");
    internal static readonly Color Panel = new("191E22");
    internal static readonly Color PanelHover = new("232A30");
    internal static readonly Color PanelPressed = new("293138");
    internal static readonly Color Text = new("EEEAE2");
    internal static readonly Color Muted = new("AEB8BB");
    internal static readonly Color DisabledText = new("78848A");
    internal static readonly Color Focus = new("E8AE43");
    internal static readonly Color Interaction = Focus;
    internal static readonly Color Warning = new("D37864");
    internal static readonly Color Success = new("80B790");
    internal static readonly Color Paper = new("EEEDE5");
    internal static readonly Color Rule = new("526066");

    private const float MinimumTextContrast = 4.5f;

    internal enum ClubPaletteKind { Blue, Red, Chalk, Green }

    internal sealed record ClubPalette(ClubPaletteKind Kind, Color Accent, Color Deep);

    internal sealed record ClubTheme(
        ClubPalette Palette,
        Color CustomInk,
        Color TextOnDeep,
        Color TextOnAccent,
        Color SelectedHoverFill,
        bool HasCustomTrim);

    internal static readonly ClubPalette BluePalette = new(ClubPaletteKind.Blue, new("1869BF"), new("054387"));
    internal static readonly ClubPalette RedPalette = new(ClubPaletteKind.Red, new("C93640"), new("951E2B"));
    internal static readonly ClubPalette ChalkPalette = new(ClubPaletteKind.Chalk, new("D8CFB9"), new("24272A"));
    internal static readonly ClubPalette GreenPalette = new(ClubPaletteKind.Green, new("299063"), new("125038"));

    internal static readonly IReadOnlyList<ClubPalette> Palettes =
        new[] { BluePalette, RedPalette, ChalkPalette, GreenPalette };

    internal static void RegisterTokens(Theme theme)
    {
        if (theme is null) return;
        theme.SetColor("base", "TerraceDesign", Base);
        theme.SetColor("panel", "TerraceDesign", Panel);
        theme.SetColor("panel_hover", "TerraceDesign", PanelHover);
        theme.SetColor("text", "TerraceDesign", Text);
        theme.SetColor("muted", "TerraceDesign", Muted);
        theme.SetColor("focus", "TerraceDesign", Focus);
        theme.SetColor("interaction", "TerraceDesign", Interaction);
        theme.SetColor("warning", "TerraceDesign", Warning);
        theme.SetColor("success", "TerraceDesign", Success);
        theme.SetColor("paper", "TerraceDesign", Paper);
        theme.SetColor("rule", "TerraceDesign", Rule);

        foreach (var palette in Palettes)
        {
            var key = palette.Kind.ToString().ToLowerInvariant();
            var resolved = BuildTheme(palette, palette.Accent, false);
            theme.SetColor(key + "_accent", "TerracePalette", palette.Accent);
            theme.SetColor(key + "_deep", "TerracePalette", palette.Deep);
            theme.SetColor(key + "_on_deep", "TerracePalette", resolved.TextOnDeep);
            theme.SetColor(key + "_on_accent", "TerracePalette", resolved.TextOnAccent);
            theme.SetColor(key + "_selected_hover", "TerracePalette", resolved.SelectedHoverFill);
            theme.SetColor(key + "_ink", "TerracePalette", resolved.CustomInk);
        }

        theme.SetColor("success", "TerraceState", Success);
        theme.SetColor("warning", "TerraceState", Warning);
        theme.SetColor("information", "TerraceState", Muted);
        theme.SetColor("disabled", "TerraceState", DisabledText);
    }

    internal static ClubPalette PaletteFor(FootballClub club) =>
        club is null ? ChalkPalette : PaletteFor(club.Id);

    internal static ClubPalette PaletteFor(ClubId id)
    {
        var ink = TerracePresentation.FieldInkFor(id);
        switch (ink)
        {
            case "blue": return BluePalette;
            case "red":
            case "burgundy": return RedPalette;
            case "green": return GreenPalette;
        }

        return ChalkPalette;
    }

    internal static ClubTheme ResolveClubTheme(FootballClub club)
    {
        if (club is null)
            return BuildTheme(ChalkPalette, ChalkPalette.Accent, hasCustomTrim: false);

        var palette = PaletteFor(club);
        var rawAccent = TerracePresentation.AccentFor(club.Id);
        var hasExplicitCustom = rawAccent != TerracePresentation.NeutralAccent;
        var preferredInk = hasExplicitCustom ? rawAccent : EnsureContrast(palette.Accent, Panel, MinimumTextContrast);
        var fieldInk = TerracePresentation.FieldInkFor(club.Id);
        var hasCustomTrim = hasExplicitCustom && (fieldInk is "yellow" or "burgundy" || palette.Kind == ClubPaletteKind.Chalk);
        return BuildTheme(palette, preferredInk, hasCustomTrim);
    }

    private static ClubTheme BuildTheme(ClubPalette palette, Color preferredInk, bool hasCustomTrim)
    {
        var customInk = EnsureContrast(preferredInk, Panel, MinimumTextContrast);
        var textOnDeep = ReadableTextOn(palette.Deep, MinimumTextContrast);
        var textOnAccent = ReadableTextOn(palette.Accent, MinimumTextContrast);
        var hoverFill = palette.Deep.Lerp(palette.Accent, 0.16f);
        if (ContrastRatio(textOnDeep, hoverFill) < MinimumTextContrast)
            hoverFill = palette.Deep;

        return new ClubTheme(palette, customInk, textOnDeep, textOnAccent, hoverFill, hasCustomTrim);
    }

    internal static Font BoldCondensed(Font condensedBase, float embolden = 0.6f) =>
        condensedBase is null || condensedBase.GetFontName().StartsWith("Oswald", StringComparison.Ordinal) ? condensedBase : new FontVariation { BaseFont = condensedBase, VariationEmbolden = embolden };

    internal static float RelativeLuminance(Color color)
    {
        static float Linear(float c) => c <= 0.03928f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
        return 0.2126f * Linear(color.R) + 0.7152f * Linear(color.G) + 0.0722f * Linear(color.B);
    }

    internal static float ContrastRatio(Color a, Color b)
    {
        var l1 = RelativeLuminance(a);
        var l2 = RelativeLuminance(b);
        return (MathF.Max(l1, l2) + 0.05f) / (MathF.Min(l1, l2) + 0.05f);
    }

    internal static Color ReadableTextOn(Color background, float minRatio = MinimumTextContrast)
    {
        var onLight = ContrastRatio(Base, background);
        var onDark = ContrastRatio(Text, background);
        var chosen = onDark >= onLight ? Text : Base;
        return ContrastRatio(chosen, background) >= minRatio ? chosen : (onDark >= onLight ? Colors.White : Colors.Black);
    }

    internal static Color EnsureContrast(Color foreground, Color background, float minRatio = MinimumTextContrast)
    {
        if (ContrastRatio(foreground, background) >= minRatio) return foreground;
        var target = RelativeLuminance(background) < 0.35f ? Text : Base;
        for (var step = 1; step <= 20; step++)
        {
            var candidate = foreground.Lerp(target, step / 20f);
            if (ContrastRatio(candidate, background) >= minRatio) return candidate;
        }
        return ReadableTextOn(background, minRatio);
    }

    internal static StyleBoxFlat FlatStyle(Color fill, Color border, int marginH, int marginV, int borderWidth = 1)
    {
        var style = new StyleBoxFlat
        {
            BgColor = fill,
            BorderColor = border,
            ContentMarginLeft = marginH,
            ContentMarginRight = marginH,
            ContentMarginTop = marginV,
            ContentMarginBottom = marginV
        };
        style.SetBorderWidthAll(borderWidth);
        return style;
    }

    internal static StyleBoxFlat WayfindingStyle(Color fill, Color border, int leftWidth, int bottomWidth, int marginH, int marginV)
    {
        var style = FlatStyle(fill, border, marginH, marginV, 0);
        style.BorderWidthLeft = leftWidth;
        style.BorderWidthBottom = bottomWidth;
        return style;
    }

    internal static StyleBoxFlat FocusStyle(Color? color = null, int borderWidth = 2, int expand = 0)
    {
        var style = new StyleBoxFlat { DrawCenter = false, BorderColor = color ?? Focus };
        style.SetBorderWidthAll(borderWidth);
        if (expand != 0) style.SetExpandMarginAll(expand);
        return style;
    }

    // Keep platform controls and focus traversal. Only their printed surfaces change.
    internal static void PrintedControls(Theme theme, Font label, bool dark)
    {
        var ink = new Color("24221e");
        var secondary = new Color("554e42");
        var stock = new Color("f5eddc");
        var edge = new Color("857963");
        var active = new Color("73362f");
        var focus = dark ? Focus : new Color("035f78");
        void Paint(string role, string state, StyleBox box) => TerracePresentation.UseStyle(theme, state, role, box);
        foreach (var role in new[] { "Button", "OptionButton", "CheckButton", "CheckBox" })
        {
            theme.SetFont("font", role, label);
            theme.SetFontSize("font_size", role, dark ? 19 : 20);
            foreach (var item in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            {
                bool down = item is "pressed" or "hover_pressed";
                bool hover = item is "hover" or "hover_pressed";
                bool disabled = item == "disabled";
                var fill = dark ? down ? PanelPressed : hover ? PanelHover : Panel
                    : down ? active : disabled ? new Color("d6cfbf") : hover ? new Color("ecd3a1") : stock;
                var text = dark || down ? disabled ? Muted : Text : disabled ? secondary : ink;
                var rule = hover ? focus : dark ? Rule : down ? active : edge;
                var flat = WayfindingStyle(fill, rule, role == "OptionButton" ? 2 : 0, down || hover ? 3 : 1, 11, 7);
                var slot = item == "hover_pressed" ? "pressed" : item;
                StyleBox skin = dark && role is ("Button" or "OptionButton") ? TerraceKitArt.Skin("secondary_" + slot, 6) : null;
                if (skin != null)
                {
                    skin.ContentMarginLeft = skin.ContentMarginRight = 10;
                    skin.ContentMarginTop = skin.ContentMarginBottom = 7;
                    flat.Dispose();
                }
                Paint(role, item, skin ?? flat);
                theme.SetColor(item == "normal" ? "font_color" : "font_" + item + "_color", role, text);
            }
            theme.SetColor("font_focus_color", role, dark ? Text : ink);
            Paint(role, "focus", FocusStyle(focus, 3));
        }
        foreach (var type in new[] { "VScrollBar", "HScrollBar" })
        {
            bool vertical = type == "VScrollBar";
            foreach (var state in new[] { "scroll", "scroll_focus", "grabber", "grabber_highlight", "grabber_pressed" })
            {
                var fill = state switch
                {
                    "grabber" => dark ? Muted : secondary,
                    "grabber_highlight" => dark ? Focus : active,
                    "grabber_pressed" => focus,
                    _ => dark ? Panel : new Color("d0c4ae")
                };
                var track = state.StartsWith("scroll", StringComparison.Ordinal);
                var strip = FlatStyle(fill, state == "scroll_focus" ? focus : dark ? Base : stock,
                    vertical ? 8 : 10, vertical ? 10 : 8, track ? 1 : 0);
                if (state != "scroll_focus")
                {
                    if (vertical) strip.BorderWidthLeft = strip.BorderWidthRight = track ? 6 : 3;
                    else strip.BorderWidthTop = strip.BorderWidthBottom = track ? 6 : 3;
                }
                Paint(type, state, strip);
            }
        }
        theme.SetFont("font", "PopupMenu", label);
        theme.SetFontSize("font_size", "PopupMenu", 19);
        theme.SetConstant("v_separation", "PopupMenu", 9);
        Paint("PopupMenu", "panel", FlatStyle(dark ? Panel : stock, dark ? Rule : edge, 10, 7));
        Paint("PopupMenu", "hover", WayfindingStyle(dark ? PanelHover : new Color("ecd3a1"), focus, 4, 0, 10, 7));
        theme.SetColor("font_color", "PopupMenu", dark ? Text : ink);
        theme.SetColor("font_hover_color", "PopupMenu", dark ? Text : ink);
        Paint("TooltipPanel", "panel", (StyleBox)TerraceKitArt.Skin("tooltip", 12) ?? FlatStyle(Panel, Rule, 12, 9));
        theme.SetColor("font_color", "TooltipLabel", Text);
        theme.SetFontSize("font_size", "TooltipLabel", 18);
        if (dark) return;
        foreach (var type in new[] { "LineEdit", "TextEdit" })
        {
            Paint(type, "normal", WayfindingStyle(stock, edge, 0, 2, 12, 7));
            Paint(type, "read_only", WayfindingStyle(new Color("ded6c4"), edge, 0, 1, 12, 7));
            Paint(type, "focus", FocusStyle(focus, 3));
            theme.SetColor("font_color", type, ink);
            theme.SetColor("font_readonly_color", type, secondary);
            theme.SetColor("selection_color", type, new Color("c3cfca"));
            theme.SetColor("font_selected_color", type, ink);
            theme.SetColor("caret_color", type, active);
        }
        foreach (var type in new[] { "TabContainer", "TabBar" })
        {
            theme.SetFont("font", type, label);
            var tab = WayfindingStyle(active, active, 0, 3, 14, 8);
            tab.CornerRadiusTopRight = 9;
            Paint(type, "tab_selected", tab);
            Paint(type, "tab_unselected", WayfindingStyle(new Color("dfd5bf"), edge, 0, 2, 14, 8));
            Paint(type, "tab_hovered", WayfindingStyle(stock, focus, 0, 3, 14, 8));
            theme.SetColor("font_selected_color", type, Text);
            theme.SetColor("font_unselected_color", type, secondary);
            theme.SetColor("font_hovered_color", type, ink);
        }
        foreach (var state in new[] { "title_panel", "title_collapsed_panel", "title_hover_panel", "title_collapsed_hover_panel" })
            Paint("FoldableContainer", state, WayfindingStyle(state.Contains("hover") ? PanelHover : Panel,
                state.Contains("hover") ? Focus : Rule, state.Contains("collapsed") ? 0 : 4, 1, 12, 7));
        foreach (var state in new[] { "font_color", "hover_font_color", "collapsed_font_color", "collapsed_hover_font_color" })
            theme.SetColor(state, "FoldableContainer", Text);
        theme.SetFont("font", "FoldableContainer", label);
        Paint("FoldableContainer", "panel", FlatStyle(new Color("e9dfc9"), edge, 12, 8, 0));
        Paint("ItemList", "panel", WayfindingStyle(stock, edge, 2, 1, 10, 7));
        Paint("ItemList", "hovered", WayfindingStyle(new Color("b886452d"), active, 3, 0, 6, 2));
        theme.SetColor("font_hovered_color", "ItemList", ink);
        foreach (var variation in new[] { "TerracePrimary", "TerraceDestructive" })
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
        {
            string key = (variation == "TerracePrimary" ? "primary_" : "danger_") + (state == "hover_pressed" ? "pressed" : state);
            if (TerraceKitArt.Skin(key, 8) is not { } style) continue;
            style.ContentMarginLeft = style.ContentMarginRight = 14;
            Paint(variation, state, style);
            theme.SetColor(state == "normal" ? "font_color" : "font_" + state + "_color", variation, Text);
        }
    }

    internal static void ApplyShellFrameTheme(Theme frame)
    {
        if (frame is null) return;
        foreach (var type in new[] { "Button", "OptionButton" })
        {
            frame.SetColor("font_color", type, Text);
            frame.SetColor("font_pressed_color", type, Text);
            frame.SetColor("font_hover_color", type, Text);
            frame.SetColor("font_hover_pressed_color", type, Text);
            frame.SetColor("font_focus_color", type, Text);
            frame.SetColor("font_disabled_color", type, DisabledText);
            TerracePresentation.UseStyle(frame, "normal", type, FlatStyle(Panel, Rule, 10, 7));
            TerracePresentation.UseStyle(frame, "hover", type, FlatStyle(PanelHover, Muted, 10, 7));
            TerracePresentation.UseStyle(frame, "pressed", type, FlatStyle(PanelPressed, Focus, 10, 7));
            TerracePresentation.UseStyle(frame, "hover_pressed", type, FlatStyle(PanelPressed, Focus, 10, 7));
            TerracePresentation.UseStyle(frame, "disabled", type, FlatStyle(Base, Rule, 10, 7));
            TerracePresentation.UseStyle(frame, "focus", type, FocusStyle(Focus, 2));
        }

        frame.SetColor("font_color", "Label", Text);
        frame.SetColor("font_color", "PopupMenu", Text);
        frame.SetColor("font_hover_color", "PopupMenu", Text);
        frame.SetColor("font_disabled_color", "PopupMenu", DisabledText);
        frame.SetColor("font_accelerator_color", "PopupMenu", Muted);
        TerracePresentation.UseStyle(frame, "panel", "PopupMenu", FlatStyle(Base, Rule, 8, 6));
        TerracePresentation.UseStyle(frame, "hover", "PopupMenu", FlatStyle(PanelHover, Focus, 8, 6));
    }

    private static StyleBoxFlat NavSelection(Color fill, Color accent)
    {
        var style = WayfindingStyle(fill, accent, 0, 3, 9, 5);
        style.Skew = new Vector2(-.06f, 0);
        return style;
    }

    internal static void ApplyNavButtonStyles(Button button, ClubTheme club)
    {
        if (button is null || club is null) return;
        // Keep the club ink on the selected chapter even after keyboard focus moves.
        var selectedFill = club.Palette.Deep;
        TerracePresentation.UseStyle(button, "normal", WayfindingStyle(Base, Rule, 0, 1, 9, 6));
        TerracePresentation.UseStyle(button, "hover", WayfindingStyle(PanelHover, club.Palette.Accent, 0, 3, 9, 6));
        TerracePresentation.UseStyle(button, "pressed", NavSelection(selectedFill, club.Palette.Accent));
        TerracePresentation.UseStyle(button, "hover_pressed", NavSelection(club.SelectedHoverFill, club.Palette.Accent));
        TerracePresentation.UseStyle(button, "disabled", WayfindingStyle(Base, Rule, 0, 1, 9, 6));
        TerracePresentation.UseStyle(button, "focus", FocusStyle(Focus, 2));

        button.AddThemeColorOverride("font_color", Muted);
        button.AddThemeColorOverride("font_hover_color", Text);
        button.AddThemeColorOverride("font_focus_color", Text);
        button.AddThemeColorOverride("font_pressed_color", ReadableTextOn(selectedFill));
        button.AddThemeColorOverride("icon_pressed_color", club.TextOnDeep);
        button.AddThemeColorOverride("font_hover_pressed_color", club.TextOnDeep);
        button.AddThemeColorOverride("font_disabled_color", DisabledText);
    }

    internal static void ApplyQuietButtonStyles(Button button)
    {
        if (button is null) return;
        TerracePresentation.UseStyle(button, "normal", FlatStyle(Base, Rule, 10, 7));
        TerracePresentation.UseStyle(button, "hover", FlatStyle(PanelHover, Muted, 10, 7));
        TerracePresentation.UseStyle(button, "pressed", FlatStyle(PanelPressed, Focus, 10, 7));
        TerracePresentation.UseStyle(button, "hover_pressed", FlatStyle(PanelPressed, Focus, 10, 7));
        TerracePresentation.UseStyle(button, "disabled", FlatStyle(Base, Rule, 10, 7));
        TerracePresentation.UseStyle(button, "focus", FocusStyle(Focus, 2));

        button.AddThemeColorOverride("font_color", Muted);
        button.AddThemeColorOverride("font_hover_color", Text);
        button.AddThemeColorOverride("font_focus_color", Text);
        button.AddThemeColorOverride("font_pressed_color", Text);
        button.AddThemeColorOverride("font_hover_pressed_color", Text);
        button.AddThemeColorOverride("font_disabled_color", DisabledText);
    }

    internal static void ApplyQuietNavExitStyles(Button button)
    {
        if (button is null) return;
        TerracePresentation.UseStyle(button, "normal", WayfindingStyle(Base, Rule, 2, 0, 12, 7));
        TerracePresentation.UseStyle(button, "hover", WayfindingStyle(PanelHover, Muted, 3, 0, 12, 7));
        TerracePresentation.UseStyle(button, "pressed", WayfindingStyle(PanelPressed, Focus, 3, 0, 12, 7));
        TerracePresentation.UseStyle(button, "focus", FocusStyle(Focus, 2));

        button.AddThemeColorOverride("font_color", Muted);
        button.AddThemeColorOverride("font_hover_color", Text);
        button.AddThemeColorOverride("font_focus_color", Text);
        button.AddThemeColorOverride("font_pressed_color", Text);
    }

    /// <summary>
    /// Angular dual-tone stadium club stripe rendered entirely within its own bounds.
    /// </summary>
    internal partial class AngularStripe : Control
    {
        internal enum Orientation { Vertical, Horizontal }

        private readonly Orientation _orientation;
        private ClubTheme _theme;

        public AngularStripe() : this(Orientation.Vertical) { }

        internal AngularStripe(Orientation orientation)
        {
            _orientation = orientation;
            MouseFilter = MouseFilterEnum.Ignore;
            _theme = ResolveClubTheme(null);
        }

        internal void SetClubTheme(ClubTheme theme)
        {
            _theme = theme ?? ResolveClubTheme(null);
            QueueRedraw();
        }

        public override void _Draw()
        {
            var width = Size.X;
            var height = Size.Y;
            if (width <= 1f || height <= 1f) return;

            var accent = _theme.Palette.Accent;
            var deep = _theme.Palette.Deep;

            if (_orientation == Orientation.Vertical)
            {
                var slant = MathF.Min(6f, width * 0.42f);
                var deepWidth = MathF.Max(2f, (width - slant) * 0.44f);
                DrawColoredPolygon(new Vector2[]
                {
                    new(slant, 0f),
                    new(slant + deepWidth, 0f),
                    new(deepWidth, height),
                    new(0f, height)
                }, deep);
                DrawColoredPolygon(new Vector2[]
                {
                    new(slant + deepWidth, 0f),
                    new(width, 0f),
                    new(width - slant, height),
                    new(deepWidth, height)
                }, accent);
                if (_theme.HasCustomTrim && width >= 10f)
                {
                    var edge = MathF.Min(2f, width * 0.16f);
                    DrawColoredPolygon(new Vector2[]
                    {
                        new(width - edge, 0f),
                        new(width, 0f),
                        new(width - slant, height),
                        new(width - slant - edge, height)
                    }, _theme.CustomInk);
                }
                return;
            }

            var barHeight = MathF.Max(2f, height - 1f);
            var cut = MathF.Min(8f, MathF.Max(3f, barHeight * 1.4f));
            var splitTop = Math.Clamp(width * 0.62f, MathF.Min(cut, width), width);
            var splitBottom = MathF.Max(0f, splitTop - cut);

            DrawColoredPolygon(new Vector2[]
            {
                new(0f, 0f),
                new(splitTop, 0f),
                new(splitBottom, barHeight),
                new(0f, barHeight)
            }, accent);
            DrawColoredPolygon(new Vector2[]
            {
                new(splitTop, 0f),
                new(width, 0f),
                new(width, barHeight),
                new(splitBottom, barHeight)
            }, deep);
            if (_theme.HasCustomTrim && width >= 36f)
            {
                var leadTop = MathF.Min(18f, splitTop * 0.25f);
                var leadBottom = MathF.Max(0f, leadTop - cut * 0.6f);
                DrawColoredPolygon(new Vector2[]
                {
                    new(0f, 0f),
                    new(leadTop, 0f),
                    new(leadBottom, barHeight),
                    new(0f, barHeight)
                }, _theme.CustomInk);
            }
            DrawLine(new Vector2(0f, height - 0.5f), new Vector2(width, height - 0.5f), Rule, 1f);
        }
    }
}
