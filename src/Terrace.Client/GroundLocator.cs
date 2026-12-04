using Godot;

public partial class GroundLocator : Control
{
    public bool Away { get; init; }
    public bool Oval { get; init; }
    private static readonly Color Ink = new("151e20");
    private static readonly Color Concrete = new("606e6b");
    private static readonly Color Mark = new("dfbd79");
    private static readonly Color Chalk = new("c7cfbc");

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Ink);
        var scale = Mathf.Min(Size.X / 320f, Size.Y / 148f);
        if (scale <= 0) return;
        DrawSetTransform(Size / 2f, 0, Vector2.One * scale);
        var plan = DesignKitPreview.Ground(Oval);
        if (plan is null) DrawTerraces();
        else
        {
            // The staged drawings have one visiting block. Mark the opposite end for the illustrative home allocation.
            var visiting = System.Array.FindIndex(plan, block => block.Guest);
            var active = visiting < 0 ? -1 : Away ? visiting : (visiting + plan.Length / 2) % plan.Length;
            for (var index = 0; index < plan.Length; index++)
                DrawColoredPolygon(plan[index].Points, index == active ? Mark : Concrete);
        }
        var pitch = new Rect2(-72, -35, 144, 70);
        DrawRect(pitch, new Color("415e50"));
        DrawRect(pitch, Chalk, false, 1.2f);
        DrawLine(new Vector2(0,-35), new Vector2(0,35), Chalk);
        DrawArc(Vector2.Zero, 10, 0, Mathf.Tau, 48, Chalk, 1, true);
        foreach (var side in new[] { -1, 1 })
        {
            DrawRect(new Rect2(side < 0 ? -72 : 54,-19,18,38), Chalk, false, 1);
            DrawRect(new Rect2(side < 0 ? -72 : 66,-8,6,16), Chalk, false, 1);
        }
    }

    private void DrawTerraces()
    {
        if (Oval)
        {
            for (var index = 0; index < 24; index++)
            {
                var a = Mathf.Tau * (index + 0.06f) / 24;
                var b = Mathf.Tau * (index + 0.94f) / 24;
                Vector2 Ring(float angle, float x, float y) => new(Mathf.Cos(angle)*x, Mathf.Sin(angle)*y);
                DrawColoredPolygon(new[] { Ring(a,147,71), Ring(b,147,71), Ring(b,116,54), Ring(a,116,54) },
                    (Away ? index is 10 or 11 : index is 22 or 23) ? Mark : Concrete);
            }
            return;
        }
        for (var i = 0; i < 7; i++)
        {
            DrawRect(new Rect2(-95 + 28*i,-66,25,20), Concrete);
            DrawRect(new Rect2(-95 + 28*i,46,25,20), Concrete);
        }
        for (var i = 0; i < 4; i++)
        {
            DrawRect(new Rect2(-125,-43+i*22,24,19), Away && i < 2 ? Mark : Concrete);
            DrawRect(new Rect2(101,-43+i*22,24,19), !Away && i >= 2 ? Mark : Concrete);
        }
    }
}
