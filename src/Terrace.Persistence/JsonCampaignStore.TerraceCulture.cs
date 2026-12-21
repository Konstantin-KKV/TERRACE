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
        banner.Bookings.Select(booking => new BannerBookingSnapshot(booking.FixtureId.Value, booking.BookedOn, booking.HistoryId.Value, booking.HandFlag)).ToList(),
        banner.Appearances.Select(appearance => new BannerAppearanceSnapshot(appearance.FixtureId.Value, appearance.Date, appearance.Venue,
            appearance.Ground, appearance.City, appearance.Carriers, appearance.Wear, appearance.ConditionAfter, appearance.NotableFor,
            appearance.HistoryId.Value,appearance.Assigned?.Select(c=>c.Value).ToList(),appearance.HandFlag)).ToList(),
        banner.Trail.Select(entry => new BannerTrailSnapshot(entry.On, entry.Kind, entry.Note, entry.HistoryId.Value)).ToList(),
        banner.Restorations.Count == 0 ? null : banner.Restorations.ToList(), banner.Cut);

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
        ValidateBannerCrews(world,snapshot.FormatVersion);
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

    private static void ValidateBannerCrews(WorldState w,int version)
    {
        int expected=w.Banners.Sum(b=>b.Appearances.Count(a=>a.Assigned!=null));
        if (version==BannerCrewVersion && expected==0)
            throw new InvalidDataException("Missing banner crew details.");
        if (w.Banners.Count==0) return;
        // Legacy histories used four references and counted everyone at the gate.
        // New settlements carry their exact booking and the assigned people in gate order.
        var orders=new Dictionary<Guid,(int Order,HistoricalEvent Row)>();
        var decisions=new List<(HistoricalEvent Row,Guid[] Keys,int Order)>();
        int lastOrder=0;
        foreach (var e in w.History)
        {
            if (e.Type=="BannerBooked")
            {
                if (e.RelatedEntityIds.Count==4 && version<BannerFlagVersion)
                    throw new InvalidDataException("This format cannot store a hand flag.");
                orders[e.Id.Value]=(++lastOrder,e);
            }
            if (e.Type is not ("BannerDisplayed" or "BannerNotDisplayed") || e.RelatedEntityIds.Count<=4) continue;
            var keys=e.RelatedEntityIds.ToArray();
            if (!orders.TryGetValue(keys[4],out var q) || !q.Row.RelatedEntityIds.Take(3).SequenceEqual(keys.Take(3)) ||
                q.Row.Date>e.Date) throw new InvalidDataException("Invalid banner booking receipt.");
            decisions.Add((e,keys,q.Order));
        }
        foreach (var cloth in w.Banners)
        {
            foreach (var booking in cloth.Bookings)
                if (!orders.TryGetValue(booking.HistoryId.Value,out var q) ||
                    !q.Row.RelatedEntityIds.SequenceEqual(BannerBooking.Keys(cloth,booking.FixtureId,booking.HandFlag)) ||
                    booking.HandFlag && (!cloth.FlagSize || cloth.ConditionBefore(booking.HistoryId)<BannerBooking.FlagMinimum))
                    throw new InvalidDataException("The selected cloth or mounting no longer matches the booking.");
            if (cloth.Appearances.Any(a=>a.HandFlag && (version<BannerFlagVersion || a.Assigned==null)))
                throw new InvalidDataException("A flag appearance needs a recorded holder.");
        }
        if (decisions.Count==0 && expected==0) return;
        var cloths=w.Banners.ToLookup(b=>b.Id.Value);
        var plans=w.MatchdayPlans.ToLookup(p=>(p.OrganizationId.Value,p.FixtureId.Value));
        var memories=w.Memories.ToLookup(m=>m.HistoricalEventId);
        foreach (var fixture in decisions.GroupBy(x=>x.Keys[2]))
        {
            var taken=new HashSet<CharacterId>();
            var seen=new HashSet<Guid>();
            foreach (var (row,keys,_) in fixture.OrderBy(x=>x.Order))
            {
                if (!seen.Add(keys[0]) || cloths[keys[0]].ToArray() is not [var cloth] ||
                    cloth.OwnerId.Value!=keys[1] ||
                    !cloth.Trail.Any(t=>t.Kind==BannerProvenanceKind.Booked && t.HistoryId.Value==keys[4]))
                    throw new InvalidDataException("Inconsistent cloth or reservation.");
                var result=plans[(keys[1],keys[2])].FirstOrDefault(p=>p.Outcome!=null)?.Outcome;
                var order=orders[keys[4]].Row;
                bool hand=order.RelatedEntityIds.Count==4;
                if (!order.RelatedEntityIds.SequenceEqual(BannerBooking.Keys(cloth,new FixtureId(keys[2]),hand)) ||
                    hand && (!cloth.FlagSize || cloth.ConditionBefore(order.Id)<BannerBooking.FlagMinimum))
                    throw new InvalidDataException("The flag booking is inconsistent with its paid piece.");
                var crew=BannerLift.Take(cloth,order.Id,result?.Attendees ?? [],taken,hand,
                    hand ? cloth.ConditionBefore(row.Id) : null);
                if (crew.Raised!=(row.Type=="BannerDisplayed") ||
                    !keys.Skip(5).SequenceEqual(crew.Assigned.Select(c=>c.Value)) ||
                    !memories[row.Id].Select(m=>m.CharacterId).OrderBy(c=>c.Value).SequenceEqual(crew.Assigned.OrderBy(c=>c.Value)))
                    throw new InvalidDataException("Banner holders disagree with attendance, priority or memories.");
                if (crew.Raised)
                {
                    if (cloth.Appearances.Where(a=>a.FixtureId.Value==keys[2]).ToArray() is not [{Assigned:not null} use] ||
                        use.HandFlag!=hand || use.HistoryId!=row.Id || use.Date!=row.Date || !use.Assigned.SequenceEqual(crew.Assigned))
                        throw new InvalidDataException("Missing or repeated banner assignment.");
                    expected--;
                }
                else if (cloth.Appearances.Any(a=>a.FixtureId.Value==keys[2]) ||
                    !cloth.Trail.Any(t=>t.Kind==BannerProvenanceKind.NotDisplayed && t.HistoryId==row.Id))
                    throw new InvalidDataException("A rolled banner was credited with an appearance.");
            }
        }
        if (expected!=0) throw new InvalidDataException("Banner carriers have no settlement.");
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

        var creation = world.History.First(h => h.Id.Value == banner.CreationHistoryId);
        if (banner.Cut is { } cut)
        {
            var id = new BannerId(banner.Id);
            var expected = BannerCut.Resolve(world.Banners, owner, id, cut.Parent, banner.Slogan,
                banner.Material, banner.Colour, banner.TextColour, banner.WidthMetres, banner.HeightMetres, out _);
            if (version < BannerCutVersion || cut != expected || creation.Date != banner.CreatedOn ||
                banner.Slogan == null || banner.Slogan != banner.Slogan.Trim() ||
                banner.WidthMetres is < 2 or > 12 || banner.HeightMetres is < 1 or > 3 ||
                !creation.RelatedEntityIds.SequenceEqual(cut.Receipt(id, owner, creator, banner.TransactionId)) ||
                !world.Transactions.Any(t => t.Id == banner.TransactionId && t.Date == banner.CreatedOn &&
                    t.Category == "Banner" && t.Destination == banner.Name) ||
                cut.Parent is { } source && world.Banners.First(b => b.Id == source).CreatedOn > banner.CreatedOn)
                throw new InvalidDataException("The purchased banner no longer matches its design or source edition.");
        }
        else if (creation.RelatedEntityIds.Count > 4)
            throw new InvalidDataException("A linked banner has lost its design record.");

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
                    && outcome.ResolvedOn == appearance.Date &&
                    (appearance.Assigned==null ? outcome.Attendees.Count==appearance.Carriers :
                        version>=BannerCrewVersion && appearance.Assigned.Count==appearance.Carriers))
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
            Cut = banner.Cut,
            Condition = banner.Condition,
            Status = banner.Status,
            StorageLocation = banner.StorageLocation,
            Provenance = banner.Provenance,
            Bookings = bookings.Select(item => new BannerBooking(new FixtureId(item.FixtureId), item.BookedOn, new EventId(item.HistoryId),item.HandFlag)).ToList(),
            Appearances = appearances.Select(item => new BannerAppearance(new FixtureId(item.FixtureId), item.Date, item.Venue, item.Ground,
                item.City, item.Carriers, item.Wear, item.ConditionAfter, item.NotableFor, new EventId(item.HistoryId))
                {Assigned=item.Assigned?.Select(id=>new CharacterId(id)).ToArray(),HandFlag=item.HandFlag}).ToList(),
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
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<BannerRestoration>? Restorations = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] BannerCut? Cut = null);

    private sealed record BannerBookingSnapshot(Guid FixtureId, DateOnly BookedOn, Guid HistoryId,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool HandFlag=false);

    private sealed record BannerAppearanceSnapshot(Guid FixtureId, DateOnly Date, MatchdayVenue Venue, string Ground, string City,
        int Carriers, int Wear, int ConditionAfter, string? NotableFor, Guid HistoryId,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] List<Guid>? Assigned=null,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool HandFlag=false);

    private sealed record BannerTrailSnapshot(DateOnly On, BannerProvenanceKind Kind, string Note, Guid HistoryId);
}
