using Terrace.Core;

namespace Terrace.Simulation;

public enum SectionLimit { Authority, Edition, Hall, Football, Calendar, Workshop, Volunteer, Money, Vote, Preparation }
public sealed record SectionAllocation(SectionPrint Terms, SectionLimit? Limit)
{
    public SectionCircuit? ReturningCrew { get; init; }
}

public sealed partial class CampaignSimulator
{
    public IEnumerable<SectionFixture> GroupSectionCalendar(OrganizationId owner)
    {
        if (_world.SectionsPausedOn!=null || !IsPlayerControlled(owner) || SportingSociety.For(_world,GetOrganization(owner).ClubId) is not { } society)
            yield break;
        foreach (var slot in society.Upcoming(_world.RandomSeed,_world.CurrentDate,2)) yield return slot;
    }

    private bool CanSetUp(Organization group,CharacterId id,DateOnly day)
    {
        var volunteer=GetCharacter(id);
        return id!=_world.Career?.CharacterId && volunteer.Age(day)>=18 && volunteer.SteppedBackOn==null &&
            volunteer.ClubAffinity==group.ClubId && LocalityOf(volunteer)==_world.Clubs[group.ClubId].City &&
            volunteer.Skills.Any(s=>s is CharacterSkill.CulturalWork or CharacterSkill.CommunityWork or CharacterSkill.Logistics) &&
            !_world.CourtDuty(id,day) && !_world.CommunityEvents.Any(e=>e.EventDate==day &&
                _world.Organizations[e.OrganizationId].Members.TryGetValue(id,out var role) && WorldState.IsCurrentMember(role));
    }

    // A delegate from the active print or logistics rota. The personal character is never volunteered in group mode.
    public IReadOnlyList<CharacterId> SectionVolunteers(OrganizationId owner,DateOnly day)
    {
        if (!IsPlayerControlled(owner)) return [];
        var group=GetOrganization(owner);
        return VotingMembers(group).Where(id=>CanSetUp(group,id,day) && !_world.SectionDuty(id,day))
            .OrderByDescending(id=>GetCharacter(id).Skills.Contains(CharacterSkill.CulturalWork)).ToList();
    }

    // Use real prices, including foreign journeys and larger groups. A travel pledge can outlive
    // a change of player control. Preserve the promised away trip even if the next game is at home.
    private decimal SectionFootballReserve(Organization group)
    {
        var dates=_world.Fixtures.Where(f=>f.Date>_world.CurrentDate && f.Result==null &&
            VenueOf(group,f)!=null && MatchdayPlanRecord(group.Id,f.Id)==null).OrderBy(f=>f.Date).ThenBy(f=>f.Id.Value);
        decimal Forecast(Fixture? match)
        {
            if (match==null || VenueOf(group,match) is not { } venue) return 0m;
            var options=AvailableMatchdayOptions(group,match,venue).Select(o=>QuoteMatchdayOption(group,o,match)).ToArray();
            var seats=FixtureRoster(group,match).Count;
            return options.Where(o=>SeatsFor(o.Capacity,seats)==seats).Select(o=>o.Cost)
                .DefaultIfEmpty(options.Select(o=>o.Cost).DefaultIfEmpty().Min()).Min();
        }
        var next=dates.FirstOrDefault();
        var reserve=Forecast(next);
        if (OutstandingMandate(group) is { } pledge && SuccessfulTrip(group.Id,pledge.Date)==null)
        {
            var away=_world.Fixtures.Where(f=>f.Kind==FootballFixtureKind.Club && f.Date>_world.CurrentDate &&
                f.Date.Year<=_world.CurrentDate.Year+1 && f.AwayClubId==group.ClubId && f.Result==null &&
                CancelledMatchdayPlanFor(group.Id,f.Id)==null).OrderBy(f=>f.Date).ThenBy(f=>f.Id.Value).FirstOrDefault();
            if (away!=null && next!=away && MatchdayPlanFor(group.Id,away.Id)==null) reserve+=Forecast(away);
        }
        return reserve;
    }

    public SectionPrint? SectionCopy(SectionPrint request)
    {
        if (!IsPlayerControlled(request.Owner)) return null;
        var used = _world.SectionPrints.Where(p => p.Carry != null).Select(p => p.Carry!.Original).ToHashSet();
        return _world.SectionPrints.Where(p => CarriedPrint.Available(p,request) && !used.Contains(p.OrderId()))
            .OrderBy(p => p.Day).FirstOrDefault();
    }

