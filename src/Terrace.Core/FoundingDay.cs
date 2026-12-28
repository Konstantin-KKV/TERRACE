namespace Terrace.Core;

/// <summary>A service milestone cannot stand in for a missing charter. A new
/// registration dates from its own filing, even after a club has folded.</summary>
public sealed record FoundingDay(OrganizationId Group, DateOnly Founded, EventId Source)
{
    public static FoundingDay? For(WorldState world,OrganizationId group)
    {
        if(world.RegionalBranches.FirstOrDefault(b=>b.BranchOrganizationId==group) is { } branch)
            return new(group,branch.FoundedOn,branch.FoundingHistoryId);
        if(world.PortRegistrations.FirstOrDefault(p=>p.Group==group) is { } port)
            return new(group,port.Filed,port.Record);
        return world.LocalOrigin(group);
    }

    // The first birthday and each fifth year. Compute from the original day
    // every time, so 29 February returns in a leap year.
    public DateOnly? Next(DateOnly today)
    {
        var years=Math.Max(1,today.Year-Founded.Year-1);
        for(;years<=9999-Founded.Year;years++)
            if((years==1 || years%5==0) && Founded.AddYears(years).DayNumber>=today.DayNumber-7)
                return Founded.AddYears(years);
        return null;
    }

    public bool CanPlan(DateOnly today,DateOnly date) =>
        Next(today) is { } birthday && birthday.DayNumber-today.DayNumber is >= -5 and <= 30 &&
        date.DayNumber-birthday.DayNumber is >=0 and <=7 && date.DayNumber-today.DayNumber is >=2 and <=30;
}

public sealed record AnniversaryOffer(FoundingDay Origin, DateOnly AsOf, DateOnly Date, CharacterId Organizer,
    CommunityEventKind Kind, string Venue, decimal Cost, int Required, int Expected, Guid Volunteers)
{
    public static readonly Guid Marker=new("f5fa7760-a1b0-4b54-a654-21b04df8accc");
    public static bool Tagged(HistoricalEvent e) => e.Type=="CommunityEventScheduled" &&
        e.RelatedEntityIds.ElementAtOrDefault(3)==Marker;

    public static Guid Roster(IEnumerable<CharacterId> people) =>
        new(CupPartners.Draw(string.Join("|",people.Select(p=>p.Value.ToString("N")))).AsSpan(0,16));

    public static Guid Place(string venue) => new(CupPartners.Draw(venue).AsSpan(0,16));

    public static Guid Receipt(FoundingDay origin,CharacterId organizer,DateOnly asOf,DateOnly date,
        CommunityEventKind kind,decimal cost,int required,Guid volunteers,Guid room) =>
        new(CupPartners.Draw(FormattableString.Invariant(
            $"founding-day|{origin.Group.Value:N}|{origin.Source.Value:N}|{origin.Founded.DayNumber}|{organizer.Value:N}|{asOf.DayNumber}|{date.DayNumber}|{kind}|{cost:G29}|{required}|{volunteers:N}|{room:N}")).AsSpan(0,16));

    // The booked room is fixed at payment. A later move must not invalidate the booking.
    public Guid[] References() => [Marker,Origin.Source.Value,Organizer.Value,Volunteers,Place(Venue),
        Receipt(Origin,Organizer,AsOf,Date,Kind,Cost,Required,Volunteers,Place(Venue))];
}

public sealed record AnniversaryEntry(CommunityEvent Session,CharacterId Organizer,DateOnly Birthday);
