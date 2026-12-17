using System.Security.Cryptography;

namespace Terrace.Core;

/// <summary>Opening dates and movement rules. All matches use the campaign's normal fixture records.</summary>
public sealed partial record LeagueCalendar(int Code, Guid Lower, string TopName, string FeederName, int TopCount,
    int Split, int Down, int Up, DateOnly[] TopDates, DateOnly[] FeederDates)
{
    public const string Carmel = "terrace-carmel";
    public const string Mesaoria = "terrace-mesaoria";
    public const string LocalBus = "shared-bus";
    public const string BusFare = "Reserved bus seats";
    public const int BusSeats = 4;
    public const string CutRecord = "LeaguePoolDraw";
    public const string MoveRecord = "LeagueDivisionChanges";
    private const int Epoch = 2026;
    private static int Games(int count) => count * (count - 1);
    private bool CalendarYear => Code == 3 || VarzeaPlayoff;
    private bool AnnualSplit => Code is 6 or 7 or 9 or 10 or 14;
    public bool DualPools => Code==14;
    public bool FeederPools(LeagueSeason season) => DualPools && season.CompetitionId==Second;
    public int PoolSize(LeagueSeason season) => FeederPools(season) ? 8 : Split;
    public int RegularGames(LeagueSeason season) => VarzeaPlayoff && (season.Id==Id(Epoch,true) || season.Id==Id(Epoch,false))
        ? Games(20)/2 : FeederPools(season) ? Games(16) : RegularGames();
    public bool IslandPools => Code==10;
    public bool CoachNetwork => IslandPools || DualPools || VarzeaPlayoff;
    public bool HalfCarry => Code==9;
    public int RegularRounds() => Cycles(true)*(TopCount-1);
    private static readonly CompetitionId Lana = new(new Guid("77000000-0000-0008-0009-000000000001"));
    private int Cycles(bool upper) => !upper ? 2 : Code is 4 or 8 ? 4 : Code is 6 or 7 or 9 ? 3 : 2;
    public int RegularGames() => Games(TopCount)*Cycles(true)/2;

    public bool UsesPools(LeagueSeason season) => FeederPools(season) || Split>0 && season.CompetitionId==Upper &&
        (AnnualSplit || season.Id==Id(Epoch,true));
    public bool AlreadyDrawn(LeagueSeason season) => UsesPools(season) && season.FixtureIds.Count>RegularGames(season);
    private DateOnly RoundDate(int year,int index) =>
        FirstRound(year,true).AddDays(TopDates[index].DayNumber-TopDates[0].DayNumber);
    public CompetitionId Upper => new(new Guid($"77000000-0000-0008-{Code:x4}-000000000001"));
    public CompetitionId Second => new(Lower);
    public bool Includes(CompetitionId id) => id == Upper || id == Second;

    internal void Check(CircuitRegister pack)
    {
        static bool Dates(DateOnly[]? days, int count) => days is { Length: > 0 } && days.Length == count
            && days[0] > new DateOnly(Epoch,7,1) && days[^1] < new DateOnly(Epoch+1,7,1)
            && days.SequenceEqual(days.Distinct().Order());
        if (pack.Regions.Count != 1 || (Code,pack.Key) is not
            ((1,"terrace-danube") or (2,"terrace-rhine") or (3,"terrace-berezina") or (4,"terrace-neretva") or (5,"terrace-ibai")
             or (6,"terrace-firth") or (7,"terrace-lough") or (8,"terrace-drini") or (9,"terrace-lana") or (10,"terrace-mesaoria") or (11,"terrace-turna") or (12,"terrace-vatra") or (13,"terrace-filigrana") or (14,"terrace-carmel") or (15,"terrace-varzea") or (16,"terrace-zellij"))
            || pack.Regions[0].Competition != Upper.Value || Lower == Guid.Empty || Second == Upper
            || string.IsNullOrWhiteSpace(TopName) || string.IsNullOrWhiteSpace(FeederName))
            throw new InvalidDataException("Invalid country calendar.");
        var feeder = pack.Regions[0].Memberships.Length - TopCount;
        var extra = HalfCarry || IslandPools || DualPools ? 10 : Split == 0 ? 0 : Math.Max(Split,TopCount-Split) - 1;
        if (TopCount is < 4 or > 32 || feeder is < 4 or > 32 || (TopCount | feeder | Split) % 2 != 0
            || (Split != 0 && (Split < 2 || Split > TopCount-2)) || Down < 1 || Up < 1 || Down > TopCount-Split
            || Up >= feeder || Up > Down || (Down-Up) % 2 != 0 || TopCount-Down+Up < 4
            || VarzeaPlayoff && (TopCount!=20 || feeder!=20 || Split!=0 || Up!=4 || Down!=4 ||
                !Dates(TopDates,19) || !Dates(FeederDates,19) ||
                TopDates[^1]!=new DateOnly(Epoch,12,6) || FeederDates[^1]!=new DateOnly(Epoch,11,14) ||
                TopDates.Any(day=>day.DayOfWeek!=DayOfWeek.Sunday) || FeederDates.Any(day=>day.DayOfWeek!=DayOfWeek.Saturday))
            || DualPools && (TopCount!=14 || feeder!=16 || Split!=6 || Up!=2 || Down!=2 ||
                TopDates is not {Length:36} || FeederDates is not {Length:37} ||
                TopDates[25].Year!=Epoch+1 || FeederDates[29].Year!=Epoch+1 || TopDates[25]>=FeederDates[29] ||
                TopDates[0].DayOfWeek!=DayOfWeek.Saturday || FeederDates[0]!=TopDates[0].AddDays(-1))
            || ItalianPlayoff && (TopCount!=20 || feeder!=20 || Split!=0 || Up!=3 || Down!=3 ||
                TopDates is not {Length:38} || FeederDates is not {Length:38} ||
                TopDates[^1].DayNumber-FeederDates[^1].DayNumber!=22)
            || CrossDivision && (TopCount!=16 || feeder!=16 || Split!=0 || Up!=2 || Down!=2 ||
                TopDates is not {Length:30} || FeederDates is not {Length:30} ||
                !TopDates.SequenceEqual(FeederDates) || TopDates[^1].Year!=Epoch+1)
            || TurnaPlayoff && (TopCount!=18 || feeder!=20 || Split!=0 || Up!=3 || Down!=3 ||
                TopDates is not {Length:34} || FeederDates is not {Length:38} ||
                TopDates[^1].DayNumber-FeederDates[^1].DayNumber!=15)
            || IslandPools && (TopCount!=14 || feeder!=6 || Split!=6 || Up!=3 || Down!=3 ||
                TopDates is not {Length:36} || TopDates[25].Year!=Epoch+1)
            || HalfCarry && (TopCount!=10 || feeder!=4 || Split!=6 || Up!=1 || Down!=1 ||
                TopDates is not {Length:37} || TopDates[26].Year!=Epoch+1)
            || Code is 6 or 7 && (TopCount!=12 || feeder!=4 || Split!=6 || Up!=1 || Down!=1 ||
                TopDates is not {Length:38} || TopDates[32].Year!=Epoch+1)
            || Code==5 && (TopCount!=12 || feeder!=4 || Split!=0 || Up!=2 || Down!=2 ||
                TopDates==null || FeederDates==null ||
                TopDates.Concat(FeederDates).Any(d=>d.DayOfWeek!=DayOfWeek.Sunday))
            || Code is 4 or 8 && (TopCount!=10 || Split!=0 || Up!=2 || Down!=2)
            || !VarzeaPlayoff && (!Dates(TopDates, Cycles(true) * (TopCount-1) + extra) ||
                !Dates(FeederDates, 2 * (feeder-1)+(DualPools ? 7 : 0))))
            throw new InvalidDataException("Invalid opening rounds or tier change.");
    }

    private SeasonId Id(int year, bool upper) =>
        new(new Guid($"8c000000-0000-{Code:x4}-{year:x4}-{(upper ? 1 : 2):x12}"));

    // A final dead heat for a boundary place is drawn once, without consuming campaign random numbers.
    // Equal title ranks still share the championship under the existing league policy.
    private static ClubId[] Places(LeagueSeason season, IEnumerable<Fixture> fixtures) =>
        OrderedPlaces(season,LeagueTable.Project(season, fixtures));

    private static ClubId[] OrderedPlaces(LeagueSeason season,IEnumerable<LeagueStandingRow> rows) =>
        rows.OrderBy(row => row.Position)
            .ThenBy(row => Convert.ToHexString(SHA256.HashData([.. season.Id.Value.ToByteArray(), .. row.ClubId.Value.ToByteArray()])),
                StringComparer.Ordinal).Select(row => row.ClubId).ToArray();

    // Before the last regular result there is no section membership, even
    // when a replay supplies a season whose fixture list already has the cut.
    public static int HalfCarryGames(LeagueSeason season)
    {
        if(season.CompetitionId!=Lana) return 0;
        var rules=CircuitRegister.For("terrace-lana").Schedule!;
        return rules.AlreadyDrawn(season) ? rules.RegularGames() : 0;
    }

    public static HashSet<ClubId>? TitlePool(LeagueSeason season, IEnumerable<Fixture> fixtures)
    {
        string? key=season.CompetitionId.Value switch
        {
            var id when id==new Guid("77000000-0000-0008-0001-000000000001")=>"terrace-danube",
            var id when id==new Guid("77000000-0000-0008-0006-000000000001")=>"terrace-firth",
            var id when id==new Guid("77000000-0000-0008-0007-000000000001")=>"terrace-lough",
            var id when id==new Guid("77000000-0000-0008-000a-000000000001")=>"terrace-mesaoria",
            var id when id==new Guid("77000000-0000-0008-000e-000000000001") ||
                id==new Guid("77000000-0000-0008-000e-000000000002")=>Carmel,
            var id when id==Lana.Value=>"terrace-lana",
            _=>null
        };
        if(key==null) return null;
        var rule=CircuitRegister.For(key).Schedule!;
        if(!rule.AlreadyDrawn(season)) return null;
        var opening=season with {FixtureIds=season.FixtureIds.Take(rule.RegularGames(season)).ToArray()};
        var ids=opening.FixtureIds.ToHashSet();
        var regular=fixtures.Where(f=>ids.Contains(f.Id) && f.Result!=null).ToArray();
        if(regular.Length!=ids.Count) return null;
        return Places(opening,regular).Take(rule.PoolSize(season)).ToHashSet();
    }

    private IEnumerable<Fixture> Draw(ClubId[] clubs, DateOnly[] days, int year, int stage, bool mirror)
    {
        var order = clubs.ToArray();
        int half = order.Length / 2;
        for (int r = 0; r < days.Length; r++)
        {
            for (int i = 0; i < half; i++)
            {
                var a = order[i];
                var b = order[^(i+1)];
                if ((i == 0 ? r % (order.Length-1) % 2 == 1 : i % 2 == 1) ^ (mirror && (r / (order.Length-1)) % 2 == 1))
                    (a,b) = (b,a);
                var id = new FixtureId(new Guid($"8d000000-{stage:x4}-{Code:x4}-{year:x4}-{(r*half+i):x12}"));
                yield return new Fixture(id,a,b,days[r]) { Provenance = DataProvenance.Simulated };
            }
            var last = order[^1];
            Array.Copy(order,1,order,2,order.Length-2);
            order[1] = last;
        }
    }

    public bool IsScheduledSeason(LeagueSeason season, DateOnly first) =>
        Includes(season.CompetitionId) && season.Id == Id(first.Year, season.CompetitionId == Upper)
        && first == FirstRound(first.Year, season.CompetitionId == Upper);

    public DateOnly FirstRound(int year, bool upper)
    {
        // Shift both divisions together. Otherwise Sunday and Saturday can shift by
        // different weeks and give the lower division too little time for the final.
        if ((TurnaPlayoff || ItalianPlayoff || DualPools) && !upper) return FirstRound(year,true).AddDays(FeederDates[0].DayNumber-TopDates[0].DayNumber);
        var anchor = (upper ? TopDates : FeederDates)[0];
        if(VarzeaPlayoff && year>Epoch) return VarzeaStart(year,upper);
        var start = CalendarYear && year > Epoch
            ? new DateOnly(year,upper ? 3 : 4,upper ? 20 : 2)
            : new DateOnly(year,anchor.Month,anchor.Day);
        return start.AddDays(((int)anchor.DayOfWeek - (int)start.DayOfWeek + 7) % 7);
    }

    private (LeagueSeason Season, Fixture[] Matches) Schedule(int year, ClubId[] clubs, bool upper)
    {
        var n = Cycles(upper)*(clubs.Length-1);
        var opening = upper ? TopDates : FeederDates;
        // Later seasons use authored dates, retaining a winter pause and home/away balance.
        DateOnly[] days;
        if (VarzeaPlayoff) days=year==Epoch ? opening : VarzeaDates(year,upper);
        else if (year == Epoch) days = opening[..n];
        else if (Code is 4 or 5 or 8 || AnnualSplit || TurnaPlayoff || CrossDivision || ItalianPlayoff)
        {
            // Keep authored Sunday gaps or midweek rounds and the winter break. Uniformly compressing
            // 36 rounds to Saturdays would create two games on one date.
            var start=FirstRound(year,upper);
            days=opening.Take(n).Select(d=>start.AddDays(d.DayNumber-opening[0].DayNumber)).ToArray();
        }
        else if (CalendarYear)
        {
            // The first short summer window starts after the campaign clock.
            // From the second year clubs play a full spring-to-autumn season.
            var start = FirstRound(year,upper);
            int weeks = (new DateOnly(year,11,30).DayNumber-start.DayNumber)/7;
            days = Enumerable.Range(0,n).Select(i=>start.AddDays(7*(i*weeks/(n-1)))).ToArray();
        }
        else
        {
            var start = FirstRound(year,upper);
            var end = new DateOnly(year+1,5,24);
            var autumn = new DateOnly(year,12,20).DayNumber - start.DayNumber;
            var weeks = (end.DayNumber - start.DayNumber) / 7 - 5;
            days = Enumerable.Range(0,n).Select(i =>
            {
                var day = i * weeks / (n-1) * 7;
                return start.AddDays(day > autumn ? day + 35 : day);
            }).ToArray();
        }
        var games = Draw(clubs,days,year,upper ? 1 : 2,true).ToArray();
        if(AnnualSplit && upper && (year-Epoch)%2==1)
            games=games.Select(Reverse).ToArray();
        var season = new LeagueSeason(Id(year,upper),upper ? Upper : Second,upper ? TopName : FeederName,
            CalendarYear ? FormattableString.Invariant($"{year}") : $"{year}/{(year+1)%100:00}",clubs,games.Select(f => f.Id).ToArray()) { Provenance = DataProvenance.Simulated };
        return (season,games);
    }

    private void Install(WorldState world, int year, ClubId[] top, ClubId[] feeder)
    {
        var first = Schedule(year,top,true);
        var second = Schedule(year,feeder,false);
        world.AddDivisionPair(first.Season,first.Matches,second.Season,second.Matches);
    }

    public void Open(WorldState world, CircuitRegister pack)
    {
        if (pack.Schedule != this || world.CurrentDate != pack.Epoch)
            throw new InvalidOperationException("The opening season must match the installed country.");
        var clubs = pack.Regions.Single().Memberships.Select(m => new ClubId(m.Club)).ToArray();
        Install(world,Epoch,clubs[..TopCount],clubs[TopCount..]);
    }

    private static Fixture Reverse(Fixture f) => f with {HomeClubId=f.AwayClubId,AwayClubId=f.HomeClubId};

    // Each group of six has 15 games. Aim for 19 home dates per club. When the
    // group collectively hosted too many or too few matches in rounds 1–33,
    // the arithmetic makes a few 18/20 seasons unavoidable. Among equally fair
    // allocations, keep as many two-home, two-away pairings as possible.
    private static Fixture[] BalanceSix(Fixture[] games,Fixture[] prior)
    {
        var clubs=games.Select(f=>f.HomeClubId).Concat(games.Select(f=>f.AwayClubId)).Distinct().ToArray();
        var home=clubs.Select(c=>prior.Count(f=>f.HomeClubId==c)).ToArray();
        var a=games.Select(f=>Array.IndexOf(clubs,f.HomeClubId)).ToArray();
        var b=games.Select(f=>Array.IndexOf(clubs,f.AwayClubId)).ToArray();
        var preferred=0;
        for(int i=0;i<games.Length;i++)
            if(prior.Count(f=>f.HomeClubId==games[i].HomeClubId && f.AwayClubId==games[i].AwayClubId)==2)
                preferred|=1<<i;
        int best=int.MaxValue,chosen=0;
        // A club that already has 17 home games needs two more. A club with 16
        // needs three. All balanced draws have two or three home games per club.
        var added=new int[6];
        void Search(int i,int mask,int reversals)
        {
            if(reversals>=best) return;
            if(i==games.Length)
            {
                var score=reversals;
                for(int j=0;j<6;j++)
                {
                    if(added[j]<2) return;
                    score+=16*Math.Abs(home[j]+added[j]-19);
                }
                if(score<best) (best,chosen)=(score,mask);
                return;
            }
            int bit=1<<i;
            for(int change=0;change<=1;change++)
            {
                bool flip=((preferred&bit)!=0)^(change!=0);
                int host=flip?b[i]:a[i];
                if(added[host]==3) continue;
                added[host]++;
                Search(i+1,flip?mask|bit:mask,reversals+change);
                added[host]--;
            }
        }
        Search(0,0,0);
        if(best==int.MaxValue) throw new InvalidDataException("A six-team section could not be balanced.");
        return games.Select((f,i)=>(chosen&(1<<i))==0 ? f : Reverse(f)).ToArray();
    }

    private Fixture[] Pools(LeagueSeason original,Fixture[] games,int year)
    {
        var order = Places(original,games);
        if(FeederPools(original))
        {
            // Promotion and lower sections freeze independently of the 14-team
            // division. Stages five and six keep both histories disjoint.
            var start=FirstRound(year,false);
            var remaining=FeederDates.Skip(30).Select(day=>
                start.AddDays(day.DayNumber-FeederDates[0].DayNumber)).ToArray();
            return Draw(order[..8],remaining,year,5,false).Concat(Draw(order[8..],remaining,year,6,false))
                .OrderBy(f=>f.Date).ToArray();
        }
        var days = TopDates.Skip(Cycles(true)*(TopCount-1))
            .Select(d=>FirstRound(year,true).AddDays(d.DayNumber-TopDates[0].DayNumber)).ToArray();
        Fixture[] Section(ClubId[] participants,int stage)
        {
            if(IslandPools || DualPools)
            {
                // All regular points count. Only the title section plays return
                // legs. Spread the lower seven rounds over the same date window.
                if(stage==3) return Draw(participants,days,year,stage,true).ToArray();
                var lower=new[]{0,1,3,4,6,7,9}.Select(n=>days[n]).ToArray();
                return Draw(participants,lower,year,stage,false).ToArray();
            }
            if(HalfCarry)
            {
                // Three meetings in the lower section, two in the upper. Give
                // the extra home leg below the line to the opposite host from
                // their third regular match so each pair has three homes.
                if(stage==3) return Draw(participants,days,year,stage,true).ToArray();
                var section=Draw(participants,days[..9],year,stage,true).ToArray();
                for(int i=12;i<section.Length;i++)
                {
                    var game=section[i];
                    var last=games.Last(f=>f.HomeClubId==game.HomeClubId && f.AwayClubId==game.AwayClubId ||
                        f.HomeClubId==game.AwayClubId && f.AwayClubId==game.HomeClubId);
                    if(last.HomeClubId==game.HomeClubId) section[i]=Reverse(game);
                }
                return section;
            }
            var draw=Draw(participants,days[..(participants.Length-1)],year,stage,false).ToArray();
            return AnnualSplit ? BalanceSix(draw,games) : draw;
        }
        return Section(order[..Split],3).Concat(Section(order[Split..],4)).OrderBy(f=>f.Date).ToArray();
    }

    public LeagueSeason? Cut(WorldState world, DateOnly on)
    {
        if(Split==0) return null;
        int year=AnnualSplit ? on.Year-1 : Epoch;
        if(year<Epoch) return null;
        bool lower=DualPools && on==FirstRound(year,false).AddDays(FeederDates[29].DayNumber-FeederDates[0].DayNumber);
        if(!lower && on!=RoundDate(year,Cycles(true)*(TopCount-1)-1)) return null;
        var season=world.Seasons.Single(s=>s.Id==Id(year,!lower));
        if(season.FixtureIds.Count!=RegularGames(season)) return null;
        var ids=season.FixtureIds.ToHashSet();
        var regular=world.Fixtures.Where(f=>ids.Contains(f.Id)).ToArray();
        if(regular.Length!=RegularGames(season) || regular.Any(f=>f.Result==null)) return null;
        return world.AddFinalPools(season,Pools(season,regular,year));
    }

    private (ClubId[] First, ClubId[] Second, ClubId[] Up, ClubId[] Down) Movement(
        LeagueSeason first, LeagueSeason second, IEnumerable<Fixture> games,ClubId? winner, DivisionChallenge? challenge)
    {
        var a = Places(first,games);
        var b = Places(second,games);
        if(TurnaPlayoff || ItalianPlayoff)
        {
            int boundary=ItalianPlayoff ? 8 : 7;
            if(winner is not { } promoted || !b[2..boundary].Contains(promoted))
                throw new InvalidDataException("No playoff winner for the third place.");
            b=[b[0],b[1],promoted,..b.Skip(2).Where(id=>id!=promoted)];
        }
        if(VarzeaPlayoff)
        {
            if(challenge is not {Seeded:true,Complete:true})
                throw new InvalidDataException("Missing Várzea promotion results.");
            ClubId[] promoted=[b[0],b[1],challenge.Third.Winner!.Value,challenge.Fourth.Winner!.Value];
            if(promoted.Distinct().Count()!=4 || promoted.Except(b[..6]).Any())
                throw new InvalidDataException("A club did not qualify for promotion.");
            return ([..a[..^4],..promoted],[..b.Except(promoted),..a[^4..]],promoted,a[^4..]);
        }
        if(CrossDivision)
        {
            if(challenge is not { Complete:true }) throw new InvalidDataException("Unresolved division challenge.");
            var changed=challenge.Ties.Where(t=>t.Changed).ToArray();
            ClubId[] rising=[..b[..Up],..changed.Select(t=>t.Challenger)];
            ClubId[] falling=[..a[^Down..],..changed.Select(t=>t.Incumbent)];
            return ([..a.Except(falling),..rising],[..b.Except(rising),..falling],rising,falling);
        }
        int down = first.Id == Id(Epoch,true) ? Down : Up;
        return ([..a[..^down],..b[..Up]],[..b[Up..],..a[^down..]],b[..Up],a[^down..]);
    }

    public (LeagueSeason First, LeagueSeason Second, ClubId[] Up, ClubId[] Down)? Next(WorldState world, DateOnly on)
    {
        var a = world.Seasons.Last(s => s.CompetitionId == Upper);
        var b = world.Seasons.Last(s => s.CompetitionId == Second);
        if (!a.IsComplete || !b.IsComplete || on.Year >= 9999) return null;
        if (CrossDivision ? on != b.CompletedOn?.AddDays(ReturnOffset) : a.CompletedOn != on && b.CompletedOn != on)
            return null;
        var promoted = ItalianPlayoff ? ItalianDraw(world,b)?.Winner : Playoff(world,b)?.Winner;
        var change = Movement(a,b,world.Fixtures,promoted,VarzeaPlayoff ? VarzeaDraw(world,b) : Challenge(world,a,b));
        if (CalendarYear && on.Year >= 9998) return null;
        Install(world,CalendarYear ? on.Year+1 : on.Year,change.First,change.Second);
        return (a,b,change.Up,change.Down);
    }

    internal void Validate(WorldState world, CircuitRegister pack)
    {
        var teams = pack.Regions.Single().Memberships.Select(m => new ClubId(m.Club)).ToArray();
        var top = teams[..TopCount];
        var lower = teams[TopCount..];
        var seasons = world.Seasons.Where(s => Includes(s.CompetitionId)).ToArray();
        var matches = world.Fixtures.ToDictionary(f => f.Id);
        var known = new HashSet<FixtureId>();
        var playoffGames=new HashSet<FixtureId>();
        int playoffDraws=0;
        // The movement record is also the evidence for later takeover hearings. A second
        // record with different relegated clubs must not pass merely because one matched.
        var evidence = world.History.Where(h => h.Type is MoveRecord or CutRecord or PlayoffRecord)
            .ToLookup(h => (h.Type, Season: h.RelatedEntityIds.FirstOrDefault()));
        if (seasons.Length < 2 || seasons.Length % 2 != 0)
            throw new InvalidDataException("Incomplete league pair.");
        for (int j = 0; j < seasons.Length; j += 2)
        {
            var year = Epoch + j / 2;
            if (year > world.CurrentDate.Year + (CalendarYear ? 1 : 0) || year > 9998) throw new InvalidDataException("Premature season.");
            var a = seasons[j];
            var b = seasons[j+1];
            var expected = Schedule(year,top,true);
            var feeder = Schedule(year,lower,false);
            var rounds = expected.Matches;
            if (UsesPools(expected.Season) && world.CurrentDate >= rounds[^1].Date)
            {
                var pools = Pools(expected.Season,rounds.Select(f => matches.GetValueOrDefault(f.Id)
                    ?? throw new InvalidDataException("Missing regular fixture.")).ToArray(),year);
                RequireEvent(CutRecord,rounds[^1].Date,[a.Id.Value,..pools.Select(f => f.Id.Value)]);
                rounds = [..rounds,..pools];
            }
            Verify(a,expected.Season,rounds);
            var lowerRounds=feeder.Matches;
            if(FeederPools(feeder.Season) && world.CurrentDate>=lowerRounds[^1].Date)
            {
                var pools=Pools(feeder.Season,lowerRounds.Select(f=>matches.GetValueOrDefault(f.Id)
                    ?? throw new InvalidDataException("Missing feeder fixture.")).ToArray(),year);
                RequireEvent(CutRecord,lowerRounds[^1].Date,[b.Id.Value,..pools.Select(f=>f.Id.Value)]);
                lowerRounds=[..lowerRounds,..pools];
            }
            Verify(b,feeder.Season,lowerRounds);
            var tie=Playoff(world,b);
            var challenge=VarzeaPlayoff ? VarzeaDraw(world,b) : Challenge(world,a,b);
            var italy=ItalianDraw(world,b);
            var draws=italy?.Rounds ?? tie?.Rounds ?? (challenge is null ? [] : new[]{challenge.Round});
            foreach(var round in draws)
            {
                playoffDraws++;
                foreach(var game in round.Games)
                    if(!playoffGames.Add(game.Id) || !matches.ContainsKey(game.Id))
                        throw new InvalidDataException("Missing or repeated playoff match.");
                RequireEvent(PlayoffRecord,round.DrawnOn,[round.Games[0].Id.Value,b.Id.Value,
                    ..round.Games.Skip(1).Select(f=>f.Id.Value)]);
            }
            if (a.IsComplete && b.IsComplete && year < 9998 && (!CrossDivision || challenge is {Complete:true}))
            {
                if (j+2 == seasons.Length) throw new InvalidDataException("Missing promotion round.");
                var next = Movement(a,b,a.FixtureIds.Concat(b.FixtureIds).Select(id => matches[id]),italy?.Winner ?? tie?.Winner,challenge);
                var date = a.CompletedOn > b.CompletedOn ? a.CompletedOn!.Value : b.CompletedOn!.Value;
                RequireEvent(MoveRecord,CrossDivision ? challenge!.Decision : date,[a.Id.Value,b.Id.Value,..next.Up.Concat(next.Down).Select(c=>c.Value)]);
                (top,lower) = (next.First,next.Second);
            }
            else if (j+2 != seasons.Length) throw new InvalidDataException("Unfinished season has a successor.");
        }
        if((TurnaPlayoff || CrossDivision || ItalianPlayoff || VarzeaPlayoff) && (world.History.Count(e=>e.Type==PlayoffRecord &&
                e.RelatedEntityIds.Count>1 && seasons.Any(s=>s.Id.Value==e.RelatedEntityIds.ElementAt(1)))!=playoffDraws ||
            world.Fixtures.Any(f=>(VarzeaPlayoff ? IsVarzeaGame(f) : ItalianPlayoff ? IsItalianTie(f) : CrossDivision ? IsChallengeGame(f) : IsPlayoffGame(f)) && !playoffGames.Contains(f.Id))))
            throw new InvalidDataException("A playoff predates its qualifying scores.");
        // The global reserved-ID check runs after all installed draws have been validated.

        void RequireEvent(string type, DateOnly date, Guid[] links)
        {
            var records = evidence[(type, links[0])].Take(2).ToList();
            if (records is not [var record] || record.Date != date || !record.RelatedEntityIds.SequenceEqual(links))
                throw new InvalidDataException("Missing or repeated seasonal history.");
        }

        void Verify(LeagueSeason actual, LeagueSeason layout, Fixture[] fixtures)
        {
            if (actual.Id != layout.Id || actual.CompetitionId != layout.CompetitionId || actual.Name != layout.Name
                || actual.CompetitionName != layout.CompetitionName || !actual.Participants.SequenceEqual(layout.Participants)
                || !actual.FixtureIds.SequenceEqual(fixtures.Select(f=>f.Id)) || actual.Provenance != layout.Provenance
                || fixtures.Any(game => !known.Add(game.Id) || !matches.TryGetValue(game.Id,out var saved)
                    || saved with { Result = null } != game || (saved.Result != null) != (game.Date <= world.CurrentDate)))
                throw new InvalidDataException("Inconsistent participants, dates, pairing or result timing.");
        }
    }
}

public sealed partial class WorldState
{
    internal LeagueSeason AddFinalPools(LeagueSeason season, Fixture[] games)
    {
        var index = _seasons.IndexOf(season);
        var ids = Fixtures.Select(f => f.Id).ToHashSet();
        if (index < 0 || season.IsComplete || games.Any(f => !ids.Add(f.Id) || f.HomeClubId == f.AwayClubId
            || !season.Participants.Contains(f.HomeClubId) || !season.Participants.Contains(f.AwayClubId)))
            throw new InvalidOperationException("Invalid pool schedule.");
        var updated = season with { FixtureIds = [.. season.FixtureIds,..games.Select(f => f.Id)] };
        Fixtures.AddRange(games);
        _seasons[index] = updated;
        return updated;
    }
}
