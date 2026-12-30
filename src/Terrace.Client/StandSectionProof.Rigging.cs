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

    // Two short stanchions behind the outer panels. Ends sit on actual treads.
    // The top fastening is inside the printed area so it cannot outline a
    // rectangle around a stepped cut. They are fixtures, never ticket holders.
    private Vector2 PanelUpright(int column, int rows, int columns, Vector2 eye,
        Func<float,float,Vector2> project)
    {
        int row = _drops[column];
        var material = _material?.Invoke(row,column);
        var corner = Pin(row,column,columns,rows,.5f,1,material,false,Air,1,project);
        float depth = (row+1f)/rows;
        float x = (column+.5f)/columns;
        var toe = project(x, SocketTread(depth-_rigClearance)+_rigClearance);
        float pitch = MathF.Abs(corner.Y-project(x,row/(float)rows).Y);
        float radius = Math.Clamp(.029f*pitch,.75f,2f);
        var foot = new Vector2(corner.X,Math.Max(toe.Y,corner.Y+radius*3));
        var dark = new Color("201f1e");
        var worn = new Color("817364");
        DrawLine(foot-Vector2.Right*radius*3,foot+Vector2.Right*radius*4,new Color(0,0,0,.4f),radius*3,true);
        DrawLine(eye,corner,dark,radius*1.6f,true);
        DrawLine(corner,foot,dark,radius*2.7f,true);
        DrawLine(corner,foot,worn,radius*.92f,true);
        DrawLine(foot-Vector2.Right*radius*2.3f,foot+Vector2.Right*radius*2.3f,dark,radius*1.8f,true);
        return corner;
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
        var cord=new Color("91856f");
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
            var knot=edge+Vector2.Up*(gauge*1.6f);
            Segment(previous,knot);
            Segment(knot,edge);
            DrawCircle(knot,1.65f*gauge,shade);
            DrawCircle(knot,.83f*gauge,cord);
            previous=knot;
        }
        Segment(previous,right);
        return contacts;
    }

    private int[] _tops = Array.Empty<int>();
    private int _panelPins = -1, _singlePins = -1;
    private void PanelPins(int count, int singles = 0)
    {
        if (_singlePins != singles) SetMeta("individual_panel_stands", _singlePins = singles);
        if (_panelPins != count) SetMeta("panel_contact_points", _panelPins = count);
    }

    private bool LoosePanel(int r, int c) =>
        _sheet.Fraction(r,c,_coverage) > .0001f && _element?.Invoke(r,c) != DesignElementKind.Flags &&
        _material?.Invoke(r,c) is not (DesignMaterial.Cloth or DesignMaterial.HeavyFabric);

    // Seat the webbing on each actual cut instead of running wires above the
    // highest occupied row. Each exposed panel has a route to a support,
    // including lone panels and interrupted vertical runs. No extra people.
    private void DrawPanelLines(int columns, int rows, Func<float,float,Vector2> project)
    {
        if (_drops.Length < columns) _drops = new int[columns];
        if (_tops.Length < columns) _tops = new int[columns];
        int begin = 0, bottom = -1, posts = 0, bays = 0;
        int lines = 0, cuts = 0, grips = 0, pins = 0, singles = 0;
        var shadow = new Color("211d1bd0");
        var web = new Color("857565b0");
        void Tape(Vector2 a,Vector2 b)
        {
            if (a.DistanceSquaredTo(b)<.04f) return;
            DrawLine(a,b,shadow,1.8f,true);
            DrawLine(a,b,web,.68f,true);
        }
        for (int c = 0; c <= columns; c++)
        {
            int first = rows, last = -1;
            if (c < columns)
            {
                for (int r = 0; r < rows; r++)
                {
                    if (!LoosePanel(r,c)) continue;
                    first = Math.Min(first, r);
                    last = r;
                }
                _tops[c] = first;
                _drops[c] = last;
            }
            if (last >= 0)
            {
                bottom = Math.Max(bottom,last);
                continue;
            }
            if (begin < c)
            {
                bool single = c == begin + 1 && _tops[begin] == _drops[begin];
                var previous = Vector2.Zero;
                var left = Vector2.Zero;
                var right = Vector2.Zero;
                for (int col = begin; col < c; col++)
                {
                    var eye = Vector2.Zero;
                    var tail = Vector2.Zero;
                    for (int r = _tops[col]; r <= _drops[col]; r++)
                    {
                        if (!LoosePanel(r,col)) continue;
                        var stock = _material?.Invoke(r,col);
                        var start = Pin(r,col,columns,rows,.5f,.14f,stock,false,Air,Raise(r,col,stock,false),project);
                        var end = Pin(r,col,columns,rows,.5f,1,stock,false,Air,1,project);
                        if (r == _tops[col]) eye = start;
                        else Tape(tail,start);
                        Tape(start,end);
                        pins++;
                        tail = end;
                    }
                    if (col > begin) Tape(previous,eye);
                    previous = eye;
                    if (col == begin || col == c-1)
                    {
                        var basePoint = PanelUpright(col,rows,columns,eye,project);
                        if (col == begin) left = basePoint;
                        else right = basePoint;
                        if (single) singles++;
                        else posts++;
                    }
                }
                if (!single) bays++;
                if (ContinuousCards(begin,c,bottom,rows))
                {
                    grips += BraceCards(begin,c,bottom,rows,columns,left,right,project);
                    lines++;
                    cuts += c-begin;
                }
            }
            begin = c+1;
            bottom = -1;
        }
        PanelPins(pins, singles);
        StampPanelFrame(bays,posts,lines,cuts,grips);
    }

    private void DrawPanelClip(Vector2[] corners, DesignMaterial? material, int row, int col,
        int columns, int rows, float wind, float raised, Func<float,float,Vector2> project)
    {
        float width = corners[0].DistanceTo(corners[1]);
        if (width < 17) return;
        float radius = Math.Clamp(width*.013f,.66f,1.8f);
        // A pressed staple at the crease, attached to the moving surface.
        var seam = Pin(row,col,columns,rows,.5f,.045f,material,false,wind,raised,project);
        var along = (corners[1]-corners[0]).Normalized() * radius * 2;
        DrawLine(seam-along,seam+along,new Color("332e2880"),radius*1.4f,true);
        DrawLine(seam-along,seam+along,new Color("e6d9bb96"),radius*.6f,true);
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
