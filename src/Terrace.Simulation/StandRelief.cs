using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // Actual group seats including transport, guest allocation and duty coverage.
    // Personal tickets and the other group's display team are not spare carriers.
    public IReadOnlyList<CharacterId> BannerCrew(OrganizationId owner,FixtureId game)
    {
        if (MatchdayPlanFor(owner,game) is not { } order) return [];
        if (order.Outcome is { } result) return result.Attendees.ToArray();
        var group=GetOrganization(owner);
        var fixture=GetFixture(game);
        var limited=WithGuestLimit(order)!;
        var ready=AssignAwaySeats(group,fixture,limited,FixtureRoster(group,fixture),limited==order,out _,out _);
        int count=Math.Min(SeatsFor(limited.Capacity,ready.Count),RotaFor(group,fixture,ready).Places);
        return ready.Take(count).ToArray();
    }

    // One of the two home volunteers is also needed to carry an already ordered
    // banner within the week. A spare carrier avoids the overload entirely.
    private void CheckStandDuty(StandDebate file)
    {
        var item=file.Latest();
        if (item.Reply!=StandReply.Played || DateOnly.MaxValue.DayNumber-item.On.DayNumber<28) return;
        var group=file.Owner;
        var member=item.People[1];
        if (_world.Career?.CharacterId==member || _world.StandBreaks.Any(b=>b.Group==group && b.Closed==null)) return;
        var orders=from cloth in _world.Banners
                   where cloth.OwnerId==file.Owner && cloth.Status==BannerStatus.Active
                   from booking in cloth.Bookings
                   let match=GetFixture(booking.FixtureId)
                   where match.Date>item.On && match.Date<=item.On.AddDays(7)
                   orderby match.Date,cloth.Id.Value
                   select (cloth,booking,match);
        foreach (var (cloth,booking,match) in orders)
        {
            if (MatchdayPlanFor(group,match.Id)==null) continue;
            var assignment=BannerAssignments(match.Id).First(a=>a.Cloth.Id==cloth.Id);
            int seats=BannerCatalog.CarriersFor(cloth.WidthMetres);
            if (seats<2 || assignment.Free!=seats || !assignment.Assigned.Contains(member)) continue;
            var next=new StandRelief(group,member,item.Record,cloth.Id,booking.HistoryId,match.Id,item.On,default);
            var note=DutyRecord(next,StandRelief.Opened);
            _world.StandBreaks.Add(next with {Notice=note.Id});
            break;
        }
    }

    private HistoricalEvent DutyRecord(StandRelief duty,string kind,params Guid[] extra) =>
        AddRestrictedHistory(kind,duty.Caption(kind),[duty.Group],
            [..duty.References(),..kind==StandRelief.Opened ? Array.Empty<Guid>() : [duty.Notice.Value],..extra]);

    private void ReviewStandDuty(DateOnly day)
    {
        for(int i=0;i<_world.StandBreaks.Count;i++)
        {
            var duty=_world.StandBreaks[i];
            if (duty.Closed!=null) continue;
            if (duty.ReviewOn()==day)
                duty=duty with {Review=DutyRecord(duty,StandRelief.Reviewed).Id};
            if (duty.ReturnOn()==day)
                duty=duty with {Closed=DutyRecord(duty,StandRelief.Ended,duty.Review!.Value.Value).Id};
            _world.StandBreaks[i]=duty;
        }
    }

    public StandRelief? WorkshopCover()
    {
        if (_world.Career is not {IsPersonalMode:true, IsRetired:false} career) return null;
        return _world.StandBreaks.FirstOrDefault(b=>b.Cover==null && b.Review==null &&
            _world.CurrentDate<b.ReviewOn() && b.Member!=career.CharacterId &&
            !_world.IsDissolved(b.Group) && MatchdayRoster(GetOrganization(b.Group)).Contains(b.Member) &&
            MatchdayRoster(GetOrganization(b.Group)).Contains(career.CharacterId) &&
            _world.StandDebates.Any(d=>d.Latest().Record==b.CupResult && d.Latest().People[0]==career.CharacterId));
    }

    // Pay the standard volunteer time and fatigue exactly once. Only the helper
    // sees the shift. The organization receives an availability review.
    public void TakeWorkshopCover(EventId notice)
    {
        if (WorkshopCover() is not { } duty || duty.Notice!=notice)
            throw new InvalidOperationException("The workshop rota changed.");
        var career=ActiveCareer();
        DoPersonalActivity(PersonalActionKind.Volunteer);
        var activity=career.Activities.Last();
        var note=AddPersonalHistory(StandRelief.Helped,duty.Caption(StandRelief.Helped),
            career.CharacterId.Value,duty.Member.Value,notice.Value,activity.RecordId.Value);
        var shift=new ReliefShift(activity.On,career.CharacterId,activity.RecordId,note.Id);
        _world.StandBreaks[_world.StandBreaks.IndexOf(duty)]=duty with {Cover=shift};
        ShiftPersonalTie(duty.Member,career.CharacterId,3,1,true);
    }

    public IReadOnlyList<Fixture> LaterBannerDates(EventId notice)
    {
        var duty=_world.StandBreaks.SingleOrDefault(b=>b.Notice==notice);
        if (duty==null || duty.Move!=null || !IsPlayerControlled(duty.Group) ||
            _world.CurrentDate>=GetFixture(duty.First).Date || _world.IsDissolved(duty.Group)) return [];
        var cloth=GetBanner(duty.Cloth);
        var booking=cloth.Bookings.FirstOrDefault(b=>b.HistoryId==duty.Booking);
        if (booking==null) return [];
        return _world.MatchdayPlans.Where(p=>p.OrganizationId==duty.Group && p.Cancellation==null && p.Outcome==null)
            .Select(p=>GetFixture(p.FixtureId)).Where(f=>f.Date>=duty.ReturnOn() &&
                BannerBookingUnavailableReason(duty.Group,duty.Cloth,f.Id,booking.HandFlag)==null &&
                AvailableCarriers(duty.Group,f.Id,cloth.Id)>=BannerCatalog.CarriersFor(cloth.WidthMetres))
            .OrderBy(f=>f.Date).ThenBy(f=>f.Id.Value).ToList();
    }

    public void DeferStandBanner(EventId notice,FixtureId target)
    {
        if (!LaterBannerDates(notice).Any(f=>f.Id==target))
            throw new InvalidOperationException("Check the paid order and carriers for the new date.");
        var duty=_world.StandBreaks.Single(b=>b.Notice==notice);
        bool hand=GetBanner(duty.Cloth).Bookings.Single(b=>b.HistoryId==duty.Booking).HandFlag;
        var banner=BookBanner(duty.Group,duty.Cloth,target,hand);
        var next=banner.Bookings.Single(b=>b.FixtureId==target);
        var proof=DutyRecord(duty,StandRelief.Deferred,target.Value,next.HistoryId.Value);
        ReplaceBanner(banner with
        {
            Bookings=banner.Bookings.Where(b=>b.HistoryId!=duty.Booking).ToArray(),
            Trail=[..banner.Trail,new BannerProvenanceEntry(_world.CurrentDate,BannerProvenanceKind.Deferred,
                $"Display moved from {GetFixture(duty.First).Date:yyyy-MM-dd} to {GetFixture(target).Date:yyyy-MM-dd} without a fee.",proof.Id)]
        });
        var move=new ReliefMove(_world.CurrentDate,target,next.HistoryId,proof.Id);
        _world.StandBreaks[_world.StandBreaks.IndexOf(duty)]=duty with {Move=move};
    }
}
