using System;
using Godot;
using Terrace.Core;

public partial class StandSectionProof
{
    private (int Lines, int Sockets, int Eyes) _clothFrame = (-1,-1,-1);

    private void StampClothFrame(int lines, int sockets, int eyes)
    {
        if (_clothFrame == (lines,sockets,eyes)) return;
        _clothFrame = (lines,sockets,eyes);
        SetMeta("cloth_top_lines",lines);
        SetMeta("cloth_top_sockets",sockets);
        SetMeta("cloth_top_eyes",eyes);
    }

    private static Vector2 ClothEye(float x, float depth, Func<float,float,Vector2> project)
        => project(x,depth-.11f);

    // Behind the textile, a fixed cable joins two sockets on a surveyed tread.
    // The top eyelets use these same projected coordinates. No extra holders.
    private (int Lines, int Sockets) DrawClothLines(int columns, int rows, Func<float,float,Vector2> project)
    {
        int lines = 0, sockets = 0;
        var shade = new Color("261d18");
        var braid = new Color("bba584");
        float radius = Math.Clamp(Size.Y*.0028f,.8f,1.8f);
        foreach (var run in _sheet.ClothLines)
        {
            float end = _sheet.LineEnd(run,CrewExtent);
            if (end <= run.First) continue;
            float depth = (float)run.Row / rows;
            float tread = SocketTread(depth-_rigClearance)+_rigClearance;
            var left = ClothEye((float)run.First/columns,depth,project);
            var right = ClothEye(end/columns,depth,project);
            void Socket(Vector2 eye, float x)
            {
                var basePoint = new Vector2(eye.X, Math.Max(eye.Y + 3*radius, project(x,tread).Y));
                var half = Vector2.Right * (2.6f*radius);
                DrawLine(basePoint-half,basePoint+half,shade,2*radius,true);
                DrawLine(eye,basePoint,shade,2.4f*radius,true);
                DrawLine(eye,basePoint,braid,.8f*radius,true);
                DrawCircle(eye,1.65f*radius,shade);
                DrawCircle(eye,.85f*radius,braid);
                sockets++;
            }
            var prev = left;
            for (int c = run.First; c < end; c++)
            {
                var next = ClothEye(Math.Min(c+1,end)/columns,depth,project);
                DrawLine(prev,next,shade,1.9f*radius,true);
                DrawLine(prev,next,braid,.72f*radius,true);
                prev = next;
            }
            Socket(left,(float)run.First/columns);
            if (right.DistanceTo(left) > radius*3f) Socket(right,end/columns);
            lines++;
        }
        return (lines,sockets);
    }

    private int[] _drops = Array.Empty<int>();
    private int _panelPosts = -1, _panelBays = -1;
    private (int Lines, int Cuts, int Grips) _panelHem = (-1,-1,-1);

    private void StampPanelFrame(int bays,int posts,int lines=0,int cuts=0,int grips=0)
    {
        if (_panelPosts!=posts) SetMeta("panel_posts",_panelPosts=posts);
        if (_panelBays!=bays) SetMeta("panel_bays",_panelBays=bays);
        if (_panelHem == (lines,cuts,grips)) return;
        _panelHem = (lines,cuts,grips);
        SetMeta("panel_lower_lines",lines);
        SetMeta("panel_lower_cuts",cuts);
        SetMeta("panel_lower_grips",grips);
    }

    // The top rope is tensioned between uprights. Work in the projection of
    // this particular stand, with the feet on a tread below the lowest card.
    // These are static fixtures. They never add a person or a hand to a grip.
    private Vector2 PanelUpright(float x, int column, int last, int rows, int columns, Vector2 eye,
        bool right, bool braced, Func<float,float,Vector2> project)
    {
        int row = _drops[column];
        var material = _material?.Invoke(row,column);
        var corner = Pin(row,column,columns,rows,right ? 1 : 0,1,material,false,Air,1,project);
        float depth = (last+1f)/rows;
        var toe = project(x,braced ? SocketTread(depth-_rigClearance)+_rigClearance :
            Math.Min(1.09f+_rigClearance,depth+.20f));
        var lip = project(x,(last+1f)/rows);
        float pitch = MathF.Abs(lip.Y-project(x,last/(float)rows).Y);
        float radius = Math.Clamp(.032f*pitch,.9f,2.4f);
        // Keep the post vertical under gravity even on the curved photographic plate.
        var foot = new Vector2(toe.X,Math.Max(toe.Y,lip.Y+radius*3));
        var cap = new Vector2(foot.X,eye.Y-3*radius);
        var wire = cap.Lerp(foot,Mathf.Clamp((corner.Y-cap.Y)/(foot.Y-cap.Y),0,1));
        var half = Vector2.Right*radius;
        var dark = new Color("201f1e");
        var worn = new Color("bcb3a1");
        DrawLine(foot-half*4.2f,foot+half*5.5f,new Color(0,0,0,.4f),radius*3.4f,true);
        DrawLine(cap,foot,dark,radius*2.9f,true);
        DrawLine(cap-half*.32f,foot-half*.32f,worn,radius*1.12f,true);
        DrawLine(foot-half*3.3f,foot+half*3.3f,dark,radius*2.3f,true);
        DrawLine(foot-half*3.3f-Vector2.Down*radius,foot+half*3.3f-Vector2.Down*radius,worn,radius*.7f,true);
        DrawTie(eye,cap+Vector2.Down*radius);
        DrawCircle(cap,radius*1.52f,dark);
        DrawTie(corner,wire);
        DrawLine(wire-half*1.48f,wire+half*1.48f,dark,radius*1.57f,true);
        return wire;
    }

