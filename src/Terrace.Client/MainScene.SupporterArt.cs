using Godot;

public partial class MainScene
{
    // The local art mount returns only individually approved pixels. Crops omit all source UI, names and club marks.
    private static HBoxContainer SupporterArtMount(Container parent, string name)
    {
        var mount = new PanelContainer { Name = name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var textile = TerraceKitArt.Skin("panel_dark", 12);
        if (textile is not null) mount.AddThemeStyleboxOverride("panel", textile);
        else TerracePresentation.UseStyle(mount, "panel", PaperStyle(new Color("222323"), new Color("726959"), 14, 12));
        parent.AddChild(mount);
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 20);
        mount.AddChild(row);
        return row;
    }

    private static bool AddSupporterPhoto(Container parent, string key, Rect2 pixels, float width, float height, bool expand = false)
    {
        var texture = TerraceKitArt.Crop(key, pixels);
        if (texture is null) return false;
        var print = new TextureRect
        {
            Texture = texture, CustomMinimumSize = new Vector2(width, height),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            SizeFlagsHorizontal = expand ? SizeFlags.ExpandFill : SizeFlags.ShrinkBegin, SizeFlagsVertical = SizeFlags.Fill,
            MouseFilter = MouseFilterEnum.Ignore, ClipContents = true
        };
        parent.AddChild(print);
        return true;
    }
}
