using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Active cloth area in square metres. Retired exhibits keep their provenance in the archive.</summary>
public sealed record BannerStorageQuote(int Used,int Capacity)
{
    public const string Full="The active banner shelf is full. Reduce the size, archive a banner or secure more room.";
    public int Free=>Math.Max(0,Capacity-Used);
}

public enum BannerRestorationBlock { ForeignOwner, Retired, Booked, Intact, Cash, Exhibition }
public sealed record BannerRestorationQuote(decimal Cost, BannerRestorationBlock? Block)
{
    public EventId? Lining { get; init; }
}

/// <summary>What the player chooses when a banner is made.</summary>
public sealed record BannerSpecification(
    string Name,
    string Slogan,
    BannerMaterial Material,
    DesignColour Colour,
    DesignColour TextColour,
    int WidthMetres,
    int HeightMetres,
    CharacterId CreatorId,
    BannerId? BasedOn = null)
{
    public BannerCut? Resolve(IReadOnlyList<BannerArtifact> stock, OrganizationId owner, BannerId piece, out string? error) =>
        BannerCut.Resolve(stock, owner, piece, BasedOn, Slogan?.Trim() ?? string.Empty, Material, Colour,
            TextColour, WidthMetres, HeightMetres, out error);
}

/// <summary>
/// Fictional, reversible pilot values for banner artifacts. They are placeholders for playtesting, not researched prices. A banner
/// copies its price when it is made, and each appearance copies the wear it caused, so changing these values rewrites nothing.
/// </summary>
public static class BannerCatalog
{
    public const string LedgerCategory = "Banner";
    public const int MinimumWidth = 2;
    public const int MaximumWidth = 12;
    public const int MinimumHeight = 1;
    public const int MaximumHeight = 3;
    public const int MaximumNameLength = 40;
    public const int MaximumSloganLength = 60;
    /// <summary>One person holds this many metres of banner; with fewer carriers present it stays rolled up.</summary>
    public const int MetresPerCarrier = BannerLift.MetresPerCarrier;

    /// <summary>Price per square metre, and condition lost at each home and each away appearance.</summary>
    public static (decimal CostPerSquareMetre, int HomeWear, int AwayWear) Material(BannerMaterial material) => material switch
    {
        BannerMaterial.PaintedCloth => (6m, 8, 14),
        BannerMaterial.Vinyl => (9m, 5, 9),
        BannerMaterial.SewnFabric => (12m, 3, 6),
        _ => throw new ArgumentOutOfRangeException(nameof(material))
    };

    public static string MaterialLabel(BannerMaterial material) => material switch
    {
        BannerMaterial.PaintedCloth => "painted cloth",
        BannerMaterial.SewnFabric => "sewn fabric",
        _ => "vinyl"
    };

    public static decimal CostOf(BannerMaterial material, int widthMetres, int heightMetres) =>
        Material(material).CostPerSquareMetre * widthMetres * heightMetres;

    public static int CarriersFor(int widthMetres) => widthMetres<=0 ? 0 : BannerLift.Required(widthMetres);

    public static int WearFor(BannerMaterial material, MatchdayVenue venue) =>
        venue == MatchdayVenue.Home ? Material(material).HomeWear : Material(material).AwayWear;

    public static string ConditionLabel(int condition) => condition switch
    {
        >= 70 => "good",
        >= 40 => "worn",
        >= 1 => "fragile",
        _ => "beyond use"
    };

    public static string RulesSummary =>
        $"A banner is paid for once, when it is made. It travels with a confirmed matchday plan and is raised only if at least one carrier per {MetresPerCarrier} m "
        + "of width actually attends. Every appearance wears it (away trips more than home matches, cheap cloth more than sewn fabric); at condition 0 it is retired "
        + "to the archive. Its first appearance, its first away trip, and flying over a complete display are recorded as notable.";
}

/// <summary>What making the banner would cost and demand, previewed against current state.</summary>
public sealed record BannerQuote(decimal Cost, int Carriers, int HomeWear, int AwayWear, decimal BalanceAfter, string? UnavailableReason);

public sealed partial class CampaignSimulator
{
    /// <summary>The organization's banners, active and retired, oldest first.</summary>
    public IReadOnlyList<BannerArtifact> BannersOf(OrganizationId organizationId)
    {
        GetOrganization(organizationId);
        return _world.Banners.Where(banner => banner.OwnerId == organizationId).ToList();
    }

