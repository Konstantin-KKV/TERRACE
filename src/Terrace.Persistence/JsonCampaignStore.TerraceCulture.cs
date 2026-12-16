using System.Text.Json.Serialization;
using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static StandDesignSnapshot ToDesignSnapshot(StandDesign design) => new(design.Id.Value,
        design.OwnerId.Value, design.Name, design.DesignerId?.Value, design.CreatedOn, design.Provenance,
        design.Revisions.Select(revision => new DesignRevisionSnapshot(revision.Number, revision.SavedOn, revision.SectorId,
            revision.SectorLabel, revision.Rows, revision.Columns, revision.Capacity, revision.Layers, revision.HistoryId.Value, revision.PrintFormat)).ToList());

    private static BannerSnapshot ToBannerSnapshot(BannerArtifact banner) => new(banner.Id.Value, banner.Name,
        banner.OwnerId.Value, banner.CreatorId.Value, banner.CreatedOn, banner.Slogan, banner.Material, banner.Colour, banner.TextColour,
        banner.WidthMetres, banner.HeightMetres, banner.Cost, banner.TransactionId, banner.CreationHistoryId.Value,
        banner.Condition, banner.Status, banner.StorageLocation, banner.Provenance,
        banner.Bookings.Select(booking => new BannerBookingSnapshot(booking.FixtureId.Value, booking.BookedOn, booking.HistoryId.Value)).ToList(),
        banner.Appearances.Select(appearance => new BannerAppearanceSnapshot(appearance.FixtureId.Value, appearance.Date, appearance.Venue,
            appearance.Ground, appearance.City, appearance.Carriers, appearance.Wear, appearance.ConditionAfter, appearance.NotableFor,
            appearance.HistoryId.Value)).ToList(),
        banner.Trail.Select(entry => new BannerTrailSnapshot(entry.On, entry.Kind, entry.Note, entry.HistoryId.Value)).ToList(),
        banner.Restorations.Count == 0 ? null : banner.Restorations.ToList());

    private static PassportStampSnapshot ToPassportSnapshot(PassportStamp stamp) => new(stamp.CharacterId.Value,
        stamp.OrganizationId?.Value, stamp.FixtureId.Value, stamp.PlanId?.Value, stamp.Date, stamp.Venue, stamp.HostClubId.Value,
        stamp.Ground, stamp.City, stamp.HistoryId.Value, stamp.Country, stamp.PersonalTripId?.Value);

    private static void LoadTerraceCulture(CampaignSnapshot snapshot, WorldState world)
    {
        if (snapshot.FormatVersion < 9)
        {
            if (snapshot.StandDesigns is { Count: > 0 } || snapshot.Banners is { Count: > 0 } || snapshot.PassportStamps is { Count: > 0 }
                || snapshot.Choreographies?.Any(item => item.Design is not null || item.Outcome?.Quality is not null) == true)
                throw new InvalidDataException($"Format version {snapshot.FormatVersion} cannot contain terrace culture records.");
            return;
        }

        foreach (var design in snapshot.StandDesigns ?? [])
        {
            try
            {
                if (design.Revisions is null || design.Revisions.Any(revision => revision.Layers is null
                        || !world.History.Any(entry => entry.Id.Value == revision.HistoryId)))
                    throw new InvalidOperationException("The design has missing layers or an unrecorded revision.");
                if (design.Revisions.Any(r => r.PrintFormat is not null && (snapshot.FormatVersion < LayerIdentityFormatVersion
                        || r.PrintFormat != StandPrintFormat.Workshop || r.Layers.Any(layer => layer?.LayerId is null))))
                    throw new InvalidOperationException("Unknown or incompatible artwork print format.");
                if (snapshot.FormatVersion < LocalMosaicFormatVersion && design.Revisions.SelectMany(r => r.Layers)
                        .Any(layer => layer?.LocalMosaic != null))
                    throw new InvalidOperationException("Private PNG layers require format 50.");
                if (snapshot.FormatVersion < LayerNameFormatVersion && design.Revisions.SelectMany(r => r.Layers)
                        .Any(layer => layer?.LayerName != null))
                    throw new InvalidOperationException("Layer names require format 47.");
                if (snapshot.FormatVersion < MirrorFormatVersion && design.Revisions.SelectMany(revision => revision.Layers)
                        .Any(layer => layer is null || layer.Mirrored))
                    throw new InvalidOperationException("Reflected layers require format 30.");
                if (snapshot.FormatVersion < LayerIdentityFormatVersion && design.Revisions.SelectMany(revision => revision.Layers)
                        .Any(layer => layer is null || layer.LayerId.HasValue || layer.Hidden))
                    throw new InvalidOperationException("Layer identity and visibility require campaign format 29.");
                if (snapshot.FormatVersion < StandTransformFormatVersion && design.Revisions.SelectMany(revision => revision.Layers)
                        .Any(layer => layer is null || layer.QuarterTurns != 0 || layer.TransparencyPercent != 0))
                    throw new InvalidOperationException("Layer transformations require campaign format 24.");
                world.AddStandDesign(new StandDesign(new StandDesignId(design.Id), new OrganizationId(design.OwnerId),
                    design.Name, design.DesignerId is { } designer ? new CharacterId(designer) : null, design.CreatedOn)
                {
                    Provenance = design.Provenance,
                    Revisions = design.Revisions.Select(revision => new StandDesignRevision(revision.Number, revision.SavedOn,
                        revision.SectorId, revision.SectorLabel, revision.Rows, revision.Columns, revision.Capacity,
                        revision.Layers, new EventId(revision.HistoryId)) { PrintFormat = revision.PrintFormat }).ToList()
                });
            }
            catch (InvalidOperationException exception)
            {
                throw new InvalidDataException($"Stand design {design.Id} is invalid: {exception.Message}", exception);
            }
        }

        try
        {
            if (snapshot.PassportStamps?.Any(item => item is null) == true)
                throw new InvalidDataException("A passport contains an empty stamp.");
            var stamps = (snapshot.PassportStamps ?? []).Select(saved => new PassportStamp(new CharacterId(saved.CharacterId),
                saved.OrganizationId is { } group ? new OrganizationId(group) : null, new FixtureId(saved.FixtureId),
                saved.PlanId is { } plan ? new MatchdayPlanId(plan) : null, saved.Date, saved.Venue, new ClubId(saved.HostClubId),
                saved.Ground, saved.City, new EventId(saved.HistoryId))
            {
                Country = saved.Country,
                PersonalTripId = saved.PersonalTripId is { } trip ? new PersonalTripId(trip) : null
            }).ToArray();
            world.RestorePassportStamps(stamps);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidDataException($"Invalid passport stamp: {exception.Message}", exception);
        }

        foreach (var banner in snapshot.Banners ?? [])
            world.Banners.Add(FromBannerSnapshot(banner, world, snapshot.FormatVersion));
        var restored = world.Banners.SelectMany(item => item.Restorations).ToList();
        if (world.Transactions.Count(item => item.Category == BannerRestoration.LedgerCategory) != restored.Count
            || world.History.Count(item => item.Type == BannerRestoration.HistoryType) != restored.Count
            || restored.Select(item => item.TransactionId).Distinct().Count() != restored.Count
            || restored.Select(item => item.HistoryId).Distinct().Count() != restored.Count)
            throw new InvalidDataException("A banner restoration does not have a unique matching receipt and history.");
    }

    private static ChoreographyDesignTerms? ValidateDesignTerms(ChoreographySnapshot choreography, WorldState world,
        OrganizationId organizationId, Fixture fixture)
    {
        if (choreography.Design is not { } terms)
        {
            if (choreography.LayoutId.StartsWith(ChoreographyDesignTerms.LayoutPrefix, StringComparison.Ordinal))
                throw new InvalidDataException($"Choreography {choreography.Id} is missing the terms of its design.");
            return null;
        }

        var designId = new StandDesignId(terms.DesignId);
        var design = world.StandDesigns.SingleOrDefault(item => item.Id == designId && item.OwnerId == organizationId);
        var revision = design?.Revisions.SingleOrDefault(item => item.Number == terms.Revision);
        if (revision is null || terms.SectorId != revision.SectorId || terms.Capacity != revision.Capacity
            || terms.Capacity < choreography.MinimumParticipants || terms.EstimatedQuality is < 0 or > 100 || terms.PreparationDays < 1
            || revision.SavedOn > choreography.ConfirmedOn || fixture.Date.DayNumber - choreography.ConfirmedOn.DayNumber < terms.PreparationDays
            || !StandDesignGeometry.Pattern(revision.Rows, revision.Columns, revision.Layers).SequenceEqual(choreography.Pattern))
            throw new InvalidDataException($"Choreography {choreography.Id} refers to an invalid design or revision.");
        return new ChoreographyDesignTerms(designId, terms.Revision, terms.SectorId, terms.Capacity, terms.PreparationDays, terms.EstimatedQuality);
    }

    private static BannerArtifact FromBannerSnapshot(BannerSnapshot banner, WorldState world, int version)
    {
        var owner = new OrganizationId(banner.OwnerId);
        var creator = new CharacterId(banner.CreatorId);
        if (!world.Organizations.ContainsKey(owner) || !world.Characters.ContainsKey(creator)
            || string.IsNullOrWhiteSpace(banner.Name) || banner.WidthMetres <= 0 || banner.HeightMetres <= 0 || banner.Cost < 0
            || !Enum.IsDefined(banner.Status) || !Enum.IsDefined(banner.Material) || !Enum.IsDefined(banner.Colour) || !Enum.IsDefined(banner.TextColour)
            || banner.Condition is < 0 or > 100 || (banner.Condition == 0 && banner.Status == BannerStatus.Active)
            || world.Banners.Any(item => item.Id.Value == banner.Id || item.TransactionId == banner.TransactionId
                || (item.OwnerId == owner && string.Equals(item.Name, banner.Name, StringComparison.OrdinalIgnoreCase)))
            || !world.Transactions.Any(item => item.Id == banner.TransactionId && item.Source == banner.OwnerId.ToString() && item.Amount == -banner.Cost)
            || !world.History.Any(item => item.Id.Value == banner.CreationHistoryId && item.Type == "BannerCreated"))
            throw new InvalidDataException($"Banner {banner.Id} has invalid ownership, design, or creation records.");

        var bookings = banner.Bookings ?? [];
        var appearances = banner.Appearances ?? [];
        var trail = banner.Trail ?? [];
        if ((banner.Status == BannerStatus.Retired && bookings.Count > 0)
            || bookings.Select(item => item.FixtureId).Concat(appearances.Select(item => item.FixtureId)).Distinct().Count() != bookings.Count + appearances.Count
            || bookings.Any(booking => !world.Fixtures.Any(fixture => fixture.Id.Value == booking.FixtureId && fixture.Result is null)
                || !world.MatchdayPlans.Any(plan => plan.FixtureId.Value == booking.FixtureId && plan.OrganizationId == owner)
                || !world.History.Any(item => item.Id.Value == booking.HistoryId && item.Type == "BannerBooked"))
            || appearances.Any(appearance => !world.MatchdayPlans.Any(plan => plan.FixtureId.Value == appearance.FixtureId
                    && plan.OrganizationId == owner && plan.Venue == appearance.Venue && plan.Outcome is { } outcome
                    && outcome.ResolvedOn == appearance.Date && outcome.Attendees.Count == appearance.Carriers)
                || appearance.Carriers <= 0 || appearance.Wear < 0 || appearance.ConditionAfter is < 0 or > 100
                || !world.History.Any(item => item.Id.Value == appearance.HistoryId && item.Type == "BannerDisplayed"))
            || trail.Count == 0 || trail[0].HistoryId != banner.CreationHistoryId
            || trail.Any(entry => !Enum.IsDefined(entry.Kind) || !world.History.Any(item => item.Id.Value == entry.HistoryId)))
            throw new InvalidDataException($"Banner {banner.Id} has inconsistent bookings, appearances, or provenance.");

        var restorations = banner.Restorations ?? [];
        var restorationTrail = trail.Where(entry => entry.Kind == BannerProvenanceKind.Restored).ToList();
        if (restorations.Count != restorationTrail.Count || (restorations.Count > 0 && version < BannerRestorationFormatVersion)
            || restorations.Select(item => item?.HistoryId).Distinct().Count() != restorations.Count
            || restorations.Select(item => item?.TransactionId).Distinct().Count() != restorations.Count
            || restorations.Any(item => item is null || item.On < banner.CreatedOn || item.On > world.CurrentDate
                || item.PreviousCondition is < 1 or >= 100 || item.RestoredCondition <= item.PreviousCondition || item.RestoredCondition > 100
                || item.Cost <= 0 || !restorationTrail.Any(entry => entry.HistoryId == item.HistoryId.Value && entry.On == item.On)
                || !world.Transactions.Any(payment => payment.Id == item.TransactionId && payment.Category == BannerRestoration.LedgerCategory
                    && payment.Date == item.On && payment.Amount == -item.Cost && payment.Source == banner.OwnerId.ToString() && payment.Destination == banner.Name)
                || !world.History.Any(record => record.Id == item.HistoryId && record.Type == BannerRestoration.HistoryType
                    && record.Date == item.On && record.RelatedEntityIds.Contains(banner.Id) && record.RelatedEntityIds.Contains(item.TransactionId)
                    && record.RestrictedTo is { Count: 1 } audience && audience.Contains(owner))))
            throw new InvalidDataException($"Banner {banner.Id} has inconsistent restoration receipts.");

        return new BannerArtifact(new BannerId(banner.Id), banner.Name, owner, creator, banner.CreatedOn, banner.Slogan,
            banner.Material, banner.Colour, banner.TextColour, banner.WidthMetres, banner.HeightMetres, banner.Cost,
            banner.TransactionId, new EventId(banner.CreationHistoryId))
        {
            Condition = banner.Condition,
            Status = banner.Status,
            StorageLocation = banner.StorageLocation,
            Provenance = banner.Provenance,
            Bookings = bookings.Select(item => new BannerBooking(new FixtureId(item.FixtureId), item.BookedOn, new EventId(item.HistoryId))).ToList(),
            Appearances = appearances.Select(item => new BannerAppearance(new FixtureId(item.FixtureId), item.Date, item.Venue, item.Ground,
                item.City, item.Carriers, item.Wear, item.ConditionAfter, item.NotableFor, new EventId(item.HistoryId))).ToList(),
            Restorations = restorations,
            Trail = trail.Select(item => new BannerProvenanceEntry(item.On, item.Kind, item.Note, new EventId(item.HistoryId))).ToList()
        };
    }

    private sealed record StandDesignSnapshot(Guid Id, Guid OwnerId, string Name, Guid? DesignerId, DateOnly CreatedOn,
        DataProvenance Provenance, List<DesignRevisionSnapshot>? Revisions);

    private sealed record DesignRevisionSnapshot(int Number, DateOnly SavedOn, string SectorId, string SectorLabel, int Rows,
        int Columns, int Capacity, IReadOnlyList<DesignElement> Layers, Guid HistoryId,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] StandPrintFormat? PrintFormat = null);

    private sealed record DesignTermsSnapshot(Guid DesignId, int Revision, string SectorId, int Capacity, int PreparationDays, int EstimatedQuality);

    private sealed record PassportStampSnapshot(Guid CharacterId, Guid? OrganizationId, Guid FixtureId, Guid? PlanId, DateOnly Date,
        MatchdayVenue Venue, Guid HostClubId, string Ground, string City, Guid HistoryId, string? Country = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? PersonalTripId = null);

    private sealed record BannerSnapshot(Guid Id, string Name, Guid OwnerId, Guid CreatorId, DateOnly CreatedOn, string Slogan,
        BannerMaterial Material, DesignColour Colour, DesignColour TextColour, int WidthMetres, int HeightMetres, decimal Cost,
        Guid TransactionId, Guid CreationHistoryId, int Condition, BannerStatus Status, string StorageLocation, DataProvenance Provenance,
        List<BannerBookingSnapshot>? Bookings, List<BannerAppearanceSnapshot>? Appearances, List<BannerTrailSnapshot>? Trail,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<BannerRestoration>? Restorations = null);

    private sealed record BannerBookingSnapshot(Guid FixtureId, DateOnly BookedOn, Guid HistoryId);

    private sealed record BannerAppearanceSnapshot(Guid FixtureId, DateOnly Date, MatchdayVenue Venue, string Ground, string City,
        int Carriers, int Wear, int ConditionAfter, string? NotableFor, Guid HistoryId);

    private sealed record BannerTrailSnapshot(DateOnly On, BannerProvenanceKind Kind, string Note, Guid HistoryId);
}
