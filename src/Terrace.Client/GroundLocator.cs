using System;
using System.Collections.Generic;
using Godot;
using Terrace.Simulation;

/// <summary>
/// The project's own drawing of a ground, seen from above with the home end nearest the reader and the visiting end at the top.
/// It is a fictional locator: it shows which end the group stands at and, for a home display, the workshop's two design sectors.
/// No block, row, seat or capacity of a real ground is drawn. Dots beside the group's end are people the campaign counted
/// (projected, expected or present), never seats. The state of the day is drawn in one of five distinct ways:
/// open (dashed pencil), planned (gold hatching), actual (solid gold), withdrawn (struck through) and not arranged (dimmed).
/// Interactive parts are real buttons placed over the geometry, so pointer, keyboard and the QA routes reach them by name.
/// </summary>
public partial class GroundLocator : Control
{
    public enum Phase { Open, Planned, Actual, Withdrawn, Unarranged }

    /// <summary>A pressable part of the drawing. <see cref="GroupEnd"/> is the whole end the group stands at.</summary>
    public sealed record Region(string Id, string NodeName, string Label, string Tooltip);

    public const string GroupEnd = "group-end";
    private const float DesignWidth = 600f;
    private const float DesignHeight = 400f;
    private const int DotColumns = 7;
    private const int DotRows = 6;

    private static readonly Color Ground = new("151e20");
    private static readonly Color Concrete = new("606e6b");
    private static readonly Color Step = new("4d5957");
    private static readonly Color Shade = new("323b39");
    private static readonly Color Mark = new("dfbd79");
    private static readonly Color Chalk = new("c7cfbc");
    private static readonly Color Turf = new("415e50");
    private static readonly Color Pencil = new("a9b5c4");
    private static readonly Color Alert = new("d0675a");
    private static readonly Color Paper = new("f2efe6");

    private static readonly Rect2 Pitch = new(222, 104, 156, 192);
    private static readonly Rect2 NorthEnd = new(222, 8, 156, 84);
    private static readonly Rect2 SouthEnd = new(222, 308, 156, 84);
    private static readonly Rect2 WestSide = new(160, 104, 50, 192);
    private static readonly Rect2 EastSide = new(390, 104, 50, 192);

    private readonly List<(Region Region, Button Button)> _regions = new();
    private Vector2[][] _tierOutlines;
    private bool? _loadedOval;

    /// <summary>True when the group is the visiting side at this fixture.</summary>
    public bool Away { get; set; }
    /// <summary>Which of the two fictional plan shapes is drawn: open corners, or a bowl with a running track.</summary>
    public bool Oval { get; set; }
    public string Archetype { get; set; }
    public Phase State { get; set; }
    /// <summary>People counted for the state: projected while open, expected once paid, present once played.</summary>
    public int People { get; set; }
    /// <summary>People the plan expects (display minimum, eligible members). Zero when the plan names nobody.</summary>
    public int Expected { get; set; }
    /// <summary>The design sector a display was confirmed for; the state is drawn on it instead of the whole end.</summary>
    public string CommittedRegion { get; set; }
    public string HomeText { get; set; } = string.Empty;
    public string AwayText { get; set; } = string.Empty;
    public string GroupText { get; set; } = string.Empty;
    public string StampText { get; set; } = string.Empty;
    public string PeopleText { get; set; } = string.Empty;

    public GroundLocator()
    {
        MouseFilter = MouseFilterEnum.Pass;
        CustomMinimumSize = new Vector2(0, 300);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Resized += OnResized;
    }

