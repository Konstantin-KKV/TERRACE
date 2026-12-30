using System.Globalization;
using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>A part of the home stand a design is drawn for: a grid of seat blocks and the number of people it holds.</summary>
public sealed record StandSector(string Id, string Label, int Rows, int Columns, int Capacity)
{
    public DataProvenance Provenance { get; init; } = DataProvenance.Fictional;
}

/// <summary>
/// Fictional, reversible pilot values for stand designs: sectors, what each kind of element and each material costs and demands,
/// and how a composition is turned into a budget, a participant minimum, preparation time, and a quality estimate. They are
/// placeholders for playtesting, not researched prices. A confirmed choreography copies the terms it was estimated at, so changing
/// these values only affects future confirmations.
/// </summary>
public static class StandDesignCatalog
{
    public const string LowerBlock = StandSurface.LowerId;
    public const string CentreSection = StandSurface.CentreId;
    public const int MaximumLayers = 8;
    public const int MaximumNameLength = 40;
    public const string LayoutPrefix = ChoreographyDesignTerms.LayoutPrefix;

    public static IReadOnlyList<StandSector> PilotSectors { get; } = new[]
    {
        Surface(StandSurface.Lower, "Home stand, lower block"),
        Surface(StandSurface.Centre, "Home stand, centre section")
    };

    private static StandSector Surface(StandSurface area, string label) =>
        new(area.Id, label, area.Rows, area.Columns, area.Capacity);

    public static StandSector? FindSector(string sectorId) =>
        PilotSectors.SingleOrDefault(sector => string.Equals(sector.Id, sectorId, StringComparison.Ordinal));

    /// <summary>Cost in units of one filled cell, and what the material adds to the quality estimate (0-9).</summary>
    public static (decimal CostPerCell, int Quality) Material(DesignMaterial material) => material switch
    {
        DesignMaterial.Paper => (1.0m, 0),
        DesignMaterial.Card => (2.0m, 3),
        DesignMaterial.Cloth => (2.5m, 5),
        DesignMaterial.Foil => (3.5m, 8),
        DesignMaterial.HeavyFabric => (4.0m, 9),
        _ => throw new ArgumentOutOfRangeException(nameof(material))
    };

    /// <summary>
    /// Per kind: a cost multiplier for the work in it, how many visible cells one person can hold, days of preparation, and its
    /// weight in the complexity count.
    /// </summary>
    public static (decimal CostFactor, int CellsPerPerson, int PreparationDays, int Complexity) Kind(DesignElementKind kind) => kind switch
    {
        DesignElementKind.Flags => (1.0m, 12, StandDesignGeometry.LayerDays(kind), 1),
        DesignElementKind.Cards => (1.0m, 12, StandDesignGeometry.LayerDays(kind), 1),
        DesignElementKind.Shape => (1.2m, 12, StandDesignGeometry.LayerDays(kind), 2),
        DesignElementKind.Text => (2.0m, 6, StandDesignGeometry.LayerDays(kind), 3),
        DesignElementKind.FabricBanner => (1.5m, 16, StandDesignGeometry.LayerDays(kind), 2),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static IReadOnlyList<DesignMaterial> MaterialsFor(DesignElementKind kind) => kind switch
    {
        DesignElementKind.Flags => new[] { DesignMaterial.Cloth, DesignMaterial.Foil, DesignMaterial.Paper },
        DesignElementKind.Cards => new[] { DesignMaterial.Paper, DesignMaterial.Card, DesignMaterial.Foil },
        DesignElementKind.Shape => new[] { DesignMaterial.Cloth, DesignMaterial.Card, DesignMaterial.Foil, DesignMaterial.Paper },
        DesignElementKind.Text => new[] { DesignMaterial.Cloth, DesignMaterial.HeavyFabric, DesignMaterial.Paper },
        DesignElementKind.FabricBanner => new[] { DesignMaterial.Cloth, DesignMaterial.HeavyFabric },
        _ => Array.Empty<DesignMaterial>()
    };

    public static string KindLabel(DesignElementKind kind) => kind switch
    {
        DesignElementKind.FabricBanner => "fabric banner",
        _ => kind.ToString().ToLowerInvariant()
    };

    public static string MaterialLabel(DesignMaterial material) => material switch
    {
        DesignMaterial.HeavyFabric => "heavy fabric",
        _ => material.ToString().ToLowerInvariant()
    };

    public static string RulesSummary =>
        "Budget: hidden layers are excluded. Each filled cell on an enabled layer costs its material rate times the kind factor. People: each person holds what is on top "
        + "where they stand, so only visible cells need people. Preparation: the slowest kind used, plus a day for every two extra layers. "
        + "Quality estimate: coverage of the sector, variety of visible kinds, materials, a readable text, and members with cultural-work skill.";

    /// <summary>The layout ID under which a design revision goes through the choreography commands.</summary>
    public static string LayoutIdFor(StandDesignId designId, int revision) =>
        string.Create(CultureInfo.InvariantCulture, $"{LayoutPrefix}{designId.Value:D}@{revision}");

    public static bool TryParseLayoutId(string layoutId, out StandDesignId designId, out int revision)
    {
        designId = default;
        revision = 0;
        if (layoutId is null || !layoutId.StartsWith(LayoutPrefix, StringComparison.Ordinal)) return false;
        var parts = layoutId[LayoutPrefix.Length..].Split('@');
        if (parts.Length != 2 || !Guid.TryParseExact(parts[0], "D", out var id)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out revision))
            return false;
        designId = new StandDesignId(id);
        return true;
    }
}

