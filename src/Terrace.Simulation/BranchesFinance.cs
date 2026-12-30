using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>A fictional place where a branch can be founded. Catalog content; the site's details are copied into the branch.</summary>
public sealed record BranchSite(string Id, string Locality, string Venue, string IndependentName, string Summary)
{
    public DataProvenance Provenance { get; init; } = DataProvenance.Fictional;
}

/// <summary>A purpose restricted money can be raised or allocated for.</summary>
public sealed record BudgetPurpose(string Id, string Label, string Summary);

/// <summary>A one-off budget expense an organization can commit to. Each is paid at most once per organization.</summary>
public sealed record BudgetExpense(string Id, string Label, string PurposeId, decimal Cost, string Summary)
{
    public DataProvenance Provenance { get; init; } = DataProvenance.Fictional;
}

/// <summary>
/// Fictional, reversible pilot values for regional branches, splits, restricted funds, and internal review. Placeholders for
/// playtesting, not researched values.
/// </summary>
public static class BranchPolicy
{
    /// <summary>A branch needs at least this many local founders, its first leader included.</summary>
    public const int MinimumFounders = 3;
    public const int FirstLeaderConfidence = 70;
    public const int SupervisedRemittancePercent = 50;
    public const int SelfGoverningRemittancePercent = 20;
    public const decimal MaximumAllocation = 1000m;
    public const decimal FundraiserPerMember = FoodCall.Gift;
    public const int FundraiserCooldownDays = 28;
    public const int ReviewCooldownDays = FinancialReview.CooldownDays;
    public const int RequestCooldownDays = 7;
    public const int RepaymentDays = 28;
    /// <summary>A member who trusts the branch leader at least this much agrees to re-designate allocated money despite tradition.</summary>
    public const int RedesignationTrust = 40;
    public const int FailedIndependenceConfidenceCost = 10;
    public const int MisuseGrievanceSeverity = 25;
    public static readonly (int Trust, int Reliability) MisuseShift = (-5, -10);
    public const int MisuseConfidenceCost = 10;
    public const int SelfDisclosureConfidenceCost = 5;
    public const int ContestedGrievanceSeverity = 30;
    public const int KeptFundsGrievanceSeverity = 20;
    public static readonly (int Trust, int Reliability) ContestedParentShift = (-15, -10);
    public const int ContestedBranchTrustShift = -5;
    public static readonly (int Trust, int Affinity) NegotiatedShift = (5, 5);

    public const string RemittanceCategory = "Branch remittance";
    public const string GrantCategory = "Branch grant (ordinary cash)";

    public const string Kalinovka = "kalinovka";
    public const string AwayTravel = "away-travel";
    public const string LocalBanner = "local-banner";
    public const string KalinovkaAwayCoach = "kalinovka-away-coach";
    public const string KalinovkaBanner = "kalinovka-banner";

    public static IReadOnlyList<BranchSite> PilotSites { get; } = new[]
    {
        new BranchSite(Kalinovka, "Kalinovka", "the rail depot social club", "Kalinovka Supporters' Union",
            "A fictional rail town two hours from the ground. A handful of Red Stars supporters there travel in together for every home match.")
    };

    public static IReadOnlyList<BudgetPurpose> Purposes { get; } = new[]
    {
        new BudgetPurpose(AwayTravel, "away travel", "Getting members to away matches."),
        new BudgetPurpose(LocalBanner, "a local banner", "A banner of the group's own, for its meeting place and the home stand."),
        new BudgetPurpose(CommunityEventCatalog.FundingPurpose, "community events", "Local cultural gatherings, charity, and supporter sport.")
    };

    public static IReadOnlyList<BudgetExpense> Expenses { get; } = new[]
    {
        new BudgetExpense(KalinovkaAwayCoach, "Hire a coach from Kalinovka for an away match", AwayTravel, 150m,
            "Seats for the whole local group on one away trip."),
        new BudgetExpense(KalinovkaBanner, "Paint a Kalinovka banner", LocalBanner, 80m,
            "Cloth, paint, and poles for a banner carrying the town's name.")
    };

    public static readonly BranchSite ReadingRoom=new(MillhavenLetter.Site,"Millhaven",InterruptedSeason.Room,
        "Millhaven Readers","Northport readers who met through the programmes of two Millhaven story evenings.");
    public static readonly BranchSite BerlinDesk=new(ArchiveLetter.Site,"Berlin",ArchiveLetter.Room,
        "Spree readers","Three readers keep the Novopolotsk programmes in Berlin. The local archivist stands for election.");
    public static BranchSite? FindSite(string siteId) =>
        siteId==ArchiveLetter.Site ? BerlinDesk :
        siteId==MillhavenLetter.Site ? ReadingRoom : PilotSites.FirstOrDefault(site => site.Id == siteId);
    public static BudgetPurpose? FindPurpose(string purposeId) => Purposes.FirstOrDefault(purpose => purpose.Id == purposeId);
    public static BudgetExpense? FindExpense(string expenseId) => Expenses.FirstOrDefault(expense => expense.Id == expenseId);
    public static readonly BudgetPurpose FoodDrive = new(DepotPantry.Appeal, DepotPantry.AppealName,
        "Donors cover the food drive. This gift cannot be reassigned to another programme.");
    public static string PurposeLabel(string purposeId) => purposeId==FoodDrive.Id
        ? FoodDrive.Label : FindPurpose(purposeId)?.Label ?? purposeId;

    public static int RemittancePercent(BranchAutonomy autonomy) =>
        autonomy == BranchAutonomy.Supervised ? SupervisedRemittancePercent : SelfGoverningRemittancePercent;

    public static string AutonomyLabel(BranchAutonomy autonomy) => autonomy == BranchAutonomy.Supervised ? "Supervised" : "Self-governing";

    public static string AutonomyRule(BranchAutonomy autonomy) => autonomy == BranchAutonomy.Supervised
        ? $"Supervised: the branch remits {SupervisedRemittancePercent}% of its monthly dues, and allocated money may only be spent on its stated purpose unless headquarters re-designates it."
        : $"Self-governing: the branch remits {SelfGoverningRemittancePercent}% of its monthly dues and may redirect allocated money on its own responsibility; headquarters can find that at review.";

    public static string SettlementLabel(AllocationSettlement settlement) => settlement switch
    {
        AllocationSettlement.ReturnUnspent => "Return unspent allocations",
        AllocationSettlement.RepayLater => $"Keep the money and repay it within {RepaymentDays} days",
        _ => "Keep the money as a final grant"
    };
}

public sealed record BranchProjection(string Summary, IReadOnlyList<string> Lines, string? UnavailableReason)
{
    public IndependenceForecast? Ballot { get; init; }
}

public sealed record LocalLeaderOption(CharacterId Id, string Name, string? UnavailableReason);

public sealed record BranchSiteOption(string SiteId, string Locality, string Venue, string Summary, IReadOnlyList<string> KnownLocals,
    IReadOnlyList<LocalLeaderOption> Leaders, string? UnavailableReason)
{
    public IReadOnlyList<CharacterId> LocalIds { get; init; } = [];
}

public sealed record BranchSummary(OrganizationId BranchId, string Name, BranchStatus Status, BranchAutonomy Autonomy, IReadOnlyList<string> Lines,
    string? AutonomyUnavailableReason);

public sealed record RedesignationOption(RestrictedFundId FundId, string ToPurposeId, string Label, BranchProjection Preview);

public sealed record IndependenceOption(AllocationSettlement Settlement, string Label, BranchProjection Preview);

/// <summary>What a branch knows of its own affiliation, and what it can ask for or decide.</summary>
public sealed record AffiliationView(OrganizationId ParentId, string ParentName, BranchStatus Status, BranchAutonomy Autonomy, IReadOnlyList<string> Lines,
    IReadOnlyList<RedesignationOption> Redesignations, IReadOnlyList<IndependenceOption> Independence);

public sealed record BranchesView(string Seat, IReadOnlyList<BranchSiteOption> Sites, IReadOnlyList<BranchSummary> Branches, AffiliationView? Affiliation);

public sealed record FundView(RestrictedFundId Id, string Label, decimal Balance, bool IsOpen, IReadOnlyList<string> Movements);

public sealed record PaymentOptionView(RestrictedFundId? FundId, string Label, string? UnavailableReason);

public sealed record ExpenseOptionView(string ExpenseId, string Label, decimal Cost, string PurposeLabel, string Summary, string? PaidText, IReadOnlyList<PaymentOptionView> Options);

public sealed record FundraiserOptionView(string PurposeId, string Label, decimal ExpectedAmount, string? UnavailableReason);

/// <summary>The organization's own books: ordinary cash, restricted funds, report by category, commitments, and reviews.</summary>
public sealed record FinanceView(
    decimal OrdinaryCash,
    decimal RestrictedTotal,
    IReadOnlyList<FundView> Funds,
    IReadOnlyList<string> GrantedAllocations,
    IReadOnlyList<ExpenseOptionView> Expenses,
    IReadOnlyList<FundraiserOptionView> Fundraisers,
    IReadOnlyList<string> Report,
    IReadOnlyList<string> Commitments,
    string ReviewScope,
    string? ReviewUnavailableReason,
    IReadOnlyList<string> Reviews)
{
    public CharacterId? TreasurerId { get; init; }
}

public sealed partial class CampaignSimulator
{
    // ----------------------------------------------------------------------------------------------------------------------
    // Lookups
    // ----------------------------------------------------------------------------------------------------------------------

    /// <summary>The branch link of an organization that was founded as a branch (affiliated or since split), if any.</summary>
    public RegionalBranch? BranchLinkOf(OrganizationId organizationId) =>
        _world.RegionalBranches.FirstOrDefault(link => link.BranchOrganizationId == organizationId);

    private RegionalBranch? AffiliatedLink(OrganizationId organizationId) =>
        _world.RegionalBranches.FirstOrDefault(link => link.IsAffiliated && link.BranchOrganizationId == organizationId);

    public string LocalityOf(Organization organization) =>
        organization.Locality ?? (_world.Clubs.TryGetValue(organization.ClubId, out var club) ? club.City : "an unrecorded place");

    private string LocalityOf(Character character) =>
        character.Locality ?? (_world.Clubs.TryGetValue(character.ClubAffinity, out var club) ? club.City : "an unrecorded place");

    private string OrganizationNameOf(OrganizationId id) => _world.Organizations.TryGetValue(id, out var organization) ? organization.Name : id.Value.ToString();

    private void ReplaceLink(RegionalBranch link, RegionalBranch updated) =>
        _world.RegionalBranches[_world.RegionalBranches.FindIndex(item => item.Id == link.Id)] = updated;

    private void ReplaceFund(RestrictedFund fund, RestrictedFund updated) =>
        _world.RestrictedFunds[_world.RestrictedFunds.FindIndex(item => item.Id == fund.Id)] = updated;

