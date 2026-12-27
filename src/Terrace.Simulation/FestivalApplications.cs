using Terrace.Core;

namespace Terrace.Simulation;

public sealed record FestivalCall(FixtureId Fixture,EventId Invitation,OrganizationId Side,DateOnly Today,DateOnly Match,
    FestivalKind Kind,FestivalRole State,FestivalBlock? Block,decimal GroupFare,decimal VenueFee,int Hours,int Health);

public sealed partial class CampaignSimulator
{
    public FestivalCall? PersonalFestival(FixtureId fixture)
    {
        var career=ActiveCareer();
        var actor=career.CharacterId;
        var today=_world.CurrentDate;
        var trip=_world.InternationalPrograms.SingleOrDefault(p=>p.FixtureId==fixture);
        if (trip?.PartnerId is not { } other || trip.Festival is not { } meeting) return null;
        var match=GetFixture(fixture);
        var pledge=meeting.Pledge;
        var mine=new[]{trip.OrganizerId,other}.Where(id=>MatchdayRoster(GetOrganization(id)).Contains(actor)).ToArray();
        if (pledge==null && (mine.Length==0 || match.Date<=today || GetCharacter(actor).Age(today)<18))
            return null;
        var side=pledge?.Side ?? mine[0];
        var team=GetOrganization(side);
        var booking=MatchdayPlanFor(side,fixture);
        var role=pledge?.State(_world,trip) ?? FestivalRole.Invited;
        var cost=WorkshopShiftHealth();
        FestivalBlock? block=null;
        if (match.Date>today && role is FestivalRole.Invited or FestivalRole.Applied)
        {
            if (meeting.Reply is { Accepted:false } || CancelledMatchdayPlanFor(side,fixture)!=null ||
                CancelledMatchdayPlanFor(side==other ? trip.OrganizerId : other,fixture)!=null) block=FestivalBlock.Cancelled;
            else if (!mine.Contains(side) || _world.IsDissolved(side)) block=FestivalBlock.NoMember;
            else if (booking==null) block=FestivalBlock.NoPlan;
            else if (PersonalHoursBalance(match.Date)<0 || ItineraryAt(career,match.Date)!=null ||
                career.SocietyDay(match.Date)!=null || _world.CourtDuty(actor,match.Date)) block=FestivalBlock.Calendar;
            else
            {
                var limited=WithGuestLimit(booking)!;
                var ready=AssignAwaySeats(team,match,limited,FixtureRoster(team,match),limited==booking,out _,out _);
                int seats=Math.Min(SeatsFor(limited.Capacity,ready.Count),RotaFor(team,match,ready).Places);
                if (!ready.Take(seats).Contains(actor)) block=FestivalBlock.NotExpected;
                else if (pledge==null && career.Health<=cost) block=FestivalBlock.Health;
                else if (pledge==null && PersonalActivityUnavailableReason(PersonalActionKind.Volunteer)!=null)
                    block=FestivalBlock.Shift;
            }
        }
        return new(fixture,meeting.Invitation,side,today,match.Date,meeting.Kind,role,block,
            booking?.Cost ?? 0m,meeting.Fee,ActivityTerms(PersonalActionKind.Volunteer).Hours,cost);
    }

    public FestivalPledge ChooseFestivalRole(FestivalCall offer,FestivalChoice choice)
    {
        var career=ActiveCareer();
        if (!Enum.IsDefined(choice) || offer.Match<=_world.CurrentDate || PersonalFestival(offer.Fixture)!=offer ||
            offer.State!=(choice==FestivalChoice.Withdraw ? FestivalRole.Applied : FestivalRole.Invited) ||
            choice==FestivalChoice.Apply && offer.Block!=null || offer.Block==FestivalBlock.Cancelled)
            throw new InvalidOperationException("Recheck this invitation, your calendar and group booking.");
        var trip=OpenExchange(offer.Fixture);
        var meeting=trip.Festival!;
        FestivalPledge next;
        if (choice==FestivalChoice.Withdraw)
        {
            var pledge=meeting.Pledge!;
            var notice=AddPersonalHistory(FestivalPledge.Released,FestivalWithdrawal.Summary,
                FestivalWithdrawal.References(pledge));
            next=pledge with { Withdrawal=new(offer.Today,notice.Id) };
        }
        else
        {
            EventId? work=null,plan=null;
            if (choice==FestivalChoice.Apply)
            {
                plan=MatchdayPlanFor(offer.Side,offer.Fixture)!.ConfirmationHistoryId;
                DoPersonalActivity(PersonalActionKind.Volunteer,null,meeting.Invitation);
                work=career.Activities[^1].RecordId;
            }
            next=new FestivalPledge(career.CharacterId,offer.Side,offer.Today,plan,work,default);
            var notice=AddPersonalHistory(FestivalPledge.Filed,next.Summary(),next.References(meeting,trip));
            next=next with { Note=notice.Id };
        }
        KeepFestival(trip,meeting with { Pledge=next });
        return next;
    }
}
