using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    internal (PresentationAudio.Context, float) AmbienceContext()
    {
        if (_liveSound is { } live) return (PresentationAudio.Context.Stadium, live.Intensity);
        if (_reviewPaused) return (PresentationAudio.Context.Silence, 0);
        if (_workspaces.Count == 0 || !_organizationMode.Visible)
            return (PresentationAudio.Context.Silence, 0);
        if (_workspaces[Workspace.Overview].Visible) return (PresentationAudio.Context.Headquarters, 0.35f);
        if (_workspaces[Workspace.Group].Visible) return (PresentationAudio.Context.Council, 0.30f);
        if (_fanzinePage?.IsVisibleInTree() == true) return (PresentationAudio.Context.Publications, 0.30f);
        if (_workspaces[Workspace.Culture].Visible) return (PresentationAudio.Context.Workshop, 0.35f);
        if (_workspaces[Workspace.Museum].Visible || _workspaces[Workspace.Records].Visible)
            return (PresentationAudio.Context.Archive, 0.25f);
        if (_journeySound is { } transport && _journeyPrint?.IsVisibleInTree() == true)
            return (transport, 0.35f);
        if (_workspaces[Workspace.Matchday].Visible && _fixtureSound is { } fixture)
            return (PresentationAudio.Context.Stadium, fixture.Intensity);
        // A city can offer several links, none of which is a ticket.
        if (_workspaces[Workspace.World].Visible) return (PresentationAudio.Context.Archive, 0.25f);
        return (PresentationAudio.Context.Silence, 0);
    }

    private PresentationAudio.Stand? _fixtureSound, _liveSound;
    internal PresentationAudio.Stand StandSound
    {
        get
        {
            var stand = _liveSound ?? _fixtureSound ?? default;
            var volume = ChantSoundMuted ? 0f : (float)(_chantVolume.Value / _chantVolume.MaxValue);
            return stand with { SongLevel = stand.SongLevel * volume };
        }
    }

    // Presentation timeline supplied by the terrace replay. No timers advance the campaign or invent scores.
    private bool _reviewPaused;

    private void SoundTerrace(int cues, int mood, float progress, float intensity, bool away, int participants) =>
        PlayStandBeat(_fixtureSound ?? default, cues, mood, progress, intensity, away, participants);

    private void PlayStandBeat(PresentationAudio.Stand stand, int cues, int mood, float progress, float intensity,
        bool away, int participants)
    {
        _reviewPaused = false;
        _liveSound = stand with
        {
            Cues = cues, Mood = (PresentationAudio.Reaction)mood, Progress = Math.Clamp(progress, 0, 1),
            Intensity = Math.Clamp(intensity, 0, 1), Away = away, Participants = Math.Max(0, participants)
        };
    }

    private void EndTerraceSound()
    {
        _liveSound = null;
        _reviewPaused = false;
    }

    private void SelectMatchdayAmbience(Fixture fixture) =>
        _fixtureSound = fixture == null ? null : SoundForFixture(fixture, GetSelectedOrganization());

    private PresentationAudio.Stand SoundForFixture(Fixture fixture, Organization organization)
    {
        var away = _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Away;
        var chant = _simulator.ChantsOf(organization.Id).FirstOrDefault(item => item.FixtureId == fixture.Id);
        var visit = _simulator.MatchdayPlanFor(organization.Id, fixture.Id)?.Outcome;
        var display = _simulator.ChoreographyFor(organization.Id, fixture.Id)?.Outcome;
        var participants = visit?.Attendance ?? display?.Participants ?? 0;
        var hasSong = chant?.Outcome is { CrowdIntensity: > 0, Voices.Count: > 0 }
            && ChantLibrary.Permits(chant.MotifId,"Stand");
        var strength = hasSong ? Math.Clamp(chant.Outcome.CrowdIntensity / 100f, 0, 1) : 0f;
        int margin = _world.ScoreForSupporters(organization.ClubId, fixture)?.Margin ?? 0;
        var mood = fixture.Result == null ? PresentationAudio.Reaction.Anticipation :
            margin < 0 ? PresentationAudio.Reaction.Disappointment :
            margin > 0 ? PresentationAudio.Reaction.Celebration : PresentationAudio.Reaction.Applause;
        var intensity = fixture.Result == null ? .12f : Math.Max(strength, participants > 0 ? .42f : .23f);
        var song = chant?.Outcome?.Performance == ChantPerformance.Coordinated ? strength : strength * .44f;
        return new PresentationAudio.Stand(
            display?.Result is ChoreographyResult.Complete or ChoreographyResult.Partial ? 32 : 0,
            mood, 1, intensity, away, participants, chant?.MotifId == ChantCatalog.TwoEndsEcho, song);
    }

    private int? ClubMargin(Fixture fixture, ClubId club) =>
        fixture.Kind == FootballFixtureKind.NationalFriendly ? null : _world.ScoreForSupporters(club, fixture)?.Margin;

    private OptionButton _chantFixture = null!;
    private CheckBox _pairPractice;
    private OptionButton _chantMotif = null!;
    private Label _chantPreview = null!;
    private Button _chantProposal;
    private Button _chantMatch;
    private Button _rehearseChant = null!;
    private ItemList _chantArchive = null!;
    private Label _chantTraditions = null!;
    private Button _listenToChant = null!;
    private HSlider _chantVolume = null!;
    private CheckButton _chantMute = null!;
    private AudioStreamPlayer _chantAudio = null!;
    private Label _chantFeedback = null!;
    private ChantPlanId? _playingChant;
    private ChantPlanId? _recordedChant;

    private Control _chantScore;
    private Label _chantMotifTitle;
    private string _scoredMotif;
    private Label _chantCredit;
    private Button _studioListen;
    private LineEdit _chantSearch;
    private bool _samplingChant;

    // The ink bars and the PCM player share a single sequence, including rests.
    internal static double[] ChantAccents(bool echo) => echo
        ? new[] { 1.0, 0.35, 0.0, 0.78, 0.93, 0.0, 0.58, 0.36 }
        : new[] { 0.88, 0.62, 0.0, 0.91, 0.55, 0.42, 0.0, 0.66 };

    private void MarkChant(string id)
    {
        if (_samplingChant && _scoredMotif!=id) StopChantPlayback();
        _scoredMotif = id;
        ShowStudioPermissions();
        var motif = ChantCatalog.Find(id);
        _chantMotifTitle.Text = ChantName(id, motif.Name);
        _chantScore.AccessibilityName = _chantMotifTitle.Text;
        _chantScore.QueueRedraw();
    }

    private void DrawChantScore()
    {
        var paper = _chantScore;
        bool echo = _scoredMotif == ChantCatalog.TwoEndsEcho;
        var accents = ChantAccents(echo);
        var pitch = paper.Size.X / accents.Length;
        paper.DrawRect(new Rect2(Vector2.Zero, paper.Size), Ink);
        var baseline = paper.Size.Y - 36;
        for (int i = 0; i < accents.Length; i++)
        {
            float left = i * pitch;
            var tone = echo && i >= 4 ? new Color("eeb365") : Sheet;
            var bars = Mathf.RoundToInt((float)accents[i] * 10);
            if (i > 0) paper.DrawLine(new Vector2(left, 6), new Vector2(left, paper.Size.Y - 6),
                i == 4 ? TerraceDesign.Focus : new Color("605e56"), i == 4 ? 3 : 1);
            paper.DrawString(_figureFont, new Vector2(left, paper.Size.Y - 10), (i + 1).ToString(),
                HorizontalAlignment.Center, pitch, 16, tone);
            for (var b = 0; b < 10; b++)
            {
                var h = (baseline - 9) / 10;
                paper.DrawRect(new Rect2(left + pitch * .21f, baseline - (b + 1) * h, pitch * .58f, h - 2),
                    b < bars ? tone : new Color("3b3b38"));
            }
        }
    }

    private void BuildChantSection(VBoxContainer section)
    {
        var desk = Columns(section, 8);
        var score = DocumentSurface(desk, "panel_dark", TerraceDesign.Panel, 1.20f, 9, 8);
        _chantMotifTitle = InnerMast(score, "chant-score-title", "stadium_mountain_ground",
            BiographyText("Rehearsal · eight beats", "Репетиция · восемь долей"), "", 168);
        _chantScore = new Control { Name = "chant-score", CustomMinimumSize = new Vector2(0, 130),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        score.AddChild(_chantScore);
        _chantCredit=OverviewLabel(score,"",16,new Color("e6dac1"));
        _chantCredit.Name="chant-credit";
        _studioListen=AddButton(score,"",HearStudioCue);
        _studioListen.Name="chant-sample";
        _studioListen.SizeFlagsHorizontal=SizeFlags.ShrinkBegin;
        var rehearsal = DocumentSurface(desk, "ticket", Sheet, 1, 20, 14);
        PressBand(rehearsal, BiographyText("REHEARSAL SHEET", "ЛИСТ РЕПЕТИЦИИ"));
        _chantScore.Draw += DrawChantScore;
        _chantScore.Resized += _chantScore.QueueRedraw;
        var planner = new VBoxContainer();
        rehearsal.AddChild(planner);
        _chantFixture = CultureSelect(planner, ChantUi("fixture"), stacked: true);
        _chantFixture.Name = "chant-fixture";
        _chantMotif = CultureSelect(planner, ChantUi("motif"), stacked: true);
        _chantMotif.Name = "chant-motif";
        Fill(_chantMotif, ChantCatalog.Motifs.Select(motif => (ChantName(motif.Id, motif.Name), motif.Id)), ChantCatalog.NorthBankPulse);
        _pairPractice = new CheckBox
        {
            Name = "chant-pairs",
            Text = BiographyText("Rehearse as a pair  ·  +2 days / +15", "Разучить вдвоём  ·  +2 дня / +15"),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin
        };
        planner.AddChild(_pairPractice);
        _pairPractice.Toggled += _ => ShowChantPreview();
        _chantFixture.ItemSelected += _ => ResetChantTerms();
        _chantMotif.ItemSelected += _ => ResetChantTerms();
        foreach (var picker in new[] { _chantFixture, _chantMotif })
        {
            picker.ClipText = true;
            picker.FitToLongestItem = false;
            picker.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            picker.GetParent<Control>().SizeFlagsHorizontal = SizeFlags.ExpandFill;
            picker.GetParent<Control>().CustomMinimumSize = new Vector2(380, 0);
        }
        Rule(rehearsal, Burgundy, 1);
        _chantPreview = OverviewLabel(rehearsal, "", 20, Ink);
        _chantPreview.Name = "chant-quote";
        _chantProposal = AddButton(rehearsal, "", ApplyRehearsalChoice);
        _chantProposal.Name = "chant-proposal";
        _chantProposal.ThemeTypeVariation = TerraceDesign.PaperLink;
        _chantProposal.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _chantMatch = AddButton(rehearsal, BiographyText("Plan attendance →", "Оформить участие →"), () =>
        {
            if (Guid.TryParse(DraftField(_chantFixture), out var id)) OpenMatchday(new FixtureId(id));
        });
        _chantMatch.Name = "chant-open-match";
        _chantMatch.ThemeTypeVariation = TerraceDesign.PaperLink;
        _chantMatch.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        // The confirmation belongs to the tab, after both the score and its quote.
        _rehearseChant = AddButton(section, ChantUi("confirm"), RehearseChant);
        _rehearseChant.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _rehearseChant.CustomMinimumSize = new Vector2(380, 44);
        _rehearseChant.Name = "chant-prepare";

        _rehearseChant.ThemeTypeVariation = TerraceDesign.Payment;
        var sound = DocumentSurface(section, "archive_folder", Sheet, 1, 18, 12);
        _chantTraditions = OverviewLabel(sound, "", 19, Ink);
        _chantSearch=new LineEdit
        {
            Name="chant-search", ClearButtonEnabled=true,
            PlaceholderText=BiographyText("Find an outing, motif, club, ground or year","Матч, заряд, клуб, стадион или год")
        };
        sound.AddChild(_chantSearch);
        _chantSearch.TextChanged+=_=>
        {
            if (_playingChant!=null) StopChantPlayback();
            RefreshChantShelf(GetSelectedOrganization());
        };
        _chantArchive = NewList(90);
        _chantArchive.Name = "chant-records";
        StyleRegisterIndex(_chantArchive);
        _chantArchive.ItemSelected += index =>
        {
            if (!Guid.TryParse(_chantArchive.GetItemMetadata((int)index).AsString(), out var id)) return;
            _recordedChant = new ChantPlanId(id);
            if (_recordedChant != _playingChant) StopChantPlayback();
            ShowChantAudioButton();
        };
        sound.AddChild(_chantArchive);
        var audioControls = new HFlowContainer();
        sound.AddChild(audioControls);
        audioControls.AddThemeConstantOverride("h_separation", 16);
        _listenToChant = AddButton(audioControls, ChantUi("replay"), PlayChant);
        _listenToChant.Name = "chant-replay";
        audioControls.AddChild(new Label { Text = ChantUi("volume") });
        _chantVolume = new HSlider { Name = "chant-volume", MinValue = 0, MaxValue = 100, Value = 50, Step = 1, CustomMinimumSize = new Vector2(188, 0) };
        audioControls.AddChild(_chantVolume);
        _chantMute = new CheckButton { Name = "chant-mute", Text = ChantUi("mute") };
        audioControls.AddChild(_chantMute);
        _chantFeedback = OverviewLabel(sound, "", 18, Burgundy);
        _chantFeedback.Name = "chant-feedback";
        _chantAudio = new AudioStreamPlayer { Name = "ChantAtmospherePlayback", Bus = PresentationAudio.BusName(PresentationAudio.Channel.Chants) };
        AddChild(_chantAudio);
        _chantAudio.Finished += () =>
        {
            PresentationAudio.Duck(false);
            _playingChant = null;
            _samplingChant=false;
            ShowChantAudioButton();
        };
        _playingChant = null;
        ReadChantPreferences();
        _chantVolume.ValueChanged += _ => ApplyChantPreferences();
        _chantMute.Toggled += _ => ApplyChantPreferences();
        UpdateChantVolume();
    }

    private void ReadChantPreferences()
    {
        using var settings = new ConfigFile();
        if (settings.Load(LanguageSettingsPath) != Error.Ok) return;
        var level = settings.GetValue("atmosphere", "volume", 50);
        if (level.VariantType == Variant.Type.Int) _chantVolume.Value = Math.Clamp(level.AsInt32(), 0, 100);
        var silent = settings.GetValue("atmosphere", "muted", false);
        if (silent.VariantType == Variant.Type.Bool) _chantMute.SetPressedNoSignal(silent.AsBool());
    }

    private void ApplyChantPreferences()
    {
        UpdateChantVolume();
        ShowChantAudioButton();
        using var settings = new ConfigFile();
        settings.Load(LanguageSettingsPath);
        settings.SetValue("atmosphere", "volume", (int)_chantVolume.Value);
        settings.SetValue("atmosphere", "muted", _chantMute.ButtonPressed);
        var error = DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("user://"));
        if (error == Error.Ok) error = settings.Save(LanguageSettingsPath);
        if (error != Error.Ok) _chantFeedback.Text += "\n" + ChantUi("preferences-failed");
    }

    private void RefreshChants()
    {
        var organization = GetSelectedOrganization();
        var fixtures = _simulator.UpcomingMatchdays(organization.Id);
        Fill(_chantFixture, fixtures.Select(fixture => ($"{MatchDate(fixture.Date)} · {FixtureLabel(fixture)}", fixture.Id.Value.ToString())),
            DraftField(_chantFixture));
        EnsureDraftSelection(_chantFixture);
        ShowChantPreview();

        var traditions = _simulator.ChantTraditionsOf(organization.Id);
        _chantTraditions.Text = traditions.Count > 0
            ? string.Join("\n", traditions.Select(item =>
                ChantUi("tradition", ChantName(item.MotifId, item.Name), MatchDate(item.EstablishedOn), item.CoordinatedPerformances)))
            : ChantUi("no-tradition");
        RefreshChantShelf(organization);
    }

    private void RefreshChantShelf(Organization organization)
    {
        var recorded = _simulator.ChantsOf(organization.Id).Where(plan => plan.Outcome is not null)
            .OrderByDescending(plan => plan.Outcome!.PerformedOn).ThenBy(plan => plan.Id.Value).ToList();
        var total=recorded.Count;
        var terms=_chantSearch.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        if(terms.Length!=0 && total>0)
        {
            var byGame=_world.Fixtures.ToDictionary(m=>m.Id);
            recorded.RemoveAll(plan=>
            {
                var game=byGame[plan.FixtureId];
                var credit=ChantLibrary.Find(plan.MotifId);
                var index=string.Join(" ",DescribeChant(plan,plan.Outcome),plan.MotifName,plan.MotifId,
                    plan.Outcome.PerformedOn.ToString("yyyy-MM-dd"),FixtureLabel(game),GroundName(game),
                    organization.Name,_world.Clubs[organization.ClubId].Name,credit?.Author,credit?.Language,
                    credit?.Access,credit?.Parts,credit?.Commercial);
                return terms.Any(word=>!index.Contains(word,StringComparison.OrdinalIgnoreCase));
            });
        }
        _chantArchive.SetMeta("matches",recorded.Count);
        _chantArchive.Clear();
        _chantArchive.CustomMinimumSize = new Vector2(0, recorded.Count == 0 ? 50 : _readingKey == "bench" ? 205 : 90);
        if (recorded.Count == 0)
        {
            _recordedChant = null;
            var index = _chantArchive.AddItem(total==0 ? ChantUi("no-performance") :
                BiographyText("No matching performances. Clear the search.","Нет таких записей. Сбросьте поиск."));
            _chantArchive.SetItemSelectable(index, false);
        }
        else
        {
            if (recorded.All(plan => plan.Id != _recordedChant)) _recordedChant = recorded[0].Id;
            for (var index = 0; index < recorded.Count; index++)
            {
                var plan = recorded[index];
                var outcome = plan.Outcome!;
                _chantArchive.AddItem(ChantUi("performance", MatchDate(outcome.PerformedOn), ChantName(plan.MotifId, plan.MotifName),
                    ChantUi($"performance-{outcome.Performance}"), outcome.Voices.Count, outcome.CrowdIntensity));
                _chantArchive.SetItemMetadata(index, plan.Id.Value.ToString());
                if (plan.Id == _recordedChant) _chantArchive.Select(index);
            }
        }
        ShowChantAudioButton();
    }

    private void ResetChantTerms()
    {
        _pairPractice.SetPressedNoSignal(false);
        ShowChantPreview();
    }

    private void OpenFixtureRehearsal(FixtureId fixture)
    {
        // The first upcoming date can be a different match. Carry the exact
        // ticket ID across, and never copy a pair supplement to another date.
        for (var index = 0; index < _chantFixture.ItemCount; index++)
        {
            if (_chantFixture.GetItemMetadata(index).AsString() != fixture.Value.ToString()) continue;
            if (_chantFixture.Selected != index) _pairPractice.SetPressedNoSignal(false);
            _chantFixture.Select(index);
            _workshopTabs.CurrentTab = _workshopTabs.GetTabIdxFromControl(_rehearseChant.GetParent<Control>());
            ShowWorkspace(Workspace.Culture);
            ShowChantPreview();
            _chantMotif.GrabFocus();
            return;
        }
    }

    private void ApplyRehearsalChoice()
    {
        if (!Guid.TryParse(DraftField(_chantFixture),out var key)) return;
        var choice = _simulator.SuggestRehearsal(GetSelectedOrganization().Id, new FixtureId(key));
        if (choice == null) { ShowChantPreview(); return; }
        for (int i=0; i<_chantMotif.ItemCount; i++)
        {
            if (_chantMotif.GetItemMetadata(i).AsString() != choice.Terms.Motif.Id) continue;
            _chantMotif.Select(i);
            _pairPractice.SetPressedNoSignal(choice.Pair);
            ShowChantPreview();
            _chantMotif.GrabFocus();
            return;
        }
    }

    private void ExplainRehearsal(OrganizationId group, FixtureId fixture, ChantOption preview)
    {
        if (_simulator.SuggestRehearsal(group,fixture) is not { } choice) return;
        var terms = choice.Terms.Motif;
        bool shown = preview.Motif.Id == terms.Id && preview.Motif.RehearsalDays == terms.RehearsalDays;
        var reason = choice.Reason switch
        {
            RehearsalReason.Tradition => BiographyText("Returning singers know this one.", "Вернувшиеся знают этот заряд."),
            RehearsalReason.ShortWindow => BiographyText("Time for one short rehearsal.", "Успеем провести короткую репетицию."),
            RehearsalReason.UnisonAfterSplit => BiographyText("Last time the voices split. Try unison.", "В прошлый раз сбились. Попробуем в унисон."),
            RehearsalReason.AnsweringEnd => BiographyText("Enough voices for two ends.", "Хватит голосов для переклички."),
            RehearsalReason.Rotate when choice.Pair => BiographyText("After unison, practise the reply in pairs.", "После унисона разучим ответ вдвоём."),
            RehearsalReason.Rotate => BiographyText("A change from the last performance.", "После прошлого выступления сменим заряд."),
            _ => BiographyText("A short call suits this line-up.", "Этим составом проще петь в унисон.")
        };
        _chantPreview.Text += "\n" + (shown ? "" : BiographyText("Suggestion · ", "Совет · ")) + reason;
        _chantPreview.SetMeta("suggestion",terms.Id);
        _chantPreview.SetMeta("suggested_pair",choice.Pair);
        _chantProposal.Visible = !shown;
        _chantProposal.Text = BiographyText("Preview · ", "Посмотреть · ") + ChantName(terms.Id,terms.Name)
            + (choice.Pair ? BiographyText(" (pair)", " (вдвоём)") : "") + " · " + Money(terms.Cost) + " →";
    }

    private void ShowChantPreview()
    {
        _chantProposal.Visible = false;
        _chantPreview.SetMeta("suggestion", "");
        _chantPreview.SetMeta("suggested_pair", false);
        _pairPractice.Visible = false;
        _chantMatch.Visible = false;
        _rehearseChant.Text = ChantUi("confirm");
        MarkChant(DraftField(_chantMotif));
        _chantFixture.TooltipText = _chantFixture.Text;
        if (!Guid.TryParse(DraftField(_chantFixture), out var fixtureId))
        {
            _chantPreview.Text = ChantUi("no-fixture");
            SetAvailability(_rehearseChant, _chantPreview.Text);
            return;
        }

        var organizationId = GetSelectedOrganization().Id;
        var fixture = new FixtureId(fixtureId);
        var attendance = _simulator.MatchdayPlanFor(organizationId, fixture);
        _chantMatch.Visible = true;
        _chantMatch.Text = attendance == null ? BiographyText("Plan attendance →", "Оформить участие →")
            : BiographyText("Match ticket", "К билету") + " · " + OverviewDate(_world.Fixtures.First(f => f.Id == fixture).Date) + " →";
        var confirmed = _simulator.ChantsOf(organizationId).FirstOrDefault(plan => plan.FixtureId == fixture);
        if (confirmed is not null)
        {
            MarkChant(confirmed.MotifId);
            _chantPreview.Text = ChantUi("confirmed", ChantName(confirmed.MotifId, confirmed.MotifName), MatchDate(confirmed.ConfirmedOn), confirmed.Cost)
                + (confirmed.PairPractice ? BiographyText(" · Pair practice", " · Разучиваем вдвоём") : "");
            SetAvailability(_rehearseChant, ChantUi("already-confirmed"));
            return;
        }
        _pairPractice.Visible = DraftField(_chantMotif) == ChantCatalog.TwoEndsEcho;
        var preview = _simulator.PreviewChant(organizationId, fixture, DraftField(_chantMotif),
            _pairPractice.Visible && _pairPractice.ButtonPressed);
        var description = attendance?.Venue == MatchdayVenue.Home && preview.Motif.Id == ChantCatalog.NorthBankPulse
            ? BiographyText("A short call the whole home end can join.", "Короткий заряд в унисон для всей домашней трибуны.")
            : ChantDescription(preview.Motif);
        _chantPreview.Text = $"{description}\n"
            + ChantUi("preview", preview.Motif.RehearsalDays, preview.Motif.Cost, preview.ProjectedVoices, preview.RequiredVoices)
            + (preview.ProjectedVoices == 0 ? "" : preview.Continuity switch
            {
                ChantContinuity.Carried => BiographyText(" · Returning voices +10", " · Знакомые голоса +10"),
                ChantContinuity.LongAbsence => BiographyText("\nTwo years silent. Sing together to bring it back.",
                    "\nДва года без заряда. Спойте слаженно, чтобы вернуть традицию."),
                ChantContinuity.NewVoices => BiographyText("\nNew singers. Revive the chant in unison.",
                    "\nНовый состав. Спойте слаженно, чтобы вернуть традицию."),
                _ => ""
            });
        ExplainRehearsal(organizationId, fixture, preview);
        string reason = preview.UnavailableReason;
        if (reason != null)
        {
            var explanation = attendance == null ? "Сначала оформите участие группы в матче."
                : reason.StartsWith("Rehearsal costs", StringComparison.Ordinal) ? $"В кассе не хватает средств на репетицию. Нужно {Money(preview.Motif.Cost)}."
                : reason.Contains("day(s)",StringComparison.Ordinal) ? $"До матча нужно дней на репетицию — {preview.Motif.RehearsalDays}."
                : reason.StartsWith("Only",StringComparison.Ordinal) ? "Назначить репетицию может только своя группа."
                : "Матч уже начался.";
            reason = BiographyText(reason,explanation);
            _chantPreview.Text += "\n" + reason;
        }
        else
        {
            _rehearseChant.Text = BiographyText("Pay for rehearsal", "Оплатить репетицию") + " · " + Money(preview.Motif.Cost);
            if (attendance is { Venue: MatchdayVenue.Away } &&
                _simulator.PreviewAwayTravelCancellation(organizationId, fixture) is { CanCancel: true } terms)
                _chantPreview.Text += "\n" + BiographyText("Paying locks the trip.", "После оплаты выезд нельзя отменить.")
                    + (terms.Refund > 0 ? BiographyText($" Refund if cancelled now · {Money(terms.Refund)}",
                        $" Возврат при отмене сейчас · {Money(terms.Refund)}") : "");
        }
        SetAvailability(_rehearseChant, reason);
    }

    private void RehearseChant() => RunCultureAction(() =>
    {
        var fixture = new FixtureId(Guid.Parse(DraftField(_chantFixture)));
        _simulator.Execute(new PrepareChantCommand(GetSelectedOrganization().Id, fixture, DraftField(_chantMotif),
            _pairPractice.Visible && _pairPractice.ButtonPressed));
        _pairPractice.SetPressedNoSignal(false);
        return ChantUi("paid");
    });

    private ChantPlan SelectedChant() =>
        _simulator.ChantsOf(GetSelectedOrganization().Id).SingleOrDefault(plan => plan.Id == _recordedChant);

    private bool ChantSoundMuted => PresentationSettingsDialog.MusicVolume == 0 || _chantMute is null || _chantMute.ButtonPressed || _chantVolume.Value <= 0 ||
        !PresentationAudio.IsAudible(PresentationAudio.Channel.Chants);

    private void ShowChantAudioButton()
    {
        var chant = SelectedChant();
        var outcome = chant?.Outcome;
        var silent = ChantSoundMuted;
        ShowStudioPermissions();
        SetAvailability(_listenToChant, outcome is not { CrowdIntensity: > 0 } || !ChantLibrary.Permits(chant.MotifId,"Replay")
            ? ChantUi("choose-record")
            : silent ? ChantUi("sound-muted") : null);
        var played=outcome==null ? null : _world.Fixtures.First(f=>f.Id==chant.FixtureId);
        _chantFeedback.Text = outcome is null ? string.Empty
            : ChantUi($"performance-{outcome.Performance}") + " · " +
              FixtureLabel(played)+" · "+ChantName(chant.MotifId,chant.MotifName)+
              (GroundName(played) is {Length:>0} ground ? " · "+ground : "") +
              BiographyText($"   /   Rehearsal {Money(chant.Cost)}", $"   /   Репетиция {Money(chant.Cost)}") + (silent ? "\n" + ChantUi("sound-muted")
                : _playingChant == chant.Id ? "\n" + ChantUi("sound-playing") : string.Empty);
    }

    private string DescribeChant(ChantPlan chant, ChantOutcome outcome) =>
        ChantUi("performance", FormatDate(outcome.PerformedOn), ChantName(chant.MotifId, chant.MotifName),
            ChantUi($"performance-{outcome.Performance}"), outcome.Voices.Count, outcome.CrowdIntensity);

    private string ChantName(string id, string name) =>
        _russian && ChantText.ContainsKey($"name-{id}") ? ChantUi($"name-{id}") : name;

    private string ChantDescription(ChantMotif motif) =>
        _russian && ChantText.ContainsKey($"description-{motif.Id}") ? ChantUi($"description-{motif.Id}") : motif.Description;

    private string ChantUi(string key, params object[] args) => LocalText(ChantText, key, args);

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> ChantText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["heading"] = ("Chants & atmosphere", "Заряды и атмосфера"),
            [$"name-{ChantCatalog.NorthBankPulse}"] = ("North Bank pulse", "Ритм северного сектора"),
            [$"name-{ChantCatalog.TwoEndsEcho}"] = ("Two Ends echo", "Перекличка двух секторов"),
            [$"description-{ChantCatalog.NorthBankPulse}"] = ("", "Короткий заряд в унисон для небольшой выездной группы."),
            [$"description-{ChantCatalog.TwoEndsEcho}"] = ("", "Два сектора отвечают друг другу. Вдвоём нужно больше репетиций."),
            ["fixture"] = ("Chant fixture", "Матч для заряда"),
            ["motif"] = ("Chant", "Заряд"),
            ["confirm"] = ("Confirm chant rehearsal", "Подтвердить репетицию"),
            ["replay"] = ("Replay atmosphere", "Прослушать запись"),
            ["volume"] = ("Atmosphere volume", "Громкость трибуны"),
            ["sound-muted"] = ("Atmosphere audio is muted. The performance is described above.",
                "Звук трибуны выключен. Описание исполнения доступно выше."),
            ["sound-playing"] = ("Playing the atmosphere from this record.", "Воспроизводится атмосфера этой записи."),
            ["preferences-failed"] = ("Could not save atmosphere preferences.", "Не удалось сохранить настройки звука трибуны."),
            ["mute"] = ("Mute atmosphere", "Выключить звук трибуны"),
            ["tradition"] = ("{0} became a tradition on {1} after two coordinated performances. Total: {2}.",
                "«{0}» стал традицией {1} после двух слаженных исполнений. Всего исполнений · {2}."),
            ["no-tradition"] = ("No established chant tradition.", "У группы пока нет традиционного заряда."),
            ["no-performance"] = ("No performances recorded.", "Записей пока нет."),
            ["performance"] = ("{0} | {1} | {2} | {3} voices | Intensity {4}/100",
                "{0} | {1} | {2} | Голосов · {3} | Интенсивность {4}/100"),
            ["performance-NotPerformed"] = ("Not performed", "Не прозвучал"),
            ["performance-Fragmented"] = ("Fragmented", "Вразнобой"),
            ["performance-Coordinated"] = ("Coordinated", "Слаженно"),
            ["no-fixture"] = ("No upcoming fixture for this organization.", "У группы нет ближайшего матча."),
            ["confirmed"] = ("{0} confirmed on {1}. Paid {2:0.00} units.", "«{0}» подтверждён {1}. Оплачено {2:0.00} ед."),
            ["already-confirmed"] = ("A rehearsal is already confirmed for this fixture.", "Репетиция к этому матчу уже подтверждена."),
            ["preview"] = ("Days to rehearse · {0}   /   Cost · {1:0.##}   /   {2} expected voices, {3} needed",
                "Дней на репетицию · {0}   /   Цена · {1:0.##}   /   Голосов · {2}, нужно {3}"),
            ["established"] = ("Established tradition", "Традиция группы"),
            ["paid"] = ("Rehearsal confirmed and paid.", "Репетиция подтверждена и оплачена."),
            ["choose-record"] = ("Choose a performed chant from the archive.", "Выберите запись заряда в архиве.")
        };

    private void ShowStudioPermissions()
    {
        if (_studioListen==null || !GodotObject.IsInstanceValid(_studioListen) || string.IsNullOrEmpty(_scoredMotif)) return;
        var credit=ChantLibrary.Find(_scoredMotif);
        var allowed=credit?.Permits("Studio")==true;
        _chantCredit.Text=allowed ? credit.Author+" · v"+credit.Edition+" · "+BiographyText("Wordless","Без слов")+
            " · "+credit.Language+"\n"+BiographyText("Rehearsal and stand · Internal use only","Репетиция и трибуна · Только для внутренних сборок") :
            BiographyText("Source under review","Источник на проверке");
        _chantCredit.SetMeta("source",_scoredMotif);
        _studioListen.Text=_samplingChant ? BiographyText("Stop preview","Стоп") :
            BiographyText("Hear a sample · Free","Послушать образец · Бесплатно");
        _studioListen.Disabled=!allowed || ChantSoundMuted;
        _studioListen.TooltipText=!allowed ? _chantCredit.Text : ChantSoundMuted ? ChantUi("sound-muted") :
            BiographyText("Studio sample. No rehearsal or match record.","Образец. Без заявки и записи в историю.");
    }

    private void HearStudioCue()
    {
        var stop=_samplingChant;
        StopChantPlayback();
        if (stop || ChantSoundMuted || !ChantLibrary.Permits(_scoredMotif,"Studio")) return;
        var echo=_scoredMotif==ChantTerms.Echo;
        var booked=Guid.TryParse(DraftField(_chantFixture),out var id)
            ? _simulator.ChantsOf(GetSelectedOrganization().Id).SingleOrDefault(c=>c.FixtureId.Value==id) : null;
        var voices=booked?.RequiredVoices ?? (echo && _pairPractice.ButtonPressed ? 2 : ChantCatalog.Find(_scoredMotif).RequiredVoices);
        _chantAudio.Stream=PresentationAudio.ChantReplay(echo,60,voices,true);
        _samplingChant=true;
        PresentationAudio.Duck(true);
        _chantAudio.Play();
        ShowChantAudioButton();
    }

    private void PlayChant() => PlayChant(SelectedChant());

    private void PlayChant(ChantPlan chant)
    {
        if (chant?.Outcome is not { CrowdIntensity: > 0 } outcome || ChantSoundMuted ||
            !ChantLibrary.Permits(chant.MotifId,"Replay")) return;
        StopChantPlayback();
        _chantAudio.Stream = PresentationAudio.ChantReplay(chant.MotifId == ChantCatalog.TwoEndsEcho,
            outcome.CrowdIntensity, outcome.Voices.Count, outcome.Performance == ChantPerformance.Coordinated);
        _playingChant = chant.Id;
        PresentationAudio.Duck(true);
        _chantAudio.Play();
        ShowChantAudioButton();
    }

    private void StopChantPlayback()
    {
        _chantAudio.Stop();
        _samplingChant=false;
        ShowStudioPermissions();
        PresentationAudio.Duck(false);
        _playingChant = null;
    }

    private void PlayLatestNewChant(DateOnly previousDate)
    {
        if (ChantSoundMuted || PresentationSettingsDialog.MuteAmbience) return;
        var latest = _simulator.ChantsOf(GetSelectedOrganization().Id)
            .Where(item => item.Outcome is { CrowdIntensity: > 0 } result && result.PerformedOn > previousDate)
            .OrderByDescending(item => item.Outcome!.PerformedOn).ThenBy(item => item.Id.Value).FirstOrDefault();
        if (latest is null) return;
        _recordedChant = latest.Id;
        RefreshChants();
        PlayChant(latest);
    }

    private void UpdateChantVolume()
    {
        var linear = _chantVolume.Value / _chantVolume.MaxValue * PresentationSettingsDialog.MusicVolume / 100d;
        if (FindChild("programme-listen",true,false) is Button play) SetProgrammeAudio(play);
        var silent = ChantSoundMuted;
        _chantAudio.VolumeDb = silent ? -80f : (float)(20 * Math.Log10(linear));
        if (silent) StopChantPlayback();
    }

}
