using System;
using System.Linq;
using System.Collections.Generic;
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

    private void PersonalBeat(Label cue, StandVisit review, StandBeat beat, PassportStamp earlier)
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
                text = MatchDate(review.Stamp.Date)+"  /  "+review.Stamp.Ground+"  /  "+AtlasCityLabel(review.Stamp.City);
                if (earlier != null)
                    text += T(" · last here "," · прошлый выезд ") + MatchDate(earlier.Date);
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

    // Inspect the recorded minimum without leaving a paused moment. Figures in
    // the camera are read separately and never added to attendance or eligibility.
    private void FillStandRegister(PanelContainer slip, StandSectionProof stage, MatchdaySequence sequence)
    {
        var roll = sequence.Register;
        var gate = sequence.Gate.Value;
        string T(string en, string ru) => BiographyText(en,ru);
        string N(int? number) => number?.ToString("N0",UiCulture) ?? "—";
        TerracePresentation.UseStyle(slip,"panel",TerraceDesign.FlatStyle(Sheet,Ink,17,12));
        var body = ColumnBody(slip);
        body.AddThemeConstantOverride("separation",6);
        Label Line(string name,string text,Color ink,int size=18)
        {
            var line = BoldLabel(body,text,size,ink);
            line.Name = "review-count-"+name;
            line.HorizontalAlignment = HorizontalAlignment.Left;
            return line;
        }
        var heading = Line("total",T($"RECORDED ATTENDANCE   /   {N(roll.Recorded)}",
            $"ПО ЗАПИСЯМ   /   {N(roll.Recorded)} чел."),Burgundy,23);
        heading.AddThemeFontOverride("font",_displayFont);
        Rule(body,Burgundy,2);
        Line("sides",roll.Neutral
            ? T("Neutral venue   /   Both groups travelled","Нейтральное поле   /   Обе группы на выезде")
            : T($"Home   {N(roll.Home)}     ·     Visitors   {N(roll.Away)}",
                $"Хозяева   {N(roll.Home)}     ·     Гости   {N(roll.Away)}"),Ink,20);
        var report = gate.Group == null ? T("No group return", "Нет отчёта группы")
            : T($"Group   {N(gate.Group)} / {N(roll.Eligible)} eligible",
            $"От группы   {N(gate.Group)} из {N(roll.Eligible)}");
        if (gate.Independent > 0) report += T("     ·     Independently   1","     ·     Отдельно   1");
        if (roll.Others > 0) report += T($"     ·     Others   {N(roll.Others)}",$"     ·     Прочие   {N(roll.Others)}");
        Line("group",report,Ink);
        if (roll.OwnHolders.HasValue)
        {
            var hands = T($"Display crew   {N(roll.OwnHolders)}",$"Участники показа   {N(roll.OwnHolders)}");
            if (roll.PartnerHolders.HasValue)
                hands += T($"     ·     Partners   {N(roll.PartnerHolders)}",$"     ·     Партнёры   {N(roll.PartnerHolders)}");
            if (roll.SecondHolders.HasValue)
                hands += T($"     ·     Second sector   {N(roll.SecondHolders)}",$"     ·     Второй сектор   {N(roll.SecondHolders)}");
            Line("crew",hands,Burgundy);
        }
        Line("scope",T("Each person counted once. Total attendance unknown.",
            "Каждый учтён один раз. Общая посещаемость неизвестна."),MutedInk,17);
        Rule(body,RuleInk,1);
        string capacity = T($"Model seats   /   Ground   {N(roll.GroundSeats)}",$"По схеме   /   Стадион   {N(roll.GroundSeats)}");
        if (!roll.Neutral)
            capacity += T($"     ·     {(roll.Visiting ? "Away end" : "Home end")}   {N(roll.EndSeats)}",
                $"   ·   {(roll.Visiting ? "Гостевой" : "Домашний")} сектор  {N(roll.EndSeats)}");
        Line("capacity",capacity,Ink);
        var figures = Line("figures","",MutedInk,17);
        int last = -2;
        void Report()
        {
            if (!slip.Visible) return;
            int crowd = stage.GetMeta("background_marks",-1).AsInt32();
            if (last == crowd) return;
            last = crowd;
            var count = crowd < 0 ? "—" : N(crowd);
            figures.Text = T($"Illustrative background figures in this view   {count}",
                $"Условные фигуры на фоне в этом ракурсе   {count}");
        }
        slip.VisibilityChanged += Report;
        stage.BackgroundChanged += Report;
        slip.TreeExiting += () => { if (GodotObject.IsInstanceValid(stage)) stage.BackgroundChanged -= Report; };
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
        var title = BoldLabel(top, FixtureLabel(game) + (game.Result is { } result
            ? $"    {BiographyText("FT","ИТОГ")}  {result.HomeGoals}–{result.AwayGoals}" : ""), 25, TerraceDesign.Text);
        title.Name = "review-score";
        title.VerticalAlignment = VerticalAlignment.Center;
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.AddThemeFontOverride("font", _displayFont);
        // Only the duration of this reconstruction is known. Scoring minutes
        // and even the order of goals are absent from historical fixtures.
        var position = BoldLabel(top, "", 16, TerraceDesign.Focus);
        position.Name = "review-position";
        position.VerticalAlignment = VerticalAlignment.Center;
        position.AutowrapMode = TextServer.AutowrapMode.Off;
        position.AddThemeFontOverride("font", _figureFont);
        position.AccessibilityDescription = position.TooltipText = played
            ? BiographyText("Replay time. The score is the final result.",
                "Время повтора. На табло итоговый счёт.")
            : BiographyText("Preview duration. No result yet.", "Длительность репетиции. Результата ещё нет.");
        var weather = StandLighting(top, "review-light", sequence.Conditions);
        weather.Select(lighting);
        AddStandCamera(top,stage);
        var mask = new MarginContainer { ClipContents = true, SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddChild(mask);
        var old = stage.CustomMinimumSize;
        var ticketCaption = stage.PrintCaption;
        var place = MatchDate(game.Date) + "   /   " + GroundName(game);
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
        var starts = new double[beats.Count + 1];
        for (var i = 0; i < beats.Count; i++) starts[i + 1] = starts[i] + beats[i].Seconds;
        int duration = (int)Math.Ceiling(starts[^1] - .00001);
        string kind = played ? BiographyText("REPLAY","ПОВТОР") : BiographyText("PREVIEW","ПРОБА");
        var shown = -1;
        bool finished = false;
        var earlier = personal?.Stamp.Venue == MatchdayVenue.Away
            ? MatchMemorySource.EarlierTrips(_world,_world.Career).GetValueOrDefault(game.Id) : null;
        weather.ItemSelected += light => stage.ApplyLight((int)light, sequence.Conditions, beats[index].Moment);
        var progress = 0f;
        bool playing = !PresentationSettingsDialog.ReducedMotion;
        double elapsed = 0;
        var tree = GetTree();
        PanelContainer slip = null;
        Button roll = null, back = null;
        Shortcut escape = null;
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
        back = AddButton(controls, (personal == null ? BiographyText("Return", "К матчу")
            : BiographyText("Back", "Назад")) + "   Esc", Close);
        back.Name = "review-close";
        // An embedded viewport can receive keyboard input directly through the GUI chain.
        escape = new Shortcut { Events = new Godot.Collections.Array { new InputEventKey { Keycode=Key.Escape } } };
        back.Shortcut = escape;
        if (sequence.Register != null)
        {
            slip = new PanelContainer
            {
                Name = "review-count-sheet", Visible = false, CustomMinimumSize = new Vector2(585,0),
                SizeFlagsHorizontal = SizeFlags.ShrinkCenter, SizeFlagsVertical = SizeFlags.ShrinkCenter
            };
            mask.AddChild(slip);
            FillStandRegister(slip,stage,sequence);
            roll = AddButton(status,BiographyText("Attendance", "Зрители"),() =>
            {
                if (Fold()) { roll.GrabFocus(); return; }
                playing = false;
                Refresh();
                // An embedded window can deliver Escape to both the window
                // and the back button. Give the open count sole priority.
                back.Shortcut = null;
                roll.Shortcut = escape;
                slip.Show();
                roll.SetPressedNoSignal(true);
            });
            roll.ToggleMode = true;
            roll.Name = "review-count";
            roll.TooltipText = BiographyText("Pause and check recorded attendance", "Пауза и сверка посещаемости");
            roll.AccessibilityDescription = roll.TooltipText;
        }
        bool Fold()
        {
            if (slip?.Visible != true) return false;
            roll.Shortcut = null;
            slip.Hide();
            Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(back) && GodotObject.IsInstanceValid(slip) && !slip.Visible) back.Shortcut = escape;
            }).CallDeferred();
            roll.SetPressedNoSignal(false);
            return true;
        }
        void Toggle()
        {
            if (finished) { index = 0; progress = 0; finished = false; }
            playing = !playing;
            Refresh();
        }
        void Seek(int position)
        {
            playing = false;
            finished = false;
            progress = .48f;
            index = Math.Clamp(position, 0, beats.Count - 1);
            Refresh();
        }
        void Refresh()
        {
            Fold();
            previous.Disabled = index == 0;
            next.Disabled = index == beats.Count - 1;
            select.Select(index);
            if (cue != null) PersonalBeat(cue,personal,beats[index],earlier);
            play.Text = playing ? BiographyText("Pause","Пауза") : finished ?
                BiographyText("Replay","Сначала") : BiographyText("Play","Смотреть");
            stage.PrintCaption = beats[index].Moment switch
            {
                StandMoment.Display => ticketCaption,
                StandMoment.Play when stage.ChantCaption != null => stage.ChantCaption,
                _ => place
            };
            stage.ApplyLight(weather.Selected, sequence.Conditions, beats[index].Moment);
            window.SetMeta("moment",beats[index].Moment.ToString());
            window.SetMeta("playing",playing);
            window.SetMeta("art_revision",order?.Design?.Revision ?? 0);
            elapsed = 0;
            Paint();
            PresentationAudio.ReviewChanged();
        }
        void Paint()
        {
            var beat = beats[index];
            var second = finished ? duration : Math.Min(duration - 1,
                (int)Math.Floor(starts[index] + progress * beat.Seconds + .00001));
            if (shown != second)
            {
                shown = second;
                position.Text = $"{kind}  {shown / 60:00}:{shown % 60:00} / {duration / 60:00}:{duration % 60:00}";
            }
            // Run the same contact path backwards when the display comes down.
            // A seek must resolve to the same fold as uninterrupted playback.
            float lift = beat.Moment switch
            {
                StandMoment.Display => progress / .49f,
                StandMoment.Play => Mathf.Max(0, 1 - progress / stage.ReleaseBy(beat.Strength)),
                _ => -1f
            };
            var amount = lift < 0 ? 0 : Mathf.SmoothStep(0, 1, lift);
            if (PresentationSettingsDialog.ReducedCrowdMotion)
                amount = beat.Moment == StandMoment.Display ? 1 : 0;
            stage.ReviewExtent(amount,beat.Moment == StandMoment.Arrival ? progress : 1, stage.FullPublicShare,
                lift);
            stage.PresentAtmosphere(beat.Layers,beat.Mood,progress,beat.Strength);
            if (PresentationAudio.TraceReview)
                window.SetMeta("review_seconds", progress * beat.Seconds);
            if (playing)
            {
                var inPlay = beat.Moment == StandMoment.Play ? game.Id.Value : (Guid?)null;
                PlayStandBeat(sound with { PlayFixture = inPlay }, (int)beat.Layers, beat.Mood,
                    progress, beat.Strength, sequence.Away, participants);
            }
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
            if (index + 1 == beats.Count) { playing = false; finished = true; progress = .6f; }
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
            stage.ReviewExtent(1,1,stage.FullPublicShare);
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
            if (key.Keycode == Key.Escape)
            {
                window.SetInputAsHandled();
                if (Fold()) roll.GrabFocus();
                else Close();
            }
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
