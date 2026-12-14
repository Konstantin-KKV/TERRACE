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
        if (_workspaces.Count == 0 || !_organizationMode.Visible)
            return (PresentationAudio.Context.Silence, 0);
        if (_workspaces[Workspace.Overview].Visible) return (PresentationAudio.Context.Headquarters, 0.35f);
        if (_journeyRail && _journeyPrint?.IsVisibleInTree() == true)
            return (PresentationAudio.Context.Travel, 0.35f);
        if (_workspaces[Workspace.Matchday].Visible)
            return (_matchdayAudioContext, _matchdayAudioIntensity);
        if (_workspaces[Workspace.World].Visible && _atlasAwayFixture.HasValue)
            return (PresentationAudio.Context.Travel, 0.35f);
        return (PresentationAudio.Context.Silence, 0);
    }

    private PresentationAudio.Context _matchdayAudioContext;
    private float _matchdayAudioIntensity;

    private void SelectMatchdayAmbience(Fixture fixture)
    {
        _matchdayAudioContext = fixture?.Result is null ? PresentationAudio.Context.Silence : PresentationAudio.Context.Stadium;
        if (_matchdayAudioContext != PresentationAudio.Context.Stadium) return;
        var chant = _simulator.ChantsOf(GetSelectedOrganization().Id).FirstOrDefault(item => item.FixtureId == fixture.Id);
        _matchdayAudioIntensity = chant?.Outcome is { } outcome ? Math.Clamp(outcome.CrowdIntensity / 100f, 0f, 1f) : 0.25f;
    }

    private OptionButton _chantFixture = null!;
    private OptionButton _chantMotif = null!;
    private Label _chantPreview = null!;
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

    // The ink bars and the PCM player share a single sequence, including rests.
    private static double[] ChantAccents(bool echo) => echo
        ? new[] { 1.0, 0.35, 0.0, 0.78, 0.93, 0.0, 0.58, 0.36 }
        : new[] { 0.88, 0.62, 0.0, 0.91, 0.55, 0.42, 0.0, 0.66 };

    private void MarkChant(string id)
    {
        _scoredMotif = id;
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
        for (int i = 0; i < accents.Length; i++)
        {
            float left = i * pitch, height = (float)accents[i] * 38;
            var tone = echo && i >= 4 ? new Color("eeb365") : Sheet;
            paper.DrawLine(new Vector2(left, 6), new Vector2(left, 76), MutedInk, i == 4 ? 3 : 1);
            paper.DrawString(_figureFont, new Vector2(left, 71), (i + 1).ToString(),
                HorizontalAlignment.Center, pitch, 16, tone);
            paper.DrawRect(new Rect2(left+pitch*.22f, 47-height, pitch*.56f, Math.Max(2,height)),
                height > 0 ? tone : MutedInk);
        }
    }

    private void BuildChantSection(VBoxContainer section)
    {
        _chantMotifTitle = InnerMast(section, "chant-score-title", "stadium_mountain_ground",
            BiographyText("Rehearsal · eight beats", "Репетиция · восемь долей"), "");
        _chantScore = new Control { Name = "chant-score", CustomMinimumSize = new Vector2(0,82),
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        section.AddChild(_chantScore);
        _chantScore.Draw += DrawChantScore;
        _chantScore.Resized += _chantScore.QueueRedraw;
        var planner = new HFlowContainer();
        section.AddChild(planner);
        _chantFixture = CultureSelect(planner, ChantUi("fixture"));
        _chantFixture.Name = "chant-fixture";
        _chantMotif = CultureSelect(planner, ChantUi("motif"));
        _chantMotif.Name = "chant-motif";
        Fill(_chantMotif, ChantCatalog.Motifs.Select(motif => (ChantName(motif.Id, motif.Name), motif.Id)), ChantCatalog.NorthBankPulse);
        _chantFixture.ItemSelected += _ => ShowChantPreview();
        _chantMotif.ItemSelected += _ => ShowChantPreview();
        _chantPreview = CultureLabel(section);
        _rehearseChant = AddButton(section, ChantUi("confirm"), RehearseChant);
        _rehearseChant.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _rehearseChant.Name = "chant-prepare";

        _chantTraditions = CultureLabel(section);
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
        section.AddChild(_chantArchive);
        var audioControls = new HFlowContainer();
        section.AddChild(audioControls);
        _listenToChant = AddButton(audioControls, ChantUi("replay"), PlayChant);
        _listenToChant.Name = "chant-replay";
        audioControls.AddChild(new Label { Text = ChantUi("volume") });
        _chantVolume = new HSlider { Name = "chant-volume", MinValue = 0, MaxValue = 100, Value = 50, Step = 1, CustomMinimumSize = new Vector2(90, 0) };
        audioControls.AddChild(_chantVolume);
        _chantMute = new CheckButton { Name = "chant-mute", Text = ChantUi("mute") };
        audioControls.AddChild(_chantMute);
        _chantFeedback = CultureLabel(section);
        _chantFeedback.Name = "chant-feedback";
        _chantAudio = new AudioStreamPlayer { Name = "ChantAtmospherePlayback", Bus = PresentationAudio.BusName(PresentationAudio.Channel.Stadium) };
        AddChild(_chantAudio);
        _chantAudio.Finished += () =>
        {
            PresentationAudio.Duck(false);
            _playingChant = null;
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
        Fill(_chantFixture, fixtures.Select(fixture => ($"{FormatDate(fixture.Date)} {FixtureLabel(fixture)}", fixture.Id.Value.ToString())),
            DraftField(_chantFixture));
        EnsureDraftSelection(_chantFixture);
        ShowChantPreview();

        var traditions = _simulator.ChantTraditionsOf(organization.Id);
        _chantTraditions.Text = traditions.Count > 0
            ? string.Join("\n", traditions.Select(item =>
                ChantUi("tradition", ChantName(item.MotifId, item.Name), MatchDate(item.EstablishedOn), item.CoordinatedPerformances)))
            : ChantUi("no-tradition");
        var recorded = _simulator.ChantsOf(organization.Id).Where(plan => plan.Outcome is not null)
            .OrderByDescending(plan => plan.Outcome!.PerformedOn).ThenBy(plan => plan.Id.Value).ToList();
        _chantArchive.Clear();
        _chantArchive.CustomMinimumSize = new Vector2(0, recorded.Count == 0 ? 50 : _readingKey == "bench" ? 205 : 90);
        if (recorded.Count == 0)
        {
            _recordedChant = null;
            var index = _chantArchive.AddItem(ChantUi("no-performance"));
            _chantArchive.SetItemSelectable(index, false);
        }
        else
        {
            if (recorded.All(plan => plan.Id != _recordedChant)) _recordedChant = recorded[0].Id;
            for (var index = 0; index < recorded.Count; index++)
            {
                var plan = recorded[index];
                var outcome = plan.Outcome!;
                _chantArchive.AddItem(ChantUi("performance", FormatDate(outcome.PerformedOn), ChantName(plan.MotifId, plan.MotifName),
                    ChantUi($"performance-{outcome.Performance}"), outcome.Voices.Count, outcome.CrowdIntensity));
                _chantArchive.SetItemMetadata(index, plan.Id.Value.ToString());
                if (plan.Id == _recordedChant) _chantArchive.Select(index);
            }
        }
        ShowChantAudioButton();
    }

    private void ShowChantPreview()
    {
        MarkChant(DraftField(_chantMotif));
        if (!Guid.TryParse(DraftField(_chantFixture), out var fixtureId))
        {
            _chantPreview.Text = ChantUi("no-fixture");
            SetAvailability(_rehearseChant, _chantPreview.Text);
            return;
        }

        var organizationId = GetSelectedOrganization().Id;
        var fixture = new FixtureId(fixtureId);
        var confirmed = _simulator.ChantsOf(organizationId).FirstOrDefault(plan => plan.FixtureId == fixture);
        if (confirmed is not null)
        {
            MarkChant(confirmed.MotifId);
            _chantPreview.Text = ChantUi("confirmed", ChantName(confirmed.MotifId, confirmed.MotifName), MatchDate(confirmed.ConfirmedOn), confirmed.Cost);
            SetAvailability(_rehearseChant, ChantUi("already-confirmed"));
            return;
        }
        var preview = _simulator.PreviewChant(organizationId, fixture, DraftField(_chantMotif));
        _chantPreview.Text = $"{ChantDescription(preview.Motif)}\n"
            + ChantUi("preview", preview.Motif.RehearsalDays, preview.Motif.Cost, preview.ProjectedVoices, preview.RequiredVoices)
            + (preview.EstablishedTradition ? $" | {ChantUi("established")}" : string.Empty);
        SetAvailability(_rehearseChant, preview.UnavailableReason);
    }

    private void RehearseChant() => RunCultureAction(() =>
    {
        var fixture = new FixtureId(Guid.Parse(DraftField(_chantFixture)));
        _simulator.Execute(new PrepareChantCommand(GetSelectedOrganization().Id, fixture, DraftField(_chantMotif)));
        return ChantUi("paid");
    });

    private ChantPlan SelectedChant() =>
        _simulator.ChantsOf(GetSelectedOrganization().Id).SingleOrDefault(plan => plan.Id == _recordedChant);

    private bool ChantSoundMuted => _chantMute.ButtonPressed || _chantVolume.Value <= 0 || AudioServer.IsBusMute(0);

    private void ShowChantAudioButton()
    {
        var chant = SelectedChant();
        var outcome = chant?.Outcome;
        var silent = ChantSoundMuted;
        SetAvailability(_listenToChant, outcome is not { CrowdIntensity: > 0 }
            ? ChantUi("choose-record")
            : silent ? ChantUi("sound-muted") : null);
        _chantFeedback.Text = outcome is null ? string.Empty
            : DescribeChant(chant, outcome) + (silent ? "\n" + ChantUi("sound-muted")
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
            [$"description-{ChantCatalog.TwoEndsEcho}"] = ("", "Две группы отвечают друг другу. Перед матчем нужно больше времени на репетиции."),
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
            ["preview"] = ("Rehearsal {0} day(s) | {1:0.00} units | {2} expected voices, {3} needed",
                "Репетиция · дн. {0} | {1:0.00} ед. | Голосов ожидается {2}, нужно {3}"),
            ["established"] = ("Established tradition", "Традиция группы"),
            ["paid"] = ("Rehearsal confirmed and paid.", "Репетиция подтверждена и оплачена."),
            ["choose-record"] = ("Choose a performed chant from the archive.", "Выберите запись заряда в архиве.")
        };

    private void PlayChant() => PlayChant(SelectedChant());

    private void PlayChant(ChantPlan chant)
    {
        if (chant?.Outcome is not { CrowdIntensity: > 0 } outcome || ChantSoundMuted) return;
        StopChantPlayback();
        _chantAudio.Stream = SynthesizeAtmosphere(chant.MotifId, outcome);
        _playingChant = chant.Id;
        PresentationAudio.Duck(true);
        _chantAudio.Play();
        ShowChantAudioButton();
    }

    private void StopChantPlayback()
    {
        _chantAudio.Stop();
        PresentationAudio.Duck(false);
        _playingChant = null;
    }

    private void PlayLatestNewChant(DateOnly previousDate)
    {
        if (ChantSoundMuted) return;
        var latest = _simulator.ChantsOf(GetSelectedOrganization().Id)
            .Where(item => item.Outcome is { CrowdIntensity: > 0 } result && result.PerformedOn > previousDate)
            .OrderByDescending(item => item.Outcome!.PerformedOn).ThenBy(item => item.Id.Value).FirstOrDefault();
        if (latest is null) return;
        _recordedChant = latest.Id;
        RefreshChants();
        PlayChant();
    }

    private void UpdateChantVolume()
    {
        var linear = _chantVolume.Value / _chantVolume.MaxValue;
        var silent = ChantSoundMuted;
        _chantAudio.VolumeDb = silent ? -80f : (float)(20 * Math.Log10(linear));
        if (silent) StopChantPlayback();
    }

    // Original pulse patterns rendered into short PCM clips. Intensity affects tempo and timbre and keeps each record reproducible.
    private static AudioStreamWav SynthesizeAtmosphere(string motifId, ChantOutcome outcome)
    {
        const int mixRate = 22050;
        var echo = motifId == ChantCatalog.TwoEndsEcho;
        var accents = ChantAccents(echo);
        var intensity = outcome.CrowdIntensity / 100.0;
        var beatSamples = (int)(mixRate * (0.44 - 0.16 * intensity));
        var samples = new byte[beatSamples * accents.Length * 2];
        for (var beat = 0; beat < accents.Length; beat++)
        {
            var accent = accents[beat];
            if (accent == 0) continue;
            var tone = echo && beat >= 4 ? 153.0 : 132.0;
            for (var sample = 0; sample < beatSamples; sample++)
            {
                var time = sample / (double)mixRate;
                var fraction = sample / (double)beatSamples;
                var envelope = Math.Min(1, fraction * 16) * Math.Pow(1 - fraction, 2);
                var hum = Math.Sin(2 * Math.PI * tone * time) * 0.35
                    + Math.Sin(2 * Math.PI * tone * 1.02 * time) * (0.12 + intensity * 0.17)
                    + Math.Sin(2 * Math.PI * 53 * time) * 0.26 * Math.Exp(-12 * fraction);
                var value = (short)(short.MaxValue * 0.55 * accent * envelope * hum * (0.35 + 0.55 * intensity));
                var offset = (beat * beatSamples + sample) * 2;
                samples[offset] = (byte)value;
                samples[offset + 1] = (byte)(value >> 8);
            }
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = mixRate, Data = samples };
    }
}
