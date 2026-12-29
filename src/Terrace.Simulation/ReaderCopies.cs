using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ReaderCopyOffer(ReaderCopy Copy, OrganizationId Group, CharacterId Reader,
    DateOnly On, DateOnly Until, int Remaining, int HoursLeft);

public sealed partial class CampaignSimulator
{
    // One recent issue per willing reader. Prefer a new contact over a repeat
    // and never take copies from a pending matchday allocation.
    public IReadOnlyList<ReaderCopyOffer> ReaderCopyOffers(OrganizationId id)
    {
        var career = ActiveCareer();
        var group = GetOrganization(id);
        var day = _world.CurrentDate;
        var me = GetCharacter(career.CharacterId);
        if (career.Duties == null || career.IsRetired || _world.IsDissolved(id) ||
            !VotingMembers(group).Contains(me.Id) || me.Age(day) < 18 || LocalityOf(me) != LocalityOf(group) ||
            _world.FootballOn(_world.PrimaryClub(me.Id), day) || ItineraryAt(career, day) != null ||
            JourneyHomeHours(day) > 0 || _world.PassportStamps.Any(s => s.Date == day && s.CharacterId == me.Id) ||
            _world.SectionDuty(me.Id, day) || _world.CourtDuty(me.Id, day) ||
            _world.CommunityEvents.Any(e => e.OrganizationId == id && e.EventDate == day)) return [];
        var hours = PersonalFreeHours(day);
        if (hours < ReaderCopy.Hours) return [];
        var given = career.Commitments.Where(c => c.Copy != null).ToArray();
        if (given.LastOrDefault()?.On == day) return [];
        var used = given.Select(c => c.Copy!.Issue).ToHashSet();
        var duties = career.Duties.Where(d => d.Kind == CareerDutyKind.EditIssue && d.Group == id &&
            day.DayNumber - d.Day.DayNumber is > 0 and <= ReaderCopy.Interval + FanzineCatalog.DistributionDays)
            .ToDictionary(d => d.Subject);
        if (duties.Count == 0) return [];
        var runs = _world.FanzineIssues.Where(i => i.EditorId == me.Id && i.OrganizationId == id &&
            duties.ContainsKey(i.Id.Value) && !used.Contains(i.Id)).Reverse().ToArray();
        if (runs.Length == 0) return [];

        var offers = new List<ReaderCopyOffer>();
        foreach (var reader in VotingMembers(group))
        {
            if (reader == me.Id || career.Muted(reader) || !CompatibleNeighbours(me.Id, reader) ||
                given.Any(c => c.Counterpart == reader && day.DayNumber - c.On.DayNumber < ReaderCopy.Interval) ||
                !OutingFree(reader, LocalityOf(me), day) ||
                CareerChoiceBlockedReason(career, CareerCommitmentKind.MeetSupporter, group, reader, null) != null)
                continue;
            var person = GetCharacter(reader);
            var topic = InterestSession.Interested(person, CareerAim.Press) ? CareerAim.Press : CareerAim.Collecting;
            if (!InterestSession.Interested(person, topic)) continue;
            foreach (var issue in runs)
            {
                if (ReaderCopy.Stock(_world, issue, day, reader) is not { } stock) continue;
                if (ReaderCopy.From(_world, issue, duties[issue.Id.Value].Record, topic, given, reader, day)
                    is not { } copy) continue;
                offers.Add(new(copy, id, reader, day, stock.Until, stock.Remaining, hours - ReaderCopy.Hours));
                break;
            }
        }
        return offers.OrderBy(o => given.LastOrDefault(c => c.Counterpart == o.Reader)?.On)
            .ThenBy(o => o.Reader.Value).ToArray();
    }

    public CareerCommitment DiscussReaderCopy(ReaderCopyOffer offer)
    {
        if (offer == null || !_world.Organizations.ContainsKey(offer.Group) || !ReaderCopyOffers(offer.Group).Contains(offer))
            throw new InvalidOperationException("Recheck this editor, edition, reader and free time.");
        var career = ActiveCareer();
        var entry = offer.Copy.Entry(career, offer.On, offer.Group, offer.Reader);
        if (_world.History.Any(h => h.Id == entry.Id)) throw new InvalidOperationException("Already recorded.");
        var visit = new CareerCommitment(CareerCommitmentKind.MeetSupporter, offer.On, ReaderCopy.Hours,
            entry.Id, offer.Group, offer.Reader) { Copy = offer.Copy };
        _world.History.Add(entry);
        career.Commitments.Add(visit);
        MeetCareerSupporter(career.CharacterId, offer.Reader);
        return visit;
    }
}
