using Terrace.Core;

namespace Terrace.Simulation;

public sealed record BookingOffer(ProgrammeOrder Order, int Expected, int Required);

public sealed partial class CampaignSimulator
{
    // One ordinary account, one meeting, one charge. An organizer may have done
    // this work before without holding the office or having the formal skill.
    private bool CanTakeOfficeHour(Organization group, CharacterId member, DateOnly at)
    {
        if (group.LeaderId is not { } chair || chair == member || !group.Members.TryGetValue(member, out var status) ||
            status is not (MembershipStatus.RegularMember or MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.Veteran) ||
            _world.OutOfStandDuty(group.Id,member,at) || GetCharacter(member).SteppedBackOn != null ||
            GetCharacter(member).Age(at) < 18 || TieOf(member,chair) is { Trust: < 0 } ||
            TieOf(chair,member) is { Trust: < 0 } || ResidentBusy(member, at) ||
            _world.Career?.CharacterId == member ||
            _world.PassportStamps.Any(s => s.CharacterId == member && s.Date == at) ||
            _world.CommunityEvents.Any(e => e.EventDate == at &&
                (e.Outcome?.Participants.Contains(member) == true || e.Team?.Jobs.Any(j => j.Worker == member) == true))) return false;
        return true;
    }

    private bool TrainedForProgramme(Organization group, CharacterId member, CommunityEventKind kind, DateOnly at)
    {
        return GetCharacter(member).Skills.Contains(CommunityEventCatalog.Find(kind).Skill) ||
            EventTeam.Credits(_world,group.Id,at).Any(c => c.Job.Worker == member && c.Meeting.Kind == kind) ||
            _world.SchoolAt(group.Id, at) is { } school && school.Learner == member && school.Kind == kind &&
            school.FollowUp(_world, _world.CurrentDate) != null;
    }

    public IReadOnlyList<BookingOffer> ProgrammeOffers(OrganizationId owner, CommunityEventKind kind,
        CommunityEventScale scale, DateOnly day)
    {
        if (!IsPlayerControlled(owner) || !Enum.IsDefined(kind) || !Enum.IsDefined(scale) ||
            OpenDispute(owner) != null || LeadershipQuestionPending(owner) ||
            _world.LatestProgrammeOrder(owner) is { Answer: null }) return [];
        var group = GetOrganization(owner);
        if (group.LeaderId is not { } chair || day.DayNumber - _world.CurrentDate.DayNumber < 2) return [];
        var template = CommunityEventCatalog.Find(kind);
        var (lead, _, _) = CommunityTerms(template, scale, owner, day);
        if (day.DayNumber - _world.CurrentDate.DayNumber <= lead) return [];
        var preview = PreviewCommunityEvent(owner, kind, scale, day);
        if (preview.Funding.First(f => f.FundId == null).UnavailableReason != null || preview.Cost <= 0) return [];
        var handoff = _world.CurrentDate.AddDays(1);
        var roster = CommunityVenueRoster(group,kind,day,scale,handoff,out _).Roster;
        var work = _world.CommunityEvents.Where(e => e.Team != null && Math.Abs(e.EventDate.DayNumber-handoff.DayNumber)<7)
            .SelectMany(e=>e.Team!.Jobs.Select(j=>(Day:e.EventDate, Job:j))).ToLookup(j=>j.Job.Worker);
        var workers = roster.Where(m => m != chair && CanTakeOfficeHour(group,m,handoff) &&
            EventTeam.Load(work[m],handoff,_world.ProgrammeHours(m)) < CrewJob.Limit &&
            !_world.ProgrammeOrders.Any(a => a.Worker == m && a.Answer == null))
            .OrderByDescending(m => TieOf(m,chair)?.Trust ?? 0).ThenBy(m => m.Value);
        var offers = new List<BookingOffer>();
        foreach (var worker in workers)
        {
            BookingReferences? evidence=null;
            if (!TrainedForProgramme(group,worker,kind,handoff))
            {
                evidence=BookingReferences.For(_world,owner,worker,kind,_world.CurrentDate);
                if (evidence==null) continue;
            }
            var order=new ProgrammeOrder(owner,chair,worker,kind,scale,_world.CurrentDate,day,preview.Cost,false,default)
                {References=evidence};
            offers.Add(new(order,preview.ExpectedParticipants,preview.Required));
        }
        return offers;
    }

