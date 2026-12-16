using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private void RegionalOwnershipReview(DateOnly date)
    {
        if (date.Month != 7 || date.Day != 25 || _world.Calendars.Count == 0) return;
        foreach (var calendar in _world.Calendars)
        {
            if (_world.RegionalOpening(calendar, date) is not { } opening) continue;
            var (club, file) = opening;
            var country = _world.CountryOf(club)!.Id;
            if (_world.ClubTransitions.Any(c => c.CountryId == country)) continue;
            var group = _world.Organizations.Values.Where(o => o.ClubId == club && !_world.IsDissolved(o.Id))
                .OrderBy(o => o.Id.Value).FirstOrDefault();
            if (group == null) continue;
            var key = new ClubTransitionId(_world.NextDeterministicGuid());
            var transfer = date.AddDays(RegionalReview.NoticeDays);
            var announcement = AddHistory(date, "ClubTransferAnnounced", file.Announcement(ClubName(club), transfer),
                key.Value, club.Value, file.PreviousDrop.Value, file.LatestDrop.Value);
            var policy = new ClubTransition(key, club, country, group.Id, RegionalReview.Trust, file.Owner(),
                date, transfer, announcement.Id) { Regional = file };
            _world.ClubTransitions.Add(policy with { AccessReviews = [OpenAccessInquiry(policy, date, file.Climate)] });
        }
    }
}
