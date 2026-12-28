using Terrace.Core;

namespace Terrace.Simulation;

public sealed record SectionInvitation(Guid Match,CharacterId Contact,OrganizationId Circle,
    EventId? Intro,int Hours,string? Blocked);

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<SectionInvitation> SectionContacts(Guid match)
    {
        var career=ActiveCareer();
        var day=_world.CurrentDate;
        if (_world.SectionsPausedOn!=null || career.SectionPasses?.SingleOrDefault(p=>p.Match==match) is not
            {Result.Entry:SectionEntry.Present} visit || day.DayNumber-visit.Day.DayNumber is <0 or >SectionExchange.Days ||
            career.SectionFriends?.Any(x=>x.Match==match)==true) return [];
        var me=GetCharacter(career.CharacterId);
        var place=LocalityOf(me);
        if (_world.PrimaryClub(me.Id)!=me.ClubAffinity ||
            SportingSociety.For(_world,me.ClubAffinity) is not {} society) return [];
        var hall=society.Sections.Single(s=>s.Game==visit.Game);
        // A circle can respond to a ticket holder for the week after a game.
        // The volunteer is offering a local meeting, not claiming a stadium stamp.
        if (place!=_world.Clubs[me.ClubAffinity].City || ItineraryAt(career,day)!=null) return [];
        var fixtures=_world.Fixtures.Where(f=>f.Date==day).Select(f=>f.Id).ToHashSet();
        var occupied=_world.PassportStamps.Where(s=>fixtures.Contains(s.FixtureId)).Select(s=>s.CharacterId).ToHashSet();
        var invites=new List<SectionInvitation>();
        foreach (var group in _world.Organizations.Values.Where(o=>!_world.IsDissolved(o.Id) &&
            SectionExchange.SharesHall(_world,me.ClubAffinity,o.ClubId,visit)))
        {
            if (_world.CommunityEvents.Any(e=>e.OrganizationId==group.Id && e.EventDate==day)) continue;
            foreach (var id in VotingMembers(group))
            {
                var other=GetCharacter(id);
                if (id==me.Id || _world.SectionDuty(id,day) || occupied.Contains(id) || other.SteppedBackOn<=day || other.Age(day)<18 ||
                    LocalityOf(other)!=place || !SectionExchange.Hosts(other,hall) ||
                    (group.ClubId!=me.ClubAffinity && (other.ClubAffinity!=group.ClubId || ResidentBusy(id,day) ||
                        _world.ReadingJourney(id,day) || _world.FootballOn(group.ClubId,day))) ||
                    TieOf(id,me.Id) is {Trust:<0} || TieOf(me.Id,id) is {Trust:<0} ||
                    career.Commitments.Any(c=>c.Counterpart==id && c.On==day)) continue;
                var prior=career.SectionFriends?.LastOrDefault(x=>x.Contact==id && day.DayNumber-x.Day.DayNumber<SectionExchange.SeasonDays);
                if (prior!=null && (prior.Introduction!=null || prior.Game==visit.Game || prior.Circle!=group.Id ||
                    prior.Day>=visit.Day || TieOf(id,me.Id) is not {Trust:>0})) continue;
                var workshop=prior!=null;
                var hours=workshop ? ActivityTerms(PersonalActionKind.Volunteer).Hours : CareerCommitmentHours(CareerCommitmentKind.MeetSupporter);
                var reason=workshop ? PersonalActivityUnavailableReason(PersonalActionKind.Volunteer)
                    : CareerChoiceBlockedReason(career,CareerCommitmentKind.MeetSupporter,group,id,null,hallVisit:visit);
                invites.Add(new(match,id,group.Id,prior?.Receipt,hours,reason));
            }
        }
        // Repeat encounters, then a different circle. Resolve ties deterministically.
        return invites.OrderBy(i=>i.Intro==null)
            .ThenBy(i=>GetOrganization(i.Circle).Members.TryGetValue(me.Id,out var role) && WorldState.IsCurrentMember(role))
            .ThenBy(i=>i.Contact.Value).ThenBy(i=>i.Circle.Value).ToArray();
    }

    public SectionExchange AcceptSectionContact(SectionInvitation offer)
    {
        var career=ActiveCareer();
        if (offer.Blocked!=null || !SectionContacts(offer.Match).Contains(offer))
            throw new InvalidOperationException("Recheck this meeting and your schedule.");
        var ticket=career.SectionPasses!.Single(p=>p.Match==offer.Match);
        EventId action;
        if (offer.Intro==null)
        {
            RecordCareerCommitment(career,CareerCommitmentKind.MeetSupporter,
                MeetCareerSupporter(career.CharacterId,offer.Contact),offer.Circle,offer.Contact,
                privateMeeting:GetOrganization(offer.Circle).ClubId!=_world.PrimaryClub(career.CharacterId));
            action=career.Commitments[^1].RecordId;
        }
        else
        {
            DoPersonalActivity(PersonalActionKind.Volunteer);
            action=career.Activities[^1].RecordId;
            ShiftPersonalTie(offer.Contact,career.CharacterId,3,1,true);
        }
        var record=AddPersonalHistory(SectionExchange.Evidence,SectionExchange.Describe(ticket,offer.Intro),
            SectionExchange.Links(ticket,career.CharacterId,offer.Contact,offer.Circle,action,offer.Intro));
        var accepted=new SectionExchange(ticket.Match,ticket.Game,_world.CurrentDate,offer.Contact,offer.Circle,
            action,offer.Intro,record.Id);
        (career.SectionFriends??=[]).Add(accepted);
        return accepted;
    }
}
