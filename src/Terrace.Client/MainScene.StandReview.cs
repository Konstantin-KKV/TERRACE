using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void AddPersonalStandLink(Container links, PersonalCareer career, PersonalTrip ticket, Fixture game) =>
        AddStandVisitLink(links,game,() => _simulator.ReadPersonalStand(career.CharacterId,ticket.Id));

    private void AddStandVisitLink(Container links, Fixture game, Func<StandVisit> read)
    {
        if (read() == null) return;
        Button open = null;
        open = RoomLink(links,BiographyText("Watch my match","Мой матч"),()=>
        {
            if (open.HasNode("personal-replay") || read() is not { } review) return;
            var stand = _world.Organizations[review.Stand];
            var host = new VBoxContainer { Name="personal-replay", MouseFilter=MouseFilterEnum.Ignore };
            open.AddChild(host);
            BuildEndStage(host,stand,game,ReadGround(stand,game,out _),review.Sequence.Away,review,open);
        });
        open.Name="career-stand-review";
    }

    private void PersonalBeat(Label cue, StandVisit review, StandBeat beat)
    {
        var phase = beat.Moment;
        var ticket = (review as PersonalStand)?.Ticket;
        string T(string en,string ru) => BiographyText(en,ru);
        string status = phase.ToString();
        string text;
        switch (phase)
        {
            case StandMoment.Arrival when ticket?.Welcome?.End is { } duty:
                status = duty.Result.ToString();
                text = WelcomeText(duty.Result);
                break;
            case StandMoment.Arrival:
                text = MatchDate(review.Stamp.Date)+"  /  "+review.Stamp.Ground+"  /  "+review.Stamp.City;
                break;
            case StandMoment.Entrance:
                status = ticket?.Result?.ToString() ?? nameof(AwayDayResult.Travelled);
                text = review.Stamp.OrganizationId is { } party
                    ? T("Entered with ","Вход с группой · ")+OrganizationName(party)
                    : T("Personal ticket · stamped","Личный билет · вход подтверждён");
                break;
            case StandMoment.Play when ticket?.Scarf is { End.Result:ScarfResult.Worn } worn:
                status = "Worn";
                text = ScarfReceipt(worn);
                break;
            case StandMoment.Interval when ticket?.Interval?.End is { } meeting:
                status = meeting.Result.ToString();
                text = CharacterName(ticket.Interval.Peer)+"  /  "+IntervalText(meeting.Result);
                break;
            case StandMoment.Interval:
                text = T("A breather at half-time","Передышка в перерыве");
                break;
            case StandMoment.Response:
                text = T("In your passport · ","В паспорте · ")+review.Stamp.Ground+"  /  "+MatchDate(review.Stamp.Date);
                break;
            default:
                text = BeatTitle(review.Sequence,beat);
                break;
        }
        cue.SetMeta("status",status);
        cue.Text=text;
        cue.AccessibilityName=text;
    }

    // Inspect the same projection. It retains the print, masks, personal banners and visitor allocation.
    private void OpenStandReview(MarginContainer aperture, StandSectionProof stage, Fixture game, MatchdaySequence sequence,
        Choreography order, int participants, Button source, int lighting, Action restore, StandVisit personal = null)
    {
        if (aperture.HasNode("stand-review")) return;
        // A journal entry can belong to a different match and organization than the group planner.
        var sound = SoundForFixture(game,personal == null ? GetSelectedOrganization() : _world.Organizations[personal.Stand]);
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
        var occasion = LeagueCalendar.IsTurnaFinal(game) && sequence.Pressure == FixturePressure.Promotion
            ? BiographyText("PROMOTION FINAL", "ФИНАЛ ЗА ВЫХОД В ЛИГУ") : Occasion(sequence.Pressure);
        var header = BoldLabel(status,occasion,18,TerraceDesign.Focus);
        header.Name = "review-occasion";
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
        Label cue = null;
        if (personal != null)
        {
            cue = BoldLabel(body,"",18,TerraceDesign.Focus);
            cue.Name="review-personal";
            cue.HorizontalAlignment=HorizontalAlignment.Center;
            if (personal is PersonalStand paid)
                window.SetMeta("personal_ticket",paid.Ticket.Id.Value.ToString("N"));
            else if (personal is PartyStand ride)
                window.SetMeta("personal_away",ride.Plan.Outcome.Value.Value.ToString("N"));
            window.SetMeta("personal_stamp",personal.Stamp.HistoryId.Value.ToString("N"));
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
        if (personal != null)
        {
            var owner = _world.Career.CharacterId;
            var page = _world.Career.Keepsakes?.Find(k => k.FixtureId == game.Id && k.Kind == PassportKeepsakeKind.MatchMemory);
            var note = AddButton(controls, page == null ? BiographyText("Make a note","Записать")
                : BiographyText("My note","Моя запись"), () =>
            {
                if (window.IsQueuedForDeletion() || _world.Career is not { IsPersonalMode: true } active ||
                    active.CharacterId != owner) return;
                var source = page != null ? null : personal switch
                {
                    PersonalStand admission => _simulator.RememberedBeat(owner, admission.Ticket.Id, beats[index].Moment),
                    PartyStand journey => _simulator.RememberedPartyBeat(owner, journey.Plan.Outcome.Value, beats[index].Moment),
                    _ => null
                };
                Close();
                // Let the embedded window release its keyboard grab first.
                Callable.From(() =>
                {
                    if (!IsInsideTree() || !ReferenceEquals(_world.Career,active)) return;
                    if (page != null) OpenLifeSource(page.HistoryId,StoryKind.Matches);
                    else OpenTicketNotebook(game.Id,PassportKeepsakeKind.MatchMemory,source?.Record);
                }).CallDeferred();
            });
            note.Name = "review-memory";
            note.SetMeta("fixture_id",game.Id.Value.ToString());
            note.AccessibilityDescription = note.TooltipText = page == null
                ? BiographyText("Private match note. Only filing costs one hour.",
                    "Личная заметка о матче. На вклейку в паспорт уйдёт один час.")
                : BiographyText("Read this match in my diary","Читать об этом матче в дневнике");
        }
        var back = AddButton(controls, (personal == null ? BiographyText("Return", "К матчу")
            : BiographyText("Back", "Назад")) + "   Esc", Close);
        back.Name = "review-close";
        // An embedded viewport can receive keyboard input directly through the GUI chain.
        back.Shortcut = new Shortcut { Events = new Godot.Collections.Array { new InputEventKey { Keycode=Key.Escape } } };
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
            if (cue != null) PersonalBeat(cue,personal,beats[index]);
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
            if (playing) PlayStandBeat(sound,(int)beat.Layers,beat.Mood,progress,beat.Strength,sequence.Away,participants);
            else
            {
                _liveSound = null;
                _reviewPaused = true;
            }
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
