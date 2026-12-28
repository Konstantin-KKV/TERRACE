using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

public enum SeasonLineKind { Join, Leave, Role, Control, Unclassified, Artwork, Issue, Meeting, MissedMeeting,
    Home, Away, Empty, Cancelled, Income, Payment, Milestone }

public sealed record SeasonLine(DateOnly On,SeasonLineKind Kind,Guid Source,decimal Amount=0,
    int Count=1,CharacterId? Person=null,CommunityEventKind? Activity=null)
{
    public bool Financial=>Kind is SeasonLineKind.Income or SeasonLineKind.Payment;
}

/// <summary>One private July to June review, indexed by dated source. No
/// statement is inferred from today's roster, prices or ranking.</summary>
public sealed record SeasonStatement(DateOnly From,DateOnly Through,SeasonLine[] Lines)
{
    public int Count(SeasonLineKind kind)=>Lines.Where(x=>x.Kind==kind).Sum(x=>x.Count);
    public decimal Income=>Lines.Where(x=>x.Kind==SeasonLineKind.Income).Sum(x=>x.Amount);
    public decimal Spending=>-Lines.Where(x=>x.Kind==SeasonLineKind.Payment).Sum(x=>x.Amount);
    public bool Closed=>Through.Month==6 && Through.Day==30;

    public static DateOnly FirstDay(WorldState world,OrganizationId owner)
    {
        var first=world.History.FirstOrDefault(e=>e.Type=="CampaignStarted")?.Date ??
            world.History.Select(e=>e.Date).DefaultIfEmpty(world.CurrentDate).Min();
        if(world.RegionalBranches.FirstOrDefault(b=>b.BranchOrganizationId==owner) is {} branch && branch.FoundedOn>first)
            first=branch.FoundedOn;
        var registration=world.PortRegistrations.FirstOrDefault(c=>c.Group==owner);
        if(registration!=null && world.History.FirstOrDefault(h=>h.Id==registration.Record) is {} notice && notice.Date>first)
            first=notice.Date;
        return first;
    }

    public static SeasonStatement Read(WorldState world,CampaignSimulator sim,OrganizationId owner,int season)
    {
        if(world.SelectedOrganizationId!=owner || world.Career?.IsPersonalMode==true)
            throw new InvalidOperationException("The selected association owns its records.");
        var book=SupporterYearbook.ForGroup(world,owner);
        var first=FirstDay(world,owner);
        if(season<1 || season<LifeChapter.Season(first) || season>LifeChapter.Season(world.CurrentDate))
            throw new ArgumentOutOfRangeException(nameof(season));
        var from=LifeChapter.Season(first)==season ? first : new DateOnly(season,7,1);
        var through=LifeChapter.Season(world.CurrentDate)==season ? world.CurrentDate : new DateOnly(season+1,6,30);
        bool Included(DateOnly d)=>d>=from && d<=through;
        var visible=world.History.Where(h=>Included(h.Date) && sim.IsHistoryVisibleTo(h,owner))
            .ToDictionary(h=>h.Id);
        var lines=new List<SeasonLine>();
        void Record(DateOnly day,SeasonLineKind kind,EventId id,int count=1,CharacterId? person=null,
            CommunityEventKind? activity=null)
        {
            if(visible.TryGetValue(id,out var source) && source.Date==day)
                lines.Add(new(day,kind,id.Value,Count:count,Person:person,Activity:activity));
        }
        foreach(var change in book.GroupChanges(season).Concat(book.GroupChanges(season+1)))
            Record(change.Day,change.Kind switch
            {
                AnnualChangeKind.Entry=>SeasonLineKind.Join,
                AnnualChangeKind.Exit=>SeasonLineKind.Leave,
                AnnualChangeKind.Role=>SeasonLineKind.Role,
                AnnualChangeKind.Control=>SeasonLineKind.Control,
                AnnualChangeKind.Artwork=>SeasonLineKind.Artwork,
                _=>SeasonLineKind.Unclassified
            },change.Record,change.Count,change.Person);
        foreach(var night in world.CommunityEvents.Where(e=>e.OrganizationId==owner))
            if(night.Outcome is {} outcome)
                Record(night.EventDate,outcome.Result==CommunityEventResult.Completed
                    ? SeasonLineKind.Meeting : SeasonLineKind.MissedMeeting,outcome.HistoryId,activity:night.Kind);
        foreach(var order in world.MatchdayPlans.Where(p=>p.OrganizationId==owner))
        {
            if(order.Cancellation is {} stop) Record(stop.CancelledOn,SeasonLineKind.Cancelled,stop.HistoryId);
            else if(order.Outcome is {} day)
                Record(day.ResolvedOn,day.Attendance==0 ? SeasonLineKind.Empty :
                    order.Venue==MatchdayVenue.Away ? SeasonLineKind.Away : SeasonLineKind.Home,day.HistoryId);
        }
        foreach(var issue in world.FanzineIssues.Where(i=>i.OrganizationId==owner))
            Record(issue.PublishedOn,SeasonLineKind.Issue,issue.HistoryId);
        foreach(var note in world.SeasonNotes.Where(n=>n.Owner==owner.Value && !n.Personal && n.Action==ChapterAction.File))
            Record(note.Day,SeasonLineKind.Milestone,note.Paper().Id);
        var restricted=world.RestrictedFunds.Where(f=>f.HolderId==owner).SelectMany(f=>f.Movements)
            .Where(m=>m.Kind!=FundMovementKind.Released).Select(m=>m.TransactionId).ToHashSet();
        var account=owner.Value.ToString();
        foreach(var payment in world.Transactions.Where(t=>Included(t.Date) && t.Amount!=0 &&
            (t.Source==account || t.Destination==account) && !restricted.Contains(t.Id)))
            lines.Add(new(payment.Date,payment.Amount>0?SeasonLineKind.Income:SeasonLineKind.Payment,payment.Id,payment.Amount));
        return new(from,through,lines.OrderByDescending(x=>x.On).ThenBy(x=>x.Kind).ThenBy(x=>x.Source).ToArray());
    }
}
