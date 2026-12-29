namespace Terrace.Core;

public enum FestivalKind { StoryTable, TargetCup, PrintDuel }
public enum FestivalState { Held, Declined, Withdrawn, Empty, ShortTeam }

public sealed record FestivalReply(DateOnly On, bool Accepted, EventId Record)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ArtMotif? Cut { get; init; }
}

public sealed record FestivalResult(EventId Record, FestivalState State, CharacterId[] Hosts, CharacterId[] Guests,
    int Home, int Away, EventId[] Sources)
{
    public bool Same(FestivalResult other) => other.Hosts!=null && other.Guests!=null && other.Sources!=null && State==other.State && Home==other.Home && Away==other.Away &&
        Hosts.SequenceEqual(other.Hosts) && Guests.SequenceEqual(other.Guests) && Sources.SequenceEqual(other.Sources);
}

/// <summary>One shared room or practice court at the fixture. The invitation
/// does not confer admission. Only a paid and attended journey supplies names.</summary>
public sealed record SupporterFestival(FestivalKind Kind, DateOnly Booked, decimal Fee, Guid Debit,
    EventId Invitation, EventId? ReturnVisit)
{
    public const string Reserved="ExchangeFestivalBooked";
    public const string Answered="ExchangeFestivalReply";
    public const string Finished="ExchangeFestivalOutcome";
    public const string Category="Supporter festival";
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ArtMotif? Cut { get; init; }
    public ArtMotif GuestCut(InternationalProgram programme)=>Reply?.Cut ?? FestivalPress.HouseCut(programme);
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public FestivalPledge? Pledge { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventId? Recollection { get; init; }
    public FestivalReply? Reply { get; init; }
    public FestivalResult? Result { get; init; }

    public static decimal Price(FestivalKind kind, bool returning) => (kind switch
    {
        FestivalKind.StoryTable => 12m,
        FestivalKind.TargetCup => 24m,
        FestivalKind.PrintDuel => 18m,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    }) - (returning ? 6m : 0m);

    public static EventId? Prior(WorldState world, InternationalProgram date, DateOnly on) =>
        world.InternationalPrograms.Where(p=>p.Id!=date.Id && p.Festival?.Result is { State:FestivalState.Held }
            && p.Outcome is { } stop && on.DayNumber-stop.On.DayNumber is >0 and <=550
            && ((p.OrganizerId==date.OrganizerId && p.PartnerId==date.PartnerId) ||
                (p.PartnerId==date.OrganizerId && p.OrganizerId==date.PartnerId)))
            .OrderByDescending(p=>p.Outcome!.On).ThenBy(p=>p.Id.Value).FirstOrDefault()?.Festival?.Result?.Record;

    // An edition can be resumed long after the return tariff expires.
    // Always use the most recent shared meeting of any kind. Skipping a
    // newer edition to replay an old cup would manufacture a long silence.
    public static InternationalProgram? LastBeforeBreak(WorldState world, InternationalProgram date, DateOnly on)
    {
        if (date.PartnerId==null || on.Year<3) return null;
        var last=world.InternationalPrograms.Where(p=>p.Id!=date.Id && p.Outcome is { } stop && stop.On<on &&
            p.Festival?.Result is { State:FestivalState.Held } &&
            (p.OrganizerId==date.OrganizerId && p.PartnerId==date.PartnerId ||
             p.OrganizerId==date.PartnerId && p.PartnerId==date.OrganizerId))
            .OrderByDescending(p=>p.Outcome!.On).ThenBy(p=>p.Id.Value).FirstOrDefault();
        return last!=null && last.Outcome!.On<=on.AddYears(-2) ? last : null;
    }

    public FinancialTransaction Payment(InternationalProgram p) =>
        new(Debit,Booked,-Fee,p.OrganizerId.Value.ToString(),"Ground room",Category);

    public HistoricalEvent Notice(InternationalProgram p) =>
        new(Invitation,Booked,Reserved,FormattableString.Invariant($"{Kind} · {Fee:0.00}") + (Cut is { } motif ? $" · {motif}" : ""),
            [p.Id.Value,p.FixtureId.Value,p.OrganizerId.Value,p.PartnerId!.Value.Value,Debit,p.AgreementHistoryId.Value,
                .. ReturnVisit is { } visit ? new[]{visit.Value} : Array.Empty<Guid>(),
                .. Recollection is { } earlier ? new[]{earlier.Value} : Array.Empty<Guid>()]);

    public HistoricalEvent Answer(InternationalProgram p, FestivalReply reply) =>
        new(reply.Record,reply.On,Answered,reply.Accepted ? "Accepted" + (reply.Cut is { } motif ? $" · {motif}" : "") : "Declined",
            [Invitation.Value,p.PartnerId!.Value.Value,p.FixtureId.Value]);

    public HistoricalEvent Report(InternationalProgram p,FestivalResult r) =>
        new(r.Record,p.Outcome!.On,Finished,FormattableString.Invariant($"{Kind} · {r.State} · {r.Home} / {r.Away}") +
            (Cut!=null && r.State==FestivalState.Held ? $" · {Cut} / {GuestCut(p)}" : ""),
            [Invitation.Value,p.Outcome.HistoryId.Value,p.OrganizerId.Value,p.PartnerId!.Value.Value,p.FixtureId.Value,
                .. Reply!=null ? new[]{Reply.Record.Value} : Array.Empty<Guid>(),
                .. r.Hosts.Concat(r.Guests).Select(id=>id.Value),..r.Sources.Select(id=>id.Value)]);

    public FestivalResult Resolve(WorldState world, InternationalProgram program, EventId record)
    {
        var day=program.Outcome!.On;
        var local=world.MatchdayPlans.SingleOrDefault(r=>r.FixtureId==program.FixtureId && r.OrganizationId==program.OrganizerId);
        var visiting=world.MatchdayPlans.SingleOrDefault(r=>r.FixtureId==program.FixtureId && r.OrganizationId==program.PartnerId);
        if (Reply is { Accepted:false }) return new(record,FestivalState.Declined,[],[],0,0,[]);
        if (local?.Cancellation!=null || visiting?.Cancellation!=null) return new(record,FestivalState.Withdrawn,[],[],0,0,[]);
        IEnumerable<CharacterId> Adults(MatchdayPlan? plan) =>
            (plan?.Outcome?.Attendees ?? []).Where(id=>world.Characters[id].Age(day)>=18 &&
                (Pledge?.Actor!=id || Pledge.Active() && plan!.OrganizationId==Pledge.Side));
        if (Kind==FestivalKind.PrintDuel)
        {
            var preferred=Pledge is { } ticket && ticket.Active() ? (CharacterId?)ticket.Actor : null;
            var first=FestivalPress.Select(world,program.OrganizerId,day,Adults(local),preferred);
            var second=FestivalPress.Select(world,program.PartnerId!.Value,day,Adults(visiting).Except(first.People),preferred);
            if (first.People.Length==0 || second.People.Length==0)
                return new(record,FestivalState.Empty,first.People,second.People,0,0,[]);
            var different=Cut!=GuestCut(program);
            return new(record,FestivalState.Held,first.People,second.People,
                FestivalPress.Score(program,Cut!.Value,first.Practice.Length,different),
                FestivalPress.Score(program,GuestCut(program),second.Practice.Length,different),
                [..first.Practice,..second.Practice]);
        }
        // A shared account takes the third speaking slot on each side.
        // Old attendance can rank an actual passenger but never supply one.
        var reunion=Recollection!=null && Reply is { Accepted:true }
            ? LastBeforeBreak(world,program,Booked) : null;
        var past=reunion?.Festival?.Result;
        CharacterId[] Witnesses(OrganizationId side) => past==null ? [] :
            reunion!.OrganizerId==side ? past.Hosts : past.Guests;
        int places=Kind==FestivalKind.TargetCup || Recollection!=null ? 2 : 3;
        CharacterId[] Team(MatchdayPlan? plan, CharacterId[] prior) =>
            Adults(plan).OrderByDescending(id=>Pledge?.Actor==id)
                .ThenByDescending(prior.Contains).ThenBy(id=>id.Value).Take(places).ToArray();
        var ours=Witnesses(program.OrganizerId);
        var theirs=Witnesses(program.PartnerId!.Value);
        var a=Team(local,ours);
        var b=Team(visiting,theirs).Except(a).ToArray();
        if (a.Length==0 || b.Length==0) return new(record,FestivalState.Empty,a,b,0,0,[]);
        if (Kind==FestivalKind.TargetCup && (a.Length<2 || b.Length<2))
            return new(record,FestivalState.ShortTeam,a,b,0,0,[]);

        // A table trades ground memories. The shooting competition uses three
        // attempts per entrant. A previous shared away trip earns one bonus hit.
        var sources=new List<EventId>();
        int Contribution(CharacterId[] team)
        {
            var trips=world.PassportStamps.Where(s=>s.Date<day && team.Contains(s.CharacterId) &&
                day.DayNumber-s.Date.DayNumber<=365).OrderByDescending(s=>s.Date).ThenBy(s=>s.HistoryId.Value).ToList();
            if (Kind==FestivalKind.StoryTable)
            {
                var pages=trips.DistinctBy(s=>s.CharacterId).DistinctBy(s=>s.HostClubId).ToArray();
                sources.AddRange(pages.Select(s=>s.HistoryId));
                return team.Length+pages.Length;
            }
            var shared=trips.Where(s=>s.Venue==MatchdayVenue.Away).GroupBy(s=>s.FixtureId)
                .FirstOrDefault(g=>g.Select(s=>s.CharacterId).Distinct().Count()==2);
            if (shared!=null) sources.AddRange(shared.Select(s=>s.HistoryId));
            int hits=0;
            foreach (var player in team)
            {
                int seed=world.RandomSeed;
                foreach (var n in program.FixtureId.Value.ToByteArray().Concat(player.Value.ToByteArray()))
                    seed=unchecked(seed*31+n);
                var random=new Random(seed);
                for (int attempt=0;attempt<3;attempt++) if (random.Next(100)<55) hits++;
            }
            return Math.Min(6,hits+(shared==null ? 0 : 1));
        }
        var home=Contribution(a);
        var away=Contribution(b);
        if (past!=null && past.Record==Recollection && a.Any(ours.Contains) && b.Any(theirs.Contains))
        {
            sources.Add(past.Record);
            home++;
            away++;
        }
        return new(record,FestivalState.Held,a,b,home,away,sources.ToArray());
    }
}
