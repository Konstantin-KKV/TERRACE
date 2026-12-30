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
    internal static readonly Color DisabledText = new("939FA4");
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

    // Logical units from the print kit. Flush joins two pieces of the same
    // object (a label and its value, or two bands of the masthead).
    internal static class Space
    {
        internal const int Flush = 0, Fact = 4, Inline = 8, Action = 12,
            Column = 16, Page = 24, Spread = 32, Section = 48;
        internal const string Frame = "TerracePageEdges";
        private static readonly int[] Steps = [Flush, Fact, Inline, Action, Column, Page, Spread, Section];

        internal static void Register(Theme theme)
        {
            theme.SetConstant("separation", "VBoxContainer", Action);
            theme.SetConstant("separation", "HBoxContainer", Inline);
            foreach (var size in Steps)
            {
                Add("TerraceRow" + size, "HBoxContainer", size);
                Add("TerraceStack" + size, "VBoxContainer", size);
            }
            theme.SetTypeVariation(Frame, "MarginContainer");
            theme.SetConstant("margin_left", Frame, Page);
            theme.SetConstant("margin_right", Frame, Page);
            theme.SetConstant("margin_top", Frame, Fact);
            theme.SetConstant("margin_bottom", Frame, Inline);

            void Add(string name, string kind, int size)
            {
                theme.SetTypeVariation(name, kind);
                theme.SetConstant("separation", name, size);
            }
        }

        // Applied as each box is constructed. Printed intersections, badge
        // overlap and exact cut dimensions may still require an optical inset.
        internal static void Row(HBoxContainer box, int size) => Set(box, "TerraceRow", size);
        internal static void Stack(VBoxContainer box, int size) => Set(box, "TerraceStack", size);

        private static void Set(BoxContainer box, string prefix, int size)
        {
            if (Array.IndexOf(Steps, size) >= 0)
                box.ThemeTypeVariation = prefix + size;
            else
                box.AddThemeConstantOverride("separation", size);
        }
    }

    internal static void RegisterTokens(Theme theme)
    {
        if (theme is null) return;
        Space.Register(theme);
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

        RegisterStates(theme);
    }

    // Status ink is chosen by paper/graphite and meaning. The club binding
    // remains independent, even when the club uses red, green or yellow.
    internal enum Signal { Error, Warning, Pending, Success }

    internal static Color StatusInk(Signal signal, bool onPaper=false)
    {
        var hex = signal switch
        {
            Signal.Error => onPaper ? "922331" : "F78C80",
            Signal.Warning => onPaper ? "775009" : "E2B95F",
            Signal.Pending => onPaper ? "275678" : "88BDE4",
            Signal.Success => onPaper ? "245D41" : "80B790",
            _ => throw new ArgumentOutOfRangeException(nameof(signal))
        };
        return EnsureContrast(new Color(hex),onPaper ? Paper : Panel);
    }

    internal static void RegisterStates(Theme theme)
    {
        foreach (var signal in Enum.GetValues<Signal>())
        {
            var key=signal.ToString().ToLowerInvariant();
            theme.SetColor(key,"TerraceState",StatusInk(signal));
            theme.SetColor(key,"TerracePaperState",StatusInk(signal,true));
        }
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

    // The texture border is independent of the content inset. All states have
    // the same measure, including keyboard focus and the no-library build.
    internal static StyleBox Binding(string key, int horizontal, int vertical, Color fill, Color edge,
        int left = 1, int bottom = 1, bool hollow = false)
    {
        if (TerraceKitArt.Skin(key, 7) is { } skin)
        {
            skin.ContentMarginLeft = skin.ContentMarginRight = horizontal;
            skin.ContentMarginTop = skin.ContentMarginBottom = vertical;
            skin.DrawCenter = !hollow;
            return skin;
        }
        return hollow ? FocusStyle(Focus, 3) : WayfindingStyle(fill, edge, left, bottom, horizontal, vertical);
    }

    private static readonly string[] PressStates = { "normal", "hover", "pressed", "hover_pressed", "disabled" };
    private static string TextKey(string state) => state == "normal" ? "font_color" : "font_" + state + "_color";

    private static StyleBox CommandPlate(string family, string state, int x, int y)
    {
        var down = state is "pressed" or "hover_pressed";
        var hot = state is "hover" or "hover_pressed";
        var ground = family switch
        {
            "primary" => new Color("8c2731"),
            "danger" => new Color("751e23"),
            "tab" => new Color("222628"),
            _ => Panel
        };
        var fill = state == "disabled" ? Base : down ? ground.Darkened(.22f) : hot ? ground.Lightened(.11f) : ground;
        var slot = state == "hover_pressed" ? "pressed" : state;
        var plate = Binding(family + "_" + slot, x, y, fill, hot ? Focus : Rule, 0, hot ? 3 : 1);
        // A few of the supplied primary/danger states have the same red stock.
        // Keep their down and hover feedback visible independently of the file.
        if (plate is StyleBoxTexture texture)
        {
            texture.ModulateColor = down ? new Color("c9bfb7") : hot ? new Color(1.17f, 1.15f, 1.10f) : Colors.White;
        }
        return plate;
    }

    internal static void Command(Button target, string family, int x = 14, int y = 8)
    {
        target.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        foreach (var state in PressStates)
        {
            TerracePresentation.UseStyle(target, state, CommandPlate(family, state, x, y));
            target.AddThemeColorOverride(TextKey(state), state == "disabled" ? Muted : state == "hover" ? Colors.White : Text);
        }
        target.AddThemeColorOverride("font_focus_color", Colors.White);
        TerracePresentation.UseStyle(target, "focus", FocusStyle(Focus, 3));
    }

    private static void RegisterCommand(Theme theme, string role, string family, Font label, int size, int x, int y)
    {
        if (role.StartsWith("Terrace", StringComparison.Ordinal)) theme.SetTypeVariation(role, "Button");
        theme.SetFont("font", role, label);
        theme.SetFontSize("font_size", role, size);
        foreach (var state in PressStates)
        {
            TerracePresentation.UseStyle(theme, state, role, CommandPlate(family, state, x, y));
            theme.SetColor(TextKey(state), role, state == "disabled" ? Muted : state == "hover" ? Colors.White : Text);
        }
        theme.SetColor("font_focus_color", role, Colors.White);
        // Focus is composited on top of the control by Godot. Never paint a
        // solid focus texture over the selected colour, label or icon.
        TerracePresentation.UseStyle(theme, "focus", role, FocusStyle(Focus, 3));
    }

    // A cash order is the point of commitment. Twin ink edges distinguish it from
    // opening a quote, including without colour or a locally installed skin.
    internal const string Payment = "TerracePayment";
    private static void RegisterPayment(Theme theme, Font label)
    {
        theme.SetTypeVariation(Payment, "Button");
        theme.SetFont("font", Payment, label);
        theme.SetFontSize("font_size", Payment, 19);
        foreach (var state in PressStates)
        {
            bool down = state is "pressed" or "hover_pressed", asleep = state == "disabled";
            var fill = asleep ? new Color("393736") : down ? new Color("541320")
                : state == "hover" ? new Color("aa3038") : new Color("85202c");
            var edge = asleep ? Rule : down ? Colors.White : new Color("e6c07d");
            var plate = WayfindingStyle(fill, edge, 6, down ? 0 : 2, 13, 8);
            plate.BorderWidthRight = 6;
            TerracePresentation.UseStyle(theme, state, Payment, plate);
            theme.SetColor(TextKey(state), Payment, asleep ? new Color("c5c0b5") : Colors.White);
        }
        theme.SetColor("font_focus_color", Payment, Colors.White);
        TerracePresentation.UseStyle(theme, "focus", Payment, FocusStyle(Focus, 3));
    }

    internal const string PaperLink = "TerracePaperLink";
    internal const string DeskLink = "TerraceDeskLink";

    private static void RegisterLink(Theme theme, bool paper, Font label)
    {
        var role = paper ? PaperLink : DeskLink;
        var ink = paper ? new Color("672129") : new Color("f5ce92");
        // Reading links are ink on the page. A commitment has a solid plate.
        var edge = paper ? new Color("8a463764") : new Color("d8b27d66");
        // Shared links can straddle dark photographic stock or a pale ticket edge.
        var fill = paper ? new Color("f4ebd8ef") : new Color("101316d8");
        theme.SetTypeVariation(role, "Button");
        theme.SetFont("font", role, label);
        theme.SetFontSize("font_size", role, 19);
        foreach (var state in PressStates)
        {
            bool down = state is "pressed" or "hover_pressed";
            bool disabled = state == "disabled";
            bool hover = state == "hover";
            var plate = WayfindingStyle(down ? new Color("78212c") : hover ? new Color("f4d296") : fill,
                down ? Focus : hover ? new Color("872b30") : disabled ? Colors.Transparent : edge,
                down ? 4 : 0, disabled ? 0 : hover ? 3 : 1, 9, 5);
            TerracePresentation.UseStyle(theme, state, role, plate);
            theme.SetColor(TextKey(state), role, down ? Colors.White : hover ? Base :
                disabled ? (paper ? new Color("564d42") : Muted) : ink);
        }
        theme.SetColor("font_focus_color", role, ink);
        TerracePresentation.UseStyle(theme, "focus", role, FocusStyle(paper ? new Color("075974") : Focus, 3));
    }

    internal static StyleBoxFlat ChapterTab(bool selected, bool hot, int x, int y)
    {
        var stock = selected ? new Color(hot ? "f7e7c1" : "e4d3b0") : hot ? new Color("363733") : new Color("171b1d");
        var ink = selected ? new Color("923339") : hot ? Focus : new Color("484b49");
        var tab = WayfindingStyle(stock, ink, 0, selected ? 5 : hot ? 3 : 1, x, y);
        tab.BorderWidthRight = selected ? 0 : 1;
        tab.CornerRadiusTopRight = selected ? 6 : 0;
        return tab;
    }

    private static Texture2D Glyph(int width, int height, string paths)
    {
        using var img = new Image();
        var svg = $"<svg xmlns='http://www.w3.org/2000/svg' width='{width}' height='{height}'>{paths}</svg>";
        if (img.LoadSvgFromString(svg) != Error.Ok) throw new InvalidOperationException("Invalid control glyph");
        return ImageTexture.CreateFromImage(img);
    }

    // Embedded windows keep native dismissal, focus trapping and drag behaviour.
    // The top strip is drawn outside the client rectangle by the parent viewport.
    internal static void BindWindow(Window window, Font face, bool destructive)
    {
        const int height = 37;
        var pigment = destructive ? new Color("812633") : new Color("32373b");
        using var frame = new StyleBoxFlat { DrawCenter = false, BorderColor = pigment, ShadowSize = 9,
            ShadowColor = new Color("00000088") };
        frame.SetBorderWidthAll(3);
        frame.BorderWidthTop = height;
        frame.SetExpandMarginAll(3);
        frame.ExpandMarginTop = height;
        window.AddThemeStyleboxOverride("embedded_border", frame);
        window.AddThemeStyleboxOverride("embedded_unfocused_border", frame);
        window.AddThemeConstantOverride("title_height", height);
        window.AddThemeConstantOverride("resize_margin", 3);
        window.AddThemeConstantOverride("close_h_offset", 31);
        window.AddThemeConstantOverride("close_v_offset", 30);
        window.AddThemeFontOverride("title_font", TerraceKitArt.Typeface("oswald", face));
        window.AddThemeFontSizeOverride("title_font_size", 22);
        window.AddThemeColorOverride("title_color", Colors.White);
        foreach (var slot in new[] { "close", "close_pressed" })
        {
            string colour = slot == "close" ? "#ffedcc" : "#f4b241";
            using var cross = Glyph(23, 23, $"<path d='M4 4l15 15M4 19L19 4' stroke='{colour}' stroke-width='3'/>");
            window.AddThemeIconOverride(slot, cross);
        }
    }

    private static void RegisterGlyphs(Theme theme)
    {
        // Stock cut-outs, square toggles and a folded corner. Outlines and
        // the position of the moving piece remain readable without colour.
        theme.SetIcon("arrow", "OptionButton", Glyph(16, 12, "<path d='M1 2h14l-7 8Z' fill='#e7c696'/>"));
        theme.SetConstant("modulate_arrow", "OptionButton", 0);
        theme.SetConstant("h_separation", "OptionButton", 9);
        foreach (bool on in new[] { false, true })
        foreach (bool disabled in new[] { false, true })
        {
            var slot = (on ? "checked" : "unchecked") + (disabled ? "_disabled" : "");
            var tone = disabled ? "#95948c" : "#f1d398";
            var block = on ? "#8f2632" : "#272c2d";
            var mark = on ? $"<path d='M5 11l4 4 8-10' fill='none' stroke='{tone}' stroke-width='3'/>" : "";
            theme.SetIcon(slot, "CheckBox", Glyph(22,22,
                $"<rect x='1' y='1' width='20' height='20' stroke='{tone}' fill='{block}'/>" + mark));
            theme.SetIcon(slot, "CheckButton", Glyph(39,20,
                $"<rect x='1' y='1' width='37' height='18' stroke='{tone}' fill='{block}'/>" +
                $"<rect x='{(on ? 22 : 4)}' y='4' width='13' height='12' fill='{tone}'/>"));
        }
        foreach (var state in new[] { "grabber", "grabber_highlight", "grabber_disabled" })
        {
            var tone = state == "grabber_disabled" ? "#a59f92" : state == "grabber" ? "#f2dbab" : "#ffffff";
            theme.SetIcon(state, "HSlider", Glyph(16,24,
                $"<path d='M1 1h14v16l-7 6-7-6Z' fill='{tone}' stroke='#181817'/><path d='M5 6h6M5 10h6' stroke='#6c352c' stroke-width='2'/>"));
        }
        foreach (var direction in new[] { "up", "down" })
        {
            var path = direction == "up" ? "M2 9l6-6 6 6Z" : "M2 3l6 6 6-6Z";
            foreach (var state in new[] { "", "_pressed", "_hover", "_disabled" })
            {
                var colour = state == "_disabled" ? "#a5a299" : state == "_hover" ? "#ffffff" : "#f3d09a";
                var background = state == "_hover" ? "_hovered" : state;
                theme.SetIcon(direction + state, "SpinBox", Glyph(16, 12, $"<path d='{path}' fill='{colour}'/>"));
                TerracePresentation.UseStyle(theme, direction + "_background" + background, "SpinBox",
                    FlatStyle(state is "_hover" or "_pressed" ? new Color("7a2931") : Panel, Rule, 1, 0));
            }
        }
        theme.SetConstant("buttons_width", "SpinBox", 24);
        theme.SetConstant("buttons_vertical_separation", "SpinBox", 1);
        theme.SetIcon("clear", "LineEdit", Glyph(18,18,"<path d='M4 4l10 10M4 14L14 4' stroke='#7c362d' stroke-width='3'/>"));
        theme.SetIcon("folded_arrow", "FoldableContainer", Glyph(18,18,"<path d='M5 2l8 7-8 7Z' fill='#f1d398'/>"));
        theme.SetIcon("expanded_arrow", "FoldableContainer", Glyph(18,18,"<path d='M2 5h14l-7 8Z' fill='#f1d398'/>"));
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
        foreach (var role in new[] { "Button", "OptionButton", "CheckButton", "CheckBox", "MenuButton" })
            RegisterCommand(theme, role, "secondary", label, dark ? 19 : 20, 10, 7);
        RegisterCommand(theme, "TerracePrimary", "primary", label, 20, 14, 8);
        RegisterCommand(theme, "TerraceDestructive", "danger", label, 20, 14, 8);
        RegisterCommand(theme, "TerraceTool", "icon", label, 19, 8, 6);
        RegisterPayment(theme, label);
        RegisterLink(theme, true, label);
        RegisterLink(theme, false, label);
        RegisterGlyphs(theme);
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
        theme.SetFont("font", "PopupMenu", label);
        theme.SetFontSize("font_size", "PopupMenu", 19);
        Paint("PopupMenu", "panel", Binding("panel_dark", 10, 7, Panel, Rule));
        theme.SetColor("font_disabled_color", "PopupMenu", Muted);
        theme.SetColor("font_accelerator_color", "PopupMenu", Muted);
        Paint("PopupMenu", "hover", WayfindingStyle(new Color("7c2631"), Focus, 4, 0, 10, 7));
        theme.SetColor("font_color", "PopupMenu", Text);
        theme.SetColor("font_hover_color", "PopupMenu", Text);
        Paint("TooltipPanel", "panel", (StyleBox)TerraceKitArt.Skin("tooltip", 12) ?? FlatStyle(Panel, Rule, 12, 9));
        theme.SetColor("font_color", "TooltipLabel", Text);
        theme.SetFontSize("font_size", "TooltipLabel", 18);
        foreach (var slot in new[] { "title_panel", "title_collapsed_panel", "title_hover_panel", "title_collapsed_hover_panel" })
        {
            bool hot = slot.Contains("hover");
            bool closed = slot.Contains("collapsed");
            var fold = WayfindingStyle(hot ? new Color("3c3a34") : closed ? new Color("1d2224") : new Color("292b29"),
                hot ? Focus : closed ? new Color("626059") : new Color("cead77"), closed ? 0 : 5, hot ? 2 : 1, 12, 7);
            Paint("FoldableContainer", slot, fold);
        }
        foreach (var state in new[] { "font_color", "hover_font_color", "collapsed_font_color", "collapsed_hover_font_color" })
            theme.SetColor(state, "FoldableContainer", Text);
        theme.SetFont("font", "FoldableContainer", label);
        Paint("FoldableContainer", "focus", FocusStyle(Focus, 3));
        if (dark) return;
        foreach (var type in new[] { "LineEdit", "TextEdit" })
        {
            Paint(type, "normal", WayfindingStyle(new Color("f6ecd4"), new Color("874037"), 3, 1, 12, 7));
            theme.SetFont("font", type, label);
            theme.SetColor("font_placeholder_color", type, secondary);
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
            Paint(type, "tab_selected", ChapterTab(true, false, 14, 8));
            Paint(type, "tab_unselected", ChapterTab(false, false, 14, 8));
            Paint(type, "tab_hovered", ChapterTab(false, true, 14, 8));
            Paint(type, "tab_disabled", CommandPlate("tab", "disabled", 14, 8));
            Paint(type, "tab_focus", FocusStyle(Focus, 3));
            theme.SetColor("font_selected_color", type, Base);
            theme.SetColor("font_unselected_color", type, Text);
            theme.SetColor("font_hovered_color", type, new Color("ffdb9c"));
            theme.SetColor("font_disabled_color", type, Muted);
        }
        Paint("FoldableContainer", "panel", FlatStyle(new Color("e9dfc9"), edge, 12, 8, 0));
        Paint("ProgressBar", "background", Binding("panel_inset", 3, 3, Panel, Rule));
        Paint("ProgressBar", "fill", FlatStyle(new Color("803037"), new Color("a0503a"), 0, 3, 0));
        theme.SetColor("font_color", "ProgressBar", Text);
        Paint("ItemList", "panel", WayfindingStyle(stock, edge, 2, 1, 10, 7));
        Paint("ItemList", "hovered", WayfindingStyle(new Color("b886452d"), active, 3, 0, 6, 2));
        theme.SetColor("font_hovered_color", "ItemList", ink);
        Paint("ItemList", "selected", WayfindingStyle(active, Focus, 4, 0, 6, 2));
        Paint("ItemList", "selected_focus", WayfindingStyle(new Color("782934"), Focus, 4, 0, 6, 2));
        theme.SetFont("font", "ItemList", label);
        theme.SetColor("font_selected_color", "ItemList", Colors.White);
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
        // Keep the same text width with keyboard focus, a selected chapter or a pointer hover.
        TerracePresentation.UseStyle(button, "normal", WayfindingStyle(Base, Rule, 0, 0, 9, 5));
        TerracePresentation.UseStyle(button, "hover", Binding("tab_hover", 9, 6, PanelHover, club.Palette.Accent, 0, 3));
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
