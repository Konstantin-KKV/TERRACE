using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private OptionButton _communityKind = null!;
    private OptionButton _communityScale = null!;
    private SpinBox _communityDays = null!;
    private OptionButton _communityFunding = null!;
    private Button _scheduleCommunity = null!;
    private Label _communityQuote = null!;
    private ItemList _communityArchive = null!;
    private Button _communityArtifact = null!;
    private CommunityEventId? _communityEventSelection;
    private ItemList _collectibleArchive = null!;
    private Label _collectibleDescription = null!;
    private Control _collectionSection = null!;
    private OptionButton _rankingKind = null!;
    private ItemList _rankingList = null!;
    private OptionButton _rankingTier = null!;
    private Label _rankingEvidence = null!;
    private Button _applyTier = null!;
    private string _rankingTarget = string.Empty;

    private void BuildCommunitySections(VBoxContainer right)
    {
        var calendar = AddSection(right, CommunityUi("calendar"));
        var controls = new HFlowContainer();
        calendar.AddChild(controls);
        _communityKind = CultureEnum<CommunityEventKind>(controls, "Event", kind => CommunityEventCatalog.Find(kind).Name);
        _communityScale = CultureEnum<CommunityEventScale>(controls, "Scale", scale => scale == CommunityEventScale.Local ? "Local" : "Open to the wider stand");
        _communityDays = CultureNumber(controls, "Days ahead", 1, CommunityEventCatalog.MaximumPlanningDays, 4, ShowCommunityPreview);
        _communityFunding = CultureSelect(controls, "Pay from");
        _communityKind.ItemSelected += _ => ShowCommunityPreview();
        _communityScale.ItemSelected += _ => ShowCommunityPreview();
        _communityFunding.ItemSelected += _ => ShowCommunityPreview();
        _communityQuote = CultureLabel(calendar);
        _scheduleCommunity = AddButton(calendar, "Schedule community event", ScheduleCommunity);
        _scheduleCommunity.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _communityArchive = NewList(100);
        _communityArchive.Name = "community-event-archive";
        _communityArchive.ItemSelected += index => ShowCommunityArchiveEntry((int)index);
        calendar.AddChild(_communityArchive);
        _communityArtifact = RoomLink(calendar, CommunityUi("open-artifact"), OpenCommunityArtifact);
        _communityArtifact.Name = "community-event-artifact";

        var collection = AddSection(right, CommunityUi("collection"));
        _collectionSection = (Control)collection.GetParent();
        _collectibleArchive = NewList(78);
        _collectibleArchive.Name = "community-collectibles";
        _collectibleArchive.ItemSelected += index => ShowCollectible((int)index);
        collection.AddChild(_collectibleArchive);
        _collectibleDescription = CultureLabel(collection);
        _collectibleDescription.Name = "community-collectible-source";

        var ranks = AddSection(right, "Player tier lists");
        _rankingKind = CultureEnum<PlayerRankingKind>(ranks, "List", kind => kind == PlayerRankingKind.TerraceAchievements ? "Terrace achievements" : "Football seasons");
        _rankingList = NewList(98);
        _rankingList.ItemSelected += index =>
        {
            _rankingTarget = _rankingList.GetItemMetadata((int)index).AsString();
            ShowRankingEntry();
        };
        _rankingKind.ItemSelected += _ =>
        {
            _rankingTarget = string.Empty;
            RefreshRankings();
        };
        ranks.AddChild(_rankingList);
        _rankingEvidence = CultureLabel(ranks);
        var rankControls = new HFlowContainer();
        ranks.AddChild(rankControls);
        _rankingTier = CultureSelect(rankControls, "My tier");
        Fill(_rankingTier, new[] { ("Unranked", string.Empty) }.Concat(Enum.GetValues<PlayerTier>().Select(tier => (tier.ToString(), tier.ToString()))), string.Empty);
        _rankingTier.ItemSelected += _ => _applyTier.Disabled = string.IsNullOrEmpty(_rankingTarget);
        _applyTier = AddButton(rankControls, "Save my tier", ApplyPlayerTier);
    }

    private CommunityEventPreview CurrentCommunityPreview()
    {
        var days = Math.Min((int)_communityDays.Value, DateOnly.MaxValue.DayNumber - _world.CurrentDate.DayNumber);
        return _simulator.PreviewCommunityEvent(GetSelectedOrganization().Id, DraftEnum<CommunityEventKind>(_communityKind),
            DraftEnum<CommunityEventScale>(_communityScale), _world.CurrentDate.AddDays(days));
    }

    private void ShowCommunityPreview()
    {
        if (_communityQuote is null) return;
        var preview = CurrentCommunityPreview();
        var selection = DraftField(_communityFunding);
        Fill(_communityFunding, preview.Funding.Select(option => (option.Label, option.FundId?.Value.ToString() ?? string.Empty)), selection);
        EnsureDraftSelection(_communityFunding);
        var paidFrom = DraftField(_communityFunding);
        var funding = preview.Funding.Single(option => (option.FundId?.Value.ToString() ?? string.Empty) == paidFrom);
        _communityQuote.Text = $"{preview.Template.Description}\n{FormatDate(preview.Date)}, {preview.Venue}\n"
            + $"Cost {preview.Cost:0.00} units | {preview.ExpectedParticipants} expected, {preview.Required} needed\n"
            + $"Projected: {preview.EstimatedImpact} {preview.Template.ImpactLabel}.";
        SetAvailability(_scheduleCommunity, funding.UnavailableReason);
    }

    private void ScheduleCommunity() => RunCultureAction(() =>
    {
        var preview = CurrentCommunityPreview();
        var fund = Guid.TryParse(DraftField(_communityFunding), out var id) ? new RestrictedFundId(id) : (RestrictedFundId?)null;
        _simulator.Execute(new ScheduleCommunityEventCommand(GetSelectedOrganization().Id, preview.Template.Kind,
            DraftEnum<CommunityEventScale>(_communityScale), preview.Date, fund));
        return $"Scheduled {preview.Template.Name} for {FormatDate(preview.Date)}.";
    });

    private void RefreshCommunitySections()
    {
        var organizationId = GetSelectedOrganization().Id;
        ShowCommunityPreview();
        _communityArchive.Clear();
        _communityArchive.AddItem(CommunityUi("standing", _simulator.CommunityStanding(organizationId)));
        _communityArchive.SetItemSelectable(0, false);
        var selected = 1;
        foreach (var item in _simulator.CommunityEventsOf(organizationId).OrderByDescending(item => item.EventDate))
        {
            var status = item.Outcome is { } outcome
                ? $"{CommunityUi(outcome.Result == CommunityEventResult.Completed ? "completed" : "understaffed")} | {outcome.Impact} {CommunityEventCatalog.Find(item.Kind).ImpactLabel}"
                    + (outcome.TournamentPlace is { } place ? CommunityUi("place", place) : string.Empty)
                    + (outcome.TraditionHistoryId is not null ? CommunityUi("tradition") : string.Empty)
                : CommunityUi("booked", item.RequiredParticipants);
            var row = _communityArchive.AddItem($"{FormatDate(item.EventDate)} | {item.Name} | {status}");
            _communityArchive.SetItemMetadata(row, item.Id.Value.ToString());
            if (item.Id == _communityEventSelection) selected = row;
        }
        if (_communityArchive.ItemCount > 1) _communityArchive.Select(selected);
        ShowCommunityArchiveEntry(selected);

        _collectibleArchive.Clear();
        foreach (var item in _simulator.CollectiblesOf(organizationId).OrderByDescending(item => item.AcquiredOn))
        {
            var index = _collectibleArchive.AddItem($"{item.Name} | {FormatDate(item.AcquiredOn)}");
            _collectibleArchive.SetItemMetadata(index, item.Id.Value.ToString());
        }
        if (_collectibleArchive.ItemCount == 0)
            _collectibleDescription.Text = CommunityUi("no-artifacts");
        else
        {
            _collectibleArchive.Select(0);
            ShowCollectible(0);
        }
        RefreshRankings();
    }

    private void ShowCommunityArchiveEntry(int row)
    {
        _communityEventSelection = row > 0 && row < _communityArchive.ItemCount
            && Guid.TryParse(_communityArchive.GetItemMetadata(row).AsString(), out var id) ? new CommunityEventId(id) : null;
        _communityArtifact.Visible = SelectedCommunityArtifact() is not null;
    }

    private CollectibleId? SelectedCommunityArtifact() => _communityEventSelection is { } selected
        ? _simulator.CommunityEventsOf(GetSelectedOrganization().Id).SingleOrDefault(item => item.Id == selected)?.Outcome?.CollectibleId
        : null;

    private async void OpenCommunityArtifact()
    {
        if (SelectedCommunityArtifact() is not { } id) return;
        for (var index = 0; index < _collectibleArchive.ItemCount; index++)
        {
            if (_collectibleArchive.GetItemMetadata(index).AsString() != id.Value.ToString()) continue;
            _collectibleArchive.Select(index);
            _collectibleArchive.EnsureCurrentIsVisible();
            ShowCollectible(index);
            _collectibleArchive.GrabFocus();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (IsInsideTree() && _collectionSection.IsVisibleInTree())
                _campaignScroll.EnsureControlVisible(_collectionSection);
            return;
        }
    }

    private void ShowCollectible(int index)
    {
        var organizationId = GetSelectedOrganization().Id;
        var id = Guid.Parse(_collectibleArchive.GetItemMetadata(index).AsString());
        var item = _simulator.CollectiblesOf(organizationId).SingleOrDefault(asset => asset.Id.Value == id);
        var source = item is null ? null : _simulator.CommunityEventsOf(organizationId).SingleOrDefault(record => record.Id == item.SourceEventId);
        _collectibleDescription.Text = source is null ? item?.Description ?? string.Empty
            : CommunityUi("artifact-source", item.Description, source.Name, source.Venue, MatchDate(source.EventDate));
    }

    private string CommunityUi(string key, params object[] args) => LocalText(CommunityText, key, args);

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> CommunityText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["calendar"] = ("Supporter community events", "События болельщиков"),
            ["open-artifact"] = ("Open the event memento", "Открыть памятный предмет"),
            ["collection"] = ("Collectible archive", "Коллекция группы"),
            ["standing"] = ("Community standing: {0}/100", "Репутация в сообществе: {0}/100"),
            ["completed"] = ("Completed", "Состоялось"),
            ["understaffed"] = ("Understaffed", "Не хватило участников"),
            ["place"] = (" | Place {0}/4", " | Место {0} из 4"),
            ["tradition"] = (" | Tradition established", " | Стало традицией"),
            ["booked"] = ("Booked | {0} participants needed", "Запланировано | Нужно участников: {0}"),
            ["no-artifacts"] = ("No collectibles have been earned.", "Коллекция пока пуста."),
            ["artifact-source"] = ("{0}\nSource: {1} · {2} · {3}", "{0}\nИсточник: {1} · {2} · {3}")
        };

    private void RefreshRankings()
    {
        _rankingList.Clear();
        var candidates = _simulator.PlayerRankingsOf(GetSelectedOrganization().Id, DraftEnum<PlayerRankingKind>(_rankingKind));
        if (candidates.All(item => item.Id != _rankingTarget))
            _rankingTarget = candidates.FirstOrDefault()?.Id ?? string.Empty;
        foreach (var candidate in candidates)
        {
            var index = _rankingList.AddItem($"{candidate.Name} | Results {candidate.SimulationTier} | Mine {candidate.PlayerTier?.ToString() ?? "—"}");
            _rankingList.SetItemMetadata(index, candidate.Id);
            if (candidate.Id == _rankingTarget) _rankingList.Select(index);
        }
        ShowRankingEntry();
    }

    private void ShowRankingEntry()
    {
        var item = _simulator.PlayerRankingsOf(GetSelectedOrganization().Id, DraftEnum<PlayerRankingKind>(_rankingKind))
            .SingleOrDefault(candidate => candidate.Id == _rankingTarget);
        _rankingEvidence.Text = item is null ? "Play matches or complete a supporter activity to earn entries."
            : $"{item.Evidence}\nResults place this entry in {item.SimulationTier}. Your tier is {item.PlayerTier?.ToString() ?? "unranked"}.";
        SetDraftField(_rankingTier, item?.PlayerTier?.ToString() ?? string.Empty);
        _rankingTier.Disabled = _applyTier.Disabled = item is null;
    }

    private void ApplyPlayerTier() => RunCultureAction(() =>
    {
        var selectedTier = Enum.TryParse<PlayerTier>(DraftField(_rankingTier), out var tier) ? tier : (PlayerTier?)null;
        _simulator.Execute(new SetPlayerTierCommand(GetSelectedOrganization().Id, DraftEnum<PlayerRankingKind>(_rankingKind),
            _rankingTarget, selectedTier));
        return selectedTier is { } assigned ? $"Your tier is {assigned}." : "Your tier was cleared.";
    });
}
