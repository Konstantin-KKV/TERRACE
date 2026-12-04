using Godot;

public partial class MainScene
{
    internal static Control RoomPhotograph(bool rented, int height) => new TextureRect
    {
        Name = rented ? "rented-room-photograph" : "informal-room-photograph",
        Texture = GD.Load<Texture2D>(rented ? "res://art/room-rented.jpg" : "res://art/room-informal.jpg"),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
        MouseFilter = MouseFilterEnum.Ignore,
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
        CustomMinimumSize = new Vector2(0, height)
    };

    internal static Control GroundDiagram(bool away, bool oval) => new GroundLocator
    {
        Away = away, Oval = oval, Name = "fixture-ground-locator",
        CustomMinimumSize = new Vector2(0, 152), SizeFlagsHorizontal = SizeFlags.ExpandFill,
        MouseFilter = MouseFilterEnum.Ignore
    };
}
