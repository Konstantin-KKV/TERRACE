using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>A reading of the current tenancy's cultural programme. No designation is carried to the next premises.</summary>
public sealed record HeadquartersCultureProgramme(bool Fitted, int Exhibitions, int CompletedEvenings, CommunityEvent? TemporaryMeeting)
{
    public const int QualifyingEvenings = 2;
    public bool IsCulturalCentre => Fitted && Exhibitions > 0 && CompletedEvenings >= QualifyingEvenings;
}

public sealed partial class CampaignSimulator
{
    public HeadquartersCultureProgramme InspectRoomProgramme(OrganizationId owner)
    {
        var today = _world.CurrentDate;
        var activity = CommunityEventsOf(owner);
        if (_world.HeadquartersTenancyOn(owner, today) is not { } tenancy)
        {
            // A dated cultural booking gives the group a meeting place for that day only.
            var meeting = activity.FirstOrDefault(item => item.Kind == CommunityEventKind.Culture &&
                item.EventDate == today && !string.IsNullOrWhiteSpace(item.Venue));
            return new(false, 0, 0, meeting);
        }

        var fitted = _world.HeadquartersImprovementOf(tenancy.Id) is { } renovation && renovation.ReadyOn <= today;
        var room = IndoorEventCapacity(owner, today);
        var evenings = activity.Where(item => item.Kind == CommunityEventKind.Culture &&
                item.EventDate >= tenancy.EffectiveOn && item.EventDate <= today && item.Venue == room.Place &&
                item.Outcome?.Result == CommunityEventResult.Completed)
            .Select(item => item.EventDate).Distinct().Count();
        var exhibitions = MuseumExhibitionsOf(owner).Count(show => show.OpenedOn >= tenancy.EffectiveOn && show.OpenedOn <= today);
        return new(fitted, exhibitions, evenings, null);
    }
}
