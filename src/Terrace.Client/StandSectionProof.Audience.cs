using System;
using Godot;
using Terrace.Core;
using Terrace.Application;
using Terrace.Simulation;

public partial class StandSectionProof
{
    private Texture2D _cutouts;
    private int _cutoutCount;
    private ulong _seenPoses;
    private int _visiblePoses = -1;
    private Color _endColour;
    private EndAtmosphere? _audience;
    private int _seasonMonth;
    private bool _visitorSide;

    // An unprofiled ground gets a consistent architectural study for every
    // ticket and camera. This has no authority over the venue or its capacity.
    internal static Sightline IllustrativeView(Guid? venue, string ground)
    {
        uint code = 2166136261;
        foreach (var c in venue?.ToString("N") ?? ground ?? string.Empty)
            code = unchecked((code ^ c) * 16777619u);
        return Venues[(int)(code % (uint)Venues.Length)];
    }

    internal const int FixtureLight = 6;

    internal void ApplyLight(int choice, StandConditions match, StandMoment phase)
    {
        bool automatic = choice == FixtureLight;
        SetMeta("fixture_light", automatic);
        SetMeta("fixture_sky", match.Sky.ToString());
        SetMeta("fixture_hour", match.KickoffHour);
        SetMeta("fixture_id", match.Fixture.Value.ToString("N"));
        var light = match.At(phase);
        SetMeta("fixture_daylight", light.ToString());
        if (!automatic) { StudyLight(choice); return; }
        // A wet night needs both the rain layer and working floodlights.
        int sky = match.Sky switch
        {
            StandSky.Rain => 2, StandSky.Cloud => 3,
            _ when light == StandLight.Dusk => 1,
            _ when light == StandLight.Lamps => 5,
            _ => 0
        };
        PaintSky(sky, light == StandLight.Lamps);
    }

    internal void StudyLight(int light) => PaintSky(light, light == 5);

    private void PaintSky(int light, bool lamps)
    {
        _weather = Math.Clamp(light, 0, 5);
        _night = lamps;
        SetMeta("weather_study", _weather);
        SetMeta("night", _night);
        QueueRedraw();
    }
    private string _illustrationLabel;
    internal void MatchEnvironment(EndAtmosphere audience, int month, string illustration, bool visitors = false)
    {
        _audience = audience;
        _seasonMonth = month;
        _visitorSide = visitors;
        SetMeta("visiting_view",visitors);
        SetMeta("known_partner_holders", audience.PartnerHolders ?? -1);
        _illustrationLabel = illustration;
        SetMeta("crowd_is_illustrative", true);
        SetMeta("event_seed", audience.Seed);
        SetMeta("known_group", audience.GroupPresent ?? -1);
        SetMeta("known_holders", audience.Holders ?? -1);
        SetMeta("known_partner_holders", audience.PartnerHolders ?? -1);
        QueueRedraw();
    }

    // Source bounds are deliberately not uniform. Scarves extend over the cell boundary.
    private static readonly int[] StartX = { 34,282,507,787,1049,1291, 13,277,556,773,1056,1284 };
    private static readonly int[] Width = { 211,213,268,219,206,222, 243,220,161,245,206,251 };
    private static readonly int[] Crown = { 486,430,438,464,453,460, 466,460,492,454,465,435 };
    private static readonly int[] Winter = { 4,0,9,10,3,5,7,1,6,2 };
    private static readonly int[] Summer = { 0,4,8,3,11,9,6,2,7,5 };
    private static readonly int[] Mild = { 12,13,14,15,16,17,18,19,4,8,3,0,9,7,5,1,2,6,11,10,23,24,22 };
    private static readonly int[] Cold = { 20,21,22,23,24,25,26,27,0,9,10,3,5,7,1,6,2,4,11,17,18 };
    private static readonly int[] Quiet = { 20,21,23,25,27,0,3,4,8,9,10,12,15,18 };
    private static readonly int[] Support = { 2,11,1,17,19,22,24,26,28,30 };
    private static readonly int[] HeadHeight = {
        338,333,342,340,336,342,340,304, 332,329,275,332,332,330,334,335,
        256,255,255,254,319,295,340,340 };
    private int[] Season => _seasonMonth is >= 5 and <= 9 && _weather != 4
        ? (_cutoutCount > 12 ? Mild : Summer)
        : (_cutoutCount > 12 ? Cold : Winter);

