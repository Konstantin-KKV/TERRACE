using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<ClubConversation> ClubContacts(ClubId team)
    {
        var career = ActiveCareer();
        if (career.IsRetired || career.LatestClub(team) == null) return [];
        var today = _world.CurrentDate;
        var contacts = new List<ClubConversation>();
        var asked = (career.Conversations ?? []).Where(e => e.Team == team).ToList();
        foreach (var e in asked.Where(e => e.CanMeet(today) && !asked.Any(m => m.Invitation == e.Record)))
            contacts.Add(e.Meeting(today));
        // At most one private disclosure per ticket and one per pair of club and acquaintance.
        var last = career.Trips.Where(t => t.OtherSide != null && t.Result == PersonalTripResult.Attended &&
            GetFixture(t.FixtureId).AwayClubId == team).MaxBy(t => GetFixture(t.FixtureId).Date);
        if (last == null || asked.Any(e => e.Admission == last.OutcomeId)) return contacts;
        var people = _world.SupporterBackgrounds.SelectMany(b => b.Ties).Where(t => t.IsKnown &&
                (t.From == career.CharacterId || t.To == career.CharacterId))
            .Select(t => t.From == career.CharacterId ? t.To : t.From)
            .Concat(career.Commitments.Where(c => c.Kind == CareerCommitmentKind.MeetSupporter).Select(c => c.Counterpart!.Value))
            .Distinct().OrderBy(id => id.Value);
        foreach (var friend in people.Where(p => !asked.Any(e => e.Friend == p)))
            if (ClubConversation.Ask(_world,career,last,friend,today,_ => true) is { } reply)
                contacts.Add(reply);
        return contacts;
    }

    public ClubConversation DiscussTrip(ClubConversation proposal)
    {
        var career = ActiveCareer();
        if (!ClubContacts(proposal.Team).Contains(proposal) || PersonalFreeHours(proposal.Day) < proposal.Hours())
            throw new InvalidOperationException("The conversation is no longer available.");
        var proof = AddPersonalHistory(ClubConversation.Evidence,proposal.Caption(),proposal.References(career.CharacterId));
        var entry = proposal with { Record=proof.Id };
        (career.Conversations ??= []).Add(entry);
        if (entry.Reply == ClubReply.Compare)
        {
            IntroduceBackgroundTies(career.CharacterId);
            IntroduceBackgroundTies(entry.Friend);
            ShiftPersonalTie(entry.Friend,career.CharacterId,6,4,true);
            ShiftPersonalTie(career.CharacterId,entry.Friend,4,4,true);
        }
        return entry;
    }
}