    // Brace only a continuous row of card bottoms. Keep open spaces,
    // stepped hems and the lower edge of any other material clear.
    private bool ContinuousCards(int start,int end,int row,int rows)
    {
        if (end-start<2) return false;
        for (int c=start;c<end;c++)
            if (_drops[c]!=row || _element?.Invoke(row,c)!=DesignElementKind.Cards ||
                row+1<rows && _sheet.Fraction(row+1,c,_coverage)>0) return false;
        return true;
    }

    // The lower line passes through the actual hand stations. Short loops
    // support the loose cards in between. Project each contact separately
    // so a bowed terrace still follows its own rake at the inspection lens.
    private int BraceCards(int start,int end,int row,int rows,int columns,Vector2 left,Vector2 right,
        Func<float,float,Vector2> project)
    {
        float pitch=project(.5f,row/(float)rows).DistanceTo(project(.5f,(row+1f)/rows));
        float gauge=Math.Clamp(pitch*.042f,.86f,1.9f);
        var shade=new Color("211e1a");
        var cord=new Color("c8b99a");
        void Segment(Vector2 a,Vector2 b)
        {
            DrawLine(a,b,shade,2.4f*gauge,true);
            DrawLine(a,b,cord,gauge,true);
        }
        var previous=left;
        int contacts=0;
        for (int c=start;c<end;c++)
        {
            int before=contacts;
            for (int i=0;i<_gripCount;i++)
            {
                if (_supports[i].Row!=row || _supports[i].Col!=c || !_grips[i].Engaged) continue;
                var grip=_grips[i].Edge;
                Segment(previous,grip);
                previous=grip;
                contacts++;
            }
            if (contacts!=before) continue;
            var edge=Pin(row,c,columns,rows,.5f,1,_material?.Invoke(row,c),false,Air,1,project);
            var knot=edge+Vector2.Down*(gauge*3.4f);
            Segment(previous,knot);
            Segment(knot,edge);
            DrawCircle(knot,1.65f*gauge,shade);
            DrawCircle(knot,.83f*gauge,cord);
            previous=knot;
        }
        Segment(previous,right);
        return contacts;
    }

    // A row of card or paper drops shares a tension line. Use its highest
    // occupied course for the entire run, including irregular shaped cuts.
    private void DrawPanelLines(int columns, int rows, Func<float,float,Vector2> project)
    {
        if (_drops.Length < columns) _drops = new int[columns];
        int begin = 0, top = rows, bottom = -1, posts = 0, bays = 0;
        int lines = 0, cuts = 0, grips = 0;
        var cord = new Color("d3bf99");
        var shade = new Color("2a201c");
        for (int c = 0; c <= columns; c++)
        {
            int first = rows, last = -1;
            if (c < columns)
            {
                for (int r = 0; r < rows; r++)
                {
                    if (_sheet.Fraction(r,c,_coverage) <= .0001f || _element?.Invoke(r,c) == DesignElementKind.Flags ||
                        _material?.Invoke(r,c) is DesignMaterial.Cloth or DesignMaterial.HeavyFabric) continue;
                    first = Math.Min(first, r);
                    last = r;
                }
                _drops[c] = last;
            }
            if (last >= 0)
            {
                top = Math.Min(top,first);
                bottom = Math.Max(bottom,last);
                continue;
            }

            // Follow the curvature of this terrace, with a little slack
            // between the two end eyes. Stop at a gap in the artwork.
            if (begin < c)
            {
                Vector2 Header(float column)
                {
                    float t = (column-begin)/(c-begin);
                    return project(column/columns, (top-.30f+.38f*t*(1-t))/rows);
                }
                var previous = Header(begin);
                bool framed = c-begin>1 || bottom>top;
                bool braced = framed && ContinuousCards(begin,c,bottom,rows);
                Vector2 left = default;
                if (framed)
                {
                    bays++;
                    posts+=2;
                    left = PanelUpright((begin-.10f)/columns,begin,bottom,rows,columns,previous,false,braced,project);
                }
                else DrawTie(previous,project((begin-.15f)/columns,(top-.52f)/rows));
                for (int col = begin; col <= c; col++)
                {
                    var eye = Header(col < c ? col+.5f : c);
                    DrawLine(previous,eye,shade,2,true);
                    DrawLine(previous,eye,cord,.87f,true);
                    if (col < c)
                    {
                        var tail = project((col+.5f)/columns, (_drops[col]+.86f)/rows);
                        DrawLine(eye,tail,shade,1.7f,true);
                        DrawLine(eye,tail,cord,.85f,true);
                        DrawCircle(eye,1.65f,shade);
                        DrawCircle(eye,.87f,cord);
                    }
                    previous = eye;
                }
                if (framed)
                {
                    var right = PanelUpright((c+.10f)/columns,c-1,bottom,rows,columns,previous,true,braced,project);
                    if (braced)
                    {
                        grips += BraceCards(begin,c,bottom,rows,columns,left,right,project);
                        lines++;
                        cuts += c-begin;
                    }
                }
                else DrawTie(previous,project((c+.15f)/columns,(top-.52f)/rows));
            }
            begin = c+1;
            top = rows;
            bottom = -1;
        }
        StampPanelFrame(bays,posts,lines,cuts,grips);
    }

