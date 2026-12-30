using System;
using System.Collections.Generic;
using Godot;

/// <summary>Original cutaway of the group's meeting place. Furniture is painted
/// in depth order on a common floor grid. No generated people, stock or trophies.
/// These triangles are presentation geometry only. The campaign owns the room.</summary>
internal sealed class ClubInterior
{
    private readonly List<Vector2> points = new();
    private readonly List<Color> colours = new();
    private readonly List<int> indices = new();
    private readonly Color ink = new("201c1a"), iron = new("57544c"), bone = new("e6d6ac");
    private readonly Color pine = new("af794c"), walnut = new("77492e");
    private readonly Color team, trim;
    internal sealed record Print(string[] Pattern, Color Field, Color Ink);
    private readonly Print banner, plaque;
    private readonly int level;
    private readonly Random grain = new(319);
    private static Vector2 P(float x, float y, float z = 0) =>
        new(712 + (x - y) * 21.6f, 233 + (x + y) * 9.65f - z);

    internal ClubInterior(int level, Color team, Color trim, Print banner, Print plaque)
    {
        this.banner = banner;
        this.plaque = plaque;
        this.level = level;
        this.team = team.Darkened(.14f);
        this.trim = trim;
    }

    private Color Vary(Color paint, float strength) =>
        paint.Darkened(grain.NextSingle() * strength);

    private int Vertex(Vector2 point, Color tint)
    {
        points.Add(point);
        colours.Add(tint);
        return points.Count - 1;
    }

