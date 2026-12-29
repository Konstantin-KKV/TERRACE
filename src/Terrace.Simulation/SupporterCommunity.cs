using Terrace.Core;

namespace Terrace.Simulation;

public sealed record CommunityEventTemplate(CommunityEventKind Kind, string Name, CharacterSkill Skill, int LeadDays,
    int Participants, decimal Cost, string ImpactLabel, string CollectibleName, string Description)
{
    public DataProvenance Provenance { get; init; } = DataProvenance.Fictional;
}

public static class CommunityEventCatalog
{
    public const string FundingPurpose = DepotPantry.Purpose;
    public const string SchoolCourt = "school five-a-side pitch";
    public const string LedgerCategory = "Community event";
    public const int MaximumPlanningDays = 30;
    public const int OpenPreparation = NationalInstitutionalProfile.OpenPreparation;

    public static int OpenReadingDays(NationalInstitutionalProfile? paper) =>
        Find(CommunityEventKind.Culture).LeadDays + OpenPreparation + (paper?.ReadingExtension() ?? 0);

    public static IReadOnlyList<CommunityEventTemplate> Events { get; } = new[]
    {
        new CommunityEventTemplate(CommunityEventKind.Culture, "Stand story evening", CharacterSkill.CulturalWork, NationalInstitutionalProfile.LocalReadingDays, 2, FleetbogenPress.StoryCost,
            "stories archived", "Stand story programme", "Members share and document stories for a local audience."),
        new CommunityEventTemplate(CommunityEventKind.Charity, "Rail depot food drive", CharacterSkill.CommunityWork, 3, 3, 2 * DepotPantry.Cost,
            "food parcels distributed", "Food drive thank-you card", "Members sort and distribute donated food through a fictional neighbourhood group."),
        new CommunityEventTemplate(CommunityEventKind.Tournament, "Supporters' five-a-side cup", CharacterSkill.Strategy, 4, 4, 65m,
            "team performance", "Five-a-side tournament badge", "Supporter sides play a small friendly football tournament.")
    };

    public static CommunityEventTemplate Find(CommunityEventKind kind) =>
        Events.SingleOrDefault(item => item.Kind == kind) ?? throw new ArgumentOutOfRangeException(nameof(kind));
}

