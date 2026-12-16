using Terrace.Core;

namespace Terrace.Simulation;

public sealed record CityInvitation(CityVisit Visit,int Hours,decimal Cost,int Fatigue,string? Blocked);

public sealed partial class CampaignSimulator
{
    public HistoricalEvent? CityReply(CityVisit visit)
    {
        if (_world.Career is not { IsPersonalMode: true, CityVisits: { } attended } ||
            !attended.Exists(v => v.Receipt == visit.Receipt && v.Host == visit.Host)) return null;
        return _world.History.FindLast(h => h.Date == visit.On && h.Type is CityVisit.FollowUp or CityVisit.Declined &&
            h.RelatedEntityIds.Contains(visit.Receipt.Value));
    }

    // The host can offer one follow-up during this visit. A preview never pens a
    // reply, commits the player to a shift or reserves an extra room.
    public CityInvitation? CurrentCityInvitation()
    {
        var career = ActiveCareer();
        if (career.CityVisits is not { Count: > 0 } visits || visits[^1].On != _world.CurrentDate) return null;
        var visit = visits[^1];
        if (CityReply(visit) != null) return null;
        var local = LocalSession(visit.Group,visit.Activity,visit.On,visit);
        if (local.Block != null || local.Place != visit.Place || local.City != visit.City ||
            local.Tenancy != visit.Tenancy || local.Venue != visit.Venue) return null;

        var routine = CareerPractice().HasWorkshopRoutine;
        if (visit.Activity == CityActivity.Exhibition)
        {
            if (HasSteppedBack(career) || !VotingMembers(GetOrganization(visit.Group)).Contains(career.CharacterId)) return null;
            return new(visit,CareerCommitmentHours(CareerCommitmentKind.HelpGroup),0,routine ? 2 : 4,
                CareerChoiceBlockedReason(career,CareerCommitmentKind.HelpGroup,GetOrganization(visit.Group),null,null));
        }
        var training = visit.Activity == CityActivity.Training;
        if (training && career.EducationSessions >= PersonalCareer.EducationTarget) return null;
        var kind = training ? PersonalActionKind.Study : PersonalActionKind.Volunteer;
        var terms = ActivityTerms(kind);
        return new(visit,terms.Hours,terms.Cost,training ? 0 : routine ? 3 : 6,PersonalActivityUnavailableReason(kind));
    }

    public HistoricalEvent AnswerCityInvitation(CityInvitation expected,bool stay)
    {
        var career = ActiveCareer();
        var offer = CurrentCityInvitation();
        if (offer == null || offer != expected)
            throw new InvalidOperationException("Recheck the host and the opening hours.");
        var visit = offer.Visit;
        if (!stay) return AddPersonalHistory(CityVisit.Declined,visit.Activity.ToString(),
            career.CharacterId.Value,visit.Host.Value,visit.Receipt.Value);
        if (offer.Blocked != null) throw new InvalidOperationException(offer.Blocked);

        EventId work;
        if (visit.Activity == CityActivity.Exhibition)
        {
            DoCareerChoice(CareerCommitmentKind.HelpGroup,visit.Group);
            work = career.Commitments[^1].RecordId;
        }
        else
        {
            DoPersonalActivity(visit.Activity == CityActivity.Training ? PersonalActionKind.Study : PersonalActionKind.Volunteer);
            work = career.Activities[^1].RecordId;
        }
        ShiftPersonalTie(visit.Host,career.CharacterId,3,1,true);
        return AddPersonalHistory(CityVisit.FollowUp,visit.Activity.ToString(),
            career.CharacterId.Value,visit.Host.Value,visit.Receipt.Value,work.Value);
    }
}