    // Check a single named worker against the same rules as a fresh open meeting.
    // The later date is quoted, never held. Do not sample tomorrow's government.
    public ReadingReserve? ProgrammeReserve(BookingOffer offer)
    {
        var order = offer.Order;
        if (order.Issued != _world.CurrentDate || _world.ReadingAtRisk(order) is not {} notice ||
            order.AllowLocal || order.Reserve != null || order.Answer != null ||
            !ProgrammeOffers(order.Group,order.Kind,order.Scale,order.Day).Contains(offer)) return null;
        for (int i = NationalInstitutionalProfile.LongestReading; i <= ReadingReserve.LastDay; i++)
        {
            var day = order.Issued.AddDays(1+i);
            if (ProgrammeOffers(order.Group,order.Kind,order.Scale,day).Any(o => o.Order.Worker == order.Worker &&
                o.Order.Limit <= order.Limit && o.Expected >= o.Required))
                return new(day,notice.Record);
        }
        return null;
    }

    public ProgrammeOrder DelegateProgramme(BookingOffer offer, bool allowLocal, ReadingReserve? reserve = null)
    {
        var request = offer.Order;
        if (allowLocal && request.Scale != CommunityEventScale.Open ||
            reserve != null && (allowLocal || reserve != ProgrammeReserve(offer)) ||
            !ProgrammeOffers(request.Group,request.Kind,request.Scale,request.Day).Contains(offer))
            throw new InvalidOperationException("Check the date, volunteer and spending limit again.");
        var order = request with { AllowLocal = allowLocal, Reserve = reserve };
        var note = AddRestrictedHistory(ProgrammeOrder.Signed,order.OrderText(),[order.Group],order.Parties());
        var filed = order with { Minute = note.Id };
        _world.ProgrammeOrders.Add(filed);
        return filed;
    }

    private void DeliverProgrammes(DateOnly date)
    {
        for (int i = _world.ProgrammeOrders.Count - 1; i >= 0; --i)
        {
            var order = _world.ProgrammeOrders[i];
            if (order.Issued >= date) continue;
            if (order.Answer != null) break;
            var group = GetOrganization(order.Group);
            var (reply, meeting) = BookUnderOrder(group, order, date);
            var note = AddRestrictedHistory(ProgrammeOrder.Returned,reply.ToString(),[order.Group],order.Sources(meeting));
            _world.ProgrammeOrders[i] = order with { Answer = new(date, reply, note.Id, meeting?.Id) };
        }
    }

    private (BookingReply, CommunityEvent?) BookUnderOrder(Organization group, ProgrammeOrder order, DateOnly date)
    {
        var owner = group.Id;
        if (_world.IsDissolved(owner) || group.LeaderId != order.Chair || LeadershipQuestionPending(owner) ||
            OpenDispute(owner) != null) return (BookingReply.OfficeChanged, null);
        if (!CanTakeOfficeHour(group,order.Worker,date) ||
            (order.References is { } proof ? BookingReferences.For(_world,owner,order.Worker,order.Kind,order.Issued)!=proof :
                !TrainedForProgramme(group,order.Worker,order.Kind,date))) return (BookingReply.Unavailable, null);
        if (order.Kind == CommunityEventKind.Charity && _world.FoodCalls.FindLast(c=>c.Owner==owner) is { Answer:null })
            return (BookingReply.TooLate, null);

        var moved = order.Reserve != null && _world.MissedReadingDeadline(order) != null;
        var day = moved ? order.Reserve!.Day : order.Day;
        var template = CommunityEventCatalog.Find(order.Kind);
        var failure = BookingReply.TooLate;
        foreach (var scale in order.AllowLocal ? new[] { order.Scale, CommunityEventScale.Local } : new[] { order.Scale })
        {
            var (lead, required, cost) = CommunityTerms(template,scale,owner,day);
            if (CommunityCalendarReason(group,order.Kind,day,lead) != null) continue;
            if (cost > order.Limit || cost > group.Cash - TravelReserve(group))
            {
                failure = BookingReply.Unfunded;
                continue;
            }
            var roster = CommunityVenueRoster(group,order.Kind,day,scale,date,out _).Roster;
            if (roster.Count < required || !roster.Contains(order.Worker))
            {
                failure = BookingReply.NoCrew;
                continue;
            }
            var cash = new CommunityFundingOption(null, "Ordinary cash", null);
            var quote = CommunityPreviewFor(group,template,scale,day,[cash]);
            if (quote.ExpectedParticipants < required)
            {
                failure = BookingReply.NoCrew;
                continue;
            }
            var meeting = WriteCommunityEvent(group,scale,quote,cash,null);
            return (moved ? BookingReply.Moved : scale == order.Scale ? BookingReply.Placed : BookingReply.Smaller,meeting);
        }
        return (failure, null);
    }
}
