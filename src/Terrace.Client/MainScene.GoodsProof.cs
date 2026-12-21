using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string GoodsTitle(GoodsKind kind) => kind switch
    {
        GoodsKind.Poster => BiographyText("Wall poster", "Плакат"),
        GoodsKind.Card => BiographyText("Postcard", "Открытка"),
        GoodsKind.Patch => BiographyText("Patch", "Нашивка"),
        GoodsKind.Scarf => BiographyText("Scarf", "Шарф"),
        _ => BiographyText("Fanzine jacket", "Обложка фанзина")
    };

    private string GoodsSize(GoodsRate rate) => $"{rate.WidthMm} × {rate.HeightMm}" + BiographyText(" mm", " мм");

    private static DesignColour GoodsStripe(StandDesignRevision drawing)
    {
        var colours = StandDesignGeometry.Pattern(drawing.Rows,drawing.Columns,drawing.Layers).SelectMany(row => row)
            .GroupBy(code => code).ToDictionary(g => g.Key,g => g.Count());
        return Enum.GetValues<DesignColour>().Where(dye => dye != DesignColour.Black)
            .OrderByDescending(dye => colours.GetValueOrDefault(StandDesignGeometry.Code(dye))).First();
    }

    private string GoodsMaterial(GoodsKind kind) => kind switch
    {
        GoodsKind.Poster => BiographyText("Matt poster paper", "Матовая бумага для плакатов"),
        GoodsKind.Card => BiographyText("Card stock", "Плотный картон"),
        GoodsKind.Patch => BiographyText("Twill and thread", "Саржа и нить"),
        GoodsKind.Scarf => BiographyText("Knitted yarn", "Трикотаж"),
        _ => BiographyText("Cover stock", "Обложечная бумага")
    };

    // The local preview draws the immutable stand revision. Crop empty outer
    // margins only, preserving the original cell ratio, holes, marks and lettering.
    private void PaintGoods(Control mount, GoodsProof proof, GoodsRate rate, GoodsTribute tribute=null, GroupMark ballot=null)
    {
        var bed = new Rect2(Vector2.Zero, mount.Size);
        mount.DrawRect(bed, new Color("24262a"));
        if (TerraceKitArt.Photo("material_graphite") is { } graphite)
            mount.DrawTextureRect(graphite, bed, true, new Color(.8f,.77f,.68f));
        if (proof == null || rate == null) return;
        var design = _simulator.GetStandDesign(proof.Design);
        var art = design.Revisions.Single(r => r.Number == proof.Revision);
        var top = StandDesignGeometry.Compose(art.Rows, art.Columns, art.Layers);
        var markEdition=ballot ?? (proof.Imprint is { } receipt ? _world.GroupMarks.LastOrDefault(m=>
            m.Design==design.Id && m.Revision==art.Number && m.Record==receipt && m.Accepted) : null);
        var pattern = markEdition?.Pattern(art) ?? StandDesignGeometry.Pattern(art.Rows, art.Columns, art.Layers);
        int minX = art.Columns, minY = art.Rows, maxX = -1, maxY = -1;
        for (int r = 0; r < art.Rows; r++)
        for (int c = 0; c < art.Columns; c++)
        {
            if (top[r,c] < 0) continue;
            minX = Math.Min(minX, c); minY = Math.Min(minY, r);
            maxX = Math.Max(maxX, c); maxY = Math.Max(maxY, r);
        }
        var ground = CultureCellColour(StandDesignGeometry.Code(proof.Field));
        var stripe = CultureCellColour(StandDesignGeometry.Code(proof.Band));
        static Color Writing(Color colour) => (colour.R*.2126f + colour.G*.7152f + colour.B*.0722f) > .54f ? new Color("191b1d") : new Color("fff7dd");
        void Type(Rect2 region, string text, int limit, Color ink, bool figure = false, Font lettering = null)
        {
            var face = lettering ?? (figure ? _figureFont : _displayFont);
            int size = Math.Min(limit,(int)(region.Size.Y * .8f));
            while (size > 9 && face.GetStringSize(text, HorizontalAlignment.Left, -1, size).X > region.Size.X) size--;
            float baseY = region.GetCenter().Y + (face.GetAscent(size)-face.GetDescent(size))*.5f;
            mount.DrawString(face,new Vector2(region.Position.X,baseY),text,HorizontalAlignment.Center,region.Size.X,size,ink);
        }
        void Mark(Rect2 area)
        {
            if (maxY < 0 || maxX < 0) return;
            int w = maxX-minX+1, h = maxY-minY+1;
            float unit = Math.Min(area.Size.X/w,area.Size.Y/h);
            var extent = new Vector2(w,h)*unit;
            var corner = area.GetCenter() - extent*.5f;
            mount.DrawRect(new Rect2(corner,extent).Grow(3), Writing(ground), false, 1.5f);
            for (int row = minY; row <= maxY; row++)
            for (int col = minX; col <= maxX; col++)
            {
                if (top[row,col] < 0) continue;
                var cell = new Rect2(corner + new Vector2(col-minX,row-minY)*unit,new Vector2(unit,unit));
                var ink = CultureCellColour(pattern[row][col]);
                mount.DrawRect(cell,ink);
                if (unit > 10 && StandLetter.At(art.Layers[top[row,col]],row,col) is { } letter)
                {
                    var mark = letter.Resolve(_displayFont);
                    Type(cell, mark.Text, (int)unit, Writing(ink), lettering: mark.Font);
                }
            }
        }
        bool scarf = proof.Kind == GoodsKind.Scarf;
        bool cloth = scarf || proof.Kind == GoodsKind.Patch;
        float scale = Math.Min((mount.Size.X-(scarf ? 110 : 74))/rate.WidthMm,(mount.Size.Y-80)/rate.HeightMm);
        if (scale <= 0) return;
        var dims = new Vector2(rate.WidthMm,rate.HeightMm)*scale;
        var cut = new Rect2((mount.Size - dims)*.5f, dims);
        Rect2 Area(float x,float y,float w,float h) => new(cut.Position + new Vector2(x,y)*dims, new Vector2(w,h)*dims);
        mount.DrawRect(new Rect2(cut.Position+new Vector2(6,9),dims),new Color("07080999"));
        mount.DrawRect(cut,ground);
        var name = _world.Organizations[design.OwnerId].Name;
        var ink = Writing(ground);
        if (scarf)
        {
            for (int i = 0; i < 2; i++)
            {
                float edge = i == 0 ? cut.Position.X : cut.End.X;
                float sign = i == 0 ? -1 : 1;
                for (int j = 0; j < 32; j++)
                {
                    float y = cut.Position.Y+(j+.5f)*dims.Y/32;
                    mount.DrawLine(new Vector2(edge,y), new Vector2(edge+sign*(21+j%5),y+MathF.Sin(j)*2),
                        j%2==0?stripe:ground,Math.Max(1,dims.Y/34));
                }
                mount.DrawRect(Area(i == 0 ? .013f : .959f,0,.028f,1),stripe);
                Mark(Area(i == 0 ? .055f : .805f,.11f,.14f,.78f));
                mount.DrawRect(Area(0,i == 0 ? .05f : .89f,1,.06f),stripe);
            }
            Type(Area(.21f,.1f,.58f,.8f),proof.Caption,56,ink);
        }
        else if (cloth)
        {
            mount.DrawRect(cut.Grow(-10),stripe,false,12);
            var stitch = cut.Grow(-22);
            foreach (var edge in new[] { (stitch.Position,new Vector2(stitch.End.X,stitch.Position.Y)),
                (new Vector2(stitch.End.X,stitch.Position.Y),stitch.End),
                (stitch.End,new Vector2(stitch.Position.X,stitch.End.Y)),
                (new Vector2(stitch.Position.X,stitch.End.Y),stitch.Position) })
                mount.DrawDashedLine(edge.Item1,edge.Item2,ink,1.5f,6);
            Type(Area(.07f,.075f,.86f,.12f),name,27,ink);
            Mark(Area(.11f,.23f,.78f,.51f));
            mount.DrawRect(Area(.065f,.79f,.87f,.13f),stripe);
            Type(Area(.09f,.79f,.82f,.13f),proof.Caption,39,Writing(stripe));
        }
        else if (proof.Kind == GoodsKind.Poster)
        {
            // The broadside keeps the complete original design between two
            // registration bars. It is not a numbered publication or match pass.
            var border = Area(.034f,.028f,.932f,.943f);
            mount.DrawRect(border,ink,false,1.4f);
            Type(Area(.065f,.045f,.87f,.078f),name,27,ink);
            mount.DrawRect(Area(.034f,.14f,.932f,.185f),stripe);
            Type(Area(.055f,.145f,.89f,.174f),proof.Caption,56,Writing(stripe));
            mount.DrawRect(Area(.034f,.339f,.932f,.009f),stripe);
            Mark(Area(.067f,.37f,.866f,.405f));
            for (int i=0;i<16;i++)
            {
                float x=.058f+.055f*i;
                mount.DrawRect(Area(x,.807f,.039f,.028f),i%4==0?ink:stripe);
            }
            Type(Area(.072f,.858f,.856f,.082f),design.Name+"  /  r"+art.Number+
                (proof.Large ? "  ·  A2" : "  ·  A3"),17,ink,true);
        }
        else
        {
            var edition = proof.Issue is { } issue ? _world.FanzineIssues.FirstOrDefault(e => e.Id == issue) : null;
            var match = proof.Fixture is { } game ? _world.Fixtures.FirstOrDefault(f => f.Id == game) : null;
            mount.DrawRect(Area(0,0,1,.20f),stripe);
            mount.DrawRect(Area(0,.216f,1,.009f),stripe);
            Type(Area(.045f,.025f,.91f,.145f),edition?.Title ?? name,43,Writing(stripe));
            if (tribute!=null)
            {
                Mark(Area(.07f,.29f,.51f,.37f));
                var stamp=Area(.64f,.30f,.29f,.36f);
                mount.DrawRect(stamp,ink,false,1.8f);
                Type(Area(.65f,.317f,.27f,.096f),$"{tribute.On:dd.MM.yy}",17,ink,true);
                Type(Area(.65f,.41f,.27f,.15f),$"{tribute.HomeGoals}–{tribute.AwayGoals}",31,ink,true);
                Type(Area(.65f,.56f,.27f,.08f),BiographyText("STAND","СЕКТОР")+$" / r{art.Number}",14,ink);
            }
            else Mark(Area(.10f,.29f,.80f,.37f));
            Type(Area(.05f,.705f,.90f,.12f),proof.Caption,35,ink);
            mount.DrawRect(Area(.05f,.853f,.90f,.006f),ink);
            var imprint = edition != null ? name + " · " + OverviewDate(edition.PublishedOn)
                : match?.Result is { } score ? $"{FixtureLabel(match)} · {score.HomeGoals}–{score.AwayGoals} · {OverviewDate(match.Date)}"
                : design.Name + "   /   r" + art.Number;
            Type(Area(.05f,.88f,.9f,.065f),imprint,16,ink,true);
        }
        if (TerraceKitArt.Photo(cloth ? "material_cloth" : "material_paper") is { } stock)
            mount.DrawTextureRect(stock,cut,true,new Color(1,.94f,.83f,cloth ? .19f : .12f));
        if (cloth)
            for (float y = cut.Position.Y; y < cut.End.Y; y+=4)
                mount.DrawLine(new Vector2(cut.Position.X,y),new Vector2(cut.End.X,y),new Color("f5eede19"));
        mount.DrawRect(cut,new Color("f9efce66"),false,1.2f);
        Type(new Rect2(0,cut.End.Y+6,mount.Size.X,28),GoodsSize(rate),17,Sheet,true);
    }
}