    /// <summary>Replaces the pressable parts. With more than one region they behave as a single choice.</summary>
    public void SetRegions(IReadOnlyList<Region> regions, string selected, Action<string> choose)
    {
        foreach (var (_, old) in _regions) old.QueueFree();
        _regions.Clear();
        var group = regions.Count > 1 ? new ButtonGroup() : null;
        foreach (var region in regions)
        {
            var id = region.Id;
            var button = new Button
            {
                Name = region.NodeName, Text = region.Label, TooltipText = region.Tooltip,
                ClipText = true, FocusMode = FocusModeEnum.All, Alignment = HorizontalAlignment.Center,
                ToggleMode = group is not null, ButtonGroup = group
            };
            if (group is not null) button.SetPressedNoSignal(id == selected);
            button.Pressed += () =>
            {
                choose?.Invoke(id);
                QueueRedraw();
            };
            Style(button);
            AddChild(button);
            _regions.Add((region, button));
        }
        PlaceButtons();
        QueueRedraw();
    }

    private void OnResized()
    {
        // Keep the drawing's proportions: the height follows the width, within limits that still fit a 720-pixel window.
        var wanted = Mathf.Clamp(Size.X * DesignHeight / DesignWidth, 280f, 440f);
        if (Mathf.Abs(CustomMinimumSize.Y - wanted) > 1f) CustomMinimumSize = new Vector2(CustomMinimumSize.X, wanted);
        PlaceButtons();
        QueueRedraw();
    }

    private (float Scale, Vector2 Offset) Fit()
    {
        var scale = Mathf.Min(Size.X / DesignWidth, Size.Y / DesignHeight);
        return (scale, (Size - new Vector2(DesignWidth, DesignHeight) * scale) / 2f);
    }

    private Rect2 Area(string id)
    {
        var end = Away ? NorthEnd : SouthEnd;
        // Front rows face the pitch; the centre section sits behind them. Both are the workshop's grid, not blocks of a ground.
        var front = Away ? end.End.Y - 34 : end.Position.Y + 4;
        var back = Away ? end.Position.Y + 4 : end.Position.Y + 40;
        return id switch
        {
            StandDesignCatalog.LowerBlock => new Rect2(end.Position.X + 4, front, end.Size.X - 8, 30),
            StandDesignCatalog.CentreSection => new Rect2(end.Position.X + 24, back, end.Size.X - 48, 40),
            _ => end
        };
    }

    private bool HasRegion(string id)
    {
        foreach (var (region, _) in _regions)
            if (region.Id == id) return true;
        return false;
    }

