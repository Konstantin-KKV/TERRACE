using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string GoodsTitle(GoodsKind kind) => kind switch
    {
        GoodsKind.Shirt => BiographyText("Printed tee", "Футболка с принтом"),
        GoodsKind.Sticker => BiographyText("Sticker", "Стикер"),
        GoodsKind.PinBadge => BiographyText("Pin badge", "Закатной значок"),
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
        GoodsKind.Shirt => BiographyText("Cotton jersey, screen ink", "Хлопок, шелкография"),
        GoodsKind.Sticker => BiographyText("Self-adhesive vinyl", "Самоклеящийся винил"),
        GoodsKind.PinBadge => BiographyText("Steel, paper and film", "Сталь, бумага, плёнка"),
        GoodsKind.Poster => BiographyText("Matt poster paper", "Матовая бумага для плакатов"),
        GoodsKind.Card => BiographyText("Card stock", "Плотный картон"),
        GoodsKind.Patch => BiographyText("Twill and thread", "Саржа и нить"),
        GoodsKind.Scarf => BiographyText("Knitted yarn", "Трикотаж"),
        _ => BiographyText("Cover stock", "Обложечная бумага")
    };

    // The catalogue is code-only. Its input has no art, byline, crest, uploaded
    // file, free text, consent bit or campaign identifier.
    private static void DrawCataloguePlate(Control mount, GoodsBlank blank)
    {
        var bed = new Rect2(Vector2.Zero, mount.Size);
        var ivory = new Color("e9dbc0");
        var red = new Color("982734");
        var carbon = new Color("19242a");
        var shadow = new Color("080d12a0");
        mount.DrawRect(bed,new Color("282b2a"));
        var rate=blank.Rate;
        var width=(float)rate.WidthMm;
        var height=(float)rate.HeightMm;
        bool shirt=blank.Kind==GoodsKind.Shirt, badge=blank.Kind==GoodsKind.PinBadge;
        bool scarf=blank.Kind==GoodsKind.Scarf;
        float scale=Math.Min((mount.Size.X-76)/(width*(shirt?1.49f:1)),(mount.Size.Y-74)/height);
        if (scale<=0) return;
        var size=new Vector2(width,height)*scale;
        var corner=bed.GetCenter()-size*.5f+new Vector2(0,12);
        Vector2 At(float x,float y)=>corner+size*new Vector2(x,y);
        Rect2 Tile(float x,float y,float w,float h)=>new(At(x,y),size*new Vector2(w,h));
        void Strip(float x,float y,float w,float h,Color ink)=>mount.DrawRect(Tile(x,y,w,h),ink);
        var offset=new Vector2(4,5);
        if (shirt)
        {
            Vector2[] seams=[At(.31f,0),At(.39f,.072f),At(.5f,.088f),At(.61f,.072f),At(.69f,0),
                At(1,.08f),At(1.235f,.29f),At(1.06f,.402f),At(1,.34f),At(1,1),
                At(0,1),At(0,.34f),At(-.06f,.402f),At(-.235f,.29f),At(0,.08f)];
            mount.DrawColoredPolygon(seams.Select(p=>p+offset).ToArray(),shadow);
            mount.DrawColoredPolygon(seams,ivory);
            mount.DrawPolyline([..seams,seams[0]],carbon,2,true);
            Strip(.03f,.964f,.94f,.004f,carbon);
            mount.DrawArc(At(.5f,-.004f),size.X*.19f,.15f,Mathf.Pi-.15f,48,red,4,true);
        }
        else if (badge)
        {
            float radius=size.X/2;
            mount.DrawCircle(At(.5f,.5f)+offset,radius,shadow);
            mount.DrawCircle(At(.5f,.5f),radius,ivory);
            mount.DrawArc(At(.5f,.5f),radius*.925f,0,Mathf.Tau,96,carbon,3,true);
            mount.DrawArc(At(.5f,.5f),radius*.86f,0,Mathf.Tau,96,red,1.5f,true);
        }
        else
        {
            mount.DrawRect(new Rect2(corner+offset,size),shadow);
            Strip(0,0,1,1,ivory);
            if (scarf)
            {
                foreach (float x in new[]{.025f,.055f,.92f,.95f}) Strip(x,0,.024f,1,red);
                for (int i=0;i<24;i++)
                {
                    mount.DrawLine(At(0,i/24f),At(-.035f,(i+.35f)/24),ivory,1);
                    mount.DrawLine(At(1,i/24f),At(1.035f,(i+.35f)/24),ivory,1);
                }
            }
            else
            {
                mount.DrawRect(Tile(.034f,.036f,.932f,.928f),carbon,false,2);
                Strip(.045f,.055f,.91f,.057f,red);
                Strip(.045f,.898f,.91f,.019f,carbon);
                if (blank.Kind==GoodsKind.Cover) Strip(.077f,.064f,.008f,.853f,carbon);
            }
        }
        // A stepped stand, the open side of a pitch and its floodlights.
        float unit=Math.Min(size.X*(shirt?.69f:badge?.68f:.78f)/36f,size.Y*(shirt?.43f:.63f)/17f);
        var origin=At(.5f,shirt?.43f:.5f)-new Vector2(18,8.5f)*unit;
        void Block(float x,float y,float w,float h,Color ink)=>
            mount.DrawRect(new Rect2(origin+new Vector2(x,y)*unit,new Vector2(w,h)*unit),ink);
        for (int row=0; row<5;row++)
        {
            Block(2+row,6+row*1.6f,12-row,1.15f,row%2==0?red:carbon);
            Block(22,6+row*1.6f,12-row,1.15f,row%2==0?carbon:red);
        }
        foreach (int side in new[]{4,31})
        {
            Block(side,1,.65f,5,carbon);
            for (int lamp=0;lamp<4;lamp++) Block(side-1.6f+lamp,0,.84f,1.8f,red);
        }
        Block(8,15,20,.62f,carbon);
        Block(17.7f,12,.6f,5,carbon);
        mount.DrawArc(origin+new Vector2(18,15)*unit,2*unit,Mathf.Pi,Mathf.Tau,22,carbon,Math.Max(1,unit*.4f),true);
    }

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
        float body = proof.Kind==GoodsKind.Shirt ? .76f : 1;
        float scale = Math.Min((mount.Size.X-(scarf ? 110 : 74))*body/rate.WidthMm,(mount.Size.Y-80)/rate.HeightMm);
        if (scale <= 0) return;
        var dims = new Vector2(rate.WidthMm/body,rate.HeightMm)*scale;
        var cut = new Rect2((mount.Size - dims)*.5f, dims);
        Rect2 Area(float x,float y,float w,float h) => new(cut.Position + new Vector2(x,y)*dims, new Vector2(w,h)*dims);
        var name = markEdition?.ClubPrint is {} series
            ? _world.Clubs[series.Club].Name : _world.Organizations[design.OwnerId].Name;
        var ink = Writing(ground);
        Vector2 At(float x,float y) => cut.Position + new Vector2(x,y)*dims;
        var shadow=new Color("07080999");
        void LabelSize() => Type(new Rect2(0,cut.End.Y+6,mount.Size.X,28),GoodsSize(rate),17,Sheet,true);
        if (proof.Kind==GoodsKind.Shirt)
        {
            // The measured width is seam to seam, excluding the two sleeves.
            var shape=new Vector2[] {At(.31f,0),At(.12f,.035f),At(-.16f,.16f),At(-.055f,.345f),
                At(.131f,.278f),At(.112f,.985f),At(.5f,1),At(.888f,.985f),At(.869f,.278f),
                At(1.055f,.345f),At(1.16f,.16f),At(.88f,.035f),At(.69f,0),At(.63f,.033f),
                At(.56f,.051f),At(.44f,.051f),At(.37f,.033f)};
            mount.DrawColoredPolygon(shape.Select(p=>p+new Vector2(5,8)).ToArray(),shadow);
            mount.DrawColoredPolygon(shape,ground);
            if (TerraceKitArt.Photo("material_cloth") is { } cotton)
                mount.DrawColoredPolygon(shape,new Color(1,.95f,.84f,.19f),
                    shape.Select(p=>(p-At(-.16f,0))/(dims*new Vector2(1.32f,1))).ToArray(),cotton);
            mount.DrawPolyline([..shape,shape[0]],new Color("f1e7c084"),1.2f,true);
            foreach (int side in new[]{0,1})
            {
                Vector2 Seam(float x,float y) => At(side==0?x:1-x,y);
                mount.DrawColoredPolygon([Seam(-.055f,.345f),Seam(.131f,.278f),
                    Seam(.124f,.249f),Seam(-.072f,.315f)],stripe);
                mount.DrawLine(Seam(.12f,.035f),Seam(.131f,.278f),new Color("f1e7c044"),1.7f,true);
                mount.DrawColoredPolygon([Seam(.131f,.278f),Seam(.194f,.5f),Seam(.151f,.905f)],new Color("00000033"));
            }
            mount.DrawPolyline([At(.31f,.012f),At(.365f,.061f),At(.44f,.085f),At(.56f,.085f),
                At(.635f,.061f),At(.69f,.012f)],stripe,Math.Max(3,dims.Y*.029f),true);
            mount.DrawDashedLine(At(.116f,.965f),At(.884f,.965f),new Color("fff3db88"),1,3);
            Mark(Area(.235f,.225f,.53f,.298f));
            Type(Area(.19f,.565f,.62f,.1f),proof.Caption,31,ink);
            mount.DrawRect(Area(.736f,.866f,.112f,.061f),stripe);
            Type(Area(.736f,.866f,.112f,.061f),proof.Large?"XL":"M",16,Writing(stripe),true);
            LabelSize();
            return;
        }
        if (proof.Kind==GoodsKind.PinBadge)
        {
            var centre=cut.GetCenter();
            var radius=dims.X*.5f;
            mount.DrawCircle(centre+new Vector2(5,8),radius,shadow,true,-1,true);
            mount.DrawCircle(centre,radius,new Color("adaca4"),true,-1,true);
            mount.DrawCircle(centre,radius*.98f,stripe,true,-1,true);
            mount.DrawCircle(centre,radius*.895f,ground,true,-1,true);
            mount.DrawArc(centre,radius*.86f,0,MathF.Tau,96,ink,1.3f,true);
            Type(Area(.219f,.205f,.562f,.1f),name,19,ink);
            Mark(Area(.178f,.34f,.644f,.28f));
            Type(Area(.208f,.655f,.584f,.114f),proof.Caption,26,ink);
            foreach (float x in new[]{.104f,.896f}) mount.DrawCircle(At(x,.5f),radius*.022f,ink);
            mount.DrawArc(centre,radius*.948f,3.39f,5.04f,48,new Color("ffffffa6"),radius*.04f,true);
            mount.DrawArc(centre,radius*.942f,.22f,1.96f,48,new Color("08091042"),radius*.06f,true);
            LabelSize();
            return;
        }
        mount.DrawRect(new Rect2(cut.Position+new Vector2(6,9),dims),shadow);
        mount.DrawRect(cut,ground);
        if (proof.Kind==GoodsKind.Sticker)
        {
            mount.DrawRect(cut.Grow(-3),Sheet,false,6);
            mount.DrawRect(Area(.028f,.046f,.944f,.214f),stripe);
            Type(Area(.048f,.047f,.904f,.2f),proof.Caption,43,Writing(stripe));
            Mark(Area(.09f,.318f,.82f,.41f));
            Type(Area(.064f,.78f,.81f,.139f),name,21,ink);
            mount.DrawColoredPolygon([At(.816f,1),At(1,.716f),At(1,1)],new Color("bba873"));
            mount.DrawColoredPolygon([At(.816f,1),At(1,.716f),At(.825f,.73f)],Sheet);
            mount.DrawLine(At(.816f,1),At(1,.716f),new Color("6c644f"),2,true);
        }
        else if (scarf)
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
            if (markEdition?.ClubPrint != null)
            {
                Type(Area(.21f,.115f,.58f,.27f),name,23,ink);
                Type(Area(.21f,.365f,.58f,.50f),proof.Caption,51,ink);
            }
            else Type(Area(.21f,.1f,.58f,.8f),proof.Caption,56,ink);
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
        LabelSize();
    }
}
