using Godot;
using Space = TerraceDesign.Space;

public partial class MainScene
{
    // Crop only the picture. The headings and actions above it are ordinary Godot controls.
    private static void PrintPhoto(Control frame, Texture2D texture, float light, float focalY)
    {
        if (texture == null) return;
        frame.Resized += frame.QueueRedraw;
        frame.Draw += () =>
        {
            var box = frame.Size;
            if (box.X < 1 || box.Y < 1) return;
            var size = texture.GetSize();
            var view = box / Mathf.Max(box.X / size.X, box.Y / size.Y);
            frame.DrawTextureRectRegion(texture, new Rect2(Vector2.Zero, box),
                new Rect2((size - view) * new Vector2(.5f, focalY), view), new Color(light, light, light));
        };
    }

    private Label PressName(Container parent, string text, int size)
    {
        var title = OverviewLabel(parent, text.ToUpper(UiCulture), size, new Color("201e18"));
        title.AddThemeFontOverride("font", _editorialFont);
        title.VerticalAlignment = VerticalAlignment.Center;
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return title;
    }

    private TextureRect PressPrint(Container parent, string name, float height)
    {
        var photo = (Texture2D)TerraceKitArt.Crop("ref13", new Rect2(496,180,839,341))
            ?? GD.Load<Texture2D>("res://art/supporter-register.jpg");
        var plate = TerraceKitArt.Plate(photo, name, height);
        plate.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
        parent.AddChild(plate);
        return plate;
    }

    // These are individual kit materials and art-only crops. Their captions and controls stay native.
    private static VBoxContainer DocumentSurface(Container parent, string key, Color fallback, float ratio = 1,
        int marginX = Space.Column, int marginY = Space.Action)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = ratio };
        panel.SetMeta("printed_paper", TerraceDesign.RelativeLuminance(fallback) > .3f);
        StyleBox skin = TerraceKitArt.Skin(key);
        skin ??= PaperStyle(fallback, new Color("57534b"), marginX, marginY);
        skin.ContentMarginLeft = marginX;
        skin.ContentMarginRight = marginX;
        skin.ContentMarginTop = marginY;
        skin.ContentMarginBottom = marginY;
        TerracePresentation.UseStyle(panel, "panel", skin);
        parent.AddChild(panel);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        Space.Stack(body, Space.Fact);
        if (key is "receipt" or "document" or "archive_folder" or "membership_card" or "fanzine" or "ticket" or "museum_label")
        {
            var surface = new Control { MouseFilter = MouseFilterEnum.Ignore, Name = "paper-grain" };
            panel.AddChild(surface);
            var paper = TerraceKitArt.Photo("material_paper");
            surface.Draw += () =>
            {
                var area = surface.Size;
                if (area.X < 20 || area.Y < 20) return;
                if (paper is not null)
                    surface.DrawTextureRect(paper, new Rect2(Vector2.Zero, area), false, new Color(1,1,1,.14f));
                if (key is "ticket" or "receipt")
                {
                    for (int i = 0; i < area.Y; i += 11)
                        surface.DrawCircle(new Vector2(area.X*.805f, i), 1.5f, new Color("54443080"));
                }
                if (key is "fanzine" or "archive_folder")
                {
                    var crease = Vector2.Right * area.X * .49f;
                    surface.DrawLine(crease, crease + Vector2.Down*area.Y, new Color("604e3723"), 3);
                    surface.DrawLine(crease+Vector2.Right*2, crease + Vector2.Down*area.Y + Vector2.Right*2, new Color("fff7ec57"));
                }
            };
            surface.Resized += surface.QueueRedraw;
        }
        panel.AddChild(body);
        return body;
    }

    private static void StyleRegisterIndex(ItemList list)
    {
        StyleBox skin = TerraceKitArt.Skin("panel_inset", 6);
        TerracePresentation.UseStyle(list, "panel", skin ?? PaperStyle(new Color("222425"), new Color("5e5a51"), 6, 6));
        list.AddThemeColorOverride("font_color", Sheet);
        list.AddThemeColorOverride("font_hovered_color", new Color("ffdc9e"));
        TerracePresentation.UseStyle(list, "hovered", TerraceDesign.WayfindingStyle(TerraceDesign.PanelHover, TerraceDesign.Focus, 3, 0, 6, 2));
        TerracePresentation.UseStyle(list, "focus", TerraceDesign.FocusStyle(TerraceDesign.Focus, 3));
        list.AddThemeColorOverride("font_selected_color", Colors.White);
        list.AddThemeColorOverride("font_unselectable_color", new Color("c9c4b9"));
        list.AddThemeConstantOverride("v_separation", 6);
    }

    private static VBoxContainer PhotographicSpread(Container parent, string key, Rect2 crop,
        string name, float ratio, int height, Rect2? glassCaseDetail = null)
    {
        var mount = new PanelContainer
        {
            Name = name, CustomMinimumSize = new Vector2(0, height), SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = ratio, ClipContents = true
        };
        StyleBox frame = TerraceKitArt.Skin("photo_frame", 4);
        TerracePresentation.UseStyle(mount, "panel", frame ?? PaperStyle(new Color("222522"), Ink, 3, 3));
        parent.AddChild(mount);
        var room = name == "museum-gallery" ? PhaseSixArt.Environment("gallery") : null;
        var picture = room ?? (Texture2D)TerraceKitArt.Crop(key, crop);
        picture ??= name switch
        {
            "museum-gallery" => GD.Load<Texture2D>("res://art/room-rented.jpg"),
            "season-fixture-print" => GD.Load<Texture2D>("res://art/supporter-register.jpg"),
            _ => null
        };
        if (picture is { } photograph)
        {
            mount.AddChild(new TextureRect
            {
                Name = "source-photograph", Texture = photograph, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore
            });
            if (room is null && glassCaseDetail is { } detail && TerraceKitArt.Crop(key, detail) is { } detailPhoto)
            {
                var overlay = new Control { MouseFilter = MouseFilterEnum.Ignore };
                mount.AddChild(overlay);
                var detailFrame = new PanelContainer
                {
                    AnchorLeft = .57f, AnchorRight = 1, AnchorBottom = 1, MouseFilter = MouseFilterEnum.Ignore
                };
                TerracePresentation.UseStyle(detailFrame, "panel", PaperStyle(new Color("22201b"), new Color("494038"), 3, 0));
                overlay.AddChild(detailFrame);
                detailFrame.AddChild(new TextureRect
                {
                    Name = "cabinet-detail", Texture = detailPhoto, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore
                });
            }
            var gradient = new Gradient { Offsets = new[] { 0f, .35f, .7f, 1f },
                Colors = new[] { new Color(0.03f,0.03f,0.025f,.90f), new Color(0.03f,0.03f,0.025f,.77f),
                    new Color(0.02f,0.02f,0.02f,.06f), new Color(0.02f,0.02f,0.02f,.05f) } };
            mount.AddChild(new TextureRect
            {
                Texture = new GradientTexture2D { Gradient = gradient, Width = 256, Height = 4, FillTo = Vector2.Right },
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore
            });
        }
        var inset = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        inset.AddThemeConstantOverride("margin_left", 24);
        inset.AddThemeConstantOverride("margin_right", 24);
        inset.AddThemeConstantOverride("margin_top", 17);
        inset.AddThemeConstantOverride("margin_bottom", 17);
        mount.AddChild(inset);
        var content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        content.AddThemeConstantOverride("separation", 5);
        inset.AddChild(content);
        return content;
    }
}