    public SectionAllocation ReviewSectionPrint(OrganizationId owner,Guid match,StandDesignId design,int revision,
        CharacterId member, EventId? bring = null)
    {
        var group=GetOrganization(owner);
        var fixture=GroupSectionCalendar(owner).FirstOrDefault(f=>f.Id==match) ??
            throw new InvalidOperationException("The section is outside this group's calendar.");
        var drawing=GetStandDesign(design);
        if (drawing.OwnerId!=owner) throw new InvalidOperationException("Another group owns this design.");
        var art=GetRevision(drawing,revision);
        var day=fixture.Day;
        var paper=SectionPrint.Paper(art);
        var left=group.Cash-(bring==null ? paper : 0)-fixture.Section.Price;
        var voices=new List<HallVoice>();
        var leader=group.LeaderId.GetValueOrDefault();
        var reserve=SectionFootballReserve(group);
        var returning=SectionCircuit.ReturnVisit(_world,owner,art.HistoryId,member,fixture.Section.Game,day);
        bool Supports(CharacterId voter)
        {
            var person=GetCharacter(voter);
            // The print team protects one football booking. Planners also retain a second materials allowance.
            bool cautious=person.Skills.Any(s=>s is CharacterSkill.Finance or CharacterSkill.Strategy);
            // For a proven repeat, the extra provision for a remake is unnecessary.
            // Neither the football reserve nor the ticket and paper charge is discounted.
            var remake = cautious && returning == null
                ? QuoteMatchdayOption(group,GetOption(MatchdayPlanCatalog.HomeBanner)).Cost : 0m;
            if (bring != null) voices.Add(new(voter,remake));
            return left - reserve >= remake;
        }
        var seats=0;
        var required=1;
        var support=0;
        bool authorized=group.LeaderId!=null && IsEligibleLeader(group,leader) &&
            !LeadershipQuestionPending(owner) && OpenDispute(owner)==null;
        if (authorized)
        {
            if (group.Governance==GovernanceKind.SingleLeader)
            {
                seats=1;
                support=Supports(leader) ? 1 : 0;
            }
            else
            {
                var poll=ConsentRule(Politics(group));
                seats=poll.Deciders.Count;
                required=poll.Required;
                support=poll.Deciders.Count(v=>Supports(v.Id));
            }
        }
        var terms=new SectionPrint(owner,match,fixture.Section.Game,day,_world.CurrentDate,design,revision,art.HistoryId,
            member,leader,group.Governance,seats,required,support,group.Cash,reserve,paper,fixture.Section.Price);
        if (bring is { } source)
        {
            if (SectionCopy(terms)?.OrderId() != source)
                throw new InvalidOperationException("Review the original sheets and delegate.");
            terms=terms with { Carry=new(source,voices.OrderBy(v=>v.Voter.Value).ToArray()) };
        }
        SectionLimit? limit=!authorized ? SectionLimit.Authority
            : _world.FiledProject(design.Value) || !SectionPrint.Original(art) || paper==0 ? SectionLimit.Edition
            : day.DayNumber-_world.CurrentDate.DayNumber<fixture.Section.PreparationDays ? SectionLimit.Preparation
            : fixture.Gate>=fixture.Section.Capacity ? SectionLimit.Hall
            : _world.FootballOn(group.ClubId,day) ? SectionLimit.Football
            : _world.CommunityEvents.Any(e=>e.OrganizationId==owner && e.EventDate==day) ? SectionLimit.Calendar
            : _world.SectionPrints.Any(p=>p.Owner==owner && Math.Abs(p.Day.DayNumber-day.DayNumber)<SectionPrint.Gap) ? SectionLimit.Workshop
            : !SectionVolunteers(owner,day).Contains(member) ? SectionLimit.Volunteer
            : left<0 ? SectionLimit.Money
            : !terms.Approved() ? SectionLimit.Vote : null;
        return new(terms,limit) { ReturningCrew=returning };
    }

    public SectionPrint CommissionSectionPrint(SectionAllocation reviewed)
    {
        var order=reviewed.Terms;
        if (reviewed.Limit!=null || reviewed!=ReviewSectionPrint(order.Owner,order.Match,order.Design,order.Revision,order.Volunteer,order.Carry?.Original))
            throw new InvalidOperationException("Review the current section budget and decision.");
        var group=GetOrganization(order.Owner);
        var game=SportingSociety.For(_world,group.ClubId)!.Fixture(_world.RandomSeed,order.Game,order.Day);
        var expense=order.Payment();
        var receipt=order.Evidence(game,false);
        if (_world.Transactions.Any(t=>t.Id==expense.Id) || _world.History.Any(h=>h.Id==receipt.Id))
            throw new InvalidOperationException("The section order is already paid.");
        _world.Organizations[order.Owner]=group with { Cash=group.Cash-order.Cost };
        _world.Transactions.Add(expense);
        _world.History.Add(receipt);
        _world.SectionPrints.Add(order);
        return order;
    }

    private void SettleSectionPrints(DateOnly day)
    {
        if (!_world.CanHaveSectionBooking(day)) return;
        for (int i=0;i<_world.SectionPrints.Count;++i)
        {
            var order=_world.SectionPrints[i];
            if (order.Day!=day || order.Result!=null) continue;
            var group=GetOrganization(order.Owner);
            var game=SportingSociety.For(_world,group.ClubId)!.Fixture(_world.RandomSeed,order.Game,day);
            var result=_world.IsDissolved(group.Id) ? SectionDisplay.Closed
                : _world.FootballOn(group.ClubId,day) ? SectionDisplay.Football
                : !VotingMembers(group).Contains(order.Volunteer) || !CanSetUp(group,order.Volunteer,day) ?
                    SectionDisplay.Unavailable : SectionDisplay.Shown;
            var settled=_world.SectionPrints[i]=order with { Result=result };
            _world.History.Add(settled.Evidence(game,true));
        }
    }
}