    // Three alternating rows cover the widest bank including both side blocks.
    // This scratch space is cleared between banks, never per spectator.
    private const int BankWidth = 128;
    private readonly ulong[] _rankPoses = new ulong[BankWidth * 3];
    private void StartRow(int row, bool first = false)
    {
        if (row == 0 || first) Array.Clear(_rankPoses);
        else Array.Clear(_rankPoses,(row % 3)*BankWidth, BankWidth);
    }

    private ulong Nearby(int row, int seat)
    {
        int site = (row % 3)*BankWidth + seat + 4;
        int behind = ((row+2) % 3)*BankWidth + seat + 4;
        int high = ((row+1) % 3)*BankWidth + seat + 4;
        return _rankPoses[site-1] | _rankPoses[site-2] | _rankPoses[site-3] | _rankPoses[site-4] |
            _rankPoses[behind-2] | _rankPoses[behind-1] | _rankPoses[behind] | _rankPoses[behind+1] | _rankPoses[behind+2] |
            _rankPoses[high-1] | _rankPoses[high] | _rankPoses[high+1];
    }

    private int Remember(int row, int seat, int pose)
    {
        _rankPoses[(row % 3)*BankWidth + seat + 4] = 1UL << pose;
        return pose;
    }

    // Avoid runs of adjacent cells from the contact sheet when several
    // neighbours have already taken the preferred pose. Each place has
    // its own stable alternatives, independent of the current occupancy.
    private static int ChooseFigure(int[] palette, uint choice, ulong occupied)
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            int pose = palette[choice % (uint)palette.Length];
            if ((occupied & (1UL << pose)) == 0) return pose;
            choice = unchecked(choice * 1664525u + 1013904223u);
        }
        return EndAtmosphere.SelectPose(palette, choice, occupied);
    }

    private int _streetCount, _lastStreetCount = -1;

    // Choose the garment after reserving the silhouette. Changing the lens,
    // chant or light must not reroll the coat or fool the spacing check.
    private static int Dressed(int pose, uint choice, bool member = false)
    {
        if (pose < 12 || ((choice >> 12) & 7) >= (member ? 2 : 5)) return pose;
        int slot = Array.IndexOf(StreetPoses, pose);
        return slot < 0 ? pose : 36 + slot;
    }

    private void Spectator(Vector2 feet,float scale,int pose,float shade,bool mirror=false)
    {
        int garment = pose - 36;
        if (garment >= 0)
        {
            pose = StreetPoses[garment];
            _streetCount++;
        }
        _seenPoses |= 1UL << pose;
        Rect2 uv;
        float ratio, sole;
        if (pose < 12)
        {
            ratio = scale / Crown[pose];
            uv = new Rect2(StartX[pose], pose < 6 ? 1 : 513, Width[pose], 506);
            sole = 499;
        }
        else
        {
            int cell = pose - 12, row = cell / 8;
            ratio = scale / HeadHeight[cell];
            int x = cell % 8 * 192;
            if (cell == 1) x += 12;
            uv = new Rect2(x, 1024 + (row == 0 ? 0 : row == 1 ? 349 : 697),
                cell == 0 ? 201 : cell == 1 ? 180 : 192, row == 0 ? 349 : row == 1 ? 348 : 327);
            if (garment >= 0) uv = new Rect2(garment * 192, StreetRow, 192, uv.Size.Y);
            sole = row == 0 ? 347 : row == 1 ? 344 : 324;
        }
        var dst = new Rect2(feet.X-uv.Size.X*ratio*.5f,feet.Y-sole*ratio,uv.Size.X*ratio,uv.Size.Y*ratio);
        if (mirror) dst.Size = new Vector2(-dst.Size.X,dst.Size.Y);
        var light = _night || _weather==4 ? new Color(.82f,.86f,.96f) : new Color(1,.98f,.95f);
        DrawTextureRectRegion(_cutouts,dst,uv,light.Darkened(Math.Clamp(shade,0,.78f)));
    }

    // Coordinates in the six source plates. Test against the aisle at the
    // current tread rather than leaving a vertical cut through a raked stair.
    private bool OpenTread(float x, float depth)
    {
        float s = Mathf.Lerp(_view.LeftTop, _view.LeftBottom, depth);
        float e = Mathf.Lerp(_view.RightTop, _view.RightBottom, depth);
        float d = MathF.Abs(Mathf.Lerp(s,e,x) - .5f);
        float t = Mathf.Clamp(depth,0,1);
        return _view.Key switch
        {
            "compact-english" => d < .24f + t * .035f || d > .285f + t * .035f,
            "balkan-terrace" => d < .26f + t * .056f,
            "modern-arena" => depth > -.035f && d > .014f && d < .404f &&
                MathF.Abs(d - (.19f + .055f*t)) > .014f && MathF.Abs(d - (.35f + .08f*t)) > .014f,
            "eastern-europe" => depth > -.055f && MathF.Abs(d - (.161f + t * .04f)) > .016f &&
                (d < .245f || depth > .69f && d < .35f),
            "italian-curved" => depth > -.021f && d > .011f && d < .395f - t * .055f &&
                MathF.Abs(d - (.157f - .034f*t)) > .012f && MathF.Abs(d - (.311f - .061f*t)) > .012f,
            _ => depth > -.05f && d > .011f && d < .326f + .033f*t &&
                MathF.Abs(d - (.173f + t * .054f)) > .012f
        };
    }

    private void PaintGallery(Func<float,float,Vector2> project, EndAtmosphere house, float density, ref int painted)
    {
        if (!_wide) return;
        // Only these plates contain a separate, visible upper ring. Keep the
        // access tunnels, advertising boards and roof out of the seat bands.
        var (top, bottom, span, rows, seats) = _view.Key switch
        {
            "modern-arena" => (.327f,.427f,.351f,8,105),
            "italian-curved" => (.371f,.487f,.364f,8,98),
            "south-american" => (.196f,.337f,.30f,10,89),
            _ => (0f,0f,0f,0,0)
        };
        var array = Season;
        for (int r = 0; r < rows; r++)
        {
            StartRow(r);
            float t = (r+.5f)/rows;
            float depth = (Mathf.Lerp(top,bottom,t) - _view.Top) / (_view.Bottom - _view.Top);
            float left = Mathf.Lerp(_view.LeftTop,_view.LeftBottom,depth);
            float width = Mathf.Lerp(_view.RightTop,_view.RightBottom,depth) - left;
            if (width <= .04f) continue;
            float pitch = project(0,depth).DistanceTo(project(1,depth)) / width * 2 * span / seats;
            for (int c = 0; c < seats; c++)
            {
                uint bits = house.Site(r+70,c);
                float offset = (2 * (c+.29f+(bits&31)/85f)/seats-1)*span*(.94f + t*.06f);
                float gap = Math.Abs(offset);
                if (gap < .018f || Math.Abs(gap - .16f)<.021f || Math.Abs(gap - .31f)<.017f) continue;
                float arch = _view.Sag * (1f - 4*offset*offset);
                float y = depth + arch / (_view.Bottom - _view.Top);
                // The lower deck curve cannot be extrapolated past the facade.
                float x = (.5f+offset-left)/width;
                var feet = project(x,depth);
                if (_view.Sag != 0)
                    feet.Y = project(0,y).Y;
                var pose = Remember(r,c,ChooseFigure(array,bits,Nearby(r,c)));
                if (!house.Occupied(r+70,c,EndAtmosphere.BankDensity(density*.77f,(float)c/seats,t))) continue;
                if (feet.Y < 0 || feet.Y > Size.Y || feet.X < 0 || feet.X > Size.X) continue;
                Spectator(feet,pitch * (1.47f + t * .32f + (bits>>16&15)*.024f), Dressed(pose,bits),
                    .38f+.1f*(1-t), (bits&128)!=0);
                painted++;
            }
        }
    }

    private float _nearTreadHeight;

    private (int Rows, int Seats, float Rise, int Aisle, float Edge) PublicCourses() => _view?.Key switch
    {
        "compact-english" => (10,38,.22f, 9,.02f),
        "balkan-terrace" => (11,46,.18f,12,.02f),
        "italian-curved" => (12,60,.23f,15,.01f),
        "modern-arena" => (15,58,.21f,19,.02f),
        "eastern-europe" => (13,48,.19f,16,.03f),
        _ => (14,52,.16f,13,.01f)
    };

    private static float PublicDepth(float t, float rise, bool share) => share
        ? (DeckDepth(t)+.53f*DeckPitch(t))*1.38f-.22f
        : -rise + t * (1.17f + rise) - .18f * t * (1 - t);

    private float SocketTread(float start)
    {
        var layout = PublicCourses();
        bool share = _people > 16;
        int rows = share ? DeckRows : layout.Rows;
        for (int i = 0; i < rows; i++)
        {
            float depth = PublicDepth((i+.5f)/rows, layout.Rise, share);
            if (depth >= start + .11f) return depth;
        }
        return 1.16f;
    }

    // Match the near group to a row of individual places. A sparse party
    // should not leave a rectangular hole across several public courses.
    private bool FrontPlaceReserved(Vector2 feet, float height, Func<float,float,Vector2> project)
    {
        float scale = FrontRowScale(_people);
        for (int back = 0; back * 8 < _people; back++)
        {
            int inRow = Math.Min(8, _people - back * 8);
            var centre = project(.5f, .986f - .15f * back);
            float span = (inRow - 1) * scale * (_people <= 4 ? .61f : .53f);
            if (Math.Abs(centre.Y - feet.Y) < .24f * (height + scale)
                && Math.Abs(centre.X - feet.X) < span * .5f + .20f * (height + scale))
                return true;
        }
        return false;
    }

    private float FrontRowScale(int count)
    {
        float scale = Math.Min(Size.Y * (count <= 4 ? .423f : count <= 8 ? .344f : .308f),
            Size.X * .80f / (Math.Min(8, count) * .65f));
        return _nearTreadHeight > 0 ? Math.Min(scale, _nearTreadHeight * 1.24f) : scale;
    }

    private int _lastBystanders = -1;

    // In a sparse rehearsal, the ordinary spectators gravitate towards the
    // display. Only move someone already queued for this tread. Keep their pose,
    // height, clothing, shade and place in the depth order. Never recruit them.
    private int GatherByPanels(Func<float,float,Vector2> project,int queued,float depth,float height,Span<bool> filled)
    {
        Span<bool> settled = stackalloc bool[queued];
        settled.Clear();
        int moved=0;
        for (int k=0;k<_hem.Count;k++)
        {
            if (filled[k]) continue;
            // Reserve the two flanks first. A cluster at one edge can
            // spread across the same row without cloning people.
            var edge = _hem[k%2==0 ? _hem.Count-1-k/2 : k/2];
            if (_element?.Invoke(edge.Row,edge.Col)!=DesignElementKind.Cards) continue;
            float hem = (edge.Row+1f)/_pattern.Count-_rigClearance;
            if (depth<=hem) continue;
            float x = (edge.Left+edge.Right)*.5f;
            if (!OpenTread(x,depth)) continue;
            var target = project(x,depth);
            float drop = (target.Y-project(x,hem).Y)/height;
            if (drop is < .92f or > 1.65f || target.X<height*.25f || target.X>Size.X-height*.25f ||
                target.Y>Size.Y || HolderStandingAt(target,height)) continue;

            int nearest=-1;
            float start = project(0,depth).X, span = project(1,depth).X-start;
            float distance=height*7f;
            for (int j=0;j<queued;j++)
            {
                ref readonly var person = ref _rowFigures[j];
                float gap=MathF.Abs(person.Feet.X-target.X);
                if (gap<height*.48f) { settled[j]=true; filled[k]=true; nearest=-1; break; }
                if (settled[j] || gap>=distance || person.Pose is 34 or 35 or 43) continue;
                // Do not move an ordinary spectator across a gangway.
                float source = (person.Feet.X-start)/Math.Max(1f,span);
                bool sameBlock=true;
                for(int p=1;p<12;p++)
                    if (!OpenTread(Mathf.Lerp(x,source,p/12f),depth)) { sameBlock=false; break; }
                if (!sameBlock) continue;
                nearest=j;
                distance=gap;
            }
            if (nearest<0) continue;
            filled[k]=true;
            settled[nearest]=true;
            _rowFigures[nearest].Feet=target;
            moved++;
        }
        return moved;
    }

    // These are drawn locations within a photographic bank, not numbered seats.
    // Upper rings and side blocks have separate masks so the image never fills the
    // entrances, roof or fences. The visitor overlay is on the locator only.
    private void PaintPublic(Func<float,float,Vector2> project, int groupFront)
    {
        _nearTreadHeight = 0;
        if (_audience is not { } publicView || _view == null || _cutouts == null) return;
        float density = PublicDensity(publicView, IsResult ? EndPhase.Match : EndPhase.Arrival);
        if (_replayTime >= 0)
        {
            float t = (float)_replayTime;
            density = Mathf.Lerp(PublicDensity(publicView, EndPhase.Arrival),density,Mathf.SmoothStep(0,.92f,t));
            density = Mathf.Lerp(density,PublicDensity(publicView, EndPhase.Departure),Mathf.SmoothStep(2.98f,3.48f,t));
        }
        var (rows, seats, rise, aisle, edge) = PublicCourses();
        bool front = SmallGroup && !_wide && _lens == 0;
        bool share = _people > 16;
        if (share) (rows,seats) = (DeckRows,SeatsPerRow);
        var array = Season;
        bool seated = _cutoutCount > 12 && _view.Key is "modern-arena" or "italian-curved" or "eastern-europe";
        // Pixels per head can fall below one at the wide lens. Cull outside the crop.
        int painted = 0, bystanders = 0;
        int marked=0;
        float ordinaryRow=-1;
        bool reserve=IsResult && !_closed && _paidSpot!=0;
        bool gather = ObservePrint!=null && !IsResult && _people is > 0 and <= 8 && _gripCount>0 &&
            _hem.Count>1 && _publicFraction is > 0f and < .45f;
        Span<bool> filled = stackalloc bool[gather ? _hem.Count : 0];
        filled.Clear();
        var bounds = Size;
        PaintGallery(project,publicView,density,ref painted);
        float course = (1.17f + rise) / rows;
        for (int r = 0; r < rows; ++r)
        {
            StartRow(r);
            float t = (r+.5f)/rows;
            float depth = PublicDepth(t,rise,share);
            float advance = share ? DeckPitch(t)*1.38f : course*(.86f+.28f*t);
            float rowPitch = project(.5f,depth).DistanceTo(project(.5f,depth + advance));
            float step = project(0,depth).DistanceTo(project(1,depth))/seats;
            float height = share ? Math.Max(3,Math.Min(step*1.13f*2.42f,rowPitch*2.23f))
                : Math.Max(3,Math.Min(step*2.80f,rowPitch*2.54f)*(.92f+.13f*t));
            if (depth <= 1.04f) _nearTreadHeight = height;
            int queued = 0;
            for (int c = -seats/2; c < seats + seats/2; ++c)
            {
                if ((c < 0 || c >= seats) && (c + seats*2)%aisle == 0) continue;
                int seat = c + 2 * seats;
                uint bits = publicView.Site(r, seat);
                float variation = (bits>>10 & 255)/255f;
                // Offset short clusters as a unit. Independent half-seat
                // jitter used to place two neighbours on the same tread.
                float cluster = (publicView.Site(r,seat / 4,12) & 255) / 255f;
                float x = (c+.23f+(r % 2)*.23f+variation*.19f+cluster*.12f)/seats;
                // Keep the reservation clear. No count is added to the match record.
                if (!front && !share && _people>_gripCount && depth>.80f && Math.Abs(x-.5f) < .012f * _people) continue;
                if (share)
                {
                    if (c >= 0 && c < seats && TicketRank(r,c,groupFront,16,_people<=96)<_people) continue;
                    x = .5f + (DeckSlot(c)-.5f)*1.13f + (variation-.5f)*.35f/seats;
                }
                if (_view.Key is "balkan-terrace" or "compact-english" && (x is > -.11f and < .01f || x is > .99f and < 1.12f)) continue;
                float limit = _view.Key switch { "balkan-terrace" => .18f, "compact-english" => .30f, _ => .51f };
                if (x < -limit+edge || x > 1+limit-edge) continue;
                if (!OpenTread(x,depth)) continue;
                var feet = project(x,depth);
                // Choose identity before occupancy and visibility. A neighbour
                // standing or sitting must never change this person's clothes.
                int slot = c + seats/2;
                ulong adjacent = Nearby(r,slot);
                int pose = ChooseFigure(array,publicView.Site(r,seat,6),adjacent);
                if (seated && (bits & 7) < (IsResult ? 1 : 3))
                {
                    int rest = 34 + (int)(bits >> 8 & 1);
                    if ((adjacent & (1UL << rest)) == 0) pose = rest;
                }
                Remember(r,slot,pose);
                // Resolve one ordinary place outside the group blocks.
                // Keep its pose and neighbours stable, including a no-show.
                bool paid=reserve && marked==0 && x is >.27f and <.72f && (_section switch
                {
                    HomeSection.Gallery => t is >=.08f and <.46f,
                    HomeSection.Public => t is >=.46f and <.76f,
                    HomeSection.Level => t>=.76f,
                    _ => t>=.62f
                });
                if (!paid && !publicView.Occupied(r, seat, EndAtmosphere.BankDensity(density,(c+.5f)/seats,t))) continue;
                if (feet.X < -height || feet.X>bounds.X+height || feet.Y < -1 || feet.Y>bounds.Y+height) continue;
                if (front && depth > .5f && FrontPlaceReserved(feet, height, project)) continue;
                if (_gripCount > 0 && HolderStandingAt(feet,height)) continue;
                if(paid)
                {
                    marked=_paidSpot;
                    ordinaryRow=t;
                    if(marked<0) continue;
                }
                float length = height*(.87f+.22f*((bits >> 18 & 255)/255f));
                // Let a response travel away from the core in small cohorts.
                // Seated spectators stay on their tread. A loss quietens the
                // bank without replacing spectators with other identities.
                float delay = 1.9f*Math.Abs(x-.5f) + .66f*(1-t) + .55f*variation;
                float mood = CueReaction(delay);
                feet.Y -= length * .045f * ((bits>>26 & 7)/7f);
                if (_mood != Mood.Ordinary && mood < 0 && pose < 34)
                    length *= 1 + .05f*mood*variation;
                if (pose < 34 && mood > 0 && (bits & 3) != 0)
                    feet.Y -= length * .105f * Math.Max(0, mood-.38f);
                // Use the same contact shadows and back-to-front ordering as
                // the booked party. A bank may include both adjacent wings.
                _rowFigures[queued++] = (feet,length,Dressed(pose,bits),.20f+.27f*(1-t)+.14f*variation,(bits&0x80000000u)!=0);
                if (queued == _rowFigures.Length) { PaintRank(queued); queued = 0; }
                if(!paid) ++painted;
            }
            if (gather && queued>0) bystanders+=GatherByPanels(project,queued,depth,height,filled);
            if (queued != 0) PaintRank(queued);
        }
        if (_lastBystanders!=bystanders) SetMeta("panel_bystanders",_lastBystanders=bystanders);
        if (_lastOrdinaryRow!=ordinaryRow) SetMeta("ordinary_row",_lastOrdinaryRow=ordinaryRow);
        if (_lastPaidSpot!=marked) SetMeta("ordinary_place",_lastPaidSpot=marked);
        if (_backgroundCount != painted) SetMeta("background_marks",_backgroundCount=painted);
    }

    private int _backgroundCount = -1;
    private int _paidSpot, _lastPaidSpot=-2;
    private HomeSection? _section;
    private float _lastOrdinaryRow=-2;
    internal void MatchGate(Terrace.Simulation.StandGate? gate)
    {
        // Only a used or retained ticket holds a place on this plate. A
        // returned ticket releases it. Group stamps already have a figure.
        _paidSpot=gate is {Independent:>0} ? 1 : gate is {Unused:>0} ? -1 : 0;
        _section=gate?.IndividualSection;
        SetMeta("ordinary_section",_section?.ToString() ?? "");
        SetMeta("known_group",gate?.Group ?? -1);
        SetMeta("known_entries",gate?.KnownEntries ?? -1);
        SetMeta("known_independent",gate?.Independent ?? -1);
        SetMeta("known_abstentions",gate?.Protest ?? -1);
        SetMeta("known_pledged",gate?.Signatures ?? -1);
        QueueRedraw();
    }
    private void PrepareEnd()
    {
        if (_view == null) return;
        if (_cutouts == null || _endColour != ClubInk)
        {
            _cutouts = EndPrint(ClubInk);
            _endColour = ClubInk;
            TextureFilter = TextureFilterEnum.LinearWithMipmaps;
            _cutoutCount = _cutouts == null ? 0 : _cutouts.GetHeight() > 1024 ? 36 : 12;
            SetMeta("cutout_count",_cutoutCount);
        }
    }
}