    /// <summary>A record restricted to the named organizations and remembered by their current members.</summary>
    private HistoricalEvent RecordBetween(IReadOnlyCollection<Organization> organizations, string type, string description, params Guid[] relatedIds)
    {
        var history = AddRestrictedHistory(type, description, organizations.Select(item => item.Id).ToArray(), relatedIds);
        AddMemories(organizations.SelectMany(CurrentMembers), history, description, 3, true);
        return history;
    }

    /// <summary>The true tie from one character to another: the relationship graph first, then ties that predate the campaign.</summary>
    private (int Trust, bool Known)? TieOf(CharacterId from, CharacterId to)
    {
        if (_world.Relationships.FirstOrDefault(edge => edge.From == from && edge.To == to) is { } edge)
            return (edge.Trust, edge.IsKnown);
        var tie = _world.SupporterBackgrounds.SelectMany(background => background.Ties).FirstOrDefault(item => item.From == from && item.To == to);
        return tie is null ? null : (tie.Trust, tie.IsKnown);
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Founding a branch
    // ----------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Club supporters who live at the site and could found a branch: not in any organization, or current members of the founding
    /// organization other than open candidates. Ordered by ID.
    /// </summary>
    private IReadOnlyList<CharacterId> LocalSupporters(Organization parent, BranchSite site) =>
        _world.Characters.Values
            .Where(character => character.ClubAffinity == parent.ClubId && LocalityOf(character) == site.Locality)
            .Where(character => site.Id!=ArchiveLetter.Site || character.Id==ArchiveLetter.Curator ||
                character.Id==ArchiveLetter.Printer || character.Id==ArchiveLetter.Reader)
            .Where(character => site.Id!=MillhavenLetter.Site || character.Id==PrintResidency.Guest ||
                _world.MillhavenLetters.Any(l=>l.Reader==character.Id))
            .Where(character => parent.Members.TryGetValue(character.Id, out var status)
                ? WorldState.IsCurrentMember(status) && status != MembershipStatus.Candidate
                : !_world.Organizations.Values.Any(other => other.Members.TryGetValue(character.Id, out var held) && WorldState.IsCurrentMember(held)))
            .Select(character => character.Id)
            .OrderBy(id => id.Value)
            .ToList();

    /// <summary>A local supporter joins unless they distrust the proposed leader (their true tie, known or not).</summary>
    private bool WillFound(CharacterId local, CharacterId leaderId, bool knownOnly)
    {
        if (local == leaderId) return true;
        var tie = TieOf(local, leaderId);
        if (tie is null || (knownOnly && !tie.Value.Known)) return true;
        return tie.Value.Trust >= 0;
    }

    private bool ConsentsToFounding(Organization parent, CharacterId member, CharacterId leaderId, bool knownOnly)
    {
        if (member == leaderId || (parent.Governance == GovernanceKind.SingleLeader && member == parent.LeaderId)) return true;
        var tie = TieOf(member, leaderId);
        return tie is null || (knownOnly && !tie.Value.Known) || tie.Value.Trust >= 0;
    }

    private string? SiteUnavailableReason(Organization parent, BranchSite site, bool petition=false)
    {
        if (petition ? _world.Career?.IsPersonalMode!=true || _world.IsDissolved(parent.Id)
                     : !IsPlayerControlled(parent.Id)) return OnlySelected;
        if (site.Id==ArchiveLetter.Site && !HasReadingRoom(parent)) return "The editors need two programmes and a working correspondence.";
        if (site.Id==MillhavenLetter.Site && !MillhavenFounders(parent)) return "Two Millhaven readers and the return of the parent assembly are needed.";
        if (site.Id==BranchPolicy.Kalinovka && MatchGrant.LocalProjects(_world,parent)) return "The depot is outside this club's region.";
        if (AffiliatedLink(parent.Id) is { } own)
            return $"{parent.Name} is itself a branch of {OrganizationNameOf(own.ParentId)}; only an organization standing on its own can found branches.";
        if (LocalityOf(parent) == site.Locality)
            return $"{parent.Name} is already based in {site.Locality}; a branch needs a locality distinct from headquarters.";
        if (_world.RegionalBranches.FirstOrDefault(link => link.ParentId == parent.Id && link.SiteId == site.Id) is { } existing)
            return $"{parent.Name} already founded a branch in {site.Locality} on {existing.FoundedOn:yyyy-MM-dd}.";
        if (OpenLeadershipDecision(parent.Id) is not null)
            return $"{parent.Name} has an open leadership decision; settle it before founding a branch.";
        return null;
    }

    public string? FoundingUnavailableReason(OrganizationId parentId, string siteId, CharacterId leaderId, BranchAutonomy autonomy)
        => FoundingBlock(parentId,siteId,leaderId,autonomy,false);

    private string? FoundingBlock(OrganizationId parentId,string siteId,CharacterId leaderId,BranchAutonomy autonomy,bool petition)
    {
        var parent = GetOrganization(parentId);
        if (!Enum.IsDefined(autonomy)) return "Choose an autonomy for the branch.";
        if (BranchPolicy.FindSite(siteId) is not { } site) return $"There is no branch site '{siteId}'.";
        if (SiteUnavailableReason(parent, site, petition) is { } reason) return reason;
        if (siteId==MillhavenLetter.Site && leaderId!=PrintResidency.Guest) return "The Millhaven readers have invited Erik Vale.";
        if (!_world.Characters.TryGetValue(leaderId, out var leader)) return "The proposed local leader does not exist.";
        // The Berlin mandate nominates a resident keeper after two actual editions.
        // HQ must still consent, and all three local readers must be available.
        if(siteId==ArchiveLetter.Site)
        {
            if(leaderId!=ArchiveLetter.Curator || !LocalSupporters(parent,site).Contains(leaderId))
                return "Only the local keeper of these programmes can lead the reading room.";
        }
        else if (!IsEligibleLeader(parent, leaderId))
            return $"{leader.Name} must be a regular, active, organizer, or veteran member of {parent.Name} to lead a branch.";
        if (parent.LeaderId == leaderId)
            return $"{leader.Name} leads {parent.Name}; founding the branch under them would leave headquarters without its leader.";
        if (LocalityOf(leader) != site.Locality) return $"{leader.Name} does not live in {site.Locality}.";
        if (_world.BranchFoundingAttempts.Any(item => item.ParentId == parentId && item.SiteId == siteId && item.LocalLeaderId == leaderId
                && item.Autonomy == autonomy && item.On == _world.CurrentDate))
            return "These exact terms did not go ahead today. Change them, or come back another day.";
        return null;
    }

    /// <summary>What the founding organization can expect, from known ties only. Who actually comes forward is decided when asked.</summary>
    public BranchProjection PreviewFounding(OrganizationId parentId, string siteId, CharacterId leaderId, BranchAutonomy autonomy)
    {
        if (FoundingUnavailableReason(parentId, siteId, leaderId, autonomy) is { } reason)
            return new BranchProjection("This branch cannot be proposed.", Array.Empty<string>(), reason);
        var parent = GetOrganization(parentId);
        var site = BranchPolicy.FindSite(siteId)!;
        var locals = LocalSupporters(parent, site);
        var lines = locals.Select(id => $"{Name(id)}: {(parent.Members.ContainsKey(id) ? $"our member, would move to the branch" : "in no group")}; "
            + (id == leaderId ? "proposed local leader" : WillFound(id, leaderId, knownOnly: true)
                ? TieOf(id, leaderId) is { Known: true } ? "known to get on with the proposed leader" : "no known tie to the proposed leader - uncertain"
                : "known to distrust the proposed leader")).ToList();
        var expectedFounders = locals.Count(id => WillFound(id, leaderId, knownOnly: true));
        var (deciders, required) = ConsentRule(Politics(parent));
        var consent = deciders.Where(entry => ConsentsToFounding(parent, entry.Id, leaderId, knownOnly: true)).Sum(entry => entry.Weight);
        lines.AddRange(deciders.Select(entry => $"{Name(entry.Id)} (weight {entry.Weight}): "
            + (ConsentsToFounding(parent, entry.Id, leaderId, knownOnly: true) ? "no objection expected" : "expected to object")));
        return new BranchProjection(
            $"Founding {parent.Name} - {site.Locality} at {site.Venue}: about {expectedFounders} of {BranchPolicy.MinimumFounders} founders needed are expected to come forward; "
            + $"expected consent at {parent.Name} {consent} of {deciders.Sum(entry => entry.Weight)}, {required} needed. {BranchPolicy.AutonomyRule(autonomy)} "
            + "Members who move to the branch leave our own roster; their history stays with us. If it does not go ahead, the attempt is recorded.",
            lines, null);
    }

    /// <summary>
    /// Proposes a branch at a catalog site with a local leader drawn from the founding organization. Local supporters are asked
    /// (each comes forward unless they distrust the leader), and the founding organization's deciders must consent. If either falls
    /// short, the attempt is recorded and nothing is founded. Returns whether the branch was founded.
    /// </summary>
    public bool FoundBranch(OrganizationId parentId, string siteId, CharacterId leaderId, BranchAutonomy autonomy)
    {
        if (FoundingUnavailableReason(parentId, siteId, leaderId, autonomy) is { } reason) throw new InvalidOperationException(reason);
        return ResolveFounding(parentId,siteId,leaderId,autonomy);
    }

    private bool ResolveFounding(OrganizationId parentId,string siteId,CharacterId leaderId,BranchAutonomy autonomy)
    {
        var parent = GetOrganization(parentId);
        var site = BranchPolicy.FindSite(siteId)!;
        var founders = LocalSupporters(parent, site).Where(id => WillFound(id, leaderId, knownOnly: false)).ToList();
        var (deciders, required) = ConsentRule(Politics(parent));
        var consent = deciders.Where(entry => ConsentsToFounding(parent, entry.Id, leaderId, knownOnly: false)).Sum(entry => entry.Weight);
        var name = $"{parent.Name} - {site.Locality}";

        if (founders.Count < BranchPolicy.MinimumFounders || consent < required)
        {
            var why = founders.Count < BranchPolicy.MinimumFounders
                ? $"only {founders.Count} local supporter(s) came forward and {BranchPolicy.MinimumFounders} are needed"
                : $"{parent.Name} withheld consent ({consent} of {deciders.Sum(entry => entry.Weight)}, {required} needed)";
            var failed = RecordInternal(parent, "BranchFoundingFailed", $"{parent.Name} proposed a branch in {site.Locality} under {Name(leaderId)}, but {why}.",
                null, parentId.Value, leaderId.Value);
            _world.BranchFoundingAttempts.Add(new BranchFoundingAttempt(parentId, siteId, leaderId, autonomy, _world.CurrentDate, founders.Count,
                BranchPolicy.MinimumFounders, consent, required, failed.Id));
            return false;
        }

        var branchId = new OrganizationId(_world.NextDeterministicGuid());
        var founded = AddHistory(_world.CurrentDate, "BranchFounded",
            $"{parent.Name} founded a branch, {name}, in {site.Locality}, meeting at {site.Venue}. Founding members: {string.Join(", ", founders.Select(Name))}. "
            + $"{Name(leaderId)} leads it locally. {BranchPolicy.AutonomyRule(autonomy)}",
            new[] { parentId.Value, branchId.Value }.Concat(founders.Select(id => id.Value)).ToArray());
        var branch = new Organization(branchId, name, parent.ClubId, 0m, GovernanceKind.Democratic)
        {
            // A branch can only acquire a stand rule through its own decision.
            Principles = parent.Principles.Where(p => p is not (TerraceMandate.OpenRule or TerraceMandate.NeutralRule))
                .Append($"Local traditions of {site.Locality}").ToList(),
            Locality = site.Locality,
            Seat = site.Venue,
            LeadershipConfidence = 0,
            Provenance = DataProvenance.Simulated
        };
        var moved = new List<CharacterId>();
        foreach (var founder in founders)
        {
            if (parent.Members.TryGetValue(founder, out var held))
            {
                moved.Add(founder);
                branch.Members[founder] = founder == leaderId ? MembershipStatus.Organizer : held;
            }
            else
                branch.Members[founder] = founder == leaderId ? MembershipStatus.Organizer : MembershipStatus.RegularMember;
        }
        _world.Organizations[branchId] = branch;
        _world.RegionalBranches.Add(new RegionalBranch(new RegionalBranchId(_world.NextDeterministicGuid()), parentId, branchId, site.Id, site.Locality,
            site.Venue, _world.CurrentDate, founded.Id) { Autonomy = autonomy });
        AddMemories(CurrentMembers(parent).Concat(founders), founded, $"{name} was founded in {site.Locality}.", 4, true);

        // Members who move keep their history with the founding organization; their place on its own roster ends.
        foreach (var memberId in moved)
        {
            var current = GetOrganization(parentId);
            current.Members[memberId] = MembershipStatus.FormerMember;
            RecordOrganizationEvent(current, "MemberTransferredToBranch",
                $"{Name(memberId)} left {current.Name}'s own roster to join its {site.Locality} branch.",
                new[] { memberId.Value, parentId.Value, branchId.Value }, new[] { memberId });
        }

        AppointLeader(GetOrganization(branchId), leaderId, BranchPolicy.FirstLeaderConfidence, $"{Name(leaderId)} became the first leader of {name}.");
        return true;
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Headquarters' dealings with an affiliated branch
    // ----------------------------------------------------------------------------------------------------------------------

    private string? ParentActionReason(OrganizationId parentId, OrganizationId branchId)
    {
        var parent = GetOrganization(parentId);
        if (!IsPlayerControlled(parentId)) return OnlySelected;
        if (!_world.Organizations.ContainsKey(branchId)) return "That organization does not exist.";
        if (BranchLinkOf(branchId) is not { } link || link.ParentId != parentId)
            return $"{OrganizationNameOf(branchId)} is not a branch of {parent.Name}.";
        if (!link.IsAffiliated)
            return $"{OrganizationNameOf(branchId)} has been independent since {link.Split!.On:yyyy-MM-dd}; {parent.Name} no longer has authority over it.";
        return null;
    }

    public string? AutonomyUnavailableReason(OrganizationId parentId, OrganizationId branchId, BranchAutonomy autonomy)
    {
        if (!Enum.IsDefined(autonomy)) return "Choose an autonomy.";
        if (ParentActionReason(parentId, branchId) is { } reason) return reason;
        return BranchLinkOf(branchId)!.Autonomy == autonomy ? $"The branch is already {BranchPolicy.AutonomyLabel(autonomy).ToLowerInvariant()}." : null;
    }

    /// <summary>Headquarters changes how much local authority an affiliated branch has. Recorded for both.</summary>
    public void SetBranchAutonomy(OrganizationId parentId, OrganizationId branchId, BranchAutonomy autonomy)
    {
        if (AutonomyUnavailableReason(parentId, branchId, autonomy) is { } reason) throw new InvalidOperationException(reason);
        var link = BranchLinkOf(branchId)!;
        var parent = GetOrganization(parentId);
        var branch = GetOrganization(branchId);
        var history = RecordBetween(new[] { parent, branch }, "BranchAutonomyChanged",
            $"{parent.Name} made {branch.Name} {BranchPolicy.AutonomyLabel(autonomy).ToLowerInvariant()} (it was {BranchPolicy.AutonomyLabel(link.Autonomy).ToLowerInvariant()}). {BranchPolicy.AutonomyRule(autonomy)}",
            link.Id.Value, parentId.Value, branchId.Value);
        ReplaceLink(link, link with
        {
            Autonomy = autonomy,
            AutonomyChanges = link.AutonomyChanges.Append(new BranchAutonomyChange(_world.CurrentDate, link.Autonomy, autonomy, history.Id)).ToList()
        });
    }

    /// <param name="purposeId">The purpose the money is restricted to, or null for an ordinary grant of cash.</param>
    public string? AllocationUnavailableReason(OrganizationId parentId, OrganizationId branchId, decimal amount, string? purposeId)
    {
        if (ParentActionReason(parentId, branchId) is { } reason) return reason;
        var parent = GetOrganization(parentId);
        if (amount <= 0 || amount > BranchPolicy.MaximumAllocation || decimal.Round(amount, 2) != amount)
            return $"An allocation must be between 0.01 and {BranchPolicy.MaximumAllocation:0} units.";
        if (purposeId is not null && BranchPolicy.FindPurpose(purposeId) is null) return $"There is no budget purpose '{purposeId}'.";
        if (amount > parent.Cash)
            return $"{parent.Name} cannot afford it: {amount:0.00} units needed, {parent.Cash:0.00} in ordinary cash.";
        var already = purposeId is null
            ? _world.Transactions.Any(item => item.Date == _world.CurrentDate && item.Category == BranchPolicy.GrantCategory
                && item.Source == parentId.Value.ToString() && item.Destination.EndsWith(GetOrganization(branchId).Name, StringComparison.Ordinal))
            : _world.RestrictedFunds.Any(fund => fund.HolderId == branchId && fund.GrantorId == parentId
                && fund.Movements.Any(movement => movement.Kind == FundMovementKind.Credit
                    && movement.On == _world.CurrentDate && movement.FundingPurposeId == purposeId));
        return already ? "The same allocation was already made to this branch today." : null;
    }

    /// <summary>
    /// Headquarters gives an affiliated branch money. With a purpose, the money is a restricted allocation held in a fund the
    /// branch must spend on that purpose and that headquarters can review and reclaim at a split. Without one, it is an ordinary
    /// grant: the branch's own cash, with no strings and no claim. Both are ledgered on each side.
    /// </summary>
    public void AllocateBranchBudget(OrganizationId parentId, OrganizationId branchId, decimal amount, string? purposeId)
    {
        if (AllocationUnavailableReason(parentId, branchId, amount, purposeId) is { } reason) throw new InvalidOperationException(reason);
        var parent = GetOrganization(parentId);
        var branch = GetOrganization(branchId);
        var link = BranchLinkOf(branchId)!;
        if (purposeId is null)
        {
            Transfer(parent, branch, amount, BranchPolicy.GrantCategory);
            RecordBetween(new[] { parent, branch }, "BranchBudgetAllocated",
                $"{parent.Name} granted {branch.Name} {amount:0.00} units of ordinary cash. It is the branch's to spend and is not reclaimable.",
                link.Id.Value, parentId.Value, branchId.Value);
            return;
        }

        var label = BranchPolicy.PurposeLabel(purposeId);
        var fund = _world.RestrictedFunds.FirstOrDefault(item => item.IsOpen && item.HolderId == branchId && item.GrantorId == parentId
            && item.Source == FundSource.Allocation && item.PurposeId == purposeId);
        if (fund is null)
        {
            fund = new RestrictedFund(new RestrictedFundId(_world.NextDeterministicGuid()), branchId, purposeId, FundSource.Allocation, parentId, _world.CurrentDate);
            _world.RestrictedFunds.Add(fund);
        }
        _world.Organizations[parentId] = parent with { Cash = parent.Cash - amount };
        _world.Transactions.Add(new FinancialTransaction(_world.NextDeterministicGuid(), _world.CurrentDate, -amount, parentId.Value.ToString(),
            $"Restricted allocation to {branch.Name} for {label}", "Branch allocation (restricted)"));
        var credit = _world.NextDeterministicGuid();
        _world.Transactions.Add(new FinancialTransaction(credit, _world.CurrentDate, amount, $"Allocation from {parent.Name} for {label}",
            branchId.Value.ToString(), "Restricted allocation received"));
        var history = RecordBetween(new[] { parent, branch }, "BranchBudgetAllocated",
            $"{parent.Name} allocated {branch.Name} {amount:0.00} units restricted to {label}. The branch holds it apart from its own cash and answers to {parent.Name} for it.",
            fund.Id.Value, parentId.Value, branchId.Value);
        ReplaceFund(fund, fund with
        {
            Movements = fund.Movements.Append(new FundMovement(_world.CurrentDate, FundMovementKind.Credit, amount, $"Allocated by {parent.Name}", credit, history.Id)
            {
                FundingPurposeId = purposeId
            }).ToList()
        });
    }

    /// <summary>
    /// On the first of the month, after dues: each affiliated branch remits its autonomy's share of this month's dues to the
    /// founding organization. Ledgered on both sides. Draws identifiers only when a branch remits.
    /// </summary>
    private void RemitBranchDues()
    {
        foreach (var link in _world.RegionalBranches.Where(item => item.IsAffiliated).OrderBy(item => item.Id.Value).ToList())
        {
            if (!_world.Organizations.TryGetValue(link.BranchOrganizationId, out var branch) || !_world.Organizations.TryGetValue(link.ParentId, out var parent)) continue;
            var dues = _world.Transactions.LastOrDefault(t => t.Date == _world.CurrentDate
                && t.Category == "Membership dues" && t.Destination == branch.Id.Value.ToString())?.Amount ?? 0m;
            var amount = RemittanceFrom(link,dues);
            if (amount <= 0 || branch.Cash < amount) continue;
            Transfer(branch, parent, amount, BranchPolicy.RemittanceCategory);
            AddRestrictedHistory("BranchRemittance",
                $"{branch.Name} remitted {amount:0.00} units ({BranchPolicy.RemittancePercent(link.Autonomy)}% of its dues) to {parent.Name}.",
                new[] { parent.Id, branch.Id }, link.Id.Value, parent.Id.Value, branch.Id.Value);
        }
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Restricted fundraising and budget expenses
    // ----------------------------------------------------------------------------------------------------------------------

    private decimal FundraiserAmount(Organization organization) => BranchPolicy.FundraiserPerMember * VotingMembers(organization).Count;

    public const string FundCovered = "Existing gifts cover a year of activity or the largest single project. Use the fund before asking again.";

    // Members see actual use of their gifts. A group can still fund the
    // largest single order even when last year's use was low. Do not count
    // diverted money, deposits, or funds belonging to another organization.
    private bool GiftsCoverWork(OrganizationId owner, string purpose)
    {
        var gifts = _world.RestrictedFunds.Where(f => f.HolderId == owner && f.PurposeId == purpose
            && f.Source == FundSource.Fundraising).ToList();
        if (gifts.Count == 0) return false;
        var largest = purpose==DepotPantry.Appeal
            ? CommunityTerms(CommunityEventCatalog.Find(CommunityEventKind.Charity),CommunityEventScale.Open).Cost
            : purpose == CommunityEventCatalog.FundingPurpose
            ? CommunityEventCatalog.Events.Max(t => CommunityTerms(t, CommunityEventScale.Open).Cost)
            : BranchPolicy.Expenses.Where(e => e.PurposeId == purpose).Max(e => e.Cost);
        var since = _world.CurrentDate.AddYears(-1);
        var used = gifts.SelectMany(f => f.Movements).Where(m => (m.Kind == FundMovementKind.PurposeSpend
            || m.Kind == FundMovementKind.Released && m.ExpenseId?.StartsWith(MatchGrant.Prefix,StringComparison.Ordinal)==true)
            && m.On > since).Sum(m => m.Amount);
        return gifts.Where(f => f.IsOpen).Sum(f => f.Balance) >= Math.Max(used, largest);
    }

    public string? FundraiserUnavailableReason(OrganizationId organizationId, string purposeId)
    {
        var organization = GetOrganization(organizationId);
        if (purposeId!=DepotPantry.Appeal && BranchPolicy.FindPurpose(purposeId) is null)
            return $"There is no budget purpose '{purposeId}'.";
        if (!IsPlayerControlled(organizationId)) return OnlySelected;
        if (_world.FoodCalls.FindLast(c=>c.Owner==organizationId) is { Answer:null })
            return "A food drive is collecting pledges until tomorrow.";
        if (VotingMembers(organization).Count == 0) return $"{organization.Name} has no members to give.";
        var last = _world.RestrictedFunds.Where(fund => fund.HolderId == organizationId && fund.Source == FundSource.Fundraising)
            .SelectMany(fund => fund.Movements).Where(movement => movement.Kind == FundMovementKind.Credit)
            .Select(movement => (DateOnly?)movement.On).Max();
        if (last is { } held && _world.CurrentDate.DayNumber - held.DayNumber < BranchPolicy.FundraiserCooldownDays)
            return $"Members gave on {held:yyyy-MM-dd}; the next collection can be held from {held.AddDays(BranchPolicy.FundraiserCooldownDays):yyyy-MM-dd}.";
        if (GiftsCoverWork(organizationId, purposeId)) return FundCovered;
        return null;
    }

    /// <summary>
    /// Members give toward one purpose. The money is restricted by the donors to that purpose for good and is held apart from
    /// ordinary cash. Each voting member gives the same fixed amount; members' own money is otherwise not modelled.
    /// </summary>
    public RestrictedFund HoldFundraiser(OrganizationId organizationId, string purposeId)
    {
        if (FundraiserUnavailableReason(organizationId, purposeId) is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        return CreditDonations(organization,purposeId,FundraiserAmount(organization));
    }

    private RestrictedFund CreditDonations(Organization organization,string purposeId,decimal amount)
    {
        var organizationId=organization.Id;
        var label = BranchPolicy.PurposeLabel(purposeId);
        var fund = _world.RestrictedFunds.FirstOrDefault(item => item.IsOpen && item.HolderId == organizationId && item.Source == FundSource.Fundraising
            && item.PurposeId == purposeId);
        if (fund is null)
        {
            fund = new RestrictedFund(new RestrictedFundId(_world.NextDeterministicGuid()), organizationId, purposeId, FundSource.Fundraising, null, _world.CurrentDate);
            _world.RestrictedFunds.Add(fund);
        }
        var credit = _world.NextDeterministicGuid();
        _world.Transactions.Add(new FinancialTransaction(credit, _world.CurrentDate, amount, $"Members' donations for {label}",
            organizationId.Value.ToString(), "Restricted fundraising"));
        var history = RecordInternal(organization, "FundraiserHeld",
            $"{organization.Name}'s members gave {amount:0.00} units for {label}. Donors restricted it to that purpose.", null, fund.Id.Value, organizationId.Value);
        var updated = fund with
        {
            Movements = fund.Movements.Append(new FundMovement(_world.CurrentDate, FundMovementKind.Credit, amount, "Members' donations", credit, history.Id)
            {
                FundingPurposeId = purposeId
            }).ToList()
        };
        ReplaceFund(fund, updated);
        return updated;
    }

    /// <param name="fundId">The restricted fund to pay from, or null to pay from ordinary cash.</param>
    public string? ExpenseUnavailableReason(OrganizationId organizationId, string expenseId, RestrictedFundId? fundId)
    {
        var organization = GetOrganization(organizationId);
        if (BranchPolicy.FindExpense(expenseId) is not { } expense) return $"There is no budget expense '{expenseId}'.";
        if (!IsPlayerControlled(organizationId)) return OnlySelected;
        if (_world.ExpensePayments.FirstOrDefault(item => item.OrganizationId == organizationId && item.ExpenseId == expenseId) is { } paid)
            return $"{organization.Name} already paid for this on {paid.PaidOn:yyyy-MM-dd}.";
        if (MatchGrant.LocalProjects(_world,organization)) return "Use a completed local match receipt instead.";
        if (fundId is not { } id)
            return expense.Cost > organization.Cash
                ? $"{organization.Name} cannot pay it from ordinary cash: {expense.Cost:0.00} units needed, {organization.Cash:0.00} available."
                : null;
        if (_world.RestrictedFunds.FirstOrDefault(item => item.Id == id) is not { } fund || fund.HolderId != organizationId || !fund.IsOpen)
            return $"{organization.Name} holds no such open restricted fund.";
        if (fund.PurposeId != expense.PurposeId)
        {
            if (fund.Source == FundSource.Fundraising)
                return $"Donations given for {BranchPolicy.PurposeLabel(fund.PurposeId)} cannot be spent on {BranchPolicy.PurposeLabel(expense.PurposeId)}: the donors' restriction is binding.";
            if (AffiliatedLink(organizationId) is not { } link || link.ParentId != fund.GrantorId)
                return "Only a branch affiliated to the grantor may redirect allocated money.";
            if (link.Autonomy == BranchAutonomy.Supervised)
                return $"Under supervised autonomy, money {OrganizationNameOf(link.ParentId)} allocated for {BranchPolicy.PurposeLabel(fund.PurposeId)} may only be spent on that. "
                    + "Ask headquarters to re-designate it, or pay from ordinary cash.";
        }
        return fund.Balance < expense.Cost
            ? $"The fund for {BranchPolicy.PurposeLabel(fund.PurposeId)} holds {fund.Balance:0.00} units; {expense.Cost:0.00} needed."
            : null;
    }

    /// <summary>
    /// Commits to and pays a catalog expense, from ordinary cash or from a restricted fund. Spending allocated money on another
    /// purpose is possible only for a self-governing branch, on its own responsibility: the record stays internal to the branch,
    /// and a later review by the grantor can find it.
    /// </summary>
    public ExpensePayment PayBudgetExpense(OrganizationId organizationId, string expenseId, RestrictedFundId? fundId)
    {
        if (ExpenseUnavailableReason(organizationId, expenseId, fundId) is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        var expense = BranchPolicy.FindExpense(expenseId)!;
        ExpensePayment payment;
        if (fundId is not { } id)
        {
            _world.Organizations[organizationId] = organization with { Cash = organization.Cash - expense.Cost };
            var transaction = _world.NextDeterministicGuid();
            _world.Transactions.Add(new FinancialTransaction(transaction, _world.CurrentDate, -expense.Cost, organizationId.Value.ToString(), expense.Label, "Budget expense"));
            var history = RecordInternal(organization, "BudgetExpensePaid",
                $"{organization.Name} paid {expense.Cost:0.00} units from its ordinary cash: {expense.Label}.", null, organizationId.Value);
            payment = new ExpensePayment(organizationId, expenseId, _world.CurrentDate, expense.Cost, PaymentSource.OrdinaryCash, null, false, transaction, history.Id);
        }
        else
        {
            var fund = _world.RestrictedFunds.Single(item => item.Id == id);
            var offPurpose = fund.PurposeId != expense.PurposeId;
            var transaction = _world.NextDeterministicGuid();
            _world.Transactions.Add(new FinancialTransaction(transaction, _world.CurrentDate, -expense.Cost, organizationId.Value.ToString(), expense.Label,
                offPurpose ? "Restricted funds spent off purpose" : "Restricted fund spending"));
            var history = RecordInternal(organization, "BudgetExpensePaid", offPurpose
                    ? $"{organization.Name} paid {expense.Cost:0.00} units for \"{expense.Label}\" out of money {OrganizationNameOf(fund.GrantorId!.Value)} allocated for {BranchPolicy.PurposeLabel(fund.PurposeId)}, on the branch's own responsibility."
                    : $"{organization.Name} paid {expense.Cost:0.00} units for \"{expense.Label}\" from its restricted fund for {BranchPolicy.PurposeLabel(fund.PurposeId)}.",
                null, fund.Id.Value, organizationId.Value);
            var updated = fund with
            {
                Movements = fund.Movements.Append(new FundMovement(_world.CurrentDate, offPurpose ? FundMovementKind.OffPurposeSpend : FundMovementKind.PurposeSpend,
                    expense.Cost, expense.Label, transaction, history.Id) { ExpenseId = expenseId }).ToList()
            };
            ReplaceFund(fund, updated.Balance == 0 ? updated with { ClosedOn = _world.CurrentDate } : updated);
            payment = new ExpensePayment(organizationId, expenseId, _world.CurrentDate, expense.Cost, PaymentSource.RestrictedFund, id, offPurpose, transaction, history.Id);
        }

        _world.ExpensePayments.Add(payment);
        return payment;
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // A branch's requests and its decision to break away
    // ----------------------------------------------------------------------------------------------------------------------

    private string? BranchActionReason(OrganizationId branchId, bool autonomous = false)
    {
        var branch = GetOrganization(branchId);
        if (autonomous ? !CanSimulateMembershipFor(branch) : !IsPlayerControlled(branchId)) return OnlySelected;
        if (BranchLinkOf(branchId) is not { } link) return $"{branch.Name} is not a branch of another organization.";
        if (!link.IsAffiliated) return $"{branch.Name} has been independent since {link.Split!.On:yyyy-MM-dd}.";
        return _world.Organizations.ContainsKey(link.ParentId) ? null : "The founding organization no longer exists.";
    }

    /// <summary>Headquarters agrees to re-designate unless the member holds to tradition and does not trust the branch leader well.</summary>
    private bool ConsentsToRedesignation(Organization branch, CharacterId member, bool knownOnly)
    {
        var tradition = BeliefOf(member, BeliefDimension.Traditionalism);
        if (tradition is null || (knownOnly && !tradition.IsDeclared) || tradition.Value < GovernancePolicy.StanceThreshold) return true;
        return branch.LeaderId is { } leaderId && TieOf(member, leaderId) is { } tie && (!knownOnly || tie.Known) && tie.Trust >= BranchPolicy.RedesignationTrust;
    }

    public string? RedesignationUnavailableReason(OrganizationId branchId, RestrictedFundId fundId, string purposeId)
    {
        if (BranchActionReason(branchId) is { } reason) return reason;
        var link = BranchLinkOf(branchId)!;
        if (BranchPolicy.FindPurpose(purposeId) is null) return $"There is no budget purpose '{purposeId}'.";
        if (_world.RestrictedFunds.FirstOrDefault(item => item.Id == fundId) is not { } fund || fund.HolderId != branchId || !fund.IsOpen
            || fund.Source != FundSource.Allocation || fund.GrantorId != link.ParentId)
            return $"{GetOrganization(branchId).Name} holds no open allocation from {OrganizationNameOf(link.ParentId)} by that reference.";
        if (fund.PurposeId == purposeId) return $"The money is already allocated for {BranchPolicy.PurposeLabel(purposeId)}.";
        var asked = link.Requests.Where(item => item.FundId == fundId && item.ToPurposeId == purposeId).Select(item => (DateOnly?)item.On).Max();
        if (asked is { } on && _world.CurrentDate.DayNumber - on.DayNumber < BranchPolicy.RequestCooldownDays)
            return $"Headquarters answered this request on {on:yyyy-MM-dd}; it can be put again from {on.AddDays(BranchPolicy.RequestCooldownDays):yyyy-MM-dd}.";
        return null;
    }

    public BranchProjection PreviewRedesignation(OrganizationId branchId, RestrictedFundId fundId, string purposeId)
    {
        if (RedesignationUnavailableReason(branchId, fundId, purposeId) is { } reason)
            return new BranchProjection("This request cannot be put.", Array.Empty<string>(), reason);
        var branch = GetOrganization(branchId);
        var parent = GetOrganization(BranchLinkOf(branchId)!.ParentId);
        var (deciders, required) = ConsentRule(Politics(parent));
        var lines = new List<string>();
        var consent = 0;
        foreach (var (id, weight) in deciders)
        {
            var agrees = ConsentsToRedesignation(branch, id, knownOnly: true);
            if (agrees) consent += weight;
            var declared = BeliefOf(id, BeliefDimension.Traditionalism) is { IsDeclared: true };
            lines.Add($"{Name(id)} (weight {weight}): {(agrees ? "expected to agree" : "expected to refuse: openly holds to the old ways")}{(declared ? string.Empty : " - uncertain: has not said how they see tradition")}");
        }
        return new BranchProjection(
            $"{parent.Name} decides. Expected consent {consent} of {deciders.Sum(entry => entry.Weight)}; {required} needed. The answer is recorded for both organizations either way.",
            lines, null);
    }

    /// <summary>
    /// The branch asks headquarters to let allocated money be spent on another purpose. Headquarters' deciders answer by its own
    /// governance; the answer is recorded for both. Returns whether it was granted.
    /// </summary>
    public bool RequestFundRedesignation(OrganizationId branchId, RestrictedFundId fundId, string purposeId)
    {
        if (RedesignationUnavailableReason(branchId, fundId, purposeId) is { } reason) throw new InvalidOperationException(reason);
        var branch = GetOrganization(branchId);
        var link = BranchLinkOf(branchId)!;
        var parent = GetOrganization(link.ParentId);
        var fund = _world.RestrictedFunds.Single(item => item.Id == fundId);
        var (deciders, required) = ConsentRule(Politics(parent));
        var answers = deciders.Select(entry => (entry.Id, entry.Weight, Agreed: ConsentsToRedesignation(branch, entry.Id, knownOnly: false))).ToList();
        var consent = answers.Where(answer => answer.Agreed).Sum(answer => answer.Weight);
        var withheld = answers.Where(answer => !answer.Agreed).Select(answer => answer.Id).ToList();
        var granted = consent >= required;
        var from = BranchPolicy.PurposeLabel(fund.PurposeId);
        var to = BranchPolicy.PurposeLabel(purposeId);
        var history = RecordBetween(new[] { parent, branch }, granted ? "FundRedesignated" : "FundRedesignationRefused",
            $"{branch.Name} asked {parent.Name} to let the {fund.Balance:0.00} units allocated for {from} be spent on {to}. "
            + (granted ? "Headquarters agreed" : "Headquarters refused")
            + $" (consent {consent} of {answers.Sum(answer => answer.Weight)}, {required} needed"
            + (withheld.Count > 0 ? $"; withheld by {string.Join(", ", withheld.Select(Name))})." : ")."),
            fund.Id.Value, parent.Id.Value, branch.Id.Value);
        if (granted)
            ReplaceFund(fund, fund with
            {
                PurposeId = purposeId,
                Redesignations = fund.Redesignations.Append(new FundRedesignation(_world.CurrentDate, fund.PurposeId, purposeId, history.Id)).ToList()
            });
        ReplaceLink(link, link with
        {
            Requests = link.Requests.Append(new FundRedesignationRequest(_world.CurrentDate, fundId, fund.PurposeId, purposeId, granted, consent, required,
                withheld, history.Id)).ToList()
        });
        return granted;
    }

    // On the monthly accounts date a self-governing branch may put independence to its ordinary vote.
    // Two refusals, or one refusal and an established accounts finding, must remain unresolved for two weeks.
    private void ConsiderNpcBranchSplits(DateOnly date)
    {
        if (!_autonomousSuccession) return;
        foreach (var link in _world.RegionalBranches.Where(item => item.IsAffiliated && item.Autonomy == BranchAutonomy.SelfGoverning)
                     .OrderBy(item => item.Id.Value).ToList())
        {
            if (link.Requests.LastOrDefault() is not { Granted: false } refusal
                || date.DayNumber - refusal.On.DayNumber < 14 || link.FailedIndependence.Any(item => item.On >= refusal.On)
                || !CanSimulateMembershipFor(GetOrganization(link.ParentId))) continue;
            var unresolved = link.Requests.Reverse().TakeWhile(request => !request.Granted).Count();
            var review = _world.FinancialReviews.LastOrDefault(record => record.ReviewerId == link.ParentId
                && record.Findings.Any(finding => finding.HolderId == link.BranchOrganizationId && finding.Established));
            if (unresolved < 2 && review is null) continue;
            var branch = link.BranchOrganizationId;
            const AllocationSettlement terms = AllocationSettlement.ReturnUnspent;
            if (IndependenceUnavailableReason(branch, terms, autonomous: true) is not null) continue;
            VoteOnIndependence(branch, terms);
            var outcome = BranchLinkOf(branch)!;
            var ballot = outcome.Split?.HistoryId ?? outcome.FailedIndependence.Last().HistoryId;
            var evidence = new List<Guid> { branch.Value, link.ParentId.Value, refusal.HistoryId.Value, ballot.Value };
            if (review is not null) evidence.Add(review.HistoryId.Value);
            AddRestrictedHistory("BranchDisagreementBallot",
                $"{GetOrganization(branch).Name} held an independence vote after its spending request remained unresolved.",
                new[] { branch, link.ParentId }, evidence.ToArray());
        }
    }

    /// <summary>
    /// Whether a branch member backs breaking away (true view unless <paramref name="knownOnly"/>): an independent-minded member
    /// does; a member who is not against independence does once headquarters has refused the branch a request; in a single-leader
    /// branch the leader's proposal is their own.
    /// </summary>
    private bool BacksIndependence(Organization branch, RegionalBranch link, CharacterId member, bool knownOnly)
    {
        if (branch.Governance == GovernanceKind.SingleLeader && member == branch.LeaderId) return true;
        var belief = BeliefOf(member, BeliefDimension.SupporterIndependence);
        if (belief is null || (knownOnly && !belief.IsDeclared)) return false;
        if (belief.Value >= GovernancePolicy.StanceThreshold) return true;
        if (belief.Value < 0) return false;
        if (link.Requests.Any(request => !request.Granted)) return true;

        // A disagreement over who may sign an appeal matters to a supporter who
        // favours the local procedure. Never turn ancestry or age into a ballot.
        if (belief.Value == 0 || RuleDifference(link) is not { } localRule) return false;
        var view = CampaignView(member);
        var position = knownOnly ? view.Statement()?.Direction : view.Direction;
        return position == (localRule == PolicyPosition.For ? -1 : 1);
    }

    /// <summary>Whether a member of headquarters accepts the proposed terms for unspent allocations.</summary>
    private bool AcceptsSplitTerms(Organization branch, CharacterId member, AllocationSettlement settlement, bool knownOnly)
    {
        switch (settlement)
        {
            case AllocationSettlement.ReturnUnspent:
                return true;
            case AllocationSettlement.RepayLater:
                return branch.LeaderId is not { } leaderId || TieOf(member, leaderId) is not { } tie || (knownOnly && !tie.Known) || tie.Trust >= 0;
            default:
                var belief = BeliefOf(member, BeliefDimension.SupporterIndependence);
                return belief is not null && (!knownOnly || belief.IsDeclared) && belief.Value >= GovernancePolicy.StanceThreshold;
        }
    }

    private decimal UnspentAllocations(RegionalBranch link) =>
        _world.RestrictedFunds.Where(fund => fund.IsOpen && fund.HolderId == link.BranchOrganizationId && fund.GrantorId == link.ParentId && fund.Source == FundSource.Allocation)
            .Sum(fund => fund.Balance);

    public string? IndependenceUnavailableReason(OrganizationId branchId, AllocationSettlement settlement) =>
        IndependenceUnavailableReason(branchId, settlement, autonomous: false);

    private string? IndependenceUnavailableReason(OrganizationId branchId, AllocationSettlement settlement, bool autonomous)
    {
        if (!Enum.IsDefined(settlement)) return "Choose what happens to unspent allocations.";
        if (BranchActionReason(branchId, autonomous) is { } reason) return reason;
        var branch = GetOrganization(branchId);
        var link = BranchLinkOf(branchId)!;
        if (branch.LeaderId is null) return $"{branch.Name} has no leader in office to put the proposal.";
        if (OpenLeadershipDecision(branchId) is not null) return $"{branch.Name} has an open leadership decision; settle it first.";
        return link.FailedIndependence.Any(item => item.On == _world.CurrentDate && item.Settlement == settlement)
            ? "The members did not back these terms today. Change them, or come back another day."
            : null;
    }

    public BranchProjection PreviewIndependence(OrganizationId branchId, AllocationSettlement settlement)
    {
        if (IndependenceUnavailableReason(branchId, settlement) is { } reason)
            return new BranchProjection("A split cannot be proposed on these terms.", Array.Empty<string>(), reason);
        var branch = GetOrganization(branchId);
        var link = BranchLinkOf(branchId)!;
        var parent = GetOrganization(link.ParentId);
        var lines = new List<string> { $"Our members ({GovernancePolicy.Deciders(branch.Governance, branch.LeaderId is not null)}):" };
        var (local, localRequired) = ConsentRule(Politics(branch));
        var backing = 0;
        foreach (var (id, weight) in local)
        {
            var backs = BacksIndependence(branch, link, id, knownOnly: true);
            if (backs) backing += weight;
            lines.Add($"  {Name(id)} (weight {weight}): {(backs ? "expected to back it" : "not expected to back it")}"
                + (BeliefOf(id, BeliefDimension.SupporterIndependence) is { IsDeclared: true } ? string.Empty : " - uncertain: has not said how they see independence"));
        }
        var (deciders, required) = ConsentRule(Politics(parent));
        var consent = 0;
        lines.Add($"{parent.Name}'s deciders, on the terms:");
        foreach (var (id, weight) in deciders)
        {
            var accepts = AcceptsSplitTerms(branch, id, settlement, knownOnly: true);
            if (accepts) consent += weight;
            lines.Add($"  {Name(id)} (weight {weight}): {(accepts ? "expected to accept" : "expected to object")}");
        }
        var unspent = UnspentAllocations(link);
        var money = unspent == 0 ? "We hold no unspent allocation from headquarters."
            : settlement switch
            {
                AllocationSettlement.ReturnUnspent => $"{unspent:0.00} units of unspent allocation go back to {parent.Name}.",
                AllocationSettlement.RepayLater => $"{unspent:0.00} units become our ordinary cash, and we owe {parent.Name} the same within {BranchPolicy.RepaymentDays} days; a missed repayment becomes a grievance.",
                _ => $"{unspent:0.00} units become our ordinary cash, with nothing owed."
            };
        return new BranchProjection(
            $"Expected backing from our members {backing} of {local.Sum(entry => entry.Weight)}; {localRequired} needed. Expected acceptance at {parent.Name} {consent} of {deciders.Sum(entry => entry.Weight)}; {required} needed. "
            + $"{money} Without our members' backing nothing changes and leadership confidence falls by {BranchPolicy.FailedIndependenceConfidenceCost}. "
            + "With it we leave either way: by agreement if headquarters accepts the terms, otherwise over its objection, which it will hold against us. "
            + $"We stay {_world.Clubs[branch.ClubId].Name} supporters; only our affiliation changes.",
            lines, null)
        {
            Ballot = new(backing,localRequired,consent,required,unspent,RuleDifference(link),
                local.Where(e=>BeliefOf(e.Id,BeliefDimension.SupporterIndependence) is not {IsDeclared:true})
                    .Sum(e=>e.Weight))
        };
    }

    /// <summary>
    /// The branch proposes to break away on the given terms for unspent allocations. Its own members decide first by its governance;
    /// without their backing the attempt is recorded and nothing changes. With it, headquarters' deciders accept or refuse the terms:
    /// accepted, the split is negotiated; refused, it goes ahead contested and headquarters holds a grievance. Either way the branch
    /// organization keeps its ID, members, club, cash, funds, and history, and both continue in the same world. Returns whether the
    /// branch left.
    /// </summary>
    public bool ProposeBranchIndependence(OrganizationId branchId, AllocationSettlement settlement)
    {
        if (IndependenceUnavailableReason(branchId, settlement) is { } reason) throw new InvalidOperationException(reason);
        return VoteOnIndependence(branchId, settlement);
    }

    private bool VoteOnIndependence(OrganizationId branchId, AllocationSettlement settlement)
    {
        var branch = GetOrganization(branchId);
        var link = BranchLinkOf(branchId)!;
        var parent = GetOrganization(link.ParentId);
        var (local, localRequired) = ConsentRule(Politics(branch));
        var backing = local.Where(entry => BacksIndependence(branch, link, entry.Id, knownOnly: false)).Sum(entry => entry.Weight);
        if (backing < localRequired)
        {
            var confidence = Math.Max(0, branch.LeadershipConfidence - BranchPolicy.FailedIndependenceConfidenceCost);
            _world.Organizations[branchId] = branch with { LeadershipConfidence = confidence };
            var failed = RecordInternal(branch, "BranchIndependenceNotBacked",
                $"{Name(branch.LeaderId!.Value)} proposed that {branch.Name} break away from {parent.Name} ({BranchPolicy.SettlementLabel(settlement).ToLowerInvariant()}), "
                + $"but the members did not back it ({backing} of {local.Sum(entry => entry.Weight)}, {localRequired} needed). Leadership confidence fell from {branch.LeadershipConfidence} to {confidence}.",
                null, link.Id.Value, branchId.Value, parent.Id.Value);
            ReplaceLink(link, link with
            {
                FailedIndependence = link.FailedIndependence.Append(new BranchIndependenceAttempt(_world.CurrentDate, settlement, backing, localRequired, failed.Id)).ToList()
            });
            return false;
        }

        var (deciders, required) = ConsentRule(Politics(parent));
        var consent = deciders.Where(entry => AcceptsSplitTerms(branch, entry.Id, settlement, knownOnly: false)).Sum(entry => entry.Weight);
        var kind = consent >= required ? SplitKind.Negotiated : SplitKind.Contested;
        var formerName = branch.Name;
        var site = BranchPolicy.FindSite(link.SiteId);
        var newName = site is not null && _world.Organizations.Values.All(item => item.Name != site.IndependentName) ? site.IndependentName : formerName;
        var unspent = UnspentAllocations(link);
        var club = _world.Clubs[branch.ClubId].Name;
        var money = unspent == 0 ? "No allocated money was outstanding."
            : settlement switch
            {
                AllocationSettlement.ReturnUnspent => $"{unspent:0.00} units of unspent allocation were returned to {parent.Name}.",
                AllocationSettlement.RepayLater => $"It kept {unspent:0.00} units of unspent allocation and owes {parent.Name} the same by {_world.CurrentDate.AddDays(BranchPolicy.RepaymentDays):yyyy-MM-dd}.",
                _ => $"It kept {unspent:0.00} units of unspent allocation as a final grant."
            };
        var split = AddHistory(_world.CurrentDate, "OrganizationSplit",
            $"{formerName} broke away from {parent.Name} and continues as an independent organization, {newName}, in {link.Locality}. "
            + (kind == SplitKind.Negotiated ? $"{parent.Name} agreed the terms." : $"{parent.Name} did not agree the terms; the branch left over its objection.")
            + $" {money} Both remain {club} supporters' organizations.",
            link.Id.Value, branchId.Value, parent.Id.Value);

        foreach (var fund in _world.RestrictedFunds.Where(item => item.IsOpen && item.HolderId == branchId && item.GrantorId == parent.Id && item.Source == FundSource.Allocation)
                     .OrderBy(item => item.Id.Value).ToList())
        {
            var balance = fund.Balance;
            Guid transaction;
            FundMovementKind movement;
            if (settlement == AllocationSettlement.ReturnUnspent)
            {
                transaction = _world.NextDeterministicGuid();
                _world.Transactions.Add(new FinancialTransaction(transaction, _world.CurrentDate, -balance, branchId.Value.ToString(),
                    $"Unspent allocation returned to {parent.Name}", "Allocation returned at split"));
                var receiver = GetOrganization(parent.Id);
                _world.Organizations[parent.Id] = receiver with { Cash = receiver.Cash + balance };
                _world.Transactions.Add(new FinancialTransaction(_world.NextDeterministicGuid(), _world.CurrentDate, balance,
                    $"Unspent allocation returned by {formerName}", parent.Id.Value.ToString(), "Allocation returned at split"));
                movement = FundMovementKind.Returned;
            }
            else
            {
                transaction = _world.NextDeterministicGuid();
                var holder = GetOrganization(branchId);
                _world.Organizations[branchId] = holder with { Cash = holder.Cash + balance };
                _world.Transactions.Add(new FinancialTransaction(transaction, _world.CurrentDate, balance,
                    $"Restricted fund for {BranchPolicy.PurposeLabel(fund.PurposeId)} released at the split", branchId.Value.ToString(), "Restriction released at split"));
                movement = FundMovementKind.Released;
            }
            ReplaceFund(fund, fund with
            {
                Movements = fund.Movements.Append(new FundMovement(_world.CurrentDate, movement, balance, "Settled at the split", transaction, split.Id)).ToList(),
                ClosedOn = _world.CurrentDate
            });
        }

        RelationshipFactId? obligationId = null;
        if (settlement == AllocationSettlement.RepayLater && unspent > 0)
        {
            obligationId = new RelationshipFactId(_world.NextDeterministicGuid());
            _world.RelationshipFacts.Add(new RelationshipFact(obligationId.Value, RelationshipFactKind.Obligation, branchId, parent.Id,
                $"{newName} owes {parent.Name} {unspent:0.00} units of unspent allocation kept at the split.", _world.CurrentDate, FactVisibility.Parties)
            {
                Amount = unspent,
                DueOn = _world.CurrentDate.AddDays(BranchPolicy.RepaymentDays),
                SourceHistoryId = split.Id
            });
        }

        if (kind == SplitKind.Contested)
        {
            _world.RelationshipFacts.Add(new RelationshipFact(new RelationshipFactId(_world.NextDeterministicGuid()), RelationshipFactKind.Grievance, parent.Id, branchId,
                $"{parent.Name} holds it against {newName} that its {link.Locality} branch broke away without agreement"
                + (settlement == AllocationSettlement.KeepAsFinalGrant && unspent > 0 ? $", keeping {unspent:0.00} units allocated to it." : "."),
                _world.CurrentDate, FactVisibility.Parties)
            {
                Severity = BranchPolicy.ContestedGrievanceSeverity + (settlement == AllocationSettlement.KeepAsFinalGrant && unspent > 0 ? BranchPolicy.KeptFundsGrievanceSeverity : 0),
                SourceHistoryId = split.Id
            });
            ShiftOrganizationRelationship(GetOrganization(parent.Id), GetOrganization(branchId), BranchPolicy.ContestedParentShift.Trust, 0, BranchPolicy.ContestedParentShift.Reliability, split.Id);
            ShiftOrganizationRelationship(GetOrganization(branchId), GetOrganization(parent.Id), BranchPolicy.ContestedBranchTrustShift, 0, 0, split.Id);
        }
        else
        {
            ShiftOrganizationRelationship(GetOrganization(parent.Id), GetOrganization(branchId), BranchPolicy.NegotiatedShift.Trust, BranchPolicy.NegotiatedShift.Affinity, 0, split.Id);
            ShiftOrganizationRelationship(GetOrganization(branchId), GetOrganization(parent.Id), BranchPolicy.NegotiatedShift.Trust, BranchPolicy.NegotiatedShift.Affinity, 0, split.Id);
        }

        _world.Organizations[branchId] = GetOrganization(branchId) with { Name = newName };
        ReplaceLink(link, link with
        {
            Split = new BranchSplit(_world.CurrentDate, kind, settlement, formerName, backing, localRequired, consent, required, unspent, obligationId, split.Id)
        });
        AddMemories(CurrentMembers(GetOrganization(branchId)), split, $"We broke away from {parent.Name} and continue as {newName}.", 5, true);
        AddMemories(CurrentMembers(GetOrganization(parent.Id)), split, $"Our {link.Locality} branch broke away and continues as {newName}.", 4, true);
        return true;
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Internal review
    // ----------------------------------------------------------------------------------------------------------------------

    /// <summary>Funds an organization answers for: those it holds, and allocations it made to branches still affiliated to it.</summary>
    private IEnumerable<RestrictedFund> ReviewScope(OrganizationId organizationId) =>
        _world.RestrictedFunds.Where(fund => fund.HolderId == organizationId
            || (fund.GrantorId == organizationId && AffiliatedLink(fund.HolderId)?.ParentId == organizationId));

    /// <summary>The member who keeps the accounts: the voting member with the finance skill and the most authority.</summary>
    private CharacterId? Treasurer(Organization organization)
    {
        var weights = AuthorityWeights(organization);
        return weights.Keys.Where(id => GetCharacter(id).Skills.Contains(CharacterSkill.Finance))
            .OrderByDescending(id => weights[id]).ThenBy(id => id.Value).Select(id => (CharacterId?)id).FirstOrDefault();
    }

    public string? ReviewUnavailableReason(OrganizationId organizationId)
    {
        GetOrganization(organizationId);
        if (!IsPlayerControlled(organizationId)) return OnlySelected;
        var last = _world.FinancialReviews.Where(item => item.ReviewerId == organizationId).Select(item => (DateOnly?)item.On).Max();
        return last is { } on && _world.CurrentDate.DayNumber - on.DayNumber < BranchPolicy.ReviewCooldownDays
            ? $"The last review was on {on:yyyy-MM-dd}; the next can be held from {on.AddDays(BranchPolicy.ReviewCooldownDays):yyyy-MM-dd}."
            : null;
    }

    /// <summary>
    /// The organization examines the restricted money it holds and the allocations it made to its affiliated branches. Money spent
    /// off purpose is found; it is established only if a member keeps the accounts, otherwise it is an indication the organization
    /// cannot act on. An established finding against a branch becomes a grievance and costs its leader confidence; one in the
    /// organization's own funds costs its own leader a little confidence for the disclosure. Each spend is established at most once.
    /// </summary>
    public FinancialReview ConductFinancialReview(OrganizationId organizationId) => ReviewBooks(organizationId, null);

    public IReadOnlyList<ReviewMandate> AvailableReviewers(OrganizationId owner)
    {
        var group = GetOrganization(owner);
        if (ReviewUnavailableReason(owner) != null || group.LeaderId is not { } chair ||
            Treasurer(group) != null || OpenDispute(owner) != null || LeadershipQuestionPending(owner)) return [];
        var day = _world.CurrentDate;
        var used = _world.FinancialReviews.Select(r => r.Mandate).OfType<ReviewMandate>()
            .SelectMany(m => new[] { m.First, m.Second }).ToHashSet();
        var offers = ReviewMandate.Pairs(_world, owner, chair, day, used)
            .Where(m => CanTakeOfficeHour(group, m.Clerk, day) && !_world.ProgrammeHours(m.Clerk).Contains(day)).ToArray();
        if (offers.Length == 0) return [];
        var shifts = _world.CommunityEvents.Where(e => e.Team != null && Math.Abs(e.EventDate.DayNumber - day.DayNumber) < 7)
            .SelectMany(e => e.Team!.Jobs.Select(j => (e.EventDate, Job: j))).ToLookup(j => j.Job.Worker);
        return offers.Where(m => EventTeam.Load(shifts[m.Clerk], day, _world.ProgrammeHours(m.Clerk)) < CrewJob.Limit).ToArray();
    }

    public FinancialReview ReviewWithClerk(ReviewMandate mandate)
    {
        if (!AvailableReviewers(mandate.Owner).Contains(mandate))
            throw new InvalidOperationException("The examiner or the signed shifts are no longer available.");
        return ReviewBooks(mandate.Owner, mandate);
    }

    private FinancialReview ReviewBooks(OrganizationId organizationId, ReviewMandate? mandate)
    {
        if (ReviewUnavailableReason(organizationId) is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        var treasurer = mandate?.Clerk ?? Treasurer(organization);
        var established = _world.FinancialReviews.Where(item => item.ReviewerId == organizationId)
            .SelectMany(item => item.Findings).Where(item => item.Established).Select(item => item.TransactionId).ToHashSet();
        var scope = ReviewScope(organizationId).OrderBy(fund => fund.Id.Value).ToList();
        var findings = scope.SelectMany(fund => fund.Movements
                .Where(movement => movement.Kind == FundMovementKind.OffPurposeSpend && !established.Contains(movement.TransactionId))
                .Select(movement => new ReviewFinding(fund.Id, fund.HolderId, movement.TransactionId, movement.Amount, treasurer is not null)))
            .ToList();

        var lines = new List<string>
        {
            $"{organization.Name} reviewed its books" + (treasurer is { } keeper ? $", with {Name(keeper)} keeping the accounts." : ", with no member who keeps accounts."),
            $"Ordinary cash {organization.Cash:0.00}; restricted funds held {scope.Where(fund => fund.HolderId == organizationId && fund.IsOpen).Sum(fund => fund.Balance):0.00}."
        };
        foreach (var fund in scope.Where(fund => fund.HolderId != organizationId && fund.IsOpen))
            lines.Add($"{OrganizationNameOf(fund.HolderId)} holds {fund.Balance:0.00} of our allocation for {BranchPolicy.PurposeLabel(fund.PurposeId)}.");
        if (findings.Count == 0)
            lines.Add("No restricted money was found spent off purpose.");
        else if (treasurer is null)
            lines.Add($"Irregularities are indicated ({findings.Sum(item => item.Amount):0.00} units of restricted money may have gone elsewhere), but without a member who keeps accounts nothing could be established.");
        else
            lines.AddRange(findings.Select(item => $"Established: {OrganizationNameOf(item.HolderId)} spent {item.Amount:0.00} units of restricted money off purpose."));

        if (mandate != null)
            lines.Add($"One review only. Accounts shifts on {mandate.Started:yyyy-MM-dd} and {mandate.Finished:yyyy-MM-dd}.");
        var history = RecordInternal(organization, "FinancialReview", string.Join(" ", lines), null,
            mandate?.Sources() ?? [organizationId.Value]);

        if (treasurer is not null)
        {
            foreach (var holderGroup in findings.GroupBy(item => item.HolderId).OrderBy(group => group.Key.Value))
            {
                var holder = GetOrganization(holderGroup.Key);
                var amount = holderGroup.Sum(item => item.Amount);
                if (holder.Id == organizationId)
                {
                    _world.Organizations[holder.Id] = holder with { LeadershipConfidence = Math.Max(0, holder.LeadershipConfidence - BranchPolicy.SelfDisclosureConfidenceCost) };
                    continue;
                }
                var findingText = $"{organization.Name}'s review established that {holder.Name} spent {amount:0.00} units of allocated money off purpose.";
                var notice = RecordBetween(new[] { organization, holder }, "FinancialReviewFinding", findingText, organizationId.Value, holder.Id.Value);
                _world.RelationshipFacts.Add(new RelationshipFact(new RelationshipFactId(_world.NextDeterministicGuid()), RelationshipFactKind.Grievance, organizationId, holder.Id,
                    findingText, _world.CurrentDate, FactVisibility.Parties)
                {
                    Severity = BranchPolicy.MisuseGrievanceSeverity,
                    SourceHistoryId = notice.Id
                });
                ShiftOrganizationRelationship(GetOrganization(organizationId), holder, BranchPolicy.MisuseShift.Trust, 0, BranchPolicy.MisuseShift.Reliability, notice.Id);
                var current = GetOrganization(holder.Id);
                _world.Organizations[holder.Id] = current with { LeadershipConfidence = Math.Max(0, current.LeadershipConfidence - BranchPolicy.MisuseConfidenceCost) };
            }
        }

        var review = new FinancialReview(new FinancialReviewId(_world.NextDeterministicGuid()), organizationId, _world.CurrentDate, treasurer, findings, history.Id) { Mandate = mandate };
        _world.FinancialReviews.Add(review);
        return review;
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Views
    // ----------------------------------------------------------------------------------------------------------------------

    /// <summary>The organization's own view of branches: where it is based, where it could found one, its branches, and its own affiliation.</summary>
    public BranchesView ViewBranches(OrganizationId organizationId)
    {
        var organization = GetOrganization(organizationId);
        var seat = $"Based in {LocalityOf(organization)}" + (organization.Seat is { } venue ? $", meeting at {venue}." : ".");
        var sites = new List<BranchSiteOption>();
        var availableSites=MillhavenFounders(organization) ? BranchPolicy.PilotSites.Append(BranchPolicy.ReadingRoom) : BranchPolicy.PilotSites;
        if(HasReadingRoom(organization) && _world.OverseasRoom()==null)
            availableSites=availableSites.Prepend(BranchPolicy.BerlinDesk);
        foreach (var site in availableSites)
        {
            if (site.Id==BranchPolicy.Kalinovka && MatchGrant.LocalProjects(_world,organization)) continue;
            var siteReason = SiteUnavailableReason(organization, site);
            var locals = LocalSupporters(organization, site);
            var known = locals.Select(id => $"{Name(id)} ({(organization.Members.TryGetValue(id, out var status) ? $"our {status}" : "in no group")})").ToList();
            var leaders = locals.Where(id => site.Id==ArchiveLetter.Site ? id==ArchiveLetter.Curator : organization.Members.ContainsKey(id))
                .Select(id => new LocalLeaderOption(id, Name(id), FoundingUnavailableReason(organizationId, site.Id, id, BranchAutonomy.Supervised))).ToList();
            sites.Add(new BranchSiteOption(site.Id, site.Locality, site.Venue, site.Summary, known, leaders,
                siteReason ?? (leaders.Any(option => option.UnavailableReason is null) ? null
                    : $"None of our members who live in {site.Locality} can lead a branch yet: a local leader must be a regular member or above of {organization.Name}.")) { LocalIds = locals });
        }

        var branches = _world.RegionalBranches.Where(link => link.ParentId == organizationId).Select(link =>
        {
            var branch = GetOrganization(link.BranchOrganizationId);
            var lines = new List<string>
            {
                $"Founded {link.FoundedOn:yyyy-MM-dd} in {link.Locality}, meeting at {link.Venue}."
            };
            if (link.IsAffiliated)
            {
                lines.Add(BranchPolicy.AutonomyRule(link.Autonomy));
                lines.Add(branch.LeaderId is { } leaderId
                    ? $"Local leadership: {Name(leaderId)} (confidence {branch.LeadershipConfidence}); {CurrentMembers(branch).Count} local member(s); governance {GovernanceText(branch.Governance)}."
                    : "Local leadership: vacant.");
                lines.Add($"Reported books: ordinary cash {branch.Cash:0.00}.");
                lines.AddRange(_world.RestrictedFunds.Where(fund => fund.HolderId == branch.Id && fund.GrantorId == organizationId && fund.IsOpen)
                    .Select(fund => $"Holds {fund.Balance:0.00} of our allocation for {BranchPolicy.PurposeLabel(fund.PurposeId)}."));
            }
            else
                lines.Add($"Independent since {link.Split!.On:yyyy-MM-dd} ({(link.Split.Kind == SplitKind.Negotiated ? "by agreement" : "over our objection")}); formerly {link.Split.FormerName}, now {branch.Name}.");
            lines.AddRange(link.Requests.Select(request => $"{request.On:yyyy-MM-dd}: asked to re-designate money from {BranchPolicy.PurposeLabel(request.FromPurposeId)} to {BranchPolicy.PurposeLabel(request.ToPurposeId)} - {(request.Granted ? "granted" : "refused")}."));
            return new BranchSummary(branch.Id, branch.Name, link.Status, link.Autonomy, lines,
                AutonomyUnavailableReason(organizationId, branch.Id, link.Autonomy == BranchAutonomy.Supervised ? BranchAutonomy.SelfGoverning : BranchAutonomy.Supervised));
        }).ToList();

        AffiliationView? affiliation = null;
        if (BranchLinkOf(organizationId) is { } own)
        {
            var parentName = OrganizationNameOf(own.ParentId);
            var lines = new List<string>
            {
                own.IsAffiliated
                    ? $"Branch of {parentName} since {own.FoundedOn:yyyy-MM-dd}, in {own.Locality} at {own.Venue}."
                    : $"Formerly the {own.Locality} branch of {parentName} ({own.Split!.FormerName}); independent since {own.Split.On:yyyy-MM-dd}, {(own.Split.Kind == SplitKind.Negotiated ? "by agreement" : $"over {parentName}'s objection")}.",
            };
            if (own.IsAffiliated)
            {
                lines.Add(BranchPolicy.AutonomyRule(own.Autonomy));
                lines.Add($"Local authority: our own members admit members, choose our leader, plan matchdays, and spend our ordinary cash. {parentName} sets our autonomy and allocates money.");
            }
            lines.AddRange(own.Requests.Select(request => $"{request.On:yyyy-MM-dd}: we asked to spend money allocated for {BranchPolicy.PurposeLabel(request.FromPurposeId)} on {BranchPolicy.PurposeLabel(request.ToPurposeId)} - {(request.Granted ? "granted" : "refused")}."));
            lines.AddRange(own.FailedIndependence.Select(attempt => $"{attempt.On:yyyy-MM-dd}: a proposal to break away was not backed by our members ({attempt.LocalSupport} of {attempt.LocalRequired} needed)."));
            var redesignations = new List<RedesignationOption>();
            var independence = new List<IndependenceOption>();
            if (own.IsAffiliated)
            {
                foreach (var fund in _world.RestrictedFunds.Where(item => item.IsOpen && item.HolderId == organizationId && item.Source == FundSource.Allocation && item.GrantorId == own.ParentId))
                    foreach (var purpose in BranchPolicy.Purposes.Where(item => item.Id != fund.PurposeId))
                        redesignations.Add(new RedesignationOption(fund.Id, purpose.Id,
                            $"Ask to spend the {fund.Balance:0.00} allocated for {BranchPolicy.PurposeLabel(fund.PurposeId)} on {purpose.Label}",
                            PreviewRedesignation(organizationId, fund.Id, purpose.Id)));
                independence.AddRange(Enum.GetValues<AllocationSettlement>().Select(settlement =>
                    new IndependenceOption(settlement, BranchPolicy.SettlementLabel(settlement), PreviewIndependence(organizationId, settlement))));
            }
            affiliation = new AffiliationView(own.ParentId, parentName, own.Status, own.Autonomy, lines, redesignations, independence);
        }

        return new BranchesView(seat, sites, branches, affiliation);
    }

    /// <summary>The organization's own books. Another organization's spending detail is never included, only balances it reports.</summary>
    public FinanceView ViewFinances(OrganizationId organizationId)
    {
        var organization = GetOrganization(organizationId);
        var key = organizationId.Value.ToString();
        var held = _world.RestrictedFunds.Where(fund => fund.HolderId == organizationId).OrderBy(fund => !fund.IsOpen).ThenBy(fund => fund.CreatedOn).ThenBy(fund => fund.Id.Value).ToList();
        string FundLabel(RestrictedFund fund) =>
            $"{(fund.Source == FundSource.Allocation ? $"Allocated by {OrganizationNameOf(fund.GrantorId!.Value)}" : "Members' donations")} for {BranchPolicy.PurposeLabel(fund.PurposeId)}";
        var funds = held.Select(fund => new FundView(fund.Id, FundLabel(fund), fund.Balance, fund.IsOpen,
            fund.Movements.Select(movement => $"{movement.On:yyyy-MM-dd} {MovementText(movement.Kind)} {movement.Amount:0.00}: {movement.Description}")
                .Concat(fund.Redesignations.Select(item => $"{item.On:yyyy-MM-dd} re-designated from {BranchPolicy.PurposeLabel(item.FromPurposeId)} to {BranchPolicy.PurposeLabel(item.ToPurposeId)}"))
                .ToList())).ToList();
        var granted = _world.RestrictedFunds.Where(fund => fund.GrantorId == organizationId && fund.IsOpen)
            .Select(fund => $"{OrganizationNameOf(fund.HolderId)} holds {fund.Balance:0.00} of our allocation for {BranchPolicy.PurposeLabel(fund.PurposeId)}.").ToList();

        var local = MatchGrant.LocalProjects(_world,organization);
        var expenses = BranchPolicy.Expenses.Where(e => !local || _world.ExpensePayments.Any(
            paid => paid.OrganizationId==organizationId && paid.ExpenseId==e.Id)).Select(expense =>
        {
            var paid = _world.ExpensePayments.FirstOrDefault(item => item.OrganizationId == organizationId && item.ExpenseId == expense.Id);
            var options = new List<PaymentOptionView> { new(null, "Pay from ordinary cash", ExpenseUnavailableReason(organizationId, expense.Id, null)) };
            options.AddRange(held.Where(fund => fund.IsOpen).Select(fund => new PaymentOptionView(fund.Id,
                $"Pay from: {FundLabel(fund)}{(fund.PurposeId == expense.PurposeId ? string.Empty : " (off purpose)")}",
                ExpenseUnavailableReason(organizationId, expense.Id, fund.Id))));
            return new ExpenseOptionView(expense.Id, expense.Label, expense.Cost, BranchPolicy.PurposeLabel(expense.PurposeId), expense.Summary,
                paid is null ? null : $"Paid {paid.PaidOn:yyyy-MM-dd} from {(paid.Source == PaymentSource.OrdinaryCash ? "ordinary cash" : paid.OffPurpose ? "a restricted fund, off purpose" : "a restricted fund")}.",
                options);
        }).ToList();
        var fundraisers = BranchPolicy.Purposes.Append(BranchPolicy.FoodDrive).Select(purpose => new FundraiserOptionView(purpose.Id, $"Collect donations for {purpose.Label}",
            FundraiserAmount(organization), FundraiserUnavailableReason(organizationId, purpose.Id))).ToList();

        var report = _world.Transactions.Where(item => item.Source == key || item.Destination == key)
            .GroupBy(item => item.Category)
            .Select(group => (Category: group.Key, Total: group.Sum(item => item.Amount), Count: group.Count()))
            .OrderBy(entry => entry.Total < 0).ThenByDescending(entry => Math.Abs(entry.Total)).ThenBy(entry => entry.Category, StringComparer.Ordinal)
            .Select(entry => $"{entry.Category}: {(entry.Total >= 0 ? "+" : "-")}{Math.Abs(entry.Total):0.00} ({entry.Count} entr{(entry.Count == 1 ? "y" : "ies")})")
            .ToList();
        var commitments = _world.RelationshipFacts
            .Where(fact => fact.Kind == RelationshipFactKind.Obligation && fact.IsOpen && fact.IsKnownTo(organizationId) && (fact.From == organizationId || fact.To == organizationId))
            .OrderBy(fact => fact.RecordedOn).ThenBy(fact => fact.Id.Value)
            .Select(fact => (fact.From == organizationId ? "We owe" : $"{OrganizationNameOf(fact.From)} owes us")
                + $" {fact.Amount:0.00}" + (fact.DueOn is { } due ? $", due {due:yyyy-MM-dd}" : string.Empty)
                + (fact.DefaultedOn is { } missed ? $" (missed on {missed:yyyy-MM-dd})" : string.Empty) + $": {fact.Description}")
            .ToList();
        var treasurer = Treasurer(organization);
        var scope = (treasurer is { } keeper ? $"{Name(keeper)} keeps the accounts, so findings can be established." : "No member keeps accounts (finance skill): a review can only indicate irregularities, not establish them.")
            + " A review covers restricted money we hold and allocations to our affiliated branches.";
        var reviews = _world.FinancialReviews.Where(item => item.ReviewerId == organizationId).OrderByDescending(item => item.On)
            .Select(item => $"{item.On:yyyy-MM-dd}: {HistoryTextFor(item.HistoryId, organizationId)}").ToList();
        return new FinanceView(organization.Cash, held.Where(fund => fund.IsOpen).Sum(fund => fund.Balance), funds, granted, expenses, fundraisers, report,
            commitments, scope, ReviewUnavailableReason(organizationId), reviews) { TreasurerId = treasurer };
    }

    private static string MovementText(FundMovementKind kind) => kind switch
    {
        FundMovementKind.Credit => "in",
        FundMovementKind.PurposeSpend => "spent",
        FundMovementKind.OffPurposeSpend => "spent off purpose",
        FundMovementKind.Returned => "returned",
        _ => "released"
    };
}