    public BannerArtifact GetBanner(BannerId bannerId) =>
        _world.Banners.SingleOrDefault(banner => banner.Id == bannerId)
        ?? throw new KeyNotFoundException($"Banner {bannerId.Value} does not exist.");

    /// <summary>Previews a banner without making it. Changes nothing and draws no identifiers.</summary>
    public BannerQuote QuoteBanner(OrganizationId organizationId, BannerSpecification specification)
    {
        var organization = GetOrganization(organizationId);
        ArgumentNullException.ThrowIfNull(specification);
        var known = Enum.IsDefined(specification.Material);
        var cost = known ? BannerCatalog.CostOf(specification.Material, Math.Max(0, specification.WidthMetres), Math.Max(0, specification.HeightMetres)) : 0m;
        return new BannerQuote(cost, BannerCatalog.CarriersFor(Math.Max(1, specification.WidthMetres)),
            known ? BannerCatalog.WearFor(specification.Material, MatchdayVenue.Home) : 0,
            known ? BannerCatalog.WearFor(specification.Material, MatchdayVenue.Away) : 0,
            organization.Cash - cost, BannerUnavailableReason(organization, specification, cost));
    }

    // Current tenancy and completed work on this lease only. Existing cloth
    // remains usable after a move even when the new shelf is over capacity.
    public BannerStorageQuote BannerStorage(OrganizationId id)
    {
        GetOrganization(id);
        var day=_world.CurrentDate;
        int capacity=36;
        if (_world.HeadquartersTenancyOn(id,day)!=null) capacity+=24;
        if (_world.HeadquartersImprovementInForceOn(id,day)!=null) capacity+=12;
        int used=_world.Banners.Where(b=>b.OwnerId==id && b.Status==BannerStatus.Active)
            .Sum(b=>b.WidthMetres*b.HeightMetres);
        return new(used,capacity);
    }

    private string? BannerUnavailableReason(Organization organization, BannerSpecification specification, decimal cost)
    {
        if (!IsPlayerControlled(organization.Id))
            return "Only the selected organization can have a banner made in this slice.";
        var name = specification.Name?.Trim() ?? string.Empty;
        if (name.Length == 0) return "A banner needs a name.";
        if (name.Length > BannerCatalog.MaximumNameLength) return $"A banner name can have at most {BannerCatalog.MaximumNameLength} characters.";
        if ((specification.Slogan?.Trim().Length ?? 0) > BannerCatalog.MaximumSloganLength)
            return $"A banner's lettering can have at most {BannerCatalog.MaximumSloganLength} characters.";
        if (!Enum.IsDefined(specification.Material) || !Enum.IsDefined(specification.Colour) || !Enum.IsDefined(specification.TextColour))
            return "The banner uses an unknown material or colour.";
        if (specification.WidthMetres is < BannerCatalog.MinimumWidth or > BannerCatalog.MaximumWidth
            || specification.HeightMetres is < BannerCatalog.MinimumHeight or > BannerCatalog.MaximumHeight)
            return $"A banner is {BannerCatalog.MinimumWidth}-{BannerCatalog.MaximumWidth} m wide and {BannerCatalog.MinimumHeight}-{BannerCatalog.MaximumHeight} m high.";
        if (!organization.Members.TryGetValue(specification.CreatorId, out var status) || !WorldState.IsCurrentMember(status))
            return "The banner must be made by a current member of the organization.";
        if (_world.Banners.Any(banner => banner.OwnerId == organization.Id && string.Equals(banner.Name, name, StringComparison.OrdinalIgnoreCase)))
            return $"{organization.Name} already has a banner named '{name}'.";
        if (specification.BasedOn != null && specification.Resolve(_world.Banners, organization.Id, default, out var error) == null)
            return error;
        if (specification.WidthMetres*specification.HeightMetres>BannerStorage(organization.Id).Free)
            return BannerStorageQuote.Full;
        if (cost > organization.Cash)
            return $"{organization.Name} cannot afford this banner: {cost:0.00} units needed, {organization.Cash:0.00} available.";
        return null;
    }

