using Terrace.Core;

namespace Terrace.Simulation;

public sealed record PreparedMeeting(OrganizationId Group,CommunityEventKind Kind,CommunityEventScale Scale,
    DateOnly Day,RestrictedFundId? Fund,decimal Fee,decimal OrdinaryBefore,decimal? RestrictedBefore,
    CharacterId Lead,CrewJob First,CrewJob Second,int Expected,int Required,decimal Committed)
{
    public DivisionAppeal? Appeal=>First.Appeal ?? Second.Appeal;
    public decimal Supplies=>First.Cost()+Second.Cost();
    public decimal OrdinaryAfter=>OrdinaryBefore-Supplies-(Fund==null?Fee:0);
}

public sealed partial class CampaignSimulator
{
    // Use the ordinary appointment rules before spending. The same candidate
    // cannot cover both roles. Prefer a lighter week, then experience, then
    // stable roster order. Searching a diary never reserves anyone's time.
    public PreparedMeeting? PreparedFor(OrganizationId owner,CommunityEventKind kind,CommunityEventScale scale,
        DateOnly day,RestrictedFundId? fund)
    {
        if(!IsPlayerControlled(owner)) return null;
        var group=GetOrganization(owner);
        if(group.LeaderId is not {} lead) return null;
        var quote=PreviewCommunityEvent(owner,kind,scale,day);
        if(!quote.Funding.Any(f=>f.FundId==fund && f.UnavailableReason==null) ||
            quote.ExpectedParticipants<quote.Required) return null;
        var tasks=CrewJob.Roles(kind);
        if(tasks.Length!=2 || group.Cash<tasks.Sum(t=>CrewJob.Terms(t).Materials)+(fund==null?quote.Cost:0)) return null;
        var (roster,_)=CommunityVenueRoster(group,kind,day,scale,_world.CurrentDate,out _);
        var candidates=CrewCandidates(group,lead,default,day,roster,tasks)
            .Where(c=>c.Block==null).OrderBy(c=>c.Assigned).ThenByDescending(c=>c.Job.Output())
            .ThenBy(c=>c.Job.Worker.Value).ToLookup(c=>c.Job.Task);
        // Only one other worker can be unavailable in any pairing.
        var pair=(from a in candidates[tasks[0]].Take(2)
                  from b in candidates[tasks[1]].Take(2)
                  where a.Job.Worker!=b.Job.Worker
                  orderby a.Assigned+b.Assigned, a.Job.Output()+b.Job.Output() descending
                  select (a,b)).FirstOrDefault();
        if(pair.a==null) return null;
        decimal? held=fund==null?null:_world.RestrictedFunds.Single(f=>f.Id==fund).Balance;
        return new(owner,kind,scale,day,fund,quote.Cost,group.Cash,held,lead,pair.a.Job,pair.b.Job,
            quote.ExpectedParticipants,quote.Required,CommittedAtMeeting(owner,day));
    }

    private decimal CommittedAtMeeting(OrganizationId owner,DateOnly day)
    {
        var debt=CashbookPaymentsOf(owner).Where(p=>p.Kind==CashbookPaymentKind.DebtRepayment && p.Due<=day)
            .Sum(p=>p.Amount);
        var room=_world.HeadquartersTenancyOn(owner,_world.CurrentDate);
        return room==null ? debt : debt+room.WeeklyRent*UnsettledRentWeeks(room,day,inclusive:true).Count;
    }

    public PreparedMeeting? FindPreparedMeeting(OrganizationId owner,CommunityEventKind kind,CommunityEventScale scale,
        DateOnly requested,RestrictedFundId? fund)
    {
        if(!IsPlayerControlled(owner) || !Enum.IsDefined(scale) || requested<=_world.CurrentDate ||
            _world.CommunityEvents.Any(e=>e.OrganizationId==owner && e.Kind==kind && e.Outcome==null)) return null;
        var last=_world.CurrentDate.DayNumber+CommunityEventCatalog.MaximumPlanningDays;
        // Never move a commitment earlier or switch the source of payment.
        for(int i=requested.DayNumber;i<=Math.Min(last,DateOnly.MaxValue.DayNumber);i++)
        {
            var day=DateOnly.FromDayNumber(i);
            if(PreparedFor(owner,kind,scale,day,fund) is {} plan) return plan;
            if(scale==CommunityEventScale.Open && PreparedFor(owner,kind,CommunityEventScale.Local,day,fund) is {} small)
                return small;
        }
        return null;
    }

    // A regular order remains available. The optional material order must
    // also leave enough for known rent and debt falling due by the event.
    public PreparedMeeting? WithDivisionAppeal(PreparedMeeting plan)
    {
        if(plan==null || plan.Appeal!=null || plan!=PreparedFor(plan.Group,plan.Kind,plan.Scale,plan.Day,plan.Fund))
            return null;
        return AppealOption(plan);
    }

    private PreparedMeeting? AppealOption(PreparedMeeting plan)
    {
        foreach(var job in new[]{plan.First,plan.Second})
        {
            if(DivisionAppeal.For(_world,plan.Group,job,plan.Day) is not {} request ||
                _world.CommunityEvents.Any(e=>e.OrganizationId==plan.Group &&
                    e.Team?.Jobs.Any(j=>j.Appeal?.Decision==request.Decision)==true)) continue;
            var revised=job with {Appeal=request};
            return job==plan.First ? plan with {First=revised} : plan with {Second=revised};
        }
        return null;
    }

    public PreparedMeeting? WithSeasonSheet(PreparedMeeting plan)
    {
        if (plan is not { Kind:CommunityEventKind.Culture, First.Task:CrewTask.Artwork } ||
            plan != PreparedFor(plan.Group,plan.Kind,plan.Scale,plan.Day,plan.Fund)) return null;
        return SheetOption(plan);
    }

    private PreparedMeeting? SheetOption(PreparedMeeting plan)
    {
        if (plan.Kind != CommunityEventKind.Culture || plan.First.Task != CrewTask.Artwork) return null;
        foreach (var sheet in SeasonSheet.Available(_world,plan.Group,plan.First.Accepted,plan.Day))
        {
            if (_world.CommunityEvents.Exists(e => e.OrganizationId==plan.Group &&
                e.Team?.Jobs.Any(j => j.Supplement==sheet)==true)) continue;
            return plan with { First=plan.First with { Supplement=sheet } };
        }
        return null;
    }

    public CommunityEvent BookPreparedMeeting(PreparedMeeting reviewed)
    {
        if(reviewed==null ||
            PreparedFor(reviewed.Group,reviewed.Kind,reviewed.Scale,reviewed.Day,reviewed.Fund) is not {} normal ||
            (reviewed!=normal && (reviewed.OrdinaryAfter<normal.Committed ||
                reviewed!=(reviewed.First.Supplement==null ? AppealOption(normal) : SheetOption(normal)))))
            throw new InvalidOperationException("Recheck this day, both shifts and their costs.");
        // Everything is checked together before the first payment. Use the
        // normal order and both existing shift receipts, with no second ledger.
        var e=ScheduleCommunityEvent(reviewed.Group,reviewed.Kind,reviewed.Scale,reviewed.Day,reviewed.Fund);
        RecordCrew(e.Id,reviewed.Lead,reviewed.First);
        RecordCrew(e.Id,reviewed.Lead,reviewed.Second);
        return _world.CommunityEvents.Single(m=>m.Id==e.Id);
    }
}
