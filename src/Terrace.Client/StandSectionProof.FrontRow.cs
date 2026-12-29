using System;
using Godot;

public partial class StandSectionProof
{
    // Fractions of the unscaled photograph. Use an uninterrupted bay next
    // to the centre stairs where the pitch axis is itself an access route.
    // These are illustrative positions. They cannot allocate ticket stock.
    private readonly record struct Landing(float Centre, float Width, float Height);
    private Landing FrontBay => _view.Key switch
    {
        "compact-english" => new(.502f,.400f,.040f),
        "modern-arena"    => new(.437f,.090f,.030f),
        "eastern-europe"  => new(.502f,.260f,.038f),
        "balkan-terrace"  => new(.468f,.414f,.047f),
        "italian-curved"  => new(.441f,.087f,.026f),
        "south-american"  => new(.440f,.087f,.034f),
        _ => throw new InvalidOperationException("No surveyed front bay.")
    };

    private readonly Vector2[] _frontFeet = new Vector2[16];
    private Vector2[] _frontSites = Array.Empty<Vector2>();
    private float _frontScale, _frontWidth;

    // TicketRank alternates left and right from the middle. Reproject the
    // exact same sites for the wide, end and section cameras. Store the
    // plate coordinates once per formation for the native geometry checks.
    private void PlaceFrontRow(Func<float,float,Vector2> project)
    {
        int count = SmallGroup && _view != null ? _people : 0;
        bool changed = _frontSites.Length != count;
        if (changed) _frontSites = new Vector2[count];
        float pixels = 0;
        // The cloth remains on the physical barrier even when performers
        // are holding a sheet higher up or a large party fills several rows.
        // Seat() extrapolates the printed deck and can reach the pitch.
        if (_view != null && (count > 0 || GroupBanner && _people > 0))
        {
            var bay = FrontBay;
            const float edge = .966f;
            float left = Mathf.Lerp(_view.LeftTop,_view.LeftBottom,edge);
            float width = Mathf.Lerp(_view.RightTop,_view.RightBottom,edge) - left;
            _railCentre = project((bay.Centre-left)/width,edge);
            pixels = (project(1,edge).X-project(0,edge).X) / width;
            _frontScale = bay.Height * pixels;
            _frontWidth = bay.Width * pixels;
        }
        if (count > 0)
        {
            var bay = FrontBay;
            float spacing = count <= 4 ? .61f : .53f;
            float height = Math.Min(bay.Height, bay.Width / (Math.Min(8,count)*spacing));
            _frontScale = pixels * height;
            float pitch = height*spacing;
            for (int first = 0; first < count; first += 8)
            {
                int row = Math.Min(8,count-first);
                float depth = first == 0 ? .966f : .734f;
                float left = Mathf.Lerp(_view.LeftTop,_view.LeftBottom,depth);
                float width = Mathf.Lerp(_view.RightTop,_view.RightBottom,depth) - left;
                for (int i = 0; i < row; i++)
                {
                    float offset = (i%2 == 0 ? -1 : 1) * (i/2+.5f) + (row%2)*.5f;
                    float x = bay.Centre + offset*pitch*(first == 0 ? 1f : .95f);
                    float u = (x-left)/width;
                    _frontFeet[first+i] = project(u,depth);
                    var site = new Vector2(x, Mathf.Lerp(_view.Top,_view.Bottom,depth) + _view.Sag*4*u*(1-u));
                    changed |= _frontSites[first+i] != site;
                    _frontSites[first+i] = site;
                }
            }
        }
        if (changed) SetMeta("front_sites",_frontSites);
    }

    private bool FrontPlaceReserved(Vector2 feet,float height)
    {
        // Keep the seat behind the passenger visible. Cull only bodies
        // close enough to compete for the same step or stand in front.
        float span = height + _frontScale;
        for (int i = 0; i < _frontSites.Length; i++)
        {
            var delta = feet - _frontFeet[i];
            if (Math.Abs(delta.Y) < .24f*span && Math.Abs(delta.X) < .22f*span) return true;
        }
        return false;
    }
}
