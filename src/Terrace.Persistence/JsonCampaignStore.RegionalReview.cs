using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Called after the two-division calendars and movement records have themselves been verified.
    private static void ValidateRegionalReviews(WorldState world, int version)
    {
        if (version == RegionalReviewVersion && !world.ClubTransitions.Any(t => t.Regional != null))
            throw new InvalidDataException("A linked ownership file has been removed.");
        foreach (var policy in world.ClubTransitions)
        {
            if (world.RegisterFor(policy.ClubId)?.Schedule is not { } calendar)
            {
                if (policy.Regional != null) throw new InvalidDataException("A regional file has no registered calendar.");
                continue;
            }
            if (version < RegionalReviewVersion || policy.Regional is not { } file ||
                world.RegionalOpening(calendar, policy.AnnouncedOn) is not { } source ||
                source.Club != policy.ClubId || source.File != file ||
                policy.PreviousOwner != RegionalReview.Trust || policy.IncomingOwner != file.Owner() ||
                policy.TransferOn != policy.AnnouncedOn.AddDays(RegionalReview.NoticeDays) ||
                policy.AccessReviews is not [var initial, ..] || initial.OpenedOn != policy.AnnouncedOn ||
                initial.Climate != file.Climate ||
                IndexFor(world).History[policy.AnnouncementId] is not [var announcement] ||
                announcement.RestrictedTo != null || announcement.Provenance != DataProvenance.Simulated ||
                !announcement.RelatedEntityIds.SequenceEqual([policy.Id.Value, policy.ClubId.Value,
                    file.PreviousDrop.Value, file.LatestDrop.Value]) ||
                announcement.Description != file.Announcement(world.Clubs[policy.ClubId].Name, policy.TransferOn))
                throw new InvalidDataException("Club ownership evidence disagrees with the relegation and attendance records.");
        }
    }
}
