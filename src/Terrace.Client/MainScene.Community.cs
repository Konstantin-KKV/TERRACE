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
    private ItemList _collectibleArchive = null!;
    private Label _collectibleDescription = null!;
    private OptionButton _rankingKind = null!;
    private ItemList _rankingList = null!;
    private OptionButton _rankingTier = null!;
    private Label _rankingEvidence = null!;
    private Button _applyTier = null!;
    private string _rankingTarget = string.Empty;

    private void BuildCommunitySections(VBoxContainer right)
    {
        var calendar = AddSection(right, "Supporter community events");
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
        calendar.AddChild(_communityArchive);

        var collection = AddSection(right, "Collectible archive");
        _collectibleArchive = NewList(78);
        _collectibleArchive.ItemSelected += index => ShowCollectible((int)index);
        collection.AddChild(_collectibleArchive);
        _collectibleDescription = CultureLabel(collection);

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
        _communityArchive.AddItem($"Community standing: {_simulator.CommunityStanding(organizationId)}/100");
        _communityArchive.SetItemSelectable(0, false);
        foreach (var item in _simulator.CommunityEventsOf(organizationId).OrderByDescending(item => item.EventDate))
        {
            var status = item.Outcome is { } outcome
                ? $"{outcome.Result} | {outcome.Impact} {CommunityEventCatalog.Find(item.Kind).ImpactLabel}"
                    + (outcome.TournamentPlace is { } place ? $" | Place {place}/4" : string.Empty)
                    + (outcome.TraditionHistoryId is not null ? " | Tradition established" : string.Empty)
                : $"Booked | {item.RequiredParticipants} participants needed";
            _communityArchive.AddItem($"{FormatDate(item.EventDate)} | {item.Name} | {status}");
        }

        _collectibleArchive.Clear();
        foreach (var item in _simulator.CollectiblesOf(organizationId).OrderByDescending(item => item.AcquiredOn))
        {
            var index = _collectibleArchive.AddItem($"{item.Name} | {FormatDate(item.AcquiredOn)}");
            _collectibleArchive.SetItemMetadata(index, item.Id.Value.ToString());
        }
        if (_collectibleArchive.ItemCount == 0)
            _collectibleDescription.Text = "No collectibles have been earned.";
        else
        {
            _collectibleArchive.Select(0);
            ShowCollectible(0);
        }
        RefreshRankings();
    }

    private void ShowCollectible(int index)
    {
        var organizationId = GetSelectedOrganization().Id;
        var id = Guid.Parse(_collectibleArchive.GetItemMetadata(index).AsString());
        var item = _simulator.CollectiblesOf(organizationId).SingleOrDefault(asset => asset.Id.Value == id);
        _collectibleDescription.Text = item is not null ? $"{item.Description}\nSource: {HistoryText(item.HistoryId)}" : string.Empty;
    }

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