public sealed record CommunityFundingOption(RestrictedFundId? FundId, string Label, string? UnavailableReason);
public sealed record CommunityEventPreview(CommunityEventTemplate Template, DateOnly Date, string Venue, decimal Cost, int Required,
    int ExpectedParticipants, int EstimatedImpact, IReadOnlyList<CommunityFundingOption> Funding)
{
    public StoryLineage? Lineage { get; init; }
    public ProgrammeReturn? Voices { get; init; }
    public int PassingBonus { get; init; }
    public int RotationBonus { get; init; }
    public GateCollection? Collection { get; init; }
    public bool SortingBoots { get; init; }
    public int PairsLent { get; init; }
    public int? ExpectedPlace { get; init; }
    public int StoriesFromInterviews { get; init; }
    public int ParcelsFromList { get; init; }
    public OralEdition? Edition { get; init; }
}
public sealed record CommunityVisit(DateOnly Date, string Name, string Venue, string Locality);
// These categories are projections of dated records. Changing a personal tier does not
// change any result, the organization's standing or a participant's reputation.
public enum AchievementField { OralHistory, Football, MutualAid, CommunityCup, StandArt }
public sealed record RankingCandidate(string Id, string Name, string Evidence, PlayerTier SimulationTier, PlayerTier? PlayerTier,
    AchievementField Field)
{
    public EventId? Report { get; init; }
    public SeasonId? Season { get; init; }
    public ClubId? Club { get; init; }
    public CommunityEvent? Activity { get; init; }
}

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<CommunityEvent> CommunityEventsOf(OrganizationId organizationId)
    {
        GetOrganization(organizationId);
        return _world.CommunityEvents.Where(item => item.OrganizationId == organizationId).ToList();
    }

    public IReadOnlyList<SupporterCollectible> CollectiblesOf(OrganizationId organizationId)
    {
        GetOrganization(organizationId);
        return _world.Collectibles.Where(item => item.OwnerId == organizationId).ToList();
    }

    public int CommunityStanding(OrganizationId organizationId) => Math.Min(100, CommunityEventsOf(organizationId)
        .Where(item => item.Kind != CommunityEventKind.Tournament && item.Outcome?.Result == CommunityEventResult.Completed)
        .Sum(item => item.Outcome!.Impact));

    public CommunityEventPreview PreviewCommunityEvent(OrganizationId organizationId, CommunityEventKind kind,
        CommunityEventScale scale, DateOnly date)
    {
        var organization = GetOrganization(organizationId);
        var template = CommunityEventCatalog.Find(kind);
        if (!Enum.IsDefined(scale)) throw new ArgumentOutOfRangeException(nameof(scale));
        var (leadDays, _, cost) = CommunityTerms(template, scale, organization.Id, date);
        var reason = CommunityScheduleReason(organization, kind, date, leadDays);
        if (kind==CommunityEventKind.Charity && _world.FoodCalls.FindLast(c=>c.Owner==organizationId) is { Answer:null })
            reason="Close the food drive pledge first.";
        var funding = new List<CommunityFundingOption>
        {
            new(null, "Ordinary cash", reason ?? (cost > organization.Cash ? $"This event needs {cost:0.00} units of ordinary cash." : null))
        };
        funding.AddRange(_world.RestrictedFunds.Where(fund => fund.HolderId == organization.Id && fund.IsOpen
                && (fund.PurposeId == CommunityEventCatalog.FundingPurpose ||
                    kind==CommunityEventKind.Charity && fund.Source==FundSource.Fundraising && fund.PurposeId==DepotPantry.Appeal))
            .Select(fund => new CommunityFundingOption(fund.Id, fund.PurposeId==DepotPantry.Appeal
                    ? $"Food drives only ({fund.Balance:0.00} units)" : $"Restricted community fund ({fund.Balance:0.00} units)",
                reason ?? (fund.Balance < cost ? $"This event needs {cost:0.00} units in the fund." : null))));
        return CommunityPreviewFor(organization, template, scale, date, funding);
    }

    /// <summary>The preview figures shared by the player command and the NPC policy; draws no identifier.</summary>
    private CommunityEventPreview CommunityPreviewFor(Organization organization, CommunityEventTemplate template,
        CommunityEventScale scale, DateOnly date, IReadOnlyList<CommunityFundingOption> funding)
    {
        var (_, required, cost) = CommunityTerms(template, scale, organization.Id, date);
        var (roster, room) = CommunityVenueRoster(organization, template.Kind, date, scale, _world.CurrentDate, out _);
        var venue = template.Kind==CommunityEventKind.Tournament &&
            (NeighbourhoodVoices.Subject(_world,organization.Id)?.LocalEdition==OralEdition.BootSizes ||
             organization.Id==EditorialRegister.Group(1401) && _world.CircuitOrigin?.Key==LeagueCalendar.Carmel)
            ? CommunityEventCatalog.SchoolCourt
            : room?.Place ?? organization.Seat ?? $"{LocalityOf(organization)} supporters' hall";
        var lineage = StoryLink(organization.Id, template.Kind, date, roster, required);
        var impact = ImpactOf(template, scale, roster, required, lineage).Impact;
        var interviews=roster.Count<required ? default : InterviewContribution(organization.Id,template.Kind,date,roster);
        if (roster.Count >= required)
            impact += CommunityRoomStoryBonus(room) + FleetbogenPress.Interviews(_world,organization.Id,roster,
                FleetbogenPress.Terms(_world,organization.Id,template.Kind,scale,_world.CurrentDate,date))
                + interviews.Amount;
        var collection=roster.Count<required ? null :
            GateCollection.For(_world,organization.Id,template.Kind,scale,_world.CurrentDate,date,roster);
        impact+=collection?.Parcels ?? 0;
        return new CommunityEventPreview(template, date, venue, cost, required, roster.Count, impact, funding)
            {
                Collection=collection,
                Lineage=lineage,
                Voices=roster.Count>=required ? ProgrammeVoices(organization,template.Kind,roster) : null,
                PassingBonus=template.Kind==CommunityEventKind.Tournament &&
                    interviews.Edition is OralEdition.CoEdited or OralEdition.Parallel ? interviews.Amount : 0,
                RotationBonus=interviews.Edition==OralEdition.RotationCard ? interviews.Amount : 0,
                SortingBoots=template.Kind==CommunityEventKind.Charity && roster.Count>=required &&
                    _world.Career?.OralHistory?.Exists(p=>p.CanSort(_world,organization.Id,date,roster))==true,
                PairsLent=interviews.Edition==OralEdition.BootSizes ? interviews.Amount : 0,
                ExpectedPlace=template.Kind==CommunityEventKind.Tournament && roster.Count>=required ? CupPlace(impact) : null,
                StoriesFromInterviews=template.Kind==CommunityEventKind.Culture ? interviews.Amount : 0,
                ParcelsFromList=template.Kind==CommunityEventKind.Charity ? interviews.Amount : 0,
                Edition=interviews.Edition
            };
    }

    public const int FitOutStoryBonus = 2;

    private static int CommunityRoomStoryBonus(HeadquartersCapacity? room) =>
        room?.Premises == HeadquartersPremisesKind.RentedRoom
            ? HeadquartersCatalog.CultureStoryBonus + (room.ImprovementBonus > 0 ? FitOutStoryBonus : 0)
            : 0;

    private (IReadOnlyList<CharacterId> Roster, HeadquartersCapacity? Room) CommunityVenueRoster(
        Organization organization, CommunityEventKind kind, DateOnly date, CommunityEventScale scale, DateOnly booked,
        out PrintLesson? pair)
    {
        pair = null;
        var roster = MatchdayRoster(organization);
        var terms=FleetbogenPress.Terms(_world,organization.Id,kind,scale,booked,date);
        if (terms==IndexStyle.BackPage)
            roster=roster.Where(id=>FleetbogenPress.Volunteers(_world,organization.Id,id,terms,date)).ToArray();
        var room = HeadquartersCatalog.IsIndoor(kind) && _world.HeadquartersDecisions.Any(item =>
            item.OrganizationId == organization.Id && item.EffectiveOn <= date) ? IndoorEventCapacity(organization.Id,date) : null;
        if (room!=null) roster=roster.Take(room.Capacity).ToArray();
        if (kind==CommunityEventKind.Culture && _world.PrintStay is { } stay && stay.Host==organization.Id)
            roster=PrintRoster(stay,roster,room?.Capacity ?? int.MaxValue,date,scale,booked,out pair);
        return (roster,room);
    }

    public NationalInstitutionalProfile? ReadingAuthority(OrganizationId owner)
    {
        if (_world.CivicLife.Count==0 || _world.CountryOf(GetOrganization(owner).ClubId) is not {} country) return null;
        return _world.CivicOn(country.Id,_world.CurrentDate) is { Change:not PublicChange.Opening } notice ? notice : null;
    }

    public int CommunityLeadDays(OrganizationId owner,CommunityEventKind kind,CommunityEventScale scale)
    {
        if (kind==CommunityEventKind.Culture && scale==CommunityEventScale.Open)
            return CommunityEventCatalog.OpenReadingDays(ReadingAuthority(owner));
        return CommunityTerms(CommunityEventCatalog.Find(kind),scale).LeadDays;
    }

    private (int LeadDays, int Required, decimal Cost) CommunityTerms(CommunityEventTemplate template,
        CommunityEventScale scale, OrganizationId owner, DateOnly date)
    {
        var terms=CommunityTerms(template,scale);
        terms.LeadDays=CommunityLeadDays(owner,template.Kind,scale);
        var edition=FleetbogenPress.Terms(_world,owner,template.Kind,scale,_world.CurrentDate,date);
        if (edition==IndexStyle.Hall) terms.Cost=FleetbogenPress.MeetingPrice(edition);
        return terms;
    }

    private static (int LeadDays, int Required, decimal Cost) CommunityTerms(CommunityEventTemplate template, CommunityEventScale scale) =>
        scale == CommunityEventScale.Open ? (template.LeadDays + CommunityEventCatalog.OpenPreparation, template.Participants + 2, template.Cost * 1.5m)
            : (template.LeadDays, template.Participants, template.Cost);

    // A diary suggestion only. The caller must preview the date again with
    // the same fund before a payment can be made. Prefer a later day on ties.
    public DateOnly? AlternativeCommunityDate(OrganizationId owner, CommunityEventKind kind,
        CommunityEventScale scale, DateOnly requested)
    {
        if (!IsPlayerControlled(owner)) return null;
        if (!Enum.IsDefined(scale)) throw new ArgumentOutOfRangeException(nameof(scale));
        var organization = GetOrganization(owner);
        var lead = CommunityLeadDays(owner,kind,scale);
        if (CommunityCalendarReason(organization,kind,requested,lead)==null ||
            _world.CommunityEvents.Any(e=>e.OrganizationId==owner && e.Kind==kind && e.Outcome==null)) return null;
        var last = Math.Min(CommunityEventCatalog.MaximumPlanningDays,DateOnly.MaxValue.DayNumber-_world.CurrentDate.DayNumber);
        if (last<lead) return null;
        var wanted = requested.DayNumber-_world.CurrentDate.DayNumber;
        foreach (var days in Enumerable.Range(lead,last-lead+1).OrderBy(n=>Math.Abs(n-wanted)).ThenByDescending(n=>n))
        {
            var day = _world.CurrentDate.AddDays(days);
            if (CommunityCalendarReason(organization,kind,day,lead)==null) return day;
        }
        return null;
    }

    private string? CommunityScheduleReason(Organization organization, CommunityEventKind kind, DateOnly date, int leadDays) =>
        !IsPlayerControlled(organization.Id) ? OnlySelected : CommunityCalendarReason(organization, kind, date, leadDays);

    /// <summary>Lead time, planning window, fixture and pending-event rules, shared by the player command and the NPC policy.</summary>
    private string? CommunityCalendarReason(Organization organization, CommunityEventKind kind, DateOnly date, int leadDays)
    {
        if (kind==CommunityEventKind.Tournament && _world.CupHold(organization.Id)!=null)
            return CupRuling.CalendarReason;
        var days = date.DayNumber - _world.CurrentDate.DayNumber;
        if (days < leadDays || days > CommunityEventCatalog.MaximumPlanningDays)
            return $"Schedule it {leadDays} to {CommunityEventCatalog.MaximumPlanningDays} days ahead.";
        if (_world.Fixtures.Any(fixture => fixture.Date == date && (fixture.HomeClubId == organization.ClubId || fixture.AwayClubId == organization.ClubId)))
            return "The club has a fixture that day.";
        if (_world.ArchiveVisits.Any(v=>v.Room==organization.Id && v.Answer?.Payment!=null && v.Window(date)))
            return "The reading room delegation is away.";
        if (_world.CommunityEvents.Any(item => item.OrganizationId == organization.Id && (item.EventDate == date
                || (item.Kind == kind && item.Outcome is null))))
            return "There is already an event on that date or a pending event of this kind.";
        return null;
    }

    public CommunityEvent ScheduleCommunityEvent(OrganizationId organizationId, CommunityEventKind kind,
        CommunityEventScale scale, DateOnly date, RestrictedFundId? fundId)
    {
        var organization = GetOrganization(organizationId);
        var preview = PreviewCommunityEvent(organizationId, kind, scale, date);
        var payment = preview.Funding.SingleOrDefault(option => option.FundId == fundId);
        if (payment is null) throw new InvalidOperationException("The selected fund is unavailable for community events.");
        if (payment.UnavailableReason is { } reason) throw new InvalidOperationException(reason);
        return WriteCommunityEvent(organization, scale, preview, payment, fundId);
    }

    /// <summary>
    /// The single writer of a scheduled community event: ledger receipt, internal record, payment and event, in that identifier
    /// order. The caller has already validated the preview and payment. <paramref name="context"/> is appended to the record's
    /// related identifiers (empty for the player command, so its records are unchanged).
    /// </summary>
    private CommunityEvent WriteCommunityEvent(Organization organization, CommunityEventScale scale, CommunityEventPreview preview,
        CommunityFundingOption payment, RestrictedFundId? fundId, Guid[]? context = null, string? proposal = null)
    {
        var organizationId = organization.Id;
        var kind = preview.Template.Kind;
        var date = preview.Date;
        var id = new CommunityEventId(_world.NextDeterministicGuid());
        var transactionId = _world.NextDeterministicGuid();
        _world.Transactions.Add(new FinancialTransaction(transactionId, _world.CurrentDate, -preview.Cost, organizationId.Value.ToString(),
            preview.Template.Name, CommunityEventCatalog.LedgerCategory));
        var record = RecordInternal(organization, "CommunityEventScheduled",
            $"{organization.Name} scheduled {preview.Template.Name} for {date:yyyy-MM-dd} at {preview.Venue}. "
            + $"{preview.Cost:0.00} units paid from {payment.Label.ToLowerInvariant()}."
            + (proposal is null ? "" : $" {proposal}"),
            null, new[] { id.Value, organizationId.Value, transactionId }.Concat(context ?? []).ToArray());
        if (fundId is { } restricted)
        {
            var fund = _world.RestrictedFunds.Single(item => item.Id == restricted);
            var paid = fund with
            {
                Movements = fund.Movements.Append(new FundMovement(_world.CurrentDate, FundMovementKind.PurposeSpend,
                    preview.Cost, preview.Template.Name, transactionId, record.Id)
                    { FundingPurposeId=fund.PurposeId==DepotPantry.Appeal ? DepotPantry.Appeal : null }).ToList()
            };
            ReplaceFund(fund, paid.Balance == 0 ? paid with { ClosedOn = _world.CurrentDate } : paid);
        }
        else
            _world.Organizations[organizationId] = organization with { Cash = organization.Cash - preview.Cost };

        var scheduled = new CommunityEvent(id, organizationId, kind, scale, preview.Template.Name, LocalityOf(organization),
            preview.Venue, _world.CurrentDate, date, preview.Required, preview.Cost, fundId, transactionId, record.Id);
        _world.CommunityEvents.Add(scheduled);
        if(preview.Voices is { } voices) _world.History.Add(voices.Entry(scheduled,false));
        return scheduled;
    }

    private StoryLineage? StoryLink(OrganizationId group, CommunityEventKind kind, DateOnly day,
        IReadOnlyList<CharacterId> participants, int required)
    {
        if (kind != CommunityEventKind.Culture || participants.Count < required) return null;
        CommunityEvent? last = null;
        bool founded = false;
        foreach (var e in _world.CommunityEvents)
        {
            if (e.OrganizationId != group || e.Kind != kind || e.EventDate >= day ||
                e.Outcome is not { Result: CommunityEventResult.Completed } result) continue;
            founded |= result.TraditionHistoryId.HasValue;
            if (last == null || e.EventDate > last.EventDate) last = e;
        }
        return founded ? StoryLineage.From(_world,last!,day,participants) : null;
    }

    private bool HasCommunityTradition(OrganizationId organizationId, CommunityEventKind kind) =>
        _world.CommunityEvents.Any(item => item.OrganizationId == organizationId && item.Kind == kind
            && item.Outcome?.TraditionHistoryId is not null);

    /// <summary>
    /// Whether the next completed event of this kind becomes a tradition: only culture events, on the second completion.
    /// Outcomes are recorded after this check, so an event being resolved is not counted among the earlier completions.
    /// </summary>
    private bool CompletionEstablishesTradition(OrganizationId organizationId, CommunityEventKind kind) =>
        kind == CommunityEventKind.Culture
        && _world.CommunityEvents.Count(previous => previous.OrganizationId == organizationId && previous.Kind == kind
            && previous.Outcome?.Result == CommunityEventResult.Completed) == 1;

    private static int CupPlace(int performance) => 1 + new[] { 5, 8, 11 }.Count(rival => rival >= performance);

    private (int Impact, int? TournamentPlace) ImpactOf(CommunityEventTemplate template, CommunityEventScale scale,
        IReadOnlyList<CharacterId> roster, int required, StoryLineage? lineage)
    {
        if (roster.Count < required) return (0, null);
        var skilled = roster.Count(id => GetCharacter(id).Skills.Contains(template.Skill));
        var scaleBonus = scale == CommunityEventScale.Open ? 4 : 0;
        if (template.Kind == CommunityEventKind.Tournament)
        {
            var performance = roster.Count + skilled * 2 + scaleBonus;
            var position = CupPlace(performance);
            return (performance, position);
        }
        if (template.Kind == CommunityEventKind.Charity)
            return (roster.Count * 4 + skilled * 2 + scaleBonus, null);
        return (roster.Count + skilled * 2 + scaleBonus + (lineage?.Stories ?? 0), null);
    }

    private void ResolveCommunityEvents(DateOnly date)
    {
        for (var index = 0; index < _world.CommunityEvents.Count; index++)
        {
            var item = _world.CommunityEvents[index];
            if (item.EventDate != date || item.Outcome is not null) continue;
            var organization = GetOrganization(item.OrganizationId);
            PrintLesson? pair = null;
            var (roster, room) = _world.NorthRoom?.Nights.Contains(item.Id) == true
                ? (ReadingRoster(organization), (HeadquartersCapacity?)null)
                : CommunityVenueRoster(organization, item.Kind, date, item.Scale, item.ScheduledOn, out pair);
            if (DebateEventRoster(item) is { } teams) roster=teams;
            if (room is not null) item = item with { Venue = room.Place };
            var template = CommunityEventCatalog.Find(item.Kind);
            var result = roster.Count >= item.RequiredParticipants ? CommunityEventResult.Completed : CommunityEventResult.Understaffed;
            var lineage = StoryLink(organization.Id, item.Kind, date, roster, item.RequiredParticipants);
            var (impact, place) = ImpactOf(template, item.Scale, roster, item.RequiredParticipants, lineage);
            if (result == CommunityEventResult.Completed)
                impact += CommunityRoomStoryBonus(room) + FleetbogenPress.Interviews(_world,organization.Id,roster,
                    FleetbogenPress.Terms(_world,organization.Id,item.Kind,item.Scale,item.ScheduledOn,date))
                    + InterviewContribution(organization.Id,item.Kind,date,roster).Amount;
            var collection=result==CommunityEventResult.Completed
                ? GateCollection.For(_world,organization.Id,item.Kind,item.Scale,item.ScheduledOn,date,roster) : null;
            impact+=collection?.Parcels ?? 0;
            if (item.Team is {} crew && result==CommunityEventResult.Completed)
                impact+=crew.Extra(roster)+(crew.Recording?.AddedStories(crew,roster) ?? 0);
            if (place.HasValue) place=CupPlace(impact);
            var description = result == CommunityEventResult.Understaffed
                ? $"{item.Name} at {item.Venue} was understaffed. {roster.Count} of {item.RequiredParticipants} participants arrived."
                : $"{item.Name} at {item.Venue} had {roster.Count} participants. Result: {impact} {template.ImpactLabel}."
                    + (place is { } position ? $" Finished place {position} out of four sides." : string.Empty);
            Guid[] references = lineage == null ? [item.Id.Value, organization.Id.Value] :
                [item.Id.Value, organization.Id.Value, lineage.Previous.Value];
            var history = AddHistory(date, "CommunityEventResolved", $"{organization.Name}: {description}", references);
            AddMemories(roster, history, description, result == CommunityEventResult.Completed ? 4 : 2, true);

            CollectibleId? collectibleId = null;
            if (result == CommunityEventResult.Completed)
            {
                var artifact = new CollectibleId(_world.NextDeterministicGuid());
                var note = $"{template.CollectibleName}, from {item.Name} in {item.Locality} on {date:yyyy-MM-dd}. {impact} {template.ImpactLabel}."
                    + (place is { } rank ? $" Tournament place {rank} of four." : string.Empty);
                var collected = AddHistory(date, "CommunityCollectibleAcquired", $"{organization.Name} archived {note}",
                    item.Id.Value, organization.Id.Value, artifact.Value, history.Id.Value);
                _world.Collectibles.Add(new SupporterCollectible(artifact, organization.Id, item.Id, date, template.CollectibleName, note, collected.Id));
                collectibleId = artifact;
            }

            EventId? traditionId = null;
            if (result == CommunityEventResult.Completed && CompletionEstablishesTradition(organization.Id, item.Kind))
            {
                var tradition = AddHistory(date, "CommunityTraditionEstablished",
                    $"{item.Name} became a tradition of {organization.Name}. Repeat gatherings can archive three more stories.",
                    organization.Id.Value, item.Id.Value, history.Id.Value);
                traditionId = tradition.Id;
            }

            _world.CommunityEvents[index] = item with
            {
                Outcome = new CommunityEventOutcome(date, result, roster.ToArray(), impact, place, history.Id, collectibleId, traditionId)
                    { Lineage = lineage }
            };
            if (_world.VolunteerEvenings.Count > 0) AnswerVolunteer(_world.CommunityEvents[index]);
            if (item.Team!=null) _world.History.AddRange(item.Team.Reports(_world.CommunityEvents[index]));
            if (item.Team?.Jobs.FirstOrDefault(j=>j.CameraOnly!=null) is {} photographer &&
                photographer.KeptByBoth(_world.CommunityEvents[index]) &&
                !_world.CommunityEvents.Any(prior=>prior.Id!=item.Id && prior.OrganizationId==organization.Id &&
                    prior.Team?.Lead==item.Team.Lead && prior.Team.Jobs.Any(j=>j.Worker==photographer.Worker &&
                        j.CameraOnly==photographer.CameraOnly && j.KeptByBoth(prior))))
                RecognizeCorrespondent(photographer.Worker,item.Team.Lead,2,0);
            if (item.Team!=null)
                foreach (var member in item.Team.Jobs)
                    if (member.FollowUp is {} follow && follow.WorkedTogether(_world.CommunityEvents[index],member.Worker))
                        RecognizeCorrespondent(member.Worker,item.Team.Lead,follow.Split ? 1 : 2,0);
            if (item.Team?.Recording is { Payment:not null } recording)
                _world.History.Add(recording.Paper(_world.CommunityEvents[index],true));
            ResolveReadingVisit(_world.CommunityEvents[index]);
            ResolveGuestShow(_world.CommunityEvents[index]);
            ResolveAnniversaryEdition(_world.CommunityEvents[index]);
            if(collection!=null) _world.History.Add(collection.Paper(_world.CommunityEvents[index]));
            if (result==CommunityEventResult.Completed && _world.Career?.OralHistory is { } pages)
                foreach(var leaf in pages.Where(p=>p.Group==item.OrganizationId && (OralLeaf.Local(p.Edition) || p.Bilingual(_world)) &&
                    date>p.Day && date.DayNumber-p.Day.DayNumber<=p.Lifetime()))
                    foreach(var receipt in leaf.UseReceipts(_world))
                        if(receipt.RelatedEntityIds.ElementAt(1)==item.Id.Value) _world.History.Add(receipt);
            if (pair != null && result == CommunityEventResult.Completed) CreditPrintLesson(pair,_world.CommunityEvents[index]);
            TeachCommunityHost(organization, _world.CommunityEvents[index], template.Skill);
            ResolveProgrammeReturn(_world.CommunityEvents[index]);
            OfferArchiveCustody(_world.CommunityEvents[index]);
            if (result == CommunityEventResult.Completed)
            {
                OfferGroupService(item.OrganizationId);
                if (item.Kind == CommunityEventKind.Culture) OfferHandover(item.OrganizationId,history.Id);
            }
            if (traditionId is { } source) OfferTraditionProject(_world.CommunityEvents[index],source);
        }
    }

    public IReadOnlyList<CommunityVisit> CommunityVisits(OrganizationId organizationId, CharacterId? participant) => _world.CommunityEvents
        .Where(item => item.Outcome?.Result == CommunityEventResult.Completed
            && (participant is { } supporter ? item.Outcome.Participants.Contains(supporter) : item.OrganizationId == organizationId))
        .OrderBy(item => item.EventDate).ThenBy(item => item.Id.Value)
        .Select(item => new CommunityVisit(item.EventDate, item.Name, item.Venue, item.Locality)).ToList();

    public IReadOnlyList<RankingCandidate> PlayerRankingsOf(OrganizationId ownerId, PlayerRankingKind kind)
    {
        GetOrganization(ownerId);
        var authored = _world.PlayerTierEntries.Where(entry => entry.OwnerId == ownerId && entry.Kind == kind).ToDictionary(entry => entry.TargetId);
        var candidates = kind switch
        {
            PlayerRankingKind.TerraceAchievements => TerraceCandidates(ownerId),
            PlayerRankingKind.FootballSeasons => FootballCandidates(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return candidates.Select(item => authored.TryGetValue(item.Id, out var saved) ? item with { PlayerTier = saved.Tier } : item).ToList();
    }

    private IEnumerable<RankingCandidate> TerraceCandidates(OrganizationId ownerId)
    {
        foreach (var item in CommunityEventsOf(ownerId).Where(item => item.Outcome?.Result == CommunityEventResult.Completed))
        {
            var outcome = item.Outcome!;
            var tier = outcome.TournamentPlace is { } place ? place switch
            {
                1 => PlayerTier.S, 2 => PlayerTier.A, 3 => PlayerTier.B, _ => PlayerTier.C
            } : outcome.Impact >= 18 ? PlayerTier.A : PlayerTier.B;
            yield return new RankingCandidate($"event:{item.Id.Value:D}", $"{item.Name} ({item.EventDate:yyyy-MM-dd})",
                outcome.TournamentPlace is { } position ? $"Place {position} out of four" : $"{outcome.Impact} {CommunityEventCatalog.Find(item.Kind).ImpactLabel}",
                tier, null, item.Kind switch
                {
                    CommunityEventKind.Culture => AchievementField.OralHistory,
                    CommunityEventKind.Charity => AchievementField.MutualAid,
                    CommunityEventKind.Tournament => AchievementField.CommunityCup,
                    _ => throw new ArgumentOutOfRangeException(nameof(item.Kind))
                }) { Report = outcome.HistoryId, Activity = item };
        }
        foreach (var banner in BannersOf(ownerId).Where(item => item.Appearances.Count > 0))
            yield return new RankingCandidate($"banner:{banner.Id.Value:D}", banner.Name,
                $"{banner.Appearances.Count} appearance(s), {banner.NotableAppearances} notable", banner.NotableAppearances >= 2 ? PlayerTier.A : PlayerTier.B,
                null, AchievementField.StandArt) { Report = banner.Appearances.MaxBy(a => a.Date)!.HistoryId };
        foreach (var display in _world.Choreographies.Where(item => item.Involves(ownerId) && item.Outcome?.Quality is not null))
        {
            var quality = display.Outcome!.Quality!.Value;
            yield return new RankingCandidate($"display:{display.Id.Value:D}", display.LayoutLabel, $"Performance quality {quality}/100",
                quality >= 80 ? PlayerTier.A : quality >= 50 ? PlayerTier.B : PlayerTier.C,
                null, AchievementField.StandArt) { Report = display.Outcome.HistoryId };
        }
    }

    private IEnumerable<RankingCandidate> FootballCandidates()
    {
        foreach (var season in _world.Seasons)
        {
            foreach (var standing in SeasonStatus(season.Id).Standings.Where(row => row.Played > 0))
            {
                var tier = standing.Position switch
                {
                    1 when season.IsComplete => PlayerTier.S,
                    1 => PlayerTier.A,
                    2 => PlayerTier.B,
                    3 => PlayerTier.C,
                    _ => PlayerTier.D
                };
                yield return new RankingCandidate($"season:{season.Id.Value:D}:{standing.ClubId.Value:D}",
                    $"{ClubName(standing.ClubId)} | {season.DisplayName}",
                    $"{(season.IsComplete ? "Final" : "Provisional")} position {standing.Position}, {standing.Points} points from {standing.Played} matches", tier, null,
                    AchievementField.Football) { Season = season.Id, Club = standing.ClubId };
            }
        }
    }

    public void SetPlayerTier(OrganizationId ownerId, PlayerRankingKind kind, string targetId, PlayerTier? tier)
    {
        if (!IsPlayerControlled(ownerId)) throw new InvalidOperationException(OnlySelected);
        if (tier is { } assigned && !Enum.IsDefined(assigned)) throw new ArgumentOutOfRangeException(nameof(tier));
        if (PlayerRankingsOf(ownerId, kind).All(item => item.Id != targetId))
            throw new InvalidOperationException("The selected entry has no eligible campaign record.");
        var index = _world.PlayerTierEntries.FindIndex(item => item.OwnerId == ownerId && item.Kind == kind && item.TargetId == targetId);
        if (tier is null)
        {
            if (index >= 0) _world.PlayerTierEntries.RemoveAt(index);
            return;
        }
        if (index >= 0 && _world.PlayerTierEntries[index].Tier == tier) return;
        var entry = new PlayerTierEntry(ownerId, kind, targetId, tier.Value, _world.CurrentDate);
        if (index < 0) _world.PlayerTierEntries.Add(entry);
        else _world.PlayerTierEntries[index] = entry;
    }
}