    private void PlaceButtons()
    {
        var (scale, offset) = Fit();
        if (scale <= 0) return;
        foreach (var (region, button) in _regions)
        {
            var area = Area(region.Id);
            button.AddThemeFontSizeOverride("font_size", (int)Mathf.Clamp(15f * scale, 12f, 19f));
            button.Position = offset + area.Position * scale;
            button.Size = area.Size * scale;
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Ground);
        var (scale, offset) = Fit();
        if (scale <= 0) return;
        DrawSetTransform(offset, 0, Vector2.One * scale);
        var font = GetThemeDefaultFont();

        bool curved = Archetype switch
        {
            "compact-english" or "balkan-terrace" => false,
            "italian-curved" or "modern-arena" or "eastern-europe" or "south-american" => true,
            _ => Oval
        };
        if (curved) DrawBowl();
        foreach (var stand in new[] { NorthEnd, SouthEnd, WestSide, EastSide }) DrawRect(stand, Concrete);
        DrawSteps();
        if (Archetype == null) DrawReferenceTerraces();
        else DrawDecks(curved);
        DrawPitch();
        DrawState();
        foreach (var (region, _) in _regions)
            if (region.Id != GroupEnd) DrawRect(Area(region.Id), Chalk with { A = 0.75f }, false, 1.5f);
        if (font is not null)
        {
            DrawEndLabel(font, NorthEnd, AwayText, Away);
            DrawEndLabel(font, SouthEnd, HomeText, !Away);
            DrawStamp(font);
            DrawPeople(font);
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    // The local kit supplies a plan viewed across the pitch. Turn its polygon coordinates onto
    // the portrait drawing. These outlines are illustrative tiers, never a source of attendance.
    private void DrawReferenceTerraces()
    {
        if (_loadedOval != Oval)
        {
            _loadedOval = Oval;
            var blocks = DesignKitPreview.Ground(Oval);
            _tierOutlines = blocks == null ? Array.Empty<Vector2[]>() : Array.ConvertAll(blocks, block =>
            {
                var outline = new Vector2[block.Points.Length + 1];
                for (var index = 0; index < block.Points.Length; index++)
                {
                    var point = block.Points[index];
                    outline[index] = new Vector2(300 + point.Y * 2.67f, 200 - point.X * 1.77f);
                }
                outline[^1] = outline[0];
                return outline;
            });
        }
        foreach (var outline in _tierOutlines)
        {
            DrawPolyline(outline, Step.Lightened(.18f), 1.35f, true);
        }
    }

    /// <summary>The bowl shape: corners closed by curved terracing and a running track around the pitch.</summary>
    private void DrawBowl()
    {
        var reach = new Vector2(62, 96);
        DrawCorner(new Vector2(222, 104), Mathf.Pi, reach);
        DrawCorner(new Vector2(378, 104), Mathf.Pi * 1.5f, reach);
        DrawCorner(new Vector2(378, 296), 0f, reach);
        DrawCorner(new Vector2(222, 296), Mathf.Pi * 0.5f, reach);
        DrawRect(new Rect2(212, 96, 176, 208), Shade);
    }

    private void DrawCorner(Vector2 centre, float from, Vector2 outer)
    {
        const int steps = 12;
        var inner = new Vector2(12, 12);
        var points = new Vector2[(steps + 1) * 2];
        for (var index = 0; index <= steps; index++)
        {
            var angle = from + Mathf.Pi / 2f * index / steps;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            points[index] = centre + direction * outer;
            points[points.Length - 1 - index] = centre + direction * inner;
        }
        DrawColoredPolygon(points, Concrete);
    }

    /// <summary>Terrace steps run parallel to the pitch, so the drawing reads as standing room rather than numbered seats.</summary>
    private void DrawSteps()
    {
        foreach (var end in new[] { NorthEnd, SouthEnd })
            for (var y = end.Position.Y + 8; y < end.End.Y; y += 8)
                DrawLine(new Vector2(end.Position.X, y), new Vector2(end.End.X, y), Step, 1f);
        foreach (var side in new[] { WestSide, EastSide })
            for (var x = side.Position.X + 8; x < side.End.X; x += 8)
                DrawLine(new Vector2(x, side.Position.Y), new Vector2(x, side.End.Y), Step, 1f);
    }

    // Illustrated construction, independent of capacity and of the interactive area IDs.
    // The opening into each access lane ends short of the front rows.
    private void DrawDecks(bool curved)
    {
        int decks = Archetype switch { "modern-arena" => 2, "south-american" => 3, _ => 1 };
        int bays = Archetype switch { "compact-english" => 3, "balkan-terrace" => 4,
            "italian-curved" => 6, "modern-arena" => 7, _ => 5 };
        var cut = Shade.Darkened(.27f);
        foreach (var side in new[] { WestSide, EastSide })
        {
            float outer = side == WestSide ? side.Position.X : side.End.X;
            float inward = side == WestSide ? 1 : -1;
            for (int d = 0; d < decks; d++)
            {
                float x = outer + inward * d * side.Size.X / decks;
                var lip = new Vector2(x, side.Position.Y);
                DrawLine(lip,lip + Vector2.Down*side.Size.Y, d==0 ? Pencil : cut, d==0 ? 2 : 4);
                for (int b = 1; b < bays; b++)
                {
                    var p = lip + Vector2.Down * (b*side.Size.Y/bays);
                    DrawLine(p,p+Vector2.Right*(inward*42/decks),cut,2);
                    DrawRect(new Rect2(p + new Vector2(inward*13/decks-3,-4),new Vector2(6,8)),Ground);
                }
            }
        }
        foreach (var end in new[] { NorthEnd, SouthEnd })
        {
            float y = end==NorthEnd ? end.Position.Y : end.End.Y;
            if (Archetype != "balkan-terrace" || end==SouthEnd)
                DrawLine(new Vector2(222,y),new Vector2(378,y),Pencil,3);
            float sign = end==NorthEnd ? 1 : -1;
            for (int d = 1; d < decks; d++)
            {
                float aisle = y + sign * d * end.Size.Y / decks;
                DrawLine(new Vector2(222,aisle),new Vector2(378,aisle),cut,4);
            }
            if (!curved)
            {
                // Detached ends, with the smaller Balkan return on the west side.
                if (Archetype == "balkan-terrace")
                    DrawLine(new Vector2(194,y+sign*24),new Vector2(194,y+sign*78),Step,24);
                continue;
            }
            foreach (float s in new[]{-1f, 1f})
            {
                var origin = new Vector2(300+78*s, y+sign*96);
                for (int b = 1; b < bays-1; b++)
                {
                    float angle = b*Mathf.Pi*.5f/(bays-1);
                    var spoke = new Vector2(s*Mathf.Sin(angle)*62, -sign*Mathf.Cos(angle)*96);
                    DrawLine(origin+spoke*.23f,origin+spoke,cut,2,true);
                }
                for (int j=1; j<=decks;j++)
                {
                    var reach = new Vector2(62,96)-(new Vector2(50,84)*(j-1)/decks);
                    var prev = origin - new Vector2(0,sign*reach.Y);
                    for (int i=1;i<=16;i++)
                    {
                        float a = i*Mathf.Pi/32;
                        var p = origin + new Vector2(s*Mathf.Sin(a),-sign*Mathf.Cos(a))*reach;
                        DrawLine(prev,p,j==1 ? Pencil : cut,j==1 ? 2 : 4,true);
                        prev = p;
                    }
                }
            }
        }
    }

    private void DrawPitch()
    {
        DrawRect(Pitch, Turf);
        for (int i=0; i<12; i+=2) DrawRect(new Rect2(222,104+16*i,156,16),Turf.Lightened(.06f));
        DrawCircle(Pitch.GetCenter(),1.7f,Chalk);
        foreach (int side in new[] {-1,1})
        {
            float y = 200 + side*96;
            var spot = new Vector2(300,y-side*20);
            DrawCircle(spot,1.4f,Chalk);
            DrawArc(spot,17,-side*Mathf.Pi*.5f-.92f,-side*Mathf.Pi*.5f+.92f,18,Chalk,1.2f,true);
            DrawRect(new Rect2(291,y+(side<0 ? -6 : 0),18,6),Chalk,false,1.2f);
        }
        DrawRect(Pitch, Chalk, false, 1.5f);
        var middle = Pitch.Position.Y + Pitch.Size.Y / 2f;
        DrawLine(new Vector2(Pitch.Position.X, middle), new Vector2(Pitch.End.X, middle), Chalk, 1.2f);
        DrawArc(new Vector2(300, middle), 18, 0, Mathf.Tau, 40, Chalk, 1.2f, true);
        DrawRect(new Rect2(262, Pitch.Position.Y, 76, 30), Chalk, false, 1.2f);
        DrawRect(new Rect2(262, Pitch.End.Y - 30, 76, 30), Chalk, false, 1.2f);
        DrawRect(new Rect2(284, Pitch.Position.Y, 32, 11), Chalk, false, 1.2f);
        DrawRect(new Rect2(284, Pitch.End.Y - 11, 32, 11), Chalk, false, 1.2f);
    }

    private void DrawState()
    {
        var end = Area(GroupEnd);
        var target = CommittedRegion is { Length: > 0 } committed && HasRegion(committed) ? Area(committed) : end;
        switch (State)
        {
            case Phase.Open:
                DrawDashedRect(end, Pencil, 2.5f);
                break;
            case Phase.Planned:
                DrawHatch(target, Mark);
                DrawRect(target, Mark, false, 3f);
                if (target != end) DrawRect(end, Mark with { A = 0.6f }, false, 1.5f);
                break;
            case Phase.Actual:
                DrawRect(target, Mark);
                if (target != end) DrawRect(end, Mark with { A = 0.6f }, false, 1.5f);
                break;
            case Phase.Withdrawn:
                DrawRect(end, Alert, false, 3f);
                DrawLine(end.Position, end.End, Alert, 3f);
                DrawLine(new Vector2(end.End.X, end.Position.Y), new Vector2(end.Position.X, end.End.Y), Alert, 3f);
                break;
            default:
                DrawRect(end, Shade with { A = 0.8f });
                DrawRect(end, Pencil with { A = 0.5f }, false, 1f);
                break;
        }
    }

    /// <summary>End names in the left margin. The group's end is gold, marked with a diamond and joined to the stand.</summary>
    private void DrawEndLabel(Font font, Rect2 end, string text, bool group)
    {
        var y = end.Position.Y + end.Size.Y / 2f;
        var colour = group ? Mark : Pencil;
        DrawMultilineString(font, new Vector2(8, y - 8), text, HorizontalAlignment.Left, 140, 15, 2, colour);
        if (!group) return;
        var at = new Vector2(14, y + 26);
        DrawColoredPolygon(new[] { at + new Vector2(0, -6), at + new Vector2(6, 0), at + new Vector2(0, 6), at + new Vector2(-6, 0) }, colour);
        DrawString(font, new Vector2(26, y + 31), GroupText, HorizontalAlignment.Left, 122, 14, colour);
        DrawLine(new Vector2(150, y), new Vector2(Oval ? 156 : end.Position.X - 4, y), colour, 2f);
    }

    /// <summary>The state stamp, in the left margin between the two ends.</summary>
    private void DrawStamp(Font font)
    {
        if (StampText.Length == 0) return;
        var box = new Rect2(8, 180, 136, 40);
        var (edge, fill, ink) = State switch
        {
            Phase.Actual => (Mark, Mark, Ground),
            Phase.Planned => (Mark, Ground, Mark),
            Phase.Withdrawn => (Alert, Ground, Alert),
            Phase.Unarranged => (Pencil with { A = 0.5f }, Ground, Pencil),
            _ => (Pencil, Ground, Pencil)
        };
        DrawRect(box, fill);
        if (State == Phase.Open) DrawDashedRect(box, edge, 2f);
        else DrawRect(box, edge, false, 2f);
        DrawString(font, new Vector2(box.Position.X, box.Position.Y + 26), StampText, HorizontalAlignment.Center, box.Size.X, 15, ink);
    }

    /// <summary>People beside the group's end: one dot per person counted, crosses for people the plan expected who were absent.</summary>
    private void DrawPeople(Font font)
    {
        var end = Area(GroupEnd);
        var box = new Rect2(456, Away ? 8 : 232, 140, 160);
        DrawMultilineString(font, box.Position + new Vector2(0, 14), PeopleText, HorizontalAlignment.Left, box.Size.X, 14, 2,
            State == Phase.Actual || State == Phase.Planned ? Mark : Pencil);
        if (State is Phase.Withdrawn or Phase.Unarranged) return;
        var total = Math.Max(People, Expected);
        if (total <= 0) return;
        var middle = end.Position.Y + end.Size.Y / 2f;
        DrawLine(new Vector2(end.End.X + 4, middle), new Vector2(box.Position.X - 4, middle), Mark with { A = 0.5f }, 1.5f);
        var slots = DotColumns * DotRows;
        var shown = Math.Min(total, slots);
        var origin = box.Position + new Vector2(10, 52);
        for (var index = 0; index < shown; index++)
        {
            var centre = origin + new Vector2(index % DotColumns * 18, index / DotColumns * 18);
            if (total > slots && index == shown - 1)
            {
                DrawString(font, centre + new Vector2(-8, 5), $"+{total - index}", HorizontalAlignment.Left, 40, 12, Chalk);
                break;
            }
            var counted = index < People;
            switch (State)
            {
                case Phase.Open when Away && counted:
                    DrawDashedArc(centre, 6f, Mark);
                    DrawCircle(centre, 2.6f, Mark);
                    break;
                case Phase.Actual when counted:
                    DrawCircle(centre, 6f, Mark);
                    break;
                case Phase.Actual:
                    DrawLine(centre - new Vector2(5, 5), centre + new Vector2(5, 5), Alert, 2f);
                    DrawLine(centre + new Vector2(-5, 5), centre + new Vector2(5, -5), Alert, 2f);
                    break;
                case Phase.Planned when counted:
                    DrawArc(centre, 6f, 0, Mathf.Tau, 18, Mark, 2.5f, true);
                    break;
                case Phase.Planned:
                    DrawArc(centre, 6f, 0, Mathf.Tau, 18, Pencil with { A = 0.6f }, 1f, true);
                    break;
                default:
                    DrawDashedArc(centre, 6f, Pencil);
                    break;
            }
        }
    }

    private void DrawDashedArc(Vector2 centre, float radius, Color colour)
    {
        for (var index = 0; index < 6; index++)
        {
            var from = Mathf.Tau * index / 6f;
            DrawArc(centre, radius, from, from + Mathf.Tau / 12f, 4, colour, 1.5f, true);
        }
    }

    private void DrawDashedRect(Rect2 rect, Color colour, float width)
    {
        var a = rect.Position;
        var b = new Vector2(rect.End.X, rect.Position.Y);
        var c = rect.End;
        var d = new Vector2(rect.Position.X, rect.End.Y);
        DrawDashedLine(a, b, colour, width, 6f);
        DrawDashedLine(b, c, colour, width, 6f);
        DrawDashedLine(c, d, colour, width, 6f);
        DrawDashedLine(d, a, colour, width, 6f);
    }

    private void DrawHatch(Rect2 rect, Color colour)
    {
        for (var offset = 6f; offset < rect.Size.X + rect.Size.Y; offset += 7f)
        {
            var from = new Vector2(rect.Position.X + Math.Min(offset, rect.Size.X), rect.Position.Y + Math.Max(0f, offset - rect.Size.X));
            var to = new Vector2(rect.Position.X + Math.Max(0f, offset - rect.Size.Y), rect.Position.Y + Math.Min(offset, rect.Size.Y));
            DrawLine(from, to, colour with { A = 0.85f }, 1.5f);
        }
    }

    private static void Style(Button button)
    {
        StyleBoxFlat Box(Color fill, Color edge, int width)
        {
            var box = new StyleBoxFlat { BgColor = fill, BorderColor = edge };
            box.SetBorderWidthAll(width);
            box.ContentMarginLeft = box.ContentMarginRight = 4;
            box.ContentMarginTop = box.ContentMarginBottom = 2;
            return box;
        }
        var clear = new Color(0, 0, 0, 0);
        button.AddThemeStyleboxOverride("normal", Box(clear, clear, 0));
        button.AddThemeStyleboxOverride("hover", Box(Chalk with { A = 0.22f }, Chalk, 2));
        button.AddThemeStyleboxOverride("pressed", Box(clear, Paper, 3));
        button.AddThemeStyleboxOverride("hover_pressed", Box(Chalk with { A = 0.22f }, Paper, 3));
        button.AddThemeStyleboxOverride("disabled", Box(clear, clear, 0));
        var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = Paper };
        focus.SetBorderWidthAll(2);
        focus.SetExpandMarginAll(3);
        button.AddThemeStyleboxOverride("focus", focus);
        foreach (var colour in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color", "font_hover_pressed_color" })
            button.AddThemeColorOverride(colour, Paper);
        button.AddThemeColorOverride("font_outline_color", Ground);
        button.AddThemeConstantOverride("outline_size", 5);
    }
}
