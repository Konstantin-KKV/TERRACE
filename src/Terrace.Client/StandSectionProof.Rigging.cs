using System;
using Godot;
using Terrace.Core;

public partial class StandSectionProof
{
    private int[] _drops = Array.Empty<int>();

    // A row of card or paper drops shares a tension line. Use its highest
    // occupied course for the entire run, including irregular shaped cuts.
    private void DrawPanelLines(int columns, int rows, Func<float,float,Vector2> project)
    {
        if (_drops.Length < columns) _drops = new int[columns];
        int begin = 0, top = rows;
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
                DrawTie(previous, project((begin-.15f)/columns, (top-.52f)/rows));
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
                DrawTie(previous,project((c+.15f)/columns, (top-.52f)/rows));
            }
            begin = c+1;
            top = rows;
        }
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

    private bool HeldPole(int row, int col)
    {
        for (int i = 0; i < _gripCount; i++)
            if (_grips[i].Pole && _grips[i].Engaged && _supports[i].Row == row && _supports[i].Col == col)
                return true;
        return false;
    }

    private void DrawSocket(Vector2 top, Vector2 pivot, float radius, float rail)
    {
        var axis = (pivot-top).Normalized();
        float length = Math.Min(top.DistanceTo(pivot)*.92f, Math.Max(0,rail-pivot.Y));
        var foot = pivot + axis*length;
        if (length < 1) return;
        DrawLine(pivot,foot,new Color("2c2017"),radius*2,true);
        DrawLine(pivot,foot,new Color("c4ae85"),radius,true);
        var half = Vector2.Right * (radius*3f);
        DrawLine(foot-half,foot+half,new Color("191b1d"),radius*2.4f,true);
        DrawLine(foot-half,foot+half,new Color("8c8a83"),radius,true);
        DrawLine(foot-axis*radius*3,foot,new Color("413a35"),radius*2.2f,true);
    }
}
