using System;
using Godot;
using Terrace.Core;

/// <summary>A scale view of the accessioned banner, using the design and condition recorded on that object.</summary>
public partial class MuseumCloth : Control
{
    private BannerArtifact _banner;
    private Label _inscription;
    private Color _fabric;

    internal void Mount(BannerArtifact banner, Color fabric, Label inscription)
    {
        _banner = banner;
        _fabric = fabric;
        _inscription = inscription;
        Resized += ArrangeInscription;
        ArrangeInscription();
    }

    private Rect2 ClothBounds()
    {
        var scale = Math.Min(Math.Max(1f, Size.X - 46) / _banner.WidthMetres,
            Math.Max(1f, Size.Y - 38) / _banner.HeightMetres);
        var size = new Vector2(_banner.WidthMetres, _banner.HeightMetres) * scale;
        return new Rect2((Size - size) / 2, size);
    }

    private void ArrangeInscription()
    {
        if (_banner is null) return;
        var cloth = ClothBounds();
        var margin = new Vector2(Math.Min(14, cloth.Size.X / 10), Math.Min(8, cloth.Size.Y / 10));
        _inscription.Position = cloth.Position + margin;
        _inscription.Size = cloth.Size - margin * 2;
        var face = _inscription.GetThemeFont("font");
        var fontSize = Math.Clamp((int)(cloth.Size.Y * .4f), 8, 44);
        while (fontSize > 8 && face.GetMultilineStringSize(_inscription.Text, HorizontalAlignment.Center,
            _inscription.Size.X, fontSize).Y > _inscription.Size.Y)
            fontSize--;
        _inscription.AddThemeFontSizeOverride("font_size", fontSize);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var backing = new Rect2(Vector2.Zero, Size);
        DrawRect(backing, new Color("30312f"));
        if (TerraceKitArt.Photo("material_graphite") is { } cabinet)
            DrawTextureRect(cabinet, backing, true, new Color(.78f, .73f, .65f));
        if (_banner is null) return;
        var cloth = ClothBounds();
        // Hang the cloth inside its own case. Keep the saved dimensions and inscription intact.
        var rail = Math.Max(4f, cloth.Position.Y - 6);
        DrawLine(new Vector2(0,rail), new Vector2(Size.X,rail), new Color("171715"), 7);
        DrawLine(new Vector2(0,rail-2), new Vector2(Size.X,rail-2), new Color("c2b18c"), 2);
        DrawRect(backing.Grow(-2), new Color("967950"), false, 3);
        for (int i=0; i<10; i++)
            DrawRect(new Rect2(0,Size.Y-3-i*2,Size.X,2), new Color(.05f,.04f,.03f,(10-i)*.048f));
        DrawRect(new Rect2(cloth.Position + new Vector2(3, 5), cloth.Size), new Color("232520"));
        DrawRect(cloth, _fabric);
        if (TerraceKitArt.Photo(_banner.Material == BannerMaterial.Vinyl ? "material_metal" : "material_cloth") is { } weave)
            DrawTextureRect(weave, cloth, true, new Color(1, .95f, .85f, .23f));
        var stitch = _fabric.Lightened(.22f);
        var thread = _banner.Material == BannerMaterial.Vinyl ? 0 : _banner.Material == BannerMaterial.SewnFabric ? 6 : 4;
        if (thread > 0)
            for (float y = cloth.Position.Y + thread; y < cloth.End.Y; y += thread)
                DrawLine(new Vector2(cloth.Position.X, y), new Vector2(cloth.End.X, y), new Color(1f, 1f, 1f, .045f));
        // Preserve the saved inscription. Creasing follows the fold, wear stays on the hem.
        for (int fold = 1; fold < 5; fold++)
        {
            var x = cloth.Position.X + cloth.Size.X * fold / 5;
            DrawRect(new Rect2(x - 3, cloth.Position.Y, 3, cloth.Size.Y), new Color("100f0c1a"));
            DrawRect(new Rect2(x, cloth.Position.Y, 2, cloth.Size.Y), new Color("f0e2b712"));
        }
        DrawRect(cloth.Grow(-2), stitch, false, 1);
        int wear = Math.Clamp(100 - _banner.Condition, 0, 100);
        for (int i = 0; i < wear; ++i)
        {
            float x = cloth.Position.X + (i*37 % 101 + .5f) * cloth.Size.X / 101;
            var point = new Vector2(x, cloth.End.Y - 1);
            DrawLine(point, point + new Vector2(1 + i % 3, -(2 + i % 7)), new Color("dbcca998"), 1.3f);
        }
        if (_banner.Restorations.Count > 0)
        {
            for (float x = cloth.Position.X + 4; x < cloth.End.X - 5; x += 8)
                DrawLine(new Vector2(x, cloth.End.Y - 6), new Vector2(x+4, cloth.End.Y - 7), new Color("e2d3a7ba"), 1.4f);
        }
        for (var i = 0; i < Math.Clamp(_banner.WidthMetres, 2, 8); i++)
        {
            var x = Mathf.Lerp(cloth.Position.X + 4, cloth.End.X - 4, i / (Math.Clamp(_banner.WidthMetres, 2, 8) - 1f));
            var eyelet = new Vector2(x, cloth.Position.Y + 4);
            DrawLine(eyelet, eyelet + new Vector2(1, -8), new Color("9b9589"), 1);
            DrawCircle(eyelet, 2, new Color("c2baaa"));
            DrawCircle(eyelet, 1, new Color("35342f"));
        }
    }
}
