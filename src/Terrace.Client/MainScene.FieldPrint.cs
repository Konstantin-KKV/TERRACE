using System;
using Godot;

public partial class MainScene
{
    // A photograph occupies the bleed. Preserve the subject at the right and
    // darken the reading edge. The caption and its action remain native controls.
    private Button PhotoLink(Container parent, string id, Texture2D image, string title,
        string detail, Action open, int height = 115)
    {
        var link = new Button
        {
            Name = id, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, height), ClipContents = true,
            TooltipText = title + " · " + detail, AccessibilityName = title + " · " + detail,
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
        parent.AddChild(link);
        foreach (var state in new[] { "normal", "hover", "pressed", "focus" })
            TerracePresentation.UseStyle(link, state, TerraceDesign.FlatStyle(TerraceDesign.Base, TerraceDesign.Base, 0, 0, 0));
        link.Pressed += open;
        link.Draw += () =>
        {
            var box = new Rect2(Vector2.Zero, link.Size);
            DrawBleed(link, image, box, link.IsHovered() || link.HasFocus() ? 1f : .79f);
            float w = box.Size.X / 32;
            for (var i = 0; i < 32; ++i)
            {
                float a = Mathf.Lerp(.88f, .12f, i / 31f);
                link.DrawRect(new Rect2(i*w, 0, w + .1f, box.Size.Y), new Color(.035f, .042f, .047f, a));
            }
            link.DrawRect(new Rect2(0, box.Size.Y * .49f, box.Size.X, box.Size.Y * .51f),
                new Color(.04f, .045f, .05f, .56f));
            if (link.IsPressed()) link.DrawRect(box, new Color("75192270"));
            if (link.IsHovered()) link.DrawLine(new Vector2(0, box.End.Y - 3), box.End - new Vector2(0,3), TerraceDesign.Focus, 5);
            if (link.HasFocus()) link.DrawRect(box.Grow(-3), TerraceDesign.Focus, false, 3);
        };
        var labels = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        link.AddChild(labels);
        labels.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        labels.OffsetLeft = 14;
        labels.OffsetRight = -12;
        labels.AddThemeConstantOverride("separation", 0);
        foreach (var (line, font, size) in new[] { (title.ToUpperInvariant(), _displayFont, 24), (detail, _labelFont, 18) })
        {
            var label = OverviewLabel(labels, line, size, TerraceDesign.Text);
            label.MouseFilter = MouseFilterEnum.Ignore;
            // The diary stamp has a date above the ground. Other photo links use one-line captions.
            label.AutowrapMode = line.Contains('\n') ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
            label.ClipText = true;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            label.SizeFlagsVertical = SizeFlags.ExpandFill;
            label.VerticalAlignment = VerticalAlignment.Center;
            label.AddThemeFontOverride("font", font);
            label.AddThemeColorOverride("font_shadow_color", Colors.Black);
        }
        return link;
    }

    private static void DrawBleed(Control paper, Texture2D image, Rect2 box, float light)
    {
        if (image == null || box.Size.X <= 0 || box.Size.Y <= 0) return;
        var source = image.GetSize();
        var crop = box.Size / Mathf.Max(box.Size.X / source.X, box.Size.Y / source.Y);
        paper.DrawTextureRectRegion(image, box, new Rect2((source - crop) * .5f, crop),
            new Color(light, light, light));
    }
}
