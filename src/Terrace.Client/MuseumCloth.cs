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
        DrawRect(new Rect2(cloth.Position + new Vector2(3, 5), cloth.Size), new Color("232520"));
        DrawRect(cloth, _fabric);
        if (TerraceKitArt.Photo(_banner.Material == BannerMaterial.Vinyl ? "material_metal" : "material_cloth") is { } weave)
            DrawTextureRect(weave, cloth, true, new Color(1, .95f, .85f, .23f));
        var stitch = _fabric.Lightened(.22f);
        var thread = _banner.Material == BannerMaterial.Vinyl ? 0 : _banner.Material == BannerMaterial.SewnFabric ? 6 : 4;
        if (thread > 0)
            for (float y = cloth.Position.Y + thread; y < cloth.End.Y; y += thread)
                DrawLine(new Vector2(cloth.Position.X, y), new Vector2(cloth.End.X, y), new Color(1f, 1f, 1f, .045f));
        DrawRect(cloth.Grow(-2), stitch, false, 1);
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
