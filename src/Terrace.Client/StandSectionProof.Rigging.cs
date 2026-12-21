using System;
using Godot;
using Terrace.Core;

public partial class StandSectionProof
{
    private int[] _drops = Array.Empty<int>();
    private int _panelPosts = -1, _panelBays = -1;

    private void StampPanelFrame(int bays,int posts)
    {
        if (_panelPosts!=posts) SetMeta("panel_posts",_panelPosts=posts);
        if (_panelBays!=bays) SetMeta("panel_bays",_panelBays=bays);
    }

    // The top rope is tensioned between uprights. Work in the projection of
    // this particular stand, with the feet on a tread below the lowest card.
    // These are static fixtures. They never add a person or a hand to a grip.
    private void PanelUpright(float x, int column, int last, int rows, int columns, Vector2 eye,
        bool right, Func<float,float,Vector2> project)
    {
        int row = _drops[column];
        var material = _material?.Invoke(row,column);
        var corner = Pin(row,column,columns,rows,right ? 1 : 0,1,material,false,Air,1,project);
        var toe = project(x,Math.Min(1.09f+_rigClearance,(last+1f)/rows+.20f));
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
    }

    // A row of card or paper drops shares a tension line. Use its highest
    // occupied course for the entire run, including irregular shaped cuts.
    private void DrawPanelLines(int columns, int rows, Func<float,float,Vector2> project)
    {
        if (_drops.Length < columns) _drops = new int[columns];
        int begin = 0, top = rows, bottom = -1, posts = 0, bays = 0;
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
                if (framed)
                {
                    bays++;
                    posts+=2;
                    PanelUpright((begin-.10f)/columns,begin,bottom,rows,columns,previous,false,project);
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
                if (framed) PanelUpright((c+.10f)/columns,c-1,bottom,rows,columns,previous,true,project);
                else DrawTie(previous,project((c+.15f)/columns,(top-.52f)/rows));
            }
            begin = c+1;
            top = rows;
            bottom = -1;
        }
        StampPanelFrame(bays,posts);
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
