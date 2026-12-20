using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // Inspect the same projection. It retains the print, masks, personal banners and visitor allocation.
    private void OpenStandReview(MarginContainer aperture, StandSectionProof stage, Fixture game, MatchdaySequence sequence,
        Choreography order, int participants, Button source, int lighting, Action restore)
    {
        if (aperture.HasNode("stand-review")) return;
        var viewport = aperture.GetViewport();
        var window = new Window { Name = "stand-review", Transient = true, Exclusive = true, Borderless = true,
            Theme = _campaignFrame, Title = FixtureLabel(game), Visible = false };
        aperture.AddChild(window);
        var sheet = new PanelContainer();
        window.AddChild(sheet);
        sheet.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TerracePresentation.UseStyle(sheet, "panel", TerraceDesign.FlatStyle(TerraceDesign.Base, TerraceDesign.Rule, 10, 8));
        var body = ColumnBody(sheet);
        var top = Columns(body, 12);
        var played = game.Result.HasValue;
        var title = BoldLabel(top, FixtureLabel(game) + (game.Result is { } result ? $"    {result.HomeGoals}–{result.AwayGoals}" : ""), 25, TerraceDesign.Text);
        title.VerticalAlignment = VerticalAlignment.Center;
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.AddThemeFontOverride("font", _displayFont);
        var weather = StandLighting(top, "review-light", sequence.Conditions);
        weather.Select(lighting);
        AddStandCamera(top,stage);
        var mask = new MarginContainer { ClipContents = true, SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddChild(mask);
        var old = stage.CustomMinimumSize;
        var ticketCaption = stage.PrintCaption;
        var place = MatchDate(game.Date) + "   /   " + _world.VenueOf(game).Ground;
        var reset = stage.BeginStandReview();
        stage.CustomMinimumSize = Vector2.Zero;
        stage.Reparent(mask,false);
        var status = Columns(body,14);
        var header = BoldLabel(status,Occasion(sequence.Pressure),18,TerraceDesign.Focus);
        header.AutowrapMode = TextServer.AutowrapMode.Off;
        var mark = order?.Design is { } print ? $"r{print.Revision}   /   " : "";
        var attendance = played ? sequence.Gate?.Group is { } group
            ? BiographyText($"Group · {group}", $"От группы · {group}")
            : BiographyText("Group attendance unknown","Явка группы неизвестна") :
            BiographyText($"Forecast · {participants}", $"Прогноз · {participants}");
        if (sequence.Gate?.Group == null && order?.Outcome is { } display)
            attendance = BiographyText($"Display crew · {display.Participants} of {order.MinimumParticipants}",
                $"Держали · {display.Participants} из {order.MinimumParticipants}");
        var facts = new[] { attendance, mark + ProgrammeStatus(order) };
        var detail = BoldLabel(status,string.Join("   /   ", facts.Where(text => text.Length > 0)),17,TerraceDesign.Text);
        detail.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var evidence=StandGateText(sequence.Gate);
        if(evidence.Length!=0)
        {
            var count=BoldLabel(body,evidence,17,TerraceDesign.Text);
            count.Name="review-gate-record";
            count.HorizontalAlignment=HorizontalAlignment.Center;
        }
        var controls = Columns(body,9);
        var index = 0;
        var beats = sequence.Beats;
        weather.ItemSelected += light => stage.ApplyLight((int)light, sequence.Conditions, beats[index].Moment);
        var progress = 0f;
        bool playing = !PresentationSettingsDialog.ReducedMotion;
        double elapsed = 0;
        var tree = GetTree();
        Button play = null, previous = null, next = null;
        OptionButton select = null;
        play = AddButton(controls,"", Toggle);
        play.Name = "review-play";
        play.CustomMinimumSize = new Vector2(112,44);
        previous = AddButton(controls,"←", () => Seek(index - 1));
        previous.Name = "review-previous";
        previous.AccessibilityName = BiographyText("Previous scene","Предыдущий эпизод");
        select = StudyOptions(controls,"review-moment",BiographyText("Stand scene","Эпизод трибуны"),
            beats.Select((b,i) => $"{i+1:00}   /   {BeatTitle(sequence,b)}").ToArray());
        select.CustomMinimumSize = new Vector2(242,44);
        select.ItemSelected += i => Seek((int)i);
        next = AddButton(controls,"→", () => Seek(index + 1));
        next.Name = "review-next";
        next.AccessibilityName = BiographyText("Next scene","Следующий эпизод");
        var legend = OverviewLabel(controls, played
            ? BiographyText("Reconstruction · goals grouped by side, no time data", "Реконструкция · голы по сторонам, время неизвестно")
            : BiographyText("Rehearsal · attendance and permission can change", "Репетиция · явка и допуск могут измениться"),16,TerraceDesign.Muted);
        legend.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        legend.VerticalAlignment = VerticalAlignment.Center;
        var back = AddButton(controls, BiographyText("Return", "К матчу") + "   Esc", Close);
        back.Name = "review-close";
        void Toggle()
        {
            if (!playing && index == beats.Count - 1) { index = 0; progress = 0; }
            playing = !playing;
            Refresh();
        }
        void Seek(int position)
        {
            playing = false;
            progress = .48f;
            index = Math.Clamp(position, 0, beats.Count - 1);
            Refresh();
        }
        void Refresh()
        {
            previous.Disabled = index == 0;
            next.Disabled = index == beats.Count - 1;
            select.Select(index);
            play.Text = playing ? BiographyText("Pause","Пауза") : index == beats.Count - 1 ?
                BiographyText("Replay","Сначала") : BiographyText("Play","Смотреть");
            stage.PrintCaption = beats[index].Moment == StandMoment.Display ? ticketCaption : place;
            stage.ApplyLight(weather.Selected, sequence.Conditions, beats[index].Moment);
            window.SetMeta("moment",beats[index].Moment.ToString());
            window.SetMeta("playing",playing);
            window.SetMeta("art_revision",order?.Design?.Revision ?? 0);
            elapsed = 0;
            Paint();
        }
        void Paint()
        {
            var beat = beats[index];
            var amount = beat.Moment == StandMoment.Display ? Mathf.SmoothStep(0,.49f,progress)
                : beat.Moment is StandMoment.Arrival or StandMoment.Entrance ? 0f :
                    beat.Moment == StandMoment.Play ? 1 - Mathf.SmoothStep(0,.42f,progress) : 0f;
            if (PresentationSettingsDialog.ReducedCrowdMotion)
                amount = beat.Moment == StandMoment.Display ? 1 : 0;
            stage.ReviewExtent(amount,beat.Moment == StandMoment.Arrival ? progress : 1, sequence.PublicStudy,
                beat.Moment == StandMoment.Display ? progress/.49f : -1);
            stage.PresentAtmosphere(beat.Layers,beat.Mood,progress,beat.Strength);
            if (playing) SoundTerrace((int)beat.Layers,beat.Mood,progress,beat.Strength,sequence.Away,participants);
            else EndTerraceSound();
        }
        void Step()
        {
            if (!playing || !window.Visible) return;
            elapsed += window.GetProcessDeltaTime();
            if (elapsed < 1.0 / 60 - .00001) return;
            progress += (float)Math.Min(.15,elapsed) / beats[index].Seconds;
            elapsed = 0;
            if (progress < 1) { Paint(); return; }
            if (index + 1 == beats.Count) { playing = false; progress = .6f; }
            else { index++; progress = 0; }
            Refresh();
        }
        tree.ProcessFrame += Step;
        window.TreeExiting += () => tree.ProcessFrame -= Step;
        void Close()
        {
            if (window.IsQueuedForDeletion()) return;
            playing = false;
            EndTerraceSound();
            stage.Reparent(aperture,false);
            stage.CustomMinimumSize = old;
            stage.PrintCaption = ticketCaption;
            stage.ReviewExtent(1,1,sequence.PublicStudy);
            reset();
            restore();
            window.Hide();
            window.QueueFree();
            source.GrabFocus();
        }
        window.CloseRequested += Close;
        window.TreeExiting += EndTerraceSound;
        window.WindowInput += e =>
        {
            if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
            if (key.Keycode == Key.Escape) { window.SetInputAsHandled(); Close(); }
        };
        window.PopupCenteredRatio(1);
        if (window.IsEmbedded())
        {
            void Fit()
            {
                if (!window.Visible) return;
                var area = (Rect2I)viewport.GetVisibleRect();
                window.Position = area.Position;
                window.Size = area.Size;
            }
            viewport.SizeChanged += Fit;
            window.TreeExiting += () => viewport.SizeChanged -= Fit;
            Fit();
        }
        Refresh();
        play.GrabFocus();
    }
}