/// <summary>
/// Components of the current workshop quote only. A paid revision retains its own frozen estimate.
/// </summary>
public readonly record struct StandQualityParts(int Basis, int Coverage, int Variety, int Material, int Text, int Experience)
{
    public int Total => Math.Clamp(Basis + Coverage + Variety + Material + Text + Experience, 0, 100);
}

/// <summary>
/// What a composition would need and deliver, under today's rules and with today's members. <see cref="Problems"/> lists why it
/// cannot be saved or used; the numbers are still filled in as far as they can be so an editor can show them while drawing.
/// <see cref="LayerNotes"/> has one line per layer, bottom to top.
/// </summary>
public sealed record StandDesignEstimate(
    decimal Budget,
    decimal JointOrganizerCost,
    decimal JointPartnerCost,
    int MinimumParticipants,
    int Capacity,
    int PreparationDays,
    int Complexity,
    int EstimatedQuality,
    int VisibleCells,
    int SectorCells,
    IReadOnlyList<string> Pattern,
    IReadOnlyList<string> LayerNotes,
    IReadOnlyList<string> Problems)
{
    public StandQualityParts QualityParts { get; init; }
    public bool IsValid => Problems.Count == 0;
    public IReadOnlyDictionary<DesignMaterial, int> MaterialCells { get; init; } = new Dictionary<DesignMaterial, int>();
}

/// <summary>One use of a design at a fixture: which revision, on what terms, and how it went.</summary>
public sealed record StandDesignUse(ChoreographyId ChoreographyId, FixtureId FixtureId, DateOnly FixtureDate, string Match, int Revision,
    decimal Paid, int MinimumParticipants, ChoreographyResult? Result, int? Participants, int? Quality)
{
    public ChoreographyCancellation? Cancellation { get; init; }
}

public sealed record RevisionCredit(CharacterId Reviewer, CharacterId? Contributor);
public sealed record RevisionInventory(int Bookings, int Runs, int Received, int Stock, int Sold);
public sealed record RevisionUse(int Shown, DateOnly? LastDate, string? LastMatch, int CounterRuns, RevisionInventory? Inventory);

public sealed partial class CampaignSimulator
{
    /// <summary>The organization's saved designs, oldest first.</summary>
    public IReadOnlyList<StandDesign> StandDesignsOf(OrganizationId organizationId)
    {
        GetOrganization(organizationId);
        return _world.StandDesigns.Where(design => design.OwnerId == organizationId).ToList();
    }

    public StandDesign GetStandDesign(StandDesignId designId) =>
        _world.StandDesigns.SingleOrDefault(design => design.Id == designId)
        ?? throw new KeyNotFoundException($"Stand design {designId.Value} does not exist.");

