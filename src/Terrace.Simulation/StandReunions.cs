using Terrace.Core;

namespace Terrace.Simulation;

public sealed record StandReunionOffer(StandReunion Proof, DateOnly Day, OrganizationId Group, CharacterId Peer,
    int HoursLeft);

public sealed partial class CampaignSimulator
{
    // An anniversary belongs to the player. It gives no mandate or spending
    // rights. Never name somebody merely because they attended the same game.
    public IReadOnlyList<StandReunionOffer> StandReunions()
    {
        var career = ActiveCareer();
        var day = _world.CurrentDate;
        if (!career.IsPersonalMode || career.StartedOn.Year + 5 > day.Year ||
            StandReunion.Opening(_world, career) is not { OrganizationId: { } groupId } first ||
            StandReunion.Window(first.Date,day) is not { } birthday ||
            career.Commitments.Exists(c => c.Reunion?.Anniversary == birthday) ||
            _world.IsDissolved(groupId) || InTransit(career,day) || _world.SectionDuty(career.CharacterId,day) ||
            _world.CourtDuty(career.CharacterId,day) || _world.FootballOn(_world.PrimaryClub(career.CharacterId),day) ||
            _world.PassportStamps.Any(s => s.Date == day && s.CharacterId == career.CharacterId) ||
            _world.CommunityEvents.Any(e => e.OrganizationId == groupId && e.EventDate == day)) return [];
        var hours = PersonalFreeHours(day);
        var group = GetOrganization(groupId);
        var person = GetCharacter(career.CharacterId);
        if (hours < StandReunion.Hours || person.Age(day) < 18 || LocalityOf(person) != LocalityOf(group)) return [];
        var members = VotingMembers(group).ToHashSet();
        var choices = new List<StandReunionOffer>();
        foreach (var peer in career.Commitments.Where(c => c.Kind == CareerCommitmentKind.MeetSupporter &&
                     c.OrganizationId == groupId && c.Counterpart != null && c.On < birthday)
                 .Select(c => c.Counterpart!.Value).Distinct().OrderBy(id => id.Value))
        {
            if (peer == person.Id || !members.Contains(peer) || career.Muted(peer) ||
                TieOf(person.Id,peer) is not { Known:true, Trust:>0 } ||
                TieOf(peer,person.Id) is not { Known:true, Trust:>0 } ||
                !OutingFree(peer,LocalityOf(person),day) ||
                career.ContactRepairs?.Any(c => c.Reader == peer && c.Day == day) == true ||
                career.WitnessPages?.Any(w => w.Reader == peer && w.Day == day) == true ||
                CareerChoiceBlockedReason(career,CareerCommitmentKind.MeetSupporter,group,peer,null) != null ||
                StandReunion.From(_world,career,first,groupId,peer,day) is not { } proof) continue;
            choices.Add(new(proof,day,groupId,peer,hours-StandReunion.Hours));
        }
        return choices;
    }

    public CareerCommitment CompareStandVisits(StandReunionOffer offer)
    {
        if (offer == null || !StandReunions().Contains(offer))
            throw new InvalidOperationException("Recheck both visits, your companion and the time available.");
        var career = ActiveCareer();
        var entry = offer.Proof.Entry(career,offer.Day,offer.Group,offer.Peer);
        if (_world.History.Any(h => h.Id == entry.Id))
            throw new InvalidOperationException("Already recorded.");
        var meeting = new CareerCommitment(CareerCommitmentKind.MeetSupporter,offer.Day,
            StandReunion.Hours,entry.Id,offer.Group,offer.Peer) { Reunion = offer.Proof };
        _world.History.Add(entry);
        career.Commitments.Add(meeting);
        MeetCareerSupporter(career.CharacterId,offer.Peer);
        return meeting;
    }
}