    /// <summary>
    /// Makes the banner: validated in full, then paid for exactly once through the ledger and entered in the organization's
    /// record. The banner starts in new condition, kept at the organization's seat.
    /// </summary>
    public BannerArtifact CreateBanner(OrganizationId organizationId, BannerSpecification specification)
    {
        var quote = QuoteBanner(organizationId, specification);
        if (quote.UnavailableReason is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        var id = new BannerId(_world.NextDeterministicGuid());
        var transactionId = _world.NextDeterministicGuid();
        var name = specification.Name.Trim();
        var slogan = specification.Slogan?.Trim() ?? string.Empty;
        var creator = GetCharacter(specification.CreatorId);
        var cut = specification.Resolve(_world.Banners, organization.Id, id, out var error)
            ?? throw new InvalidOperationException(error);
        _world.Organizations[organization.Id] = organization with { Cash = organization.Cash - quote.Cost };
        _world.Transactions.Add(new FinancialTransaction(transactionId, _world.CurrentDate, -quote.Cost, organization.Id.Value.ToString(), name,
            BannerCatalog.LedgerCategory));
        var lettering = slogan.Length > 0 ? $", lettered \"{slogan}\"" : string.Empty;
        var history = RecordOrganizationEvent(organization, "BannerCreated",
            $"{creator.Name} made the banner {name} for {organization.Name}: {specification.WidthMetres} m by {specification.HeightMetres} m of "
            + $"{BannerCatalog.MaterialLabel(specification.Material)}{lettering} ({quote.Cost:0.00} units).",
            cut.Receipt(id, organization.Id, creator.Id, transactionId));
        var storage = organization.Seat ?? $"with the members of {organization.Name}";
        var banner = new BannerArtifact(id, name, organization.Id, creator.Id, _world.CurrentDate, slogan, specification.Material, specification.Colour,
            specification.TextColour, specification.WidthMetres, specification.HeightMetres, quote.Cost, transactionId, history.Id)
        {
            Cut = cut,
            StorageLocation = storage,
            Trail = new[] { new BannerProvenanceEntry(_world.CurrentDate, BannerProvenanceKind.Created, $"Made by {creator.Name}; kept at {storage}.", history.Id) }
        };
        _world.Banners.Add(banner);
        return banner;
    }

    /// <summary>Returns null when the banner can be booked for the fixture now, otherwise a player-facing reason.</summary>
    public string? BannerBookingUnavailableReason(OrganizationId organizationId, BannerId bannerId, FixtureId fixtureId, bool handFlag = false)
    {
        var organization = GetOrganization(organizationId);
        var banner = GetBanner(bannerId);
        var fixture = GetFixture(fixtureId);
        if (!IsPlayerControlled(organization.Id))
            return "Only the selected organization can book its banners in this slice.";
        if (banner.OwnerId != organization.Id)
            return $"{banner.Name} belongs to another organization.";
        if (banner.Status == BannerStatus.Retired)
            return $"{banner.Name} has been retired and is kept in the archive.";
        if (HangingInMuseum(banner)) return ClothOnShow;
        if (handFlag && (!banner.FlagSize || banner.Condition < BannerBooking.FlagMinimum))
            return BannerBooking.Unsuitable;
        if (VenueOf(organization, fixture) is null)
            return $"{ClubName(organization.ClubId)} does not play in {FixtureLabel(fixture)}.";
        if (fixture.Result is not null || fixture.Date <= _world.CurrentDate)
            return "A banner must be booked before matchday.";
        if (_world.StandBreaks.Any(b=>b.Cloth==bannerId && b.First==fixtureId && b.Move!=null))
            return "The carrying team has already moved this banner to another fixture.";
        if (banner.Bookings.Any(booking => booking.FixtureId == fixture.Id))
            return $"{banner.Name} is already booked for this fixture.";
        if (MatchdayPlanFor(organization.Id, fixture.Id) is null)
            return "A banner travels with a confirmed matchday plan. Confirm a plan for this fixture first.";
        return null;
    }

    /// <summary>Books the banner. Booking is free and is recorded; whether the banner is raised is decided by who attends.</summary>
    public BannerArtifact BookBanner(OrganizationId organizationId, BannerId bannerId, FixtureId fixtureId, bool handFlag = false)
    {
        if (BannerBookingUnavailableReason(organizationId, bannerId, fixtureId, handFlag) is { } reason)
            throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        var banner = GetBanner(bannerId);
        var fixture = GetFixture(fixtureId);
        var carriers = BannerCatalog.CarriersFor(banner.WidthMetres);
        var history = AddHistory(_world.CurrentDate, "BannerBooked",
            $"{organization.Name} will take the {(handFlag ? "hand flag" : "banner")} {banner.Name} to {FixtureLabel(fixture)} on {fixture.Date:yyyy-MM-dd}. It needs {carriers} carrier(s) on the day.",
            BannerBooking.Keys(banner, fixture.Id, handFlag));
        return ReplaceBanner(banner with
        {
            Bookings = banner.Bookings.Append(new BannerBooking(fixture.Id, _world.CurrentDate, history.Id, handFlag)).ToArray(),
            Trail = banner.Trail.Append(new BannerProvenanceEntry(_world.CurrentDate, BannerProvenanceKind.Booked,
                $"Booked for {FixtureLabel(fixture)} on {fixture.Date:yyyy-MM-dd}.", history.Id)).ToArray()
        });
    }

    public string? BannerRetirementUnavailableReason(OrganizationId organizationId, BannerId bannerId)
    {
        var organization = GetOrganization(organizationId);
        var banner = GetBanner(bannerId);
        if (!IsPlayerControlled(organization.Id))
            return "Only the selected organization can retire its banners in this slice.";
        if (banner.OwnerId != organization.Id)
            return $"{banner.Name} belongs to another organization.";
        if (banner.Status == BannerStatus.Retired)
            return $"{banner.Name} has already been retired.";
        if (banner.Bookings.Count > 0)
            return $"{banner.Name} is booked for a fixture; it can be retired after that match.";
        return null;
    }

    /// <summary>Retires the banner by decision. It stays in the archive with its whole record and can no longer be booked.</summary>
    public BannerArtifact RetireBanner(OrganizationId organizationId, BannerId bannerId)
    {
        if (BannerRetirementUnavailableReason(organizationId, bannerId) is { } reason)
            throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        var banner = GetBanner(bannerId);
        var history = RecordOrganizationEvent(organization, "BannerRetired",
            $"{organization.Name} retired the banner {banner.Name} after {banner.Appearances.Count} appearance(s), in {BannerCatalog.ConditionLabel(banner.Condition)} "
            + $"condition ({banner.Condition} of 100). It is preserved at {banner.StorageLocation}.",
            new[] { banner.Id.Value, organization.Id.Value });
        return ReplaceBanner(banner with
        {
            Status = BannerStatus.Retired,
            Trail = banner.Trail.Append(new BannerProvenanceEntry(_world.CurrentDate, BannerProvenanceKind.Retired,
                $"Retired by decision of {organization.Name} and preserved.", history.Id)).ToArray()
        });
    }

    public BannerRestorationQuote PreviewBannerRestoration(OrganizationId organizationId, BannerId bannerId)
    {
        var organization = GetOrganization(organizationId);
        var banner = GetBanner(bannerId);
        if (!IsPlayerControlled(organization.Id) || banner.OwnerId != organization.Id)
            return new BannerRestorationQuote(0, BannerRestorationBlock.ForeignOwner);
        if (banner.Status != BannerStatus.Active)
            return new BannerRestorationQuote(0, BannerRestorationBlock.Retired);
        if (banner.Bookings.Count > 0)
            return new BannerRestorationQuote(0, BannerRestorationBlock.Booked);
        if (banner.Condition >= 100)
            return new BannerRestorationQuote(0, BannerRestorationBlock.Intact);
        if (HangingInMuseum(banner))
            return new BannerRestorationQuote(0, BannerRestorationBlock.Exhibition);
        // Two units of bench time plus the worn share of this particular cloth.
        // Price only a new repair. Historic invoices retain their actual debits.
        var lining = ReadyLining(banner);
        var cost = RepairLining.Price(banner.Cost,banner.Condition);
        if (lining != null) cost = RepairLining.WithLining(cost);
        return new BannerRestorationQuote(cost, organization.Cash < cost ? BannerRestorationBlock.Cash : null)
            { Lining = lining };
    }

    public BannerArtifact RestoreBanner(OrganizationId organizationId, BannerId bannerId)
    {
        var quote = PreviewBannerRestoration(organizationId, bannerId);
        if (quote.Block is not null)
            throw new InvalidOperationException($"Banner restoration is unavailable ({quote.Block}).");
        var banner = GetBanner(bannerId);
        var group = GetOrganization(organizationId);
        var date = _world.CurrentDate;
        var paymentId = _world.NextDeterministicGuid();
        var note = FormattableString.Invariant($"{group.Name} restored {banner.Name} from {banner.Condition} to 100 for {quote.Cost:0.00} units.");
        Guid[] links = [banner.Id.Value, group.Id.Value, paymentId];
        var history = RecordInternal(group, BannerRestoration.HistoryType, note, null,
            quote.Lining is { } prep ? [..links,prep.Value] : links);
        var payment = new FinancialTransaction(paymentId, date, -quote.Cost, group.Id.Value.ToString(),
            banner.Name, BannerRestoration.LedgerCategory);
        _world.Transactions.Add(payment);
        _world.Organizations[group.Id] = group with { Cash = group.Cash - quote.Cost };
        var restoration = new BannerRestoration(date, banner.Condition, 100, quote.Cost, payment.Id, history.Id)
            { Lining = quote.Lining };
        return ReplaceBanner(banner with
        {
            Condition = restoration.RestoredCondition,
            Trail = banner.Trail.Append(new BannerProvenanceEntry(date, BannerProvenanceKind.Restored, note, history.Id)).ToArray(),
            Restorations = banner.Restorations.Append(restoration).ToArray()
        });
    }

    /// <summary>The banner's own record, oldest first, as its owner may read it.</summary>
    public IReadOnlyList<string> BannerRecord(BannerId bannerId)
    {
        var banner = GetBanner(bannerId);
        return banner.Trail.Select(entry => $"{entry.On:yyyy-MM-dd}: {entry.Note}").ToList();
    }

    // A same-day booking is ordered by its receipt in history, regardless of
    // lettering, manufacture date, object ID or the current workshop selection.
    public IReadOnlyList<BannerLift> BannerAssignments(FixtureId game)
    {
        var orders=(from cloth in _world.Banners
                    from q in cloth.Bookings where q.FixtureId==game
                    select (cloth,q.HistoryId,q.HandFlag)).ToArray();
        if (orders.Length==0) return [];
        if (orders.Length>1)
        {
            var positions=orders.ToDictionary(o=>o.HistoryId,_=>-1);
            int left=orders.Length;
            for (int i=_world.History.Count-1;i>=0 && left>0;i--)
                if (positions.ContainsKey(_world.History[i].Id))
                {
                    positions[_world.History[i].Id]=i;
                    left--;
                }
            Array.Sort(orders,(a,b)=>positions[a.HistoryId].CompareTo(positions[b.HistoryId]));
        }
        var taken=new HashSet<CharacterId>();
        var rosters=orders.Select(o=>o.cloth.OwnerId).Distinct().ToDictionary(id=>id,id=>BannerCrew(id,game));
        return orders.Select(o=>BannerLift.Take(o.cloth,o.HistoryId,rosters[o.cloth.OwnerId],taken,o.HandFlag)).ToArray();
    }

    public int AvailableCarriers(OrganizationId group,FixtureId game,BannerId id)
    {
        var booked=BannerAssignments(game);
        if (booked.FirstOrDefault(b=>b.Cloth.Id==id && b.Cloth.OwnerId==group) is { } own) return own.Free;
        return BannerCrew(group,game).Except(booked.SelectMany(b=>b.Assigned)).Count();
    }

    /// <summary>
    /// Settles every banner booked for a just-resolved fixture, after matchday plans and choreographies. A banner is raised only when
    /// its owner's plan recorded enough attendees to carry it; then it wears, and the appearance is recorded on the banner, in public
    /// history, and in the carriers' memories. Otherwise the record says it stayed rolled up, and it does not wear. No random
    /// draws. Fixtures without a booked banner consume no identifiers.
    /// </summary>
    private void ResolveBannerBookings(Fixture fixture, HistoricalEvent fixtureHistory)
    {
        foreach (var lift in BannerAssignments(fixture.Id))
        {
            var banner=lift.Cloth;
            var owner = GetOrganization(banner.OwnerId);
            var plan = MatchdayPlanFor(owner.Id, fixture.Id);
            var attendees=lift.Assigned;
            var carriers=lift.Needed;
            var remaining = banner.Bookings.Where(booking => booking.FixtureId != fixture.Id).ToArray();
            var match = FixtureLabel(fixture);
            if (plan?.Outcome is null || !lift.Raised)
            {
                var missed = AddHistory(_world.CurrentDate, "BannerNotDisplayed",
                    lift.TooWorn ? $"{owner.Name} kept {banner.Name} rolled up at {match}. The cloth needs repair before waving." :
                    $"{owner.Name} had booked the banner {banner.Name} for {match}, but only {lift.Free} member(s) were available and it needs {carriers} to carry it. It stayed rolled up.",
                    banner.Id.Value, owner.Id.Value, fixture.Id.Value, fixtureHistory.Id.Value, lift.Booking.Value);
                ReplaceBanner(banner with
                {
                    Bookings = remaining,
                    Trail = banner.Trail.Append(new BannerProvenanceEntry(_world.CurrentDate, BannerProvenanceKind.NotDisplayed,
                        lift.TooWorn ? $"Not raised at {match}. Repair needed." :
                        $"Not raised at {match}: too few carriers attended.", missed.Id)).ToArray()
                });
                continue;
            }

            var (ground, city) = _world.VenueOf(fixture);
            var wear = Math.Min(banner.Condition, BannerCatalog.WearFor(banner.Material, plan.Venue));
            var condition = banner.Condition - wear;
            var notable = new List<string>();
            if (banner.Appearances.Count == 0)
                notable.Add("its first appearance");
            if (plan.Venue == MatchdayVenue.Away && banner.Appearances.All(appearance => appearance.Venue != MatchdayVenue.Away))
                notable.Add($"its first away trip, to {city}");
            if (ChoreographyFor(owner.Id, fixture.Id) is { Outcome.Result: ChoreographyResult.Complete } display)
                notable.Add($"it flew over the complete {display.LayoutLabel} display");
            var notableFor = notable.Count > 0 ? string.Join("; ", notable) : null;

            var history = AddHistory(_world.CurrentDate, "BannerDisplayed",
                $"{owner.Name} raised the {(lift.HandFlag ? "hand flag" : "banner")} {banner.Name} at {match} ({ground}, {city}), carried by {attendees.Count} member(s). "
                + $"Condition is now {BannerCatalog.ConditionLabel(condition)} ({condition} of 100)."
                + (notableFor is null ? string.Empty : $" Notable: {notableFor}."),
                [banner.Id.Value, owner.Id.Value, fixture.Id.Value, fixtureHistory.Id.Value, lift.Booking.Value,
                    ..attendees.Select(id=>id.Value)]);
            AddMemories(attendees, history, $"Carried the banner {banner.Name} at {match}.", notableFor is null ? 3 : 4, true);
            var trail = banner.Trail.Append(new BannerProvenanceEntry(_world.CurrentDate, BannerProvenanceKind.Displayed,
                $"Raised at {match}, {ground}, {city} ({plan.Venue.ToString().ToLowerInvariant()}); wear {wear}, condition {condition}."
                + (notableFor is null ? string.Empty : $" Notable: {notableFor}."), history.Id)).ToList();
            var status = banner.Status;
            if (condition == 0)
            {
                // Worn out: it can no longer be raised. It is kept, not discarded; any later bookings lapse with a record.
                var wornOut = AddHistory(_world.CurrentDate, "BannerRetired",
                    $"The banner {banner.Name} of {owner.Name} is too worn to be raised again after {banner.Appearances.Count + 1} appearance(s). It is preserved at {banner.StorageLocation}.",
                    banner.Id.Value, owner.Id.Value);
                trail.Add(new BannerProvenanceEntry(_world.CurrentDate, BannerProvenanceKind.Retired, "Worn out and preserved; later bookings lapsed.", wornOut.Id));
                status = BannerStatus.Retired;
                remaining = Array.Empty<BannerBooking>();
            }

            ReplaceBanner(banner with
            {
                Condition = condition,
                Status = status,
                Bookings = remaining,
                Appearances = banner.Appearances.Append(new BannerAppearance(fixture.Id, _world.CurrentDate, plan.Venue, ground, city, attendees.Count, wear,
                    condition, notableFor, history.Id) { Assigned=attendees, HandFlag=lift.HandFlag }).ToArray(),
                Trail = trail
            });
            DeferGoodsForBanner(owner.Id, attendees, history.Id);
        }
    }

    private BannerArtifact ReplaceBanner(BannerArtifact banner)
    {
        _world.Banners[_world.Banners.FindIndex(item => item.Id == banner.Id)] = banner;
        return banner;
    }
}