    private void DrawPanelClip(Vector2[] corners, DesignMaterial? material, int row, int col,
        int columns, int rows, float wind, float raised, Func<float,float,Vector2> project)
    {
        float width = corners[0].DistanceTo(corners[1]);
        if (width < 17) return;
        var centre = Pin(row,col,columns,rows,.5f,0,material,false,wind,raised,project);
        var pivot = project((col+.5f)/columns,(row-.03f)/rows);
        float radius = Math.Clamp(width*.017f,.8f,2.4f);
        DrawLine(pivot,centre,new Color("d3bf99"),1f,true);
        DrawLine(centre-Vector2.Down*radius,centre+Vector2.Down*radius*2,new Color("392e23"),radius*2.7f,true);
        DrawCircle(centre+Vector2.Down*radius,radius*.68f,new Color("d8cbb5"));
        if (material != DesignMaterial.Card) return;
        var normal = (corners[2]-corners[1]).Normalized();
        DrawLine(corners[3]-normal*radius,corners[2]-normal*radius,new Color("cda67083"),radius,true);
    }

    private int PoleCarrier(int row, int col)
    {
        for (int i = 0; i < _gripCount; i++)
            if (_grips[i].Pole && _grips[i].Engaged && _supports[i].Row == row && _supports[i].Col == col)
                return i;
        return -1;
    }

    private Vector2 _lastSocket;
    private int _lastSocketRow, _lastSocketColumn;

    private void DrawSocket(Vector2 top, Vector2 pivot, float radius, float x, float depth,
        Func<float,float,Vector2> project, int row, int column)
    {
        // Fix each uncarried flag to a real projected course. The old uniform
        // pole length ended above people's shoulders on the rear steps.
        float tread = SocketTread(depth - _rigClearance);
        float y = project(x, tread + _rigClearance).Y;
        var axis = (pivot-top).Normalized();
        float length = (y-pivot.Y)/Math.Max(.25f,axis.Y);
        if (length < 1) return;
        var foot = pivot + axis*length;
        // Join neighbouring footplates along the same step. Keep openings
        // in the print, passages and the working space of bearers clear.
        if (_lastSocketRow == row && column - _lastSocketColumn <= 2 &&
            (column - _lastSocketColumn == 1 || _pattern[row][column-1] == '.'))
        {
            DrawLine(_lastSocket,foot,new Color("1e1916"),2.4f*radius,true);
            var crown = Vector2.Up * .52f * radius;
            DrawLine(_lastSocket+crown,foot+crown,new Color("9b9589"),.83f*radius,true);
        }
        (_lastSocket,_lastSocketRow,_lastSocketColumn) = (foot,row,column);
        var shadow = Vector2.Right * (radius * 4.5f);
        DrawLine(foot-shadow,foot+shadow,new Color(0,0,0,.38f),radius*3,true);
        DrawLine(pivot,foot,new Color("2c2017"),radius*2,true);
        DrawLine(pivot,foot,new Color("c4ae85"),radius,true);
        var half = Vector2.Right * (radius*3f);
        DrawLine(foot-half,foot+half,new Color("191b1d"),radius*2.4f,true);
        DrawLine(foot-half,foot+half,new Color("8c8a83"),radius,true);
        DrawLine(foot-axis*radius*3,foot,new Color("413a35"),radius*2.2f,true);
    }
}