    private void Triangle(int a, int b, int c)
    {
        indices.Add(a);
        indices.Add(b);
        indices.Add(c);
    }

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color paint, Color? far = null)
    {
        int n = Vertex(a, paint);
        Vertex(b, paint);
        Vertex(c, far ?? paint);
        Vertex(d, far ?? paint);
        Triangle(n, n+1, n+2);
        Triangle(n, n+2, n+3);
    }

    private void Line(Vector2 a, Vector2 b, Color paint, float width = 1.4f)
    {
        var offset = (b-a).Normalized().Orthogonal() * (.5f * width);
        Quad(a-offset, a+offset, b+offset, b-offset, paint);
    }

    private void Round(Vector2 at, float w, float h, Color paint, bool fade = false)
    {
        int root = Vertex(at, paint);
        var edge = fade ? new Color(paint, 0) : paint;
        int steps = w < 8 ? 10 : 32;
        for (int i = 0; i <= steps; i++)
        {
            float angle = Mathf.Tau * i / steps;
            int k = Vertex(at + new Vector2(w*Mathf.Cos(angle), h*Mathf.Sin(angle)), edge);
            if (i > 0) Triangle(root, k-1, k);
        }
    }

    private void Plank(float x, float y, float z, float w, float d, Color tint, float rule = 0)
    {
        var a = P(x,y,z);
        var b = P(x+w,y,z);
        var c = P(x+w,y+d,z);
        var e = P(x,y+d,z);
        Quad(a,b,c,e,tint,tint.Darkened(.08f));
        if (rule <= 0) return;
        Line(a,b,ink,rule);
        Line(b,c,ink,rule);
        Line(c,e,ink,rule);
        Line(e,a,ink,rule);
    }

    private void Box(float x, float y, float z, float w, float d, float h, Color tint, float rule = 1.3f)
    {
        var left = P(x,y+d,z);
        var right = P(x+w,y,z);
        var front = P(x+w,y+d,z);
        var height = new Vector2(0,h);
        Quad(left-height,front-height,front,left,tint.Darkened(.18f),tint.Darkened(.36f));
        Quad(front-height,right-height,right,front,tint.Darkened(.33f),tint.Darkened(.51f));
        if (rule > 0)
        {
            Line(left,front,ink,rule);
            Line(right,front,ink,rule);
            foreach (var corner in new[]{left,front,right}) Line(corner,corner-height,ink,rule);
        }
        Plank(x,y,z+h,w,d,tint,rule);
    }

    private void Shadow(float x,float y,float w,float d)
    {
        for (int i = 4; i >= 0; --i)
            Plank(x-.1f*i,y-.08f*i,0,w+.3f*i,d+.28f*i,new Color("170f0b20"));
    }

    private void Shell()
    {
        Round(new Vector2(710,465),510,230,new Color("000000df"),true);
        Box(0,0,-29,21,21,29,level == 1 ? iron : walnut,3);
        // Long, staggered floorboards with knots and light pouring in from the door.
        for (int i = 0; i < 32; i++)
        {
            const float wide = 21f/32;
            float y = i*wide;
            float length = 2+grain.Next(6);
            for (float x = 0; x < 20.99f;)
            {
                length = Math.Min(21-x,length);
                var wood = level switch
                {
                    1 => new Color("917658"),
                    2 => new Color("aa7c54"),
                    3 => new Color("bf9060"),
                    _ => new Color("956139")
                };
                Plank(x,y,0,length,wide-.038f,Vary(wood,.23f),.65f);
                if (length > 1)
                {
                    for(int j=0;j<3;j++)
                    {
                        var grainY = y+.1f+grain.NextSingle()*.45f;
                        Line(P(x+.1f,grainY),P(x+length*.8f,grainY),new Color("55311544"),.65f);
                    }
                    Line(P(x,y),P(x+length,y),new Color("ead29d65"),.8f);
                    if (grain.Next(3)==1) Round(P(x+.34f,y+.2f),1.6f,1,new Color("301e1866"));
                }
                x+=length;
                length = 5+grain.Next(5);
            }
        }
        Wall(false);
        Wall(true);
        var brown = new Color("29190990");
        Quad(P(0,0),P(0,21),P(4,21),P(4,0),brown,new Color(brown,0));
        Quad(P(0,0),P(21,0),P(21,4),P(0,4),brown,new Color(brown,0));
        Round(P(10,11),270,151,new Color("ffcd734d"),true);
        if (level > 2)
        {
            Plank(6.6f,6,0,9.3f,9.5f,team.Darkened(.5f),2);
            Plank(6.9f,6.3f,0,8.7f,8.9f,bone.Darkened(.3f));
            Plank(7,6.4f,0,8.5f,8.7f,team.Darkened(.42f));
        }
    }

    private void Wall(bool right)
    {
        Vector2 At(float along, float h) => right ? P(along,0,h) : P(0,along,h);
        void Paint(float a, float b, float z, float h, Color tint)
        {
            Quad(At(a,z),At(b,z),At(b,z+h),At(a,z+h),tint,tint.Lightened(.045f));
        }
        const int high = 202;
        var mortar = level==1 ? new Color("655044") : new Color("948674");
        Paint(0,21,0,high,mortar);
        for (int i=0;i<20;i++)
        {
            for(float j=(i%2==0?0:-.55f);j<21;j+=1.1f)
            {
                var shade = level switch
                {
                    1 => right ? new Color("71483a") : new Color("945d48"),
                    2 => right ? new Color("8b513c") : new Color("ab6750"),
                    3 => right ? new Color("985343") : new Color("b76e51"),
                    _ => right ? new Color("966844") : new Color("a96d44")
                };
                Paint(Math.Max(j,0), Math.Min(21,j+1.05f),i*10+.45f,9,Vary(shade,.33f));
            }
        }
        Paint(0,21,0,high,new Color("130f0d26"));
        if (level>1)
        {
            Paint(0,21,0,58,level==2 ? new Color("4a5351") : walnut);
            for (float j=0;j<21;j+=.55f) Paint(j,j+.04f,0,58,new Color("1e19199d"));
            Paint(0,21,56,5,bone.Darkened(.28f));
        }
        Paint(0,21,0,12,ink);
        Paint(0,21,192,10,iron);
        foreach (float a in new[]{0f,9.8f,18.75f,20.72f})
        {
            Paint(a,a+.26f,0,high,new Color("39332d"));
            Paint(a,a+.06f,0,high,new Color("b99c76"));
        }
        var ledge = new Vector2(right ? 9 : -9,-4);
        Quad(At(0,high),At(21,high),At(21,high)+ledge,At(0,high)+ledge,new Color("c2ab8e"));
        Quad(At(21,high),At(21,0),At(21,0)+ledge,At(21,high)+ledge,iron);
        Line(At(0,high),At(21,high),ink,2.4f);
        foreach (int z in new[]{170,175})
            Line(At(0,z),At(21,z),new Color("382a1e"),2.8f);
        for (int j=1;j<21;j+=3)
            Line(At(j,167),At(j,179),new Color("e6ccb2"),2.6f);
        if (right)
        {
            // The two series have separate votes. Map the adopted silhouette
            // to the wall in the same orientation as the proof, with square cells.
            void Mount(Print art,float left,float rightEdge,float bottom,float top)
            {
                Paint(left,rightEdge,bottom,top-bottom,art.Field);
                int rows = art.Pattern.Length, columns = art.Pattern[0].Length;
                float pitch = MathF.Min((rightEdge-left)*21.6f/columns,(top-bottom)/rows)*.82f;
                float x = (left+rightEdge-columns*pitch/21.6f)/2;
                float y = (bottom+top+rows*pitch)/2;
                for (int row=0; row<rows; row++)
                    for (int col=0; col<columns; col++)
                        if (art.Pattern[row][col]=='#')
                            Paint(x+col*pitch/21.6f,x+(col+1)*pitch/21.6f,y-(row+1)*pitch,pitch,art.Ink);
            }
            if (banner != null) Mount(banner,1,6.6f,63,160);
            else
            {
                Paint(1,6.6f,63,97,trim);
                for(int i=0;i<6;i++) for(int j=0;j<5;j++)
                    if ((i+j)%2==0) Paint(1+i*.93f,1+(i+1)*.93f,63+j*19,19,team);
            }
            for(int j=0;j<6;j++) Paint(1+j*.93f,1.08f+j*.93f,63,97,new Color("120a0944"));
            Paint(13,17,75,82,walnut);
            Paint(13.2f,16.8f,79,74,bone);
            if (plaque != null) Mount(plaque,13.4f,16.6f,83,149);
            else
            {
                Paint(13.4f,16.6f,83,66,team);
                for(int k=0;k<4;k++) Paint(13.7f+k*.68f,14.14f+k*.68f,89,18+k*10,trim);
            }
        }
        else
        {
            Paint(12,16,0,140,ink);
            Paint(12.23f,15.77f,2,132,level==1 ? iron : walnut);
            for(int j=0;j<6;j++) Paint(12.23f+j*.59f,12.29f+j*.59f,2,132,new Color("1e161449"));
            Round(At(12.7f,61),5,5,ink);
            Round(At(12.7f,61),3,3,new Color("d9b477"));
            Paint(13.4f,14.6f,144,14,new Color("ffeca1"));
            Round(At(14,150),92,76,new Color("ffe6ad6c"),true);
            Paint(17,19,38,95,team);
            for(int j=0;j<3;j++) Paint(17.23f,18.77f,54+j*14,6,trim);
            // Corkboard. The interactive label carries the actual fixture.
            Paint(2,9.4f,48,98,ink);
            Paint(2.12f,9.28f,50,94,pine);
            Paint(2.32f,9.08f,54,86,new Color("765438"));
            for(int j=0;j<7;j++)
            {
                float a=2.55f+(j%4)*1.6f;
                float z=57+j/4*41;
                Paint(a,a+1.35f,z,36,j==3 ? trim : Vary(bone,.15f));
                Round(At(a+.64f,z+33),2.3f,2.3f,team);
                for (int row=0; row<3; row++) Paint(a+.17f,a+1.16f,z+7+6*row,1.5f,iron);
            }
        }
    }

    private void Furniture(float x,float y,float w,float d,float height,Color wood)
    {
        Shadow(x,y,w,d);
        foreach (float dx in new[]{.12f,w-.33f})
            foreach (float dy in new[]{.12f,d-.33f})
                Box(x+dx,y+dy,0,.24f,.24f,height-4,wood.Darkened(.22f));
        Box(x+.18f,y+.18f,height-14,w-.36f,d-.36f,10,wood.Darkened(.18f));
        Box(x,y,height-5,w,d,5,wood,2.1f);
        for(float b=.52f;b<d;b+=.52f)
            Line(P(x,y+b,height),P(x+w,y+b,height),new Color("553b2c88"),.86f);
    }

    private void Chair(float x,float y,bool back)
    {
        Furniture(x,y,1.3f,1.4f,30,walnut);
        var side = back ? y+.02f : y+1.24f;
        foreach(float a in new[]{x+.03f,x+1.1f}) Box(a,side,30,.14f,.14f,34,walnut);
        Box(x,side,45,1.3f,.14f,15,pine);
        if (level>2) Plank(x+.09f,y+.18f,31,1.12f,1.02f,team,1);
    }

    private void Sheet(float x,float y,float h,Color shade)
    {
        Plank(x,y,h,1.14f,1.54f,shade,.9f);
        for(int i=1;i<5;i++)
            Line(P(x+.17f,y+.27f*i,h),P(x+.96f,y+.27f*i,h),i==1?team:iron,i==1?1.9f:.84f);
    }

    private void Can(float x,float y,float z,float radius,float height,Color paint)
    {
        var top = P(x,y,z+height);
        var low = P(x,y,z);
        var r = new Vector2(radius,0);
        Round(low,radius,radius*.48f,ink);
        Quad(top-r,top+r,low+r,low-r,paint,paint.Darkened(.3f));
        Line(top-r*.48f,low-r*.48f,new Color("fff7db5e"),2.6f);
        Round(top,radius,radius*.48f,ink);
        Round(top,radius-1,radius*.42f,bone);
        Round(top,radius-2,radius*.31f,paint.Darkened(.55f));
    }

    private void CouncilTable()
    {
        Chair(8,6.6f,true);
        Chair(11.9f,6.6f,true);
        if (level>1) Chair(13.8f,9,true);
        if (level>2) Chair(5.5f,10,true);
        Furniture(7,8.35f,6.8f,4.4f,56,level==1 ? pine.Darkened(.1f) : pine);
        Sheet(7.5f,8.9f,57,bone);
        Plank(9,8.76f,57,3.54f,2.82f,new Color("f1e4c2"),1.2f);
        for (int i=0;i<6;i++) Line(P(9.4f+i*.55f,9,57),P(9.4f+i*.55f,11.43f,57),new Color("a6977b"),.85f);
        for (int j=0;j<4;j++) Line(P(9.2f,9.44f+j*.52f,57),P(12.32f,9.44f+j*.52f,57),new Color("a6977b"),.95f);
        Line(P(9.7f,9.07f,57),P(11.86f,10.4f,57),team,2.2f);
        Sheet(11.9f,10.48f,57,bone);
        Box(8.54f,11.36f,57,1.6f,.87f,4,team);
        Can(8.22f,10.98f,56,7,12,bone);
        Can(12.83f,9.3f,56,7,12,bone);
        Line(P(10.7f,12,57),P(11.64f,12.24f,57),ink,2.8f);
        if (level>=3)
        {
            Box(7.15f,8.6f,56,.3f,1.3f,9,iron);
            Box(7.35f,8.6f,56,.12f,1.3f,36,ink);
            Box(7.47f,8.72f,60,.04f,1.08f,29,new Color("82bed0"));
        }
        Chair(9.48f,13.07f,false);
        if (level==4) Chair(12.08f,13.07f,false);
    }

    private void Bench()
    {
        Shadow(1,17,9,2.7f);
        Furniture(1.33f,16.9f,7.75f,2.85f,53,pine);
        Plank(4.09f,17.1f,54,4.45f,2.58f,trim,1);
        for(int i=0;i<4;i++)
        {
            if (i%2==0) Plank(4.25f+i,17.12f,55,.89f,2.58f,team);
            var a = P(4.18f+i,19.76f,54);
            var b = P(5.18f+i,19.76f,54);
            var drape = new Vector2(0,29);
            Quad(a,b,b+drape,a+drape,i%2==0?team:trim,(i%2==0?team:trim).Darkened(.32f));
            Line(a+drape,b+drape,bone,1.5f);
        }
        Can(2.1f,17.4f,54,13,22,team);
        Can(3.43f,17.61f,54,12,19,iron);
        Can(2.63f,18.75f,54,9,13,bone);
        for(int i=0;i<5;i++)
        {
            var a = P(3.43f,17.61f,73);
            Line(a,a+new Vector2(6*i-13,-20-i%2*13),walnut,3);
        }
        Sheet(6.76f,17.68f,56,bone);
        // Rolled cloth in a corner crate.
        Box(.37f,15.4f,0,1.19f,1,29,walnut);
        for(int j=0;j<4;j++) Can(.6f+j*.27f,15.8f+j%2*.29f,29,5.5f,45+7*j,j%2==0?trim:team);
        if (level>=3)
        {
            Box(8.4f,16.43f,2,2.1f,2.67f,42,iron);
            Box(8.2f,16.4f,44,2.44f,2.78f,15,bone.Darkened(.24f));
            Box(8.5f,16.58f,59,1.8f,1.24f,14,iron);
            Sheet(9,17.7f,60,bone);
        }
    }

    private void Archive()
    {
        int count = level+1;
        Shadow(6,.3f,6.15f,1.79f);
        for (int j=0;j<=count;j++)
        {
            float z = j*31;
            Box(6,.3f,z,6.14f,1.7f,4,level>2 ? pine : iron);
            if (j==count) break;
            for (int k=0;k<4;k++)
            {
                float x = 6.18f+k*1.48f;
                if ((j+k)%3==0)
                {
                    for(int t=0;t<5;t++)
                    {
                        var dye = t%3==0 ? team : t%2==0 ? bone : iron;
                        Box(x+t*.26f,.58f,z+4,.22f,1.26f,17+grain.Next(8),dye,.8f);
                    }
                }
                else
                {
                    Box(x,.56f,z+4,1.33f,1.3f,20,pine.Darkened(.15f));
                    Line(P(x+.39f,1.9f,z+14),P(x+1.07f,1.9f,z+14),bone,5);
                }
            }
        }
        foreach(float x in new[]{6,8.95f,12})
            Box(x,1.88f,0,.14f,.15f,count*31+5,iron);
        if (level>1)
        {
            Can(7.3f,1.3f,count*31+4,17,20,team);
            Can(10,1.3f,count*31+4,10,23,bone);
        }
        if (level==4)
        {
            // Framed prints, not claims about the existence of particular records.
            for(int j=0;j<3;j++)
            {
                Box(1.16f+j*1.4f,.42f,0,1.23f,.22f,52,pine);
                Box(1.22f+j*1.4f,.65f,4,1.11f,.05f,42,j%2==0?bone:team);
            }
        }
    }

    private void Till()
    {
        var finish = level >= 3 ? new Color("62706a") : new Color("786451");
        Shadow(16.55f,4.72f,2.6f,6.84f);
        Box(16.55f,4.72f,0,2.6f,6.84f,47,finish);
        Box(16.4f,4.49f,47,2.91f,7.2f,5,level==1 ? pine : bone.Darkened(.21f));
        for (float dy=5;dy<11;dy+=1.47f)
        {
            Line(P(19.17f,dy,2),P(19.17f,dy,44),ink,1.8f);
            Line(P(19.17f,dy+.28f,34),P(19.17f,dy+.92f,34),bone,2.6f);
        }
        if(level>1)
        {
            Box(16.85f,4.88f,52,1.87f,1.75f,47,iron);
            Box(16.99f,6.64f,57,1.56f,.09f,37,iron);
            Round(P(17.79f,6.76f,78),7,8,ink);
            Round(P(17.79f,6.76f,78),5,6,bone.Darkened(.38f));
        }
        Box(17.33f,7.61f,52,1.45f,1.14f,8,ink);
        for (int k=0;k<3;k++) for(int j=0;j<3;j++)
            Plank(17.52f+.37f*k,7.8f+j*.32f,61,.21f,.18f,bone);
        Box(16.74f,9.28f,52,1.65f,1.9f,5,walnut);
        Sheet(16.99f,9.46f,58,bone);
    }

    private void Lamp(float x,float y,float z)
    {
        var bulb = P(x,y,z);
        var shade = level==1?iron:new Color("393c36");
        Line(bulb,bulb-Vector2.Down*68,ink,3.1f);
        Round(bulb,24,12,ink);
        Quad(bulb+new Vector2(-7,-27),bulb+new Vector2(7,-27),bulb+new Vector2(23,0),bulb+new Vector2(-23,0),shade,ink);
        Round(bulb,21,8,new Color("fed391"));
        Round(bulb,9,6,new Color("fffad5"));
        Round(bulb,66,46,new Color("ffe6a864"),true);
        Quad(bulb+new Vector2(-20,0),bulb+new Vector2(20,0),bulb+new Vector2(94,147),bulb+new Vector2(-94,147),
            new Color("ffce7e35"),new Color("ffce7e00"));
    }

    internal ArrayMesh Make()
    {
        Shell();
        Archive();
        CouncilTable();
        Bench();
        Till();
        Lamp(2.4f,11.3f,146);
        Lamp(14.04f,2.64f,169);
        if (level>1) Lamp(7.8f,7.8f,192);
        var edge = level < 3 ? iron : walnut;
        Box(0,20.72f,0,14.4f,.3f,16,edge,2);
        Box(20.72f,0,0,.3f,13.1f,16,edge,2);
        Box(19.2f,20.72f,0,1.81f,.3f,16,edge,2);
        Box(20.72f,17.23f,0,.3f,3.77f,16,edge,2);
        using var data = new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        data[(int)Mesh.ArrayType.Color] = colours.ToArray();
        data[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
        return mesh;
    }
}