    /// <summary>Estimates a draft that has not been saved. Changes nothing and draws no identifiers.</summary>
    public StandDesignEstimate EstimateStandDesign(OrganizationId organizationId, string sectorId, IReadOnlyList<DesignElement> layers)
    {
        var organization = GetOrganization(organizationId);
        ArgumentNullException.ThrowIfNull(layers);
        return StandDesignCatalog.FindSector(sectorId) is { } sector
            ? Estimate(organization, sector.Rows, sector.Columns, sector.Capacity, layers)
            : Estimate(organization, 1, 1, 1, layers) with { Problems = new[] { $"Stand sector '{sectorId}' does not exist." } };
    }

    /// <summary>Estimates a saved revision (the latest when <paramref name="revision"/> is null) for its owner, as of today.</summary>
    public StandDesignEstimate EstimateStandDesign(StandDesignId designId, int? revision = null)
    {
        var design = GetStandDesign(designId);
        var saved = GetRevision(design, revision ?? design.Latest.Number);
        return Estimate(GetOrganization(design.OwnerId), saved.Rows, saved.Columns, saved.Capacity, saved.Layers);
    }

    /// <summary>
    /// Returns null when the draft can be saved now, otherwise a player-facing reason. <paramref name="designId"/> null means a
    /// new design; otherwise the draft would become the next revision of that design and its name is not changed.
    /// </summary>
    public string? StandDesignUnavailableReason(OrganizationId organizationId, StandDesignId? designId, string name, string sectorId,
        IReadOnlyList<DesignElement> layers, CharacterId? designerId = null)
    {
        var organization = GetOrganization(organizationId);
        ArgumentNullException.ThrowIfNull(layers);
        if (!IsPlayerControlled(organization.Id))
            return "Only the selected organization can save stand designs in this slice.";
        if (designerId is { } designer && !(organization.Members.TryGetValue(designer, out var status) && WorldState.IsCurrentMember(status)))
            return "The designer must be a current member of the organization.";
        if (designId is { } existingId)
        {
            var design = GetStandDesign(existingId);
            if (design.OwnerId != organization.Id)
                return $"{design.Name} belongs to another organization.";
            if (_world.FiledProject(existingId.Value))
                return "Restore this project before saving another revision.";
            var latest = design.Latest;
            if (latest.SectorId == sectorId && StandDesignGeometry.SameArtwork(latest.Layers, layers))
                return $"Nothing has changed since revision {latest.Number} of {design.Name}.";
        }
        else
        {
            var trimmed = name?.Trim() ?? string.Empty;
            if (trimmed.Length == 0)
                return "A design needs a name.";
            if (trimmed.Length > StandDesignCatalog.MaximumNameLength)
                return $"A design name can have at most {StandDesignCatalog.MaximumNameLength} characters.";
            if (_world.StandDesigns.Any(design => design.OwnerId == organization.Id && string.Equals(design.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
                return $"{organization.Name} already has a design named '{trimmed}'. Save a revision of it or choose another name.";
        }

        if (layers.Any(layer => SymbolRegistry.Resolve(layer?.StencilId) is { } mark &&
                !SymbolRegistry.CanPrint(_world,organizationId,mark,_world.CurrentDate)))
            return "This motif is unavailable in this workshop on this date.";
        return EstimateStandDesign(organizationId, sectorId, layers).Problems.FirstOrDefault();
    }

    /// <summary>
    /// Saves a new design, or the next revision of an existing one. Saving is free: materials are paid for when a choreography is
    /// confirmed. Earlier revisions, and every choreography confirmed with them, are left exactly as they were.
    /// </summary>
    public StandDesign SaveStandDesign(OrganizationId organizationId, StandDesignId? designId, string name, string sectorId,
        IReadOnlyList<DesignElement> layers, CharacterId? designerId = null)
    {
        if (StandDesignUnavailableReason(organizationId, designId, name, sectorId, layers, designerId) is { } reason)
            throw new InvalidOperationException(reason);
        return WriteStandDesign(organizationId,designId,name,sectorId,layers,designerId);
    }

    private StandDesign WriteStandDesign(OrganizationId organizationId, StandDesignId? designId, string name, string sectorId,
        IReadOnlyList<DesignElement> layers, CharacterId? designerId, StandDesignRevision? original = null)
    {
        var organization = GetOrganization(organizationId);
        var sector = StandDesignCatalog.FindSector(sectorId)!;
        var copy = layers.ToArray();
        var print = original != null ? original.PrintFormat : copy.Any(layer => layer.LayerId.HasValue) ? StandPrintFormat.Workshop : null;
        var estimate = Estimate(organization, sector.Rows, sector.Columns, sector.Capacity, copy);
        var terms = $"{sector.Label}, {copy.Length} layer(s); estimated budget {estimate.Budget:0.00} units, at least {estimate.MinimumParticipants} participants, "
            + $"{estimate.PreparationDays} day(s) of preparation, quality {estimate.EstimatedQuality} of 100";

        if (designId is { } existingId)
        {
            var design = GetStandDesign(existingId);
            var number = design.Revisions.Count + 1;
            var history = AddHistory(_world.CurrentDate, "StandDesignRevised",
                $"{organization.Name} saved revision {number} of its stand design {design.Name} ({terms}). Earlier revisions and displays already confirmed keep their own terms.",
                design.Id.Value, organization.Id.Value);
            return _world.AddDesignRevision(design.Id,
                new StandDesignRevision(number, _world.CurrentDate, sector.Id, sector.Label, sector.Rows, sector.Columns, sector.Capacity, copy, history.Id) { PrintFormat = print });
        }

        var id = new StandDesignId(_world.NextDeterministicGuid());
        var title = name.Trim();
        var by = designerId is { } designer ? $", drawn by {GetCharacter(designer).Name}" : string.Empty;
        var created = AddHistory(_world.CurrentDate, "StandDesignCreated",
            $"{organization.Name} created the stand design {title}{by} ({terms}).",
            designerId is { } author ? new[] { id.Value, organization.Id.Value, author.Value } : new[] { id.Value, organization.Id.Value });
        _world.AddStandDesign(new StandDesign(id, organization.Id, title, designerId, _world.CurrentDate)
        {
            Revisions = new[] { new StandDesignRevision(1, _world.CurrentDate, sector.Id, sector.Label, sector.Rows, sector.Columns, sector.Capacity, copy, created.Id) { PrintFormat = print } }
        });
        return GetStandDesign(id);
    }

    /// <summary>Every choreography confirmed with any revision of the design, oldest fixture first.</summary>
    public IReadOnlyList<StandDesignUse> StandDesignUses(StandDesignId designId)
    {
        GetStandDesign(designId);
        return _world.Choreographies
            .Where(item => item.Design?.DesignId == designId || item.SecondSector?.Assignment.DesignId == designId)
            .Select(item => (Item: item, Fixture: GetFixture(item.FixtureId)))
            .OrderBy(entry => entry.Fixture.Date)
            .ThenBy(entry => entry.Item.Id.Value)
            .SelectMany(entry => Uses(entry.Item, entry.Fixture))
            .ToList();

        IEnumerable<StandDesignUse> Uses(Choreography order, Fixture fixture)
        {
            if (order.Design?.DesignId == designId)
                yield return new StandDesignUse(order.Id, fixture.Id, fixture.Date, FixtureLabel(fixture), order.Design.Revision,
                    order.Cost + (order.Partner?.Cost ?? 0m), order.MinimumParticipants, order.Outcome?.Result,
                    order.Outcome?.Participants, order.Outcome?.Quality) { Cancellation = order.Cancellation };
            if (order.SecondSector is { } side && side.Assignment.DesignId == designId)
                yield return new StandDesignUse(order.Id, fixture.Id, fixture.Date, FixtureLabel(fixture), side.Assignment.Revision,
                    side.Cost, side.HandsPerCopy * side.Assignment.Copies, side.Result, side.Deployment?.Holders.Count, null)
                    { Cancellation = order.Cancellation };
        }
    }

    // A commission licenses the original drawing. Later edits are not the co-author's work.
    public RevisionCredit? CommissionCredit(StandDesignId id, int revision)
    {
        if (revision != 1 || _world.Career is not { DesignCommissions: { } jobs } career) return null;
        var drawing = GetStandDesign(id);
        if (!IsPlayerControlled(drawing.OwnerId) && !(career.IsPersonalMode && career.CharacterId == drawing.DesignerId))
            return null;
        var terms = jobs.FirstOrDefault(c => c.Closure is { Result: ArtResult.Accepted } end && end.Drawing == id &&
            c.Terms.Client == drawing.OwnerId && c.Terms.Artist == drawing.DesignerId)?.Terms;
        return terms == null ? null : new(terms.Reviewer, terms.Contributor);
    }

    /// <summary>Actual displays and delivered goods for one edition, including one-off orders and retained partial lots.</summary>
    public RevisionUse ReadRevisionUse(StandDesignId id, int revision)
    {
        var drawing = GetStandDesign(id);
        GetRevision(drawing, revision);
        var bookings = StandDesignUses(id).Where(u => u.Revision == revision && u.Cancellation == null).ToArray();
        var shown = bookings.Where(u => u.Result is ChoreographyResult.Complete or ChoreographyResult.Partial)
            .DistinctBy(u => u.FixtureId).ToArray();
        var last = shown.LastOrDefault();
        var runs = _world.GoodsRuns.Where(g => g.Owner == drawing.OwnerId && g.Proof.Design == id &&
            g.Proof.Revision == revision && g.Received > 0).ToArray();
        // Counter access does not confer access to the client's stock, buyers or order book.
        var inventory = IsPlayerControlled(drawing.OwnerId)
            ? new RevisionInventory(bookings.Length, runs.Length, runs.Sum(g => g.Received),
                runs.Sum(g => g.Stock), runs.Sum(g => g.SoldCount))
            : null;
        return new(shown.Length, last?.FixtureDate, last?.Match, runs.Count(CanSeeCounter), inventory);
    }

    private static StandDesignRevision GetRevision(StandDesign design, int number) =>
        design.Revisions.SingleOrDefault(revision => revision.Number == number)
        ?? throw new ArgumentException($"{design.Name} has no revision {number}.", nameof(number));

    /// <summary>
    /// Turns a saved revision into the terms the choreography commands work with. The label names the revision, so records of a
    /// display always say which state of the design was shown.
    /// </summary>
    private ChoreographyLayout DesignLayout(Organization organization, string layoutId)
    {
        if (!StandDesignCatalog.TryParseLayoutId(layoutId, out var designId, out var number)
            || _world.StandDesigns.SingleOrDefault(item => item.Id == designId) is not { } design)
            throw new ArgumentException($"Choreography layout '{layoutId}' does not exist.", nameof(layoutId));
        if (design.OwnerId != organization.Id)
            throw new InvalidOperationException($"{design.Name} belongs to another organization and cannot be used by {organization.Name}.");
        var revision = GetRevision(design, number);
        var estimate = Estimate(organization, revision.Rows, revision.Columns, revision.Capacity, revision.Layers);
        if (estimate.Problems.FirstOrDefault() is { } problem)
            throw new InvalidOperationException($"{design.Name} (revision {number}) cannot be used: {problem}");
        return new ChoreographyLayout(layoutId, $"{design.Name} (revision {number})", estimate.Budget, estimate.JointOrganizerCost,
            estimate.JointPartnerCost, estimate.MinimumParticipants, estimate.Pattern,
            $"A design of {organization.Name} for the {revision.SectorLabel.ToLowerInvariant()}: {revision.Layers.Count} layer(s), "
            + $"{estimate.PreparationDays} day(s) of preparation, room for {revision.Capacity} people, estimated quality {estimate.EstimatedQuality} of 100.")
        {
            Provenance = design.Provenance,
            Design = new ChoreographyDesignTerms(design.Id, number, revision.SectorId, revision.Capacity, estimate.PreparationDays, estimate.EstimatedQuality)
        };
    }

    /// <summary>The one estimation rule, used by the editor preview, by saving, and by confirmation.</summary>
    private StandDesignEstimate Estimate(Organization organization, int rows, int columns, int capacity, IReadOnlyList<DesignElement> layers)
    {
        var problems = new List<string>();
        if (layers.Count == 0)
            problems.Add("A design needs at least one element.");
        if (layers.Count > StandDesignCatalog.MaximumLayers)
            problems.Add($"A design can have at most {StandDesignCatalog.MaximumLayers} layers.");
        if (StandDesignGeometry.LayerIdentityProblem(layers) is { } identityError)
            problems.Add(identityError);
        var sound = new List<DesignElement>();
        for (var index = 0; index < layers.Count; index++)
        {
            var element = layers[index];
            if (StandDesignGeometry.ElementProblem(element, rows, columns) is { } problem)
                problems.Add($"Layer {index + 1} ({(Enum.IsDefined(element.Kind) ? StandDesignCatalog.KindLabel(element.Kind) : "unknown")}): {problem}");
            else if (!StandDesignCatalog.MaterialsFor(element.Kind).Contains(element.Material))
                problems.Add($"Layer {index + 1}: a {StandDesignCatalog.KindLabel(element.Kind)} element cannot be made of {StandDesignCatalog.MaterialLabel(element.Material)}.");
            else if (!element.Hidden)
                sound.Add(element);
        }

        // Numbers are worked out from the well-formed layers only, so a draft with one bad layer still shows a useful preview.
        var top = StandDesignGeometry.Compose(rows, columns, sound);
        var filled = sound.Select(layer => StandDesignGeometry.FilledCells(layer, rows, columns)).ToArray();
        var visible = new int[sound.Count];
        for (var row = 0; row < rows; row++)
            for (var column = 0; column < columns; column++)
            {
                if (top[row, column] >= 0)
                    visible[top[row, column]]++;
            }

        decimal cost = 0m, people = 0m;
        var (materialQuality, complexity, visibleCells) = (0, 0, 0);
        var notes = new List<string>();
        var materials = new Dictionary<DesignMaterial, int>();
        for (var index = 0; index < sound.Count; index++)
        {
            var element = sound[index];
            var kind = StandDesignCatalog.Kind(element.Kind);
            var material = StandDesignCatalog.Material(element.Material);
            var layerCost = filled[index] * material.CostPerCell * kind.CostFactor;
            cost += layerCost;
            if (filled[index] > 0) materials[element.Material] = materials.GetValueOrDefault(element.Material) + filled[index];
            people += (decimal)visible[index] / kind.CellsPerPerson;
            materialQuality += visible[index] * material.Quality;
            complexity += kind.Complexity;
            visibleCells += visible[index];
            notes.Add($"{StandDesignCatalog.KindLabel(element.Kind)} in {StandDesignCatalog.MaterialLabel(element.Material)}: {filled[index]} cell(s) filled, "
                + $"{visible[index]} visible, {layerCost:0.00} units"
                + (filled[index] == 0 ? " - fills nothing" : visible[index] == 0 ? " - completely hidden by the layers above" : string.Empty));
        }

        var sectorCells = rows * columns;
        var budget = Math.Round(cost, 0, MidpointRounding.AwayFromZero);
        var partnerShare = Math.Round(budget / 3m, 0, MidpointRounding.AwayFromZero);
        var minimum = Math.Max(1, (int)Math.Ceiling(people));
        var preparation = StandDesignGeometry.ProductionDays(sound);
        complexity += Math.Max(0, sound.Select(element => element.Colour).Concat(sound.Where(element => element.SecondaryColour is not null)
            .Select(element => element.SecondaryColour!.Value)).Distinct().Count() - 1);

        var visibleKinds = sound.Where((_, index) => visible[index] > 0).Select(element => element.Kind).Distinct().Count();
        var readable = sound.Where((element, index) => element.Kind == DesignElementKind.Text && visible[index] > 0).Any();
        var creative = MatchdayRoster(organization).Count(id => _world.Characters.TryGetValue(id, out var member) && member.Skills.Contains(CharacterSkill.CulturalWork));
        var parts = visibleCells == 0 ? default : new StandQualityParts(
            15, (70 * visibleCells + sectorCells) / (2 * sectorCells),
            6 * Math.Min(3, visibleKinds - 1),
            (2 * materialQuality + visibleCells) / (2 * visibleCells),
            readable ? 6 : 0,
            Math.Min(16, 8 * creative));
        var quality = parts.Total;

        if (sound.Count > 0 && visibleCells == 0)
            problems.Add("Nothing in this design is visible.");
        if (visibleCells > 0 && minimum > capacity)
            problems.Add($"It needs at least {minimum} people but the sector holds {capacity}.");

        return new StandDesignEstimate(budget, budget - partnerShare, partnerShare, minimum, capacity, preparation, complexity, quality,
            visibleCells, sectorCells, StandDesignGeometry.Pattern(rows, columns, sound), notes, problems) { MaterialCells = materials, QualityParts = parts };
    }
}
