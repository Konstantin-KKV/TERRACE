using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Validate the exceptional date only after the country and its calendar
    // have been bound. The ordinary receipt already authenticated its links.
    private static void ValidateCourtDates(WorldState world)
    {
        if (world.Career?.CityVisits is not { Count: > 0 } visits) return;
        foreach (var visit in visits)
        {
            if (visit.SaturdayFixture is not { } fixture) continue;
            var club = world.Clubs[world.Organizations[visit.Group].ClubId];
            if (CityVisit.MovedFor(world, visit.Group, visit.Activity, visit.On) != fixture ||
                visit.Venue != club.HomeVenueId?.Value || visit.City != club.City ||
                visit.Place != (club.Ground ?? club.Name) ||
                visit.Rate != world.EconomyAt(club.Id, visit.On).Materials ||
                world.FootballOn(club.Id, visit.On))
                throw new InvalidDataException("A Friday session must precede the home fixture at this ground.");
        }
    }

    private static void ValidateCityVisits(WorldState world,int version)
    {
        bool moved = world.Career?.CityVisits?.Exists(v => v?.SaturdayFixture != null) == true;
        if (moved ? version < CourtMoveVersion : version == CourtMoveVersion)
            throw new InvalidDataException("A moved court session requires its original date and fixture.");
        const string category = "Personal: " + CityVisit.Fee;
        var receipts = world.History.Where(h => h.Type == CityVisit.HistoryType).ToArray();
        var replies = world.History.Where(h => h.Type is CityVisit.FollowUp or CityVisit.Declined).ToArray();
        var fees = world.Transactions.Count(t => t.Category == category);
        if (world.Career is not { CityVisits: { } visits } career)
        {
            if (version is CivicPlaceVersion or CityVisitFormatVersion || receipts.Length != 0 || replies.Length != 0 || fees != 0)
                throw new InvalidDataException("A city session is missing its participants.");
            return;
        }
        if (version < CityVisitFormatVersion || visits.Count == 0 || visits.Count != receipts.Length || fees != visits.Count)
            throw new InvalidDataException("Incompatible or incomplete visit register.");
        if (visits.Any(v => v != null && CivicPlace.For(v.Activity) != null)
            ? version < CivicPlaceVersion : version == CivicPlaceVersion)
            throw new InvalidDataException("A civic meeting needs a dated public place.");
        var index = IndexFor(world);
        var meetings = career.Commitments.ToDictionary(c => c.RecordId);
        var commitments = new HashSet<EventId>();
        var charges = new HashSet<Guid>();
        var leases = world.HeadquartersDecisions.Where(d => d.Kind == HeadquartersDecisionKind.RentRoom).ToDictionary(d => d.Id);
        var fittings = world.HeadquartersImprovements.ToDictionary(d => d.TenancyId);
        var positions = world.History.Select((item,n) => (item.Id,n)).ToDictionary(pair => pair.Id,pair => pair.n);
        var closings = world.History.Where(h => h.Type == "MuseumExhibitionClosed")
            .ToLookup(h => h.RelatedEntityIds.LastOrDefault());
        for (int i = 0; i < visits.Count; ++i)
        {
            var v = visits[i];
            var note = receipts[i];
            if (v == null || (v.SaturdayFixture == null &&
                    !CityVisit.Scheduled(v.Activity,v.On) && !OralLeaf.Thursday(v.Activity,v.On)) || v.On < career.StartedOn || v.On > world.CurrentDate ||
                i > 0 && visits[i-1].On >= v.On || string.IsNullOrWhiteSpace(v.Place) || string.IsNullOrWhiteSpace(v.City) ||
                v.Participants == null || v.Participants.Count == 0 || v.Participants.Count >= v.Capacity ||
                v.Participants[0] != v.Host || v.Participants.Distinct().Count() != v.Participants.Count ||
                v.Participants.Any(person => person == career.CharacterId || !world.Characters.ContainsKey(person)) ||
                !world.Organizations.ContainsKey(v.Group) || !commitments.Add(v.Meeting) ||
                !meetings.TryGetValue(v.Meeting,out var action) || action.Kind != CareerCommitmentKind.MeetSupporter ||
                action.OrganizationId != v.Group || action.Counterpart != v.Host || action.On != v.On || action.Hours != CityVisit.Hours ||
                v.Receipt != note.Id || note.Date != v.On || note.RestrictedTo is not { Count: 0 } ||
                v.Rate is <= 0m or > 10m || note.Description != CityVisit.Summary(v.Activity,v.City,v.Place,v.Capacity,v.Rate) ||
                !note.RelatedEntityIds.SequenceEqual(CityVisit.Links(career.CharacterId,v.Group,v.Host,
                    v.Meeting,v.Payment,v.Tenancy,v.Venue,v.Participants,v.SaturdayFixture)))
                throw new InvalidDataException("A city session lacks its dated meeting or venue receipt.");
            if (world.Organizations[v.Group].ClubId!=world.ClubAtEntry(career,v.On,v.Meeting) &&
                (!positions.TryGetValue(v.Meeting,out var at) ||
                 !HouseholdMove.PrintGuest(career,v.Group,v.Activity,v.On,id=>positions.TryGetValue(id,out var order) && order<at) ||
                 !world.Cities.TryGetValue(PrintResidency.Port,out var port) || port.Name!=v.City ||
                 v.Rate!=world.EconomyAt(PrintResidency.Athletic,v.On).Materials))
                throw new InvalidDataException("A visiting print worker requires a dated Northport residence.");
            if (!charges.Add(v.Payment) || index.Transactions[v.Payment] is not [var transfer] ||
                transfer.Category != category || transfer.Destination != CityVisit.Fee || transfer.Date != v.On ||
                transfer.Amount != -CityVisit.Quote(v.Activity,v.Rate) || transfer.Source != career.CharacterId.Value.ToString())
                throw new InvalidDataException("A city session lacks its personal payment.");
            if (CivicPlace.At(world,v.Activity,v.On) is { } publicRoom)
            {
                if (CivicPlace.Inventory(world,v.Activity,v.On) || v.Tenancy != null || !CivicPlace.Covers(world,v.Group,v.City) || v.Venue != publicRoom.Id ||
                    v.Place != publicRoom.Name || v.Capacity != publicRoom.Seats ||
                    v.Rate != world.EconomyAt(DepotPlacement.Club,v.On).Materials)
                    throw new InvalidDataException("The city venue does not match the advertised meeting.");
                continue;
            }
            if (v.Activity == CityActivity.Training)
            {
                if (v.Tenancy != null || v.Capacity != CityVisit.CourtPlaces ||
                    v.Venue is not { } site || !world.Venues.ContainsKey(new(site)))
                    throw new InvalidDataException("The practice needs a registered sports ground.");
                continue;
            }

            // Keep the tenancy that was actually used. Later changes on the same day
            // and the host's eventual departure cannot invalidate an earlier visit.
            if (v.Tenancy is { } tenancy)
            {
                if (!leases.TryGetValue(tenancy,out var room) || room.OrganizationId != v.Group ||
                    room.EffectiveOn > v.On || room.Place != v.Place || positions[room.HistoryId] > positions[note.Id] ||
                    world.HeadquartersDecisions.Any(d => d.EndsTenancyId == tenancy && positions[d.HistoryId] < positions[note.Id]))
                    throw new InvalidDataException("The visit and rental receipt disagree.");
                var seats = room.IndoorCapacity;
                if (fittings.TryGetValue(tenancy,out var fit) && positions[fit.HistoryId] < positions[note.Id])
                {
                    if (fit.ReadyOn > v.On) throw new InvalidDataException("The work table was being refitted.");
                    seats += fit.IndoorCapacityBonus;
                }
                if (v.Capacity != seats) throw new InvalidDataException("Incorrect fitted capacity.");
            }
            else if (v.Capacity != HeadquartersCatalog.InformalIndoorCapacity)
                throw new InvalidDataException("Incorrect informal capacity.");
            if (v.Activity == CityActivity.Exhibition)
            {
                if (v.Venue is not { } show ||
                    index.History[new(show)] is not [{ Type: "MuseumExhibitionOpened" } open] ||
                    open.RestrictedTo?.Contains(v.Group) != true || open.RelatedEntityIds.FirstOrDefault() != v.Group.Value ||
                    open.Date > v.On || positions[open.Id] > positions[note.Id] ||
                    closings[show].Any(end => positions[end.Id] < positions[note.Id]))
                    throw new InvalidDataException("The visit needs a real open exhibition.");
            }
            else if (v.Venue != null) throw new InvalidDataException("A workshop entry has a spurious venue reference.");
        }

        if (replies.Length == 0) return;
        var seen = new HashSet<EventId>();
        var doors = visits.ToDictionary(v => v.Receipt);
        var activities = career.Activities.ToDictionary(a => a.RecordId);
        foreach (var reply in replies)
        {
            var links = reply.RelatedEntityIds.ToArray();
            bool stayed = reply.Type == CityVisit.FollowUp;
            if (links.Length != (stayed ? 4 : 3) || reply.RestrictedTo is not { Count: 0 } ||
                !doors.TryGetValue(new(links[2]),out var visit) || !seen.Add(visit.Receipt) ||
                links[0] != career.CharacterId.Value || links[1] != visit.Host.Value ||
                visit.On != reply.Date || reply.Description != visit.Activity.ToString() ||
                positions[reply.Id] <= positions[visit.Receipt])
                throw new InvalidDataException("A city invitation requires exactly one reply to the host on the day.");
            if (!stayed) continue;

            EventId work = new(links[3]);
            if (!positions.TryGetValue(work,out var shift) || shift <= positions[visit.Receipt] || shift >= positions[reply.Id])
                throw new InvalidDataException("A follow-up cannot claim earlier or missing work.");
            if (visit.Activity == CityActivity.Exhibition)
            {
                if (!meetings.TryGetValue(work,out var duty) || duty.Kind != CareerCommitmentKind.HelpGroup ||
                    duty.OrganizationId != visit.Group || duty.On != visit.On ||
                    closings[visit.Venue!.Value].Any(end => positions[end.Id] < shift))
                    throw new InvalidDataException("An exhibition invitation requires an actual shift before closure.");
            }
            else if (!activities.TryGetValue(work,out var session) || session.On != visit.On || session.ReportNumber != null ||
                session.Kind != (visit.Activity == CityActivity.Training ? PersonalActionKind.Study : PersonalActionKind.Volunteer))
                throw new InvalidDataException("A city invitation needs the agreed activity.");
        }
    }
}
