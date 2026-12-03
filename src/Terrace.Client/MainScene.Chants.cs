using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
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
    private ChantPlanId? _recordedChant;

    private void BuildChantSection(VBoxContainer section)
    {
        var planner = new HFlowContainer();
        section.AddChild(planner);
        _chantFixture = CultureSelect(planner, "Chant fixture");
        _chantMotif = CultureSelect(planner, "Chant");
        Fill(_chantMotif, ChantCatalog.Motifs.Select(motif => (motif.Name, motif.Id)), ChantCatalog.NorthBankPulse);
        _chantFixture.ItemSelected += _ => ShowChantPreview();
        _chantMotif.ItemSelected += _ => ShowChantPreview();
        _chantPreview = CultureLabel(section);
        _rehearseChant = AddButton(section, "Confirm chant rehearsal", RehearseChant);
        _rehearseChant.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;

        _chantTraditions = CultureLabel(section);
        _chantArchive = NewList(90);
        _chantArchive.ItemSelected += index =>
        {
            _recordedChant = new ChantPlanId(Guid.Parse(_chantArchive.GetItemMetadata((int)index).AsString()));
            ShowChantAudioButton();
        };
        section.AddChild(_chantArchive);
        var audioControls = new HFlowContainer();
        section.AddChild(audioControls);
        _listenToChant = AddButton(audioControls, "Replay atmosphere", PlayChant);
        audioControls.AddChild(new Label { Text = "Atmosphere volume" });
        _chantVolume = new HSlider { MinValue = 0, MaxValue = 100, Value = 50, Step = 1, CustomMinimumSize = new Vector2(90, 0) };
        audioControls.AddChild(_chantVolume);
        _chantMute = new CheckButton { Text = "Mute atmosphere" };
        audioControls.AddChild(_chantMute);
        _chantAudio = new AudioStreamPlayer { Name = "ChantAtmospherePlayback" };
        AddChild(_chantAudio);
        _chantVolume.ValueChanged += _ => UpdateChantVolume();
        _chantMute.Toggled += _ => UpdateChantVolume();
        UpdateChantVolume();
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
                $"{item.Name} became a tradition on {FormatDate(item.EstablishedOn)} after two coordinated performances. Total: {item.CoordinatedPerformances}."))
            : "No established chant tradition.";
        var recorded = _simulator.ChantsOf(organization.Id).Where(plan => plan.Outcome is not null)
            .OrderByDescending(plan => plan.Outcome!.PerformedOn).ThenBy(plan => plan.Id.Value).ToList();
        _chantArchive.Clear();
        if (recorded.Count == 0)
        {
            _recordedChant = null;
            var index = _chantArchive.AddItem("No performances recorded.");
            _chantArchive.SetItemSelectable(index, false);
        }
        else
        {
            if (recorded.All(plan => plan.Id != _recordedChant)) _recordedChant = recorded[0].Id;
            for (var index = 0; index < recorded.Count; index++)
            {
                var plan = recorded[index];
                var outcome = plan.Outcome!;
                _chantArchive.AddItem($"{FormatDate(outcome.PerformedOn)} | {plan.MotifName} | {outcome.Performance} | "
                    + $"{outcome.Voices.Count} voices | Intensity {outcome.CrowdIntensity}/100");
                _chantArchive.SetItemMetadata(index, plan.Id.Value.ToString());
                if (plan.Id == _recordedChant) _chantArchive.Select(index);
            }
        }
        ShowChantAudioButton();
    }

    private void ShowChantPreview()
    {
        if (!Guid.TryParse(DraftField(_chantFixture), out var fixtureId))
        {
            _chantPreview.Text = "No upcoming fixture for this organization.";
            SetAvailability(_rehearseChant, _chantPreview.Text);
            return;
        }

        var organizationId = GetSelectedOrganization().Id;
        var fixture = new FixtureId(fixtureId);
        var confirmed = _simulator.ChantsOf(organizationId).FirstOrDefault(plan => plan.FixtureId == fixture);
        if (confirmed is not null)
        {
            _chantPreview.Text = $"{confirmed.MotifName} confirmed on {FormatDate(confirmed.ConfirmedOn)}. Paid {confirmed.Cost:0.00} units.";
            SetAvailability(_rehearseChant, "A rehearsal is already confirmed for this fixture.");
            return;
        }
        var preview = _simulator.PreviewChant(organizationId, fixture, DraftField(_chantMotif));
        _chantPreview.Text = $"{preview.Motif.Description}\nRehearsal {preview.Motif.RehearsalDays} day(s) | {preview.Motif.Cost:0.00} units | "
            + $"{preview.ProjectedVoices} expected voices, {preview.RequiredVoices} needed"
            + (preview.EstablishedTradition ? " | Established tradition" : string.Empty);
        SetAvailability(_rehearseChant, preview.UnavailableReason);
    }

    private void RehearseChant() => RunCultureAction(() =>
    {
        var fixture = new FixtureId(Guid.Parse(DraftField(_chantFixture)));
        _simulator.Execute(new PrepareChantCommand(GetSelectedOrganization().Id, fixture, DraftField(_chantMotif)));
        return "Rehearsal confirmed and paid.";
    });

    private ChantPlan SelectedChant() =>
        _simulator.ChantsOf(GetSelectedOrganization().Id).SingleOrDefault(plan => plan.Id == _recordedChant);

    private void ShowChantAudioButton() => SetAvailability(_listenToChant, SelectedChant()?.Outcome is { CrowdIntensity: > 0 }
        ? null : "Choose a performed chant from the archive.");

    private void PlayChant()
    {
        var chant = SelectedChant();
        if (chant?.Outcome is not { CrowdIntensity: > 0 } outcome) return;
        _chantAudio.Stop();
        _chantAudio.Stream = SynthesizeAtmosphere(chant.MotifId, outcome);
        _chantAudio.Play();
        UpdateChantVolume();
    }

    private void PlayLatestNewChant(DateOnly previousDate)
    {
        if (_chantMute.ButtonPressed || _chantVolume.Value <= 0) return;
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
        var silent = _chantMute.ButtonPressed || linear <= 0;
        _chantAudio.VolumeDb = silent ? -80f : (float)(20 * Math.Log10(linear));
        _chantAudio.StreamPaused = silent;
    }

    // Original pulse patterns rendered into short PCM clips. Intensity affects tempo and timbre and keeps each record reproducible.
    private static AudioStreamWav SynthesizeAtmosphere(string motifId, ChantOutcome outcome)
    {
        const int mixRate = 22050;
        var echo = motifId == ChantCatalog.TwoEndsEcho;
        var accents = echo ? new[] { 1.0, 0.35, 0.0, 0.78, 0.93, 0.0, 0.58, 0.36 }
            : new[] { 0.88, 0.62, 0.0, 0.91, 0.55, 0.42, 0.0, 0.66 };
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
