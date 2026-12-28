namespace Terrace.Core;

/// <summary>Two editors can invite one another back for one extra edition in
/// a rolling year. The project records only the two adopted editorial rules.
/// It does not disclose either ballot, or infer a position from silence.</summary>
public sealed record EditorsReturn(EventId Earlier,EventId? HomeRule,EventId? GuestRule,EditorialAccord Accord)
{
    public static EditorsReturn? From(WorldState world,IReadOnlyList<TwinEdition> chain,
        EditionDesk home,EditionDesk guest,DateOnly today,DateOnly on,EventId? agreement=null)
    {
        if (chain.Count<2 || world.CountryOf(world.Organizations[home.Group].ClubId) is not {} a ||
            world.CountryOf(world.Organizations[guest.Group].ClubId) is not {} b || a.Id==b.Id ||
            chain.Any(i=>i.Return!=null && today.DayNumber-i.Booked.DayNumber<365)) return null;
        var last=chain[^1];
        var first=chain[^2];
        bool Same(TwinEdition issue) => issue.Result==ReadingResult.Exchanged && issue.Receipt!=null &&
            (issue.Home.Group==home.Group && issue.Home.Editor==home.Editor && issue.Guest.Editor==guest.Editor ||
             issue.Guest.Group==home.Group && issue.Guest.Editor==home.Editor && issue.Home.Editor==guest.Editor);
        if (!Same(first) || !Same(last) || first.On>=last.On || today.DayNumber-first.On.DayNumber>365 ||
            today.DayNumber-last.On.DayNumber is <14 or >=28 || on.DayNumber-last.On.DayNumber>=28) return null;
        PolicyDispute? Rule(OrganizationId id) => agreement is {} receipt
            ? world.DecisionBefore(id,receipt) : world.Decision(id);
        var left=Rule(home.Group);
        var right=Rule(guest.Group);
        var accord=left==null || right==null ? EditorialAccord.Unspecified :
            left.SettledPosition==right.SettledPosition ? EditorialAccord.Matching : EditorialAccord.Different;
        return new(first.Receipt!.Value,left?.SettledHistoryId,right?.SettledHistoryId,accord);
    }
}

public enum EditorialAccord { Unspecified, Matching, Different }
