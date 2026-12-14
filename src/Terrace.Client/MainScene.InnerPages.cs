using Godot;
using System;

public partial class MainScene
{
    // Keep headings native. Only the background uses a crop from the art library.
    private Label InnerMast(Container page, string id, string image, string caption, string title, int height = 88)
    {
        var strip = new Control { Name = id, CustomMinimumSize = new Vector2(0, height),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        page.AddChild(strip);
        var photo = TerraceKitArt.Photo(image);
        strip.Draw += () =>
        {
            var box = new Rect2(Vector2.Zero, strip.Size);
            strip.DrawRect(box, TerraceDesign.Base);
            DrawBleed(strip, photo, box, .85f);
            for (int i = 0; i < 48; i++)
            {
                float w = box.Size.X / 48;
                strip.DrawRect(new Rect2(i*w,0,w+1,box.Size.Y),new Color(.05f,.06f,.07f,.9f-.72f*i/48));
            }
            strip.DrawRect(new Rect2(0,0,6,box.Size.Y), Burgundy);
        };
        strip.Resized += strip.QueueRedraw;
        var labels = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        strip.AddChild(labels);
        labels.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        labels.OffsetLeft = 18;
        labels.OffsetRight = -15;
        labels.AddThemeConstantOverride("separation", 0);
        var overline = BoldLabel(labels, caption.ToUpper(UiCulture), 16, new Color("efbd77"));
        var subject = EditorialLabel(labels, title, 32, Sheet);
        foreach (var label in new[] { overline, subject })
        {
            label.AutowrapMode = TextServer.AutowrapMode.Off;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            label.ClipText = true;
            label.AddThemeColorOverride("font_shadow_color", TerraceDesign.Base);
            label.MouseFilter = MouseFilterEnum.Ignore;
        }
        strip.AccessibilityName = caption;
        return subject;
    }

    private HBoxContainer PrintLine(Container page, string heading, string value, Color? color = null)
    {
        var line = new HBoxContainer();
        page.AddChild(line);
        var caption = OverviewLabel(line, heading, 18, Ink);
        caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        caption.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var detail = BoldLabel(line, value, 20, color ?? Burgundy);
        detail.AutowrapMode = TextServer.AutowrapMode.Off;
        detail.AddThemeFontOverride("font", _figureFont);
        return line;
    }

    private static HBoxContainer Columns(Container page, int gutter = 14)
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", gutter);
        page.AddChild(row);
        return row;
    }

    private void DecisionPaper(ConfirmationDialog dialog, string subject)
    {
        dialog.AddThemeStyleboxOverride("panel", TerraceDesign.FlatStyle(TerraceDesign.Panel, Burgundy, 24, 22));
        var message = dialog.GetLabel();
        message.AddThemeFontOverride("font", _editorialFont);
        message.AddThemeFontSizeOverride("font_size", 21);
        message.AddThemeColorOverride("font_color", Sheet);
        message.AddThemeConstantOverride("line_spacing", 4);
        dialog.DialogAutowrap = true;
        dialog.DialogText = subject + "\n\n" + dialog.DialogText;
        dialog.MinSize = new Vector2I(480, 208);
        var ok = dialog.GetOkButton();
        var cancel = dialog.GetCancelButton();
        foreach (var button in new[] { ok, cancel })
        {
            button.AddThemeFontOverride("font", _labelFont);
            button.AddThemeFontSizeOverride("font_size", 18);
            var fill = button == ok ? Burgundy : Ink;
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                button.AddThemeStyleboxOverride(state, TerraceDesign.FlatStyle(state == "normal" ? fill : fill.Lightened(.11f), RuleInk, 17, 9));
            foreach (var attribute in new[] { "font_color", "font_focus_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
                button.AddThemeColorOverride(attribute, Colors.White);
            button.AddThemeStyleboxOverride("focus", TerraceDesign.FocusStyle(TerraceDesign.Focus, 2));
        }
    }

    private static VBoxContainer ColumnBody(Container row, float weight = 1)
    {
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = weight };
        row.AddChild(body);
        return body;
    }
}
