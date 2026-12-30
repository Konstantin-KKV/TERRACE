using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Label _assemblyDeciders, _assemblyPolicyTitle, _assemblyRecordDate;
    private Label _assemblyQuestionStatus, _assemblyBallot;
    private Button _assemblyRollLink, _findParticipant;
    private Label _assemblyHeading;
    private Control _assemblyPortraits;
    private HBoxContainer _positionKey;
    private Label _declarationKey;
    private Control _receiptPaper;
    private Label _speakerName, _speakerStanding;
    private TextureRect _speakerImage;
    private Label _assemblyRollHeading, _assemblyAgendaCaption, _assemblyActionCaption;
    private VBoxContainer _assemblyRoll, _decisionReceipt;
    private FoldableContainer _assemblyParticipants, _assemblyAdministration;
    private Control _assemblySignedFile;

    private VBoxContainer BuildAssemblyAdministration(VBoxContainer room)
    {
        _assemblyAdministration = new FoldableContainer
        {
            Name = "assembly-administration", Folded = true, Title = BiographyText(
                "Constitution, leadership and membership", "Устав, руководство и состав")
        };
        StyleRegisterCover(_assemblyAdministration);
        room.AddChild(_assemblyAdministration);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _assemblyAdministration.AddChild(body);
        return body;
    }

    private void OpenAssemblyAdministration() => _assemblyAdministration.Folded = false;

    private ShaderMaterial _assemblyFabric;
    private Control _speakingSeat;
    private Label _ballotPaper, _councilMarginTitle, _councilMargin;
    private void BuildAssemblyFront(VBoxContainer room)
    {
        var spread = new HBoxContainer { Name = "assembly-front", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 9);
        room.AddChild(spread);
        var table = Panel(spread, PaperStyle(TerraceDesign.Panel, TerraceDesign.Rule, 3, 3), 1.48f);
        table.AddThemeConstantOverride("separation", 0);
        // The room and its textiles remain visible behind the register.
        var art = OS.GetCmdlineUserArgs().Contains("--hq-shipped-art") ? null :
            PhaseSixArt.Environment("meeting-room") ?? TerraceKitArt.Crop("ref05", new Rect2(209, 154, 1034, 277));
        art ??= GD.Load<Texture2D>("res://art/room-informal.jpg");
        var stage = new Control { Name = "council-stage", CustomMinimumSize = new Vector2(0, 236), SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        table.AddChild(stage);
        var plate = TerraceKitArt.Plate(art, "council-meeting-photo");
        stage.AddChild(plate);
        _assemblyFabric = !OS.GetCmdlineUserArgs().Contains("--hq-shipped-art") &&
            art == PhaseSixArt.Environment("meeting-room") ? RoomTextiles(plate, "meeting-room") : null;
        plate.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        plate.AccessibilityName = BiographyText("Illustration of the meeting table", "Иллюстрация стола собрания");
        var cover = Panel(table, PaperStyle(Ink, Ink, 24, 14), 1f);
        var photograph = cover.GetParent<Control>();
        photograph.Name = "council-assembly-print";
        photograph.CustomMinimumSize = new Vector2(0, 254);
        table.MoveChild(photograph, 0);
        var scene = OS.GetCmdlineUserArgs().Contains("--hq-shipped-art") ? null :
            TerraceKitArt.Crop("ref05", new Rect2(209, 154, 1034, 277));
        PrintPhoto(photograph, (Texture2D)scene ?? GD.Load<Texture2D>("res://art/room-rented.jpg"), .79f, .52f);
        var ribbon = Panel(cover, PaperStyle(new Color("13130fe3"), Ink, 16, 3), 1f);
        ribbon.GetParent<Control>().SizeFlagsHorizontal = SizeFlags.ExpandFill;
        ribbon.GetParent<Control>().SizeFlagsVertical = SizeFlags.ShrinkBegin;
        _assemblyHeading = EditorialLabel(ribbon, "", 36, TerraceDesign.Text);
        _assemblyHeading.MaxLinesVisible = 2;
        _assemblyHeading.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        if (_displayFont is not null) _assemblyHeading.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        Rule(table, Burgundy, 5);
        table.MoveChild(table.GetChild(-1), 1);
        var minutes = new PanelContainer { Name = "council-table-paper", MouseFilter = MouseFilterEnum.Ignore };
        TerracePresentation.UseStyle(minutes, "panel", (StyleBox)TerraceKitArt.Skin("document", 12)
            ?? PaperStyle(new Color("dbceb4"), RuleInk, 12, 9));
        cover.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        var foot = Columns(cover, 16);
        foot.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        var margin = Panel(foot, PaperStyle(new Color("111517e6"), Ink, 15, 8), 1f);
        margin.GetParent<Control>().SizeFlagsVertical = SizeFlags.ShrinkEnd;
        _councilMarginTitle = BoldLabel(margin, string.Empty, 17, new Color("efc58d"));
        _councilMarginTitle.AddThemeFontOverride("font", _figureFont);
        _councilMargin = OverviewLabel(margin, string.Empty, 20, Sheet);
        _councilMargin.Name = "council-settlement-margin";
        minutes.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        minutes.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        minutes.CustomMinimumSize = new Vector2(245, 0);
        foot.AddChild(minutes);
        // Keep the seat labels legible against light windows and displayed textiles.
        var wash = new ColorRect { Color = new Color("100f0e83"), MouseFilter = MouseFilterEnum.Ignore };
        stage.AddChild(wash);
        wash.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _ballotPaper = OverviewLabel(minutes, "", 17, Ink);
        _ballotPaper.AddThemeFontOverride("font", _figureFont);
        _ballotPaper.HorizontalAlignment = HorizontalAlignment.Center;
        _ballotPaper.MouseFilter = MouseFilterEnum.Ignore;
        _assemblyPortraits = new Control { Name = "assembly-front-people", MouseFilter = MouseFilterEnum.Ignore };
        stage.AddChild(_assemblyPortraits);
        _assemblyPortraits.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _assemblyPortraits.Resized += ArrangeCouncilSeats;

        var journal = Panel(spread, PaperStyle(TerraceDesign.Panel, TerraceDesign.Rule, 10, 10), 1f);
        PressBand(journal, BiographyText("ON THE AGENDA", "ПОВЕСТКА ДНЯ"));
        var docket = Panel(journal, PaperStyle(TerraceDesign.Paper, TerraceDesign.Rule, 16, 12), 1f);
        docket.GetParent<Control>().SizeFlagsVertical = SizeFlags.ShrinkBegin;
        docket.Name = "council-agenda";
        docket.AddThemeConstantOverride("separation", 5);
        _assemblyAgendaCaption = BoldLabel(docket, string.Empty, 17, Burgundy);
        _assemblyPolicyTitle = EditorialLabel(docket, string.Empty, 29, Ink);
        _assemblyPolicyTitle.AddThemeFontOverride("font", _displayFont);
        _assemblyPolicyTitle.Name = "council-question";
        _assemblyRecordDate = OverviewLabel(docket, string.Empty, 17, Ink);
        Rule(docket, Ink, 2);
        _assemblyRollHeading = BoldLabel(docket, string.Empty, 21, Burgundy);
        _assemblyRollHeading.Name = "council-eligibility";
        _assemblyDeciders = OverviewLabel(docket, string.Empty, 20, Ink);
        _assemblyDeciders.Name = "council-decision-rule";
        _assemblyQuestionStatus = OverviewLabel(docket, string.Empty, 18, Ink);
        _assemblyQuestionStatus.Name = "council-declared-count";
        _assemblyBallot = OverviewLabel(docket, string.Empty, 18, Burgundy);
        _assemblyBallot.Name = "council-recorded-ballot";
        var rollLinks = new HFlowContainer();
        docket.AddChild(rollLinks);
        _assemblyRollLink = RoomLink(rollLinks, BiographyText("Read the roll", "Список участников"), ReadAssemblyRoll);
        _assemblyRollLink.Name = "council-open-roll";
        _findParticipant = RoomLink(rollLinks, BiographyText("Find by role or name", "Найти по роли или имени"), () =>
        {
            ReadAssemblyRoll();
            if (_assemblyRoll.FindChild("council-roll-search", true, false) is LineEdit search)
            {
                search.GrabFocus();
                _campaignScroll.EnsureControlVisible(search);
            }
        });
        _findParticipant.Name = "council-find-person";

        _declarationKey = BoldLabel(journal, BiographyText("DECLARED POSITIONS", "ЗАЯВЛЕННЫЕ ПОЗИЦИИ"), 16, TerraceDesign.Muted);
        _positionKey = new HBoxContainer { Name = "council-position-key" };
        _positionKey.AddThemeConstantOverride("separation", 3);
        journal.AddChild(_positionKey);
        var speaker = new HBoxContainer { Name = "council-speaker" };
        journal.AddChild(speaker);
        _speakerImage = new TextureRect
        {
            CustomMinimumSize = new Vector2(78, 78), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        speaker.AddChild(_speakerImage);
        var identity = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        speaker.AddChild(identity);
        _speakerName = BoldLabel(identity, string.Empty, 22, TerraceDesign.Text);
        _speakerName.Name = "council-speaker-name";
        _speakerStanding = OverviewLabel(identity, string.Empty, 18, TerraceDesign.Muted);
        var strip = new VBoxContainer();
        journal.AddChild(strip);
        strip.Name = "assembly-decision-strip";
        // Keep the entire decision immediately after the motion at large text scales.
        void PlaceActions()
        {
            if (IsInstanceValid(journal) && journal.IsInsideTree() && !journal.IsQueuedForDeletion()
                && IsInstanceValid(strip) && strip.GetParent() == journal && IsInsideTree())
                journal.MoveChild(strip, 2);
        }
        journal.Resized += PlaceActions;
        Callable.From(PlaceActions).CallDeferred();
        var actionLine = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        actionLine.AddThemeConstantOverride("separation", 6);
        strip.AddChild(actionLine);
        _assemblyActionCaption = BoldLabel(actionLine, string.Empty, 19, TerraceDesign.Focus);
        _assemblyActionCaption.CustomMinimumSize = new Vector2(128, 0);
        _assemblyActionCaption.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _policyButtons = new VBoxContainer { Name = "council-next-actions", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        actionLine.AddChild(_policyButtons);
        _consultReason = OverviewLabel(strip, string.Empty, 17, TerraceDesign.Muted);
        _decisionReceipt = new VBoxContainer { Name = "council-last-decision" };
        var paper = Panel(room, PaperStyle(TerraceDesign.Paper, TerraceDesign.Rule, 18, 8), 1f);
        _receiptPaper = paper.GetParent<Control>();
        paper.AddChild(_decisionReceipt);

        _assemblyParticipants = new FoldableContainer { Name = "assembly-participants", Title = string.Empty, Folded = true };
        StyleRegisterCover(_assemblyParticipants);
        room.AddChild(_assemblyParticipants);
        var records = DocumentSurface(_assemblyParticipants, "archive_folder", Sheet, 1, 16, 11);
        var returnToQuestion = RoomLink(records, BiographyText("Back to the agenda", "Вернуться к повестке"), () =>
        {
            _assemblyParticipants.Folded = true;
            _assemblyRollLink.GrabFocus();
            _campaignScroll.EnsureControlVisible(_assemblyRollLink);
        });
        returnToQuestion.Name = "council-return-to-question";
        returnToQuestion.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _assemblyRoll = new VBoxContainer { Name = "council-table", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        records.AddChild(_assemblyRoll);
        _assemblyQuestion = DocumentSurface(room, "document", Sheet, 1, 16, 11);
        _assemblySignedFile = _assemblyQuestion.GetParent<Control>();
    }

    private void OpenStandMinutes()
    {
        ShowWorkspace(Workspace.Group);
        ReadAssemblyRoll();
        Callable.From(FocusStandMinutes).CallDeferred();
    }

    private async void FocusStandMinutes()
    {
        if (!IsInsideTree() || _assemblyRoll.FindChild("stand-minutes",true,false) is not Control slip) return;
        // The entire roll can be taller than the viewport. Anchor its decision
        // after the foldout has reflowed, unless the reader has moved on.
        var tree = GetTree();
        var previous = GetViewport().GuiGetFocusOwner();
        for (var frame = 0; frame < 3; frame++)
        {
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!GodotObject.IsInstanceValid(slip) || !slip.IsVisibleInTree() ||
                !IsInsideTree() || GetViewport().GuiGetFocusOwner() != previous) return;
        }
        if (slip.FindChild("stand-testimonies",true,false) is Control accounts && accounts.IsVisibleInTree())
            accounts.GrabFocus();
        // FollowFocus may already have changed the bar while the content still
        // has its previous transform. Measure both points in the same frame.
        var paper = _campaignScroll.GetChild<Control>(0);
        _campaignScroll.ScrollVertical = Mathf.RoundToInt(slip.GlobalPosition.Y - paper.GlobalPosition.Y) - 8;
    }

    private string StandMinuteText(StandMinute m)
    {
        var title=TerracePresentation.StandTitle(m.Result,_russian);
        if(m.Motion==StandMotion.Opening)
        {
            var date=MatchDate(StandCompact.Charters[m.Group].Since);
            return title+BiographyText($" since {date}   /   Fictional group",$" с {date}   /   Вымышленная группа");
        }
        if (m.Pair is { } pair)
            return $"{MatchDate(m.On)}   /   {CharacterName(pair.Founder)} + {CharacterName(pair.Volunteer)}   /   {title}   ·   "+
                BiographyText($"{m.For} willing, {m.Against} opposed",$"готовы {m.For}, против {m.Against}");
        var mode=m.Motion==StandMotion.Archive ? BiographyText("Archive only","Только архив") :
            BiographyText("Volunteers","Добровольцы");
        return $"{MatchDate(m.On)}   /   {mode}   /   {title}   ·   "+BiographyText(
            $"{m.For} willing, {m.Against} opposed",$"готовы {m.For}, против {m.Against}");
    }

    private void StandAttendance(VBoxContainer sheet,Organization group)
    {
        if(_world.ActivityAtStand(group.Id) is not {} status) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var position=TerracePresentation.StandTitle(status.Position,_russian);
        var since=MatchDate(status.Since);
        var recent=T($"Members {status.Members} · at gatherings in the last 365 days {status.Participants}",
            $"В группе {status.Members} · участвовали во встречах за год {status.Participants}");
        OverviewLabel(sheet,position+T(" since "," с ")+since+"  /  "+recent,16,Ink).Name="stand-current";
        if(status.Position==StandPosition.New)
            OverviewLabel(sheet,T("To establish a group, bring at least two people to two matches on different days. One person must return.",
                "Для закрепления группы нужны два матча в разные дни. На каждом нужны хотя бы двое, один участник должен прийти оба раза."),16,Ink)
                .Name="stand-first-season";
        if(status.Position is StandPosition.DiasporaBased or StandPosition.Dissolved)
        {
            OverviewLabel(sheet,status.Position==StandPosition.DiasporaBased
                ? T("The readers keep their own archive. Sending a programme does not reserve match tickets.",
                    "У читателей свой архив. Отправка программки не даёт брони на матч.")
                : T("A new meeting needs willing local members. Earlier minutes stay in the archive.",
                    "Для нового собрания нужны местные участники, готовые вернуться. Старые протоколы остаются в архиве."),
                17,Ink).Name="stand-participation";
        }
        if(!StandCompact.Charters.TryGetValue(group.Id,out var charter) || _world.Compact(group.Id)==null) return;
        var folder=new FoldableContainer {Name="stand-testimonies",Folded=true,
            Title=T("Two voices at the opening meeting","Два голоса на первом собрании")};
        sheet.AddChild(folder);
        var statements=new VBoxContainer();
        folder.AddChild(statements);
        var opening=MatchDate(StandCompact.Epoch);
        OverviewLabel(statements,opening+T(" · Fictional accounts. Current positions of real groups are unknown here.",
            " · Вымышленные свидетельства. Нынешние позиции реальных групп неизвестны."),16,MutedInk).Name="stand-limits";
        foreach(var account in StandOrigins.For(group.Id))
        {
            var id=charter.Founder(account.Index);
            if(_world.Career?.CharacterId==id) continue;
            var intent=charter.Voice(id) switch
            {
                StandVoice.Hold=>T("Stay away","Не идти"),
                StandVoice.Document=>T("Archive first","Сначала архив"),
                _=>T("Ready to go","Готовность вернуться")
            };
            var who=CharacterName(id);
            BoldLabel(statements,who+"  /  "+intent,17,Burgundy);
            OverviewLabel(statements,T(account.En,account.Ru),17,Ink).Name="stand-voice-"+account.Index;
        }
    }

    private void LaterVolunteerLine(VBoxContainer sheet, Organization group)
    {
        if (_simulator.IsPlayerControlled(group.Id) && _simulator.PreviewVolunteerEvening(group.Id) is { } offer)
        {
            var names = CharacterName(offer.Member) + " · " + CharacterName(offer.Sponsor);
            var funds = Money(offer.Cash) + " → " + Money(offer.Cash - offer.Cost);
            OverviewLabel(sheet, names + "\n" + BiographyText(
                $"A later recruit can opt in at a story evening with the sponsor. The original vote stands. Group cash {funds}.",
                $"После приёма в группу можно записаться на трибуну на вечере с поручителем. Прежнее решение остаётся в силе. Касса группы {funds}."),
                18, Ink).Name = "stand-invitation-terms";
            var caption = BiographyText("Pay for the evening", "Оплатить вечер") +
                $" · {MatchDate(offer.Date)} · −{Money(offer.Cost)}";
            var pay = RoomLink(sheet, caption, () =>
            {
                RunCultureAction(() =>
                {
                    _simulator.InviteVolunteer(offer);
                    return BiographyText("The room is booked. Attendance is voluntary.",
                        "Зал оплачен. На трибуну записываются по желанию.");
                });
                Callable.From(FocusStandMinutes).CallDeferred();
            });
            pay.Name = "stand-invitation-pay";
            return;
        }
        if (_world.VolunteerEvenings.FindLast(e => e.Group == group.Id) is not { } entry) return;
        var when = _world.CommunityEvents.First(e => e.Id == entry.Meeting).EventDate;
        var outcome = entry.Reply == null ? BiographyText("Room booked. No signature yet.", "Зал оплачен. Подписи пока нет.")
            : entry.Reply.Accepted ? BiographyText("Signed up for group matches.", "Есть подпись на участие в матчах группы.")
            : BiographyText("No signature. The roll stays as it was.", "Подписи нет. Список остался прежним.");
        OverviewLabel(sheet, $"{MatchDate(when)} · {CharacterName(entry.Member)} · {outcome}", 18, Burgundy)
            .Name = "stand-invitation-status";
        RoomLink(sheet, BiographyText("Read the record", "Читать запись"),
            () => OpenArchiveRecord(entry.Reply?.Evidence ?? entry.Invitation)).Name = "stand-invitation-proof";
    }

    private void BuildStandMinutes(VBoxContainer table,Organization group)
    {
        if(_world.Compact(group.Id) is not { } last)
        {
            if(_world.IsDissolved(group.Id)) StandAttendance(table,group);
            else if(FleetbogenPress.Participates(_world,group.Id)) FleetbogenDesk(table,group);
            else if(_world.OverseasRoom()?.BranchOrganizationId==group.Id)
            {
                var room=new VBoxContainer{Name="stand-minutes"};
                table.AddChild(room);
                StandAttendance(room,group);
                ArchiveDesk(room,group);
            }
            return;
        }
        var sheet=new VBoxContainer{Name="stand-minutes"};
        table.AddChild(sheet);
        var charter=StandCompact.Charters[group.Id];
        var original=last.Motion==StandMotion.Opening && _world.ActivityAtStand(group.Id)?.Position!=last.Result;
        BoldLabel(sheet,(original ? BiographyText("At the opening · ","На старте · ") : "")+
            StandMinuteText(last),21,Burgundy).Name="stand-verdict";
        var discussion = _simulator.CompactEvening(group.Id)?.Id ?? last.Source;
        if (discussion is { } meeting && _world.StandBallotFor(meeting) is { } signedAnswer)
            ShowSignedStandAnswer(sheet, signedAnswer);
        EditorialHistory(sheet,group.Id);
        StandAttendance(sheet,group);
        string Names(StandVoice voice) => string.Join(", ",Enumerable.Range(0,4).Select(charter.Founder)
            .Where(id=>charter.Voice(id)==voice).Select(CharacterName));
        var voices=new List<string>();
        foreach(var voice in new[]{StandVoice.Hold,StandVoice.Document,StandVoice.Return})
        {
            var names=Names(voice);
            if(names.Length==0) continue;
            var intent=voice==StandVoice.Hold ? BiographyText("Stay away","Не идти") :
                voice==StandVoice.Document ? BiographyText("Archive first","Сначала архив") :
                    BiographyText("Ready to go","Готовы идти");
            voices.Add(intent+"  —  "+names);
        }
        OverviewLabel(sheet,BiographyText("Opening statements","Первые заявления")+"   /   "+string.Join("    ·    ",voices),18,Ink);
        var links=new HFlowContainer();
        sheet.AddChild(links);
        EditorialSummary(sheet,group.Id,false);
        if(last.Source!=null)
            RoomLink(links,BiographyText("First minute","Первый протокол"),
                ()=>OpenArchiveRecord(charter.Opening().Evidence().Id)).Name="first-compact";
        if (last.Pair is { } filed)
            RoomLink(links,BiographyText("Earlier meeting","Предыдущая встреча"),
                ()=>OpenArchiveRecord(filed.Earlier)).Name="joint-prior";
        if(_world.IsDissolved(group.Id)) return;
        if(last.Permits())
        {
            var count=group.Members.Count(p=>WorldState.IsCurrentMember(p.Value) && _world.TakesGroupPlace(group.Id,p.Key));
            OverviewLabel(sheet,BiographyText($"Volunteers for the stand · {count}",$"На трибуну по желанию · {count}"),18,Ink).Name="stand-active";
            LaterVolunteerLine(sheet, group);
        }
        else
        {
            var limit=_world.ThirdWitness(group.Id,_world.CurrentDate) ? 3 : 2;
            var terms=BiographyText($"Group orders paused. Private tickets are separate. Two calls, at least {limit} willing and more for than against.",
                $"Общие заказы приостановлены. Личные билеты отдельно. Два сбора, на каждом нужно {limit} добровольца и больше голосов за, чем против.");
            if(limit==3) terms+=BiographyText(" Two story evenings this year lower next year's threshold to two.",
                " Два вечера историй за год снизят порог до двух в следующем году.");
            OverviewLabel(sheet,terms,18,Ink);
            void Act(Func<string> doWork)
            {
                RunCultureAction(doWork);
                Callable.From(FocusStandMinutes).CallDeferred();
            }
            if(_simulator.CompactEvening(group.Id) is { } session)
            {
                var date=MatchDate(session.EventDate.AddDays(14));
                var end=MatchDate(session.EventDate.AddDays(42));
                OverviewLabel(sheet,BiographyText("Review window","Обсудить на совете")+$"   {date} — {end}",18,Burgundy).Name="stand-window";
                if(_simulator.PreviewStandReview(group.Id,StandMotion.Archive)!=null)
                {
                    void AddMotion(StandMotion pick,string text,string id) =>
                        RoomLink(links,text,()=>Act(()=>StandMinuteText(_simulator.ReviewStand(group.Id,pick)))).Name=id;
                    if(_simulator.PreviewStandReview(group.Id,StandMotion.JointCall) is {Pair:{ } pair} call)
                    {
                        var names=$"{CharacterName(pair.Founder)} + {CharacterName(pair.Volunteer)}";
                        OverviewLabel(sheet,names+BiographyText(
                            " · After two evenings together a founder and a new member offer to lead a trial. A second vote is still required.",
                            " · После двух общих вечеров основатель и новый участник готовы собрать группу. Для возвращения понадобится ещё одно голосование."),18,Ink).Name="joint-pair";
                        AddMotion(StandMotion.JointCall,BiographyText($"Hear both · {call.For} for / {call.Against} against",
                            $"Поддержать двоих · за {call.For} / против {call.Against}"),"stand-joint");
                    }
                    AddMotion(StandMotion.Archive,BiographyText("Keep the current decision","Оставить всё в силе"),"stand-keep");
                    if(_simulator.PreviewStandReview(group.Id,StandMotion.Volunteers) is { } vote)
                        AddMotion(StandMotion.Volunteers,BiographyText($"Call volunteers · {vote.For} for / {vote.Against} against",
                            $"Созвать желающих · за {vote.For} / против {vote.Against}"),"stand-call");
                    else OverviewLabel(sheet,BiographyText("A call needs the same members, a leader, trust of 40 and 60 in reserve.",
                        "Для сбора нужны прежний состав встречи, лидер, доверие от 40 и 60 в кассе."),18,Burgundy);
                }
            }
            else if(_world.CommunityEvents.FirstOrDefault(e=>e.OrganizationId==group.Id &&
                e.Kind==CommunityEventKind.Culture && e.Outcome==null) is { } pending)
                OverviewLabel(sheet,BiographyText("Story evening booked","Вечер историй оплачен")+"   /   "+MatchDate(pending.EventDate),
                    18,Burgundy).Name="stand-booked";
            else if(_simulator.NextStandEvening(group.Id) is { } q)
            {
                var text=BiographyText("Book story evening","Оплатить вечер историй")+$"   /   {MatchDate(q.Date)}   /   −{Money(q.Cost)}";
                var pay=RoomLink(links,text,()=>Act(()=>
                {
                    _simulator.ScheduleCommunityEvent(group.Id,CommunityEventKind.Culture,CommunityEventScale.Local,q.Date,null);
                    return text;
                }));
                pay.Name="stand-book";
                pay.Disabled=q.Funding.First(f=>f.FundId==null).UnavailableReason!=null;
                OverviewLabel(sheet,BiographyText($"After booking · {Money(group.Cash-q.Cost)}. Review in 14 to 42 days after the evening.",
                    $"После оплаты · {Money(group.Cash-q.Cost)}. Обсуждение через 14–42 дня после вечера."),17,Ink);
            }
        }
        if(group.Id==ArchiveLetter.Home.Group) ArchiveDesk(sheet,group);
        YearbookDesk(sheet,group);
        Rule(sheet,Burgundy,2);
    }

    private void EditorialHistory(VBoxContainer sheet,OrganizationId owner)
    {
        if(EditorialRegister.Context(_world,owner) is not { } book) return;
        var heading=BiographyText("Historical context","Историческая справка");
        var line=OverviewLabel(sheet,heading+"   /   "+string.Join(" ",book.History.Select(n=>_russian ? n.Ru : n.En)),17,Ink);
        line.Name="editorial-history";
        line.TooltipText=string.Join("\n",book.History.Select(n=>n.Outlet+"   ·   "+MatchDate(n.Published)));
        line.MouseFilter=MouseFilterEnum.Pass;
        var text=BiographyText("Fictional group · individual statements","Вымышленная группа · мнения участников");
        BoldLabel(sheet,text,17,Burgundy).Name="editorial-fiction";
    }

    private void FleetbogenDesk(VBoxContainer table,Organization group)
    {
        var desk=new VBoxContainer{Name="stand-minutes"};
        table.AddChild(desk);
        var edition=_world.GroupEdition(group.Id,_world.CurrentDate.Year);
        var members=group.Members.Where(m=>WorldState.IsCurrentMember(m.Value))
            .OrderBy(m=>m.Key.Value).Select(m=>m.Key).ToList();
        string Names(Func<PressStatement,bool> supports) => string.Join(", ",members.Where(id=>
            FleetbogenPress.Declared(_world,group.Id,id) is { } view && supports(view)).Select(CharacterName));
        var heading=BiographyText("HAMBURG   /   THE BACK PAGE","ГАМБУРГ   /   ПОСЛЕДНЯЯ ПОЛОСА");
        BoldLabel(desk,heading+"     ·     "+OrganizationName(group.Id),21,Burgundy).Name="press-heading";
        if(edition==null)
        {
            EditorialHistory(desk,group.Id);
            var hall=Names(s=>s.SharedHall);
            var signers=Names(s=>s.TicketAppeal);
            var hold=Names(s=>!s.Advertising);
            if(hall.Length!=0) OverviewLabel(desk,BiographyText("Share the hall fee","За взнос на зал")+"   /   "+hall,18,Ink);
            if(signers.Length!=0) OverviewLabel(desk,BiographyText("For affordable tickets","За доступные билеты")+"   /   "+signers,18,Ink);
            if(hold.Length!=0) OverviewLabel(desk,BiographyText("Will sit out sponsored evenings","Не придут на встречи с рекламой")+"   /   "+hold,18,Ink);
        }
        var pending=_world.CommunityEvents.FirstOrDefault(e=>e.OrganizationId==group.Id &&
            e.Kind==CommunityEventKind.Culture && e.Outcome==null);
        if(pending!=null)
            OverviewLabel(desk,BiographyText("Story evening paid","Вечер историй оплачен")+"   /   "+
                MatchDate(pending.EventDate)+"   ·   "+Money(pending.Cost),18,Burgundy).Name="press-reserved";
        else if(_simulator.NextPressEvening(group.Id) is { } q)
        {
            var bar=new HBoxContainer();
            desk.AddChild(bar);
            var text=BiographyText("Book story evening","Оплатить вечер историй")+$"   /   {MatchDate(q.Date)}   ·   −{Money(q.Cost)}";
            var book=RoomLink(bar,text,()=>
            {
                RunCultureAction(()=>
                {
                    _simulator.ScheduleCommunityEvent(group.Id,CommunityEventKind.Culture,CommunityEventScale.Local,q.Date,null);
                    return text;
                });
                Callable.From(FocusStandMinutes).CallDeferred();
            });
            book.Name="press-book";
            book.Disabled=q.Funding.First(f=>f.FundId==null).UnavailableReason!=null;
            var forecast=BiographyText($"Expected {q.ExpectedParticipants} · need {q.Required} · {q.EstimatedImpact} stories",
                $"Ждём {q.ExpectedParticipants} · нужно {q.Required} · историй {q.EstimatedImpact}");
            var estimate=OverviewLabel(bar,forecast,17,book.Disabled || q.ExpectedParticipants<q.Required ? Burgundy : Ink);
            estimate.Name="press-forecast";
            estimate.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            estimate.VerticalAlignment=VerticalAlignment.Center;
        }
        if(edition==null && !_world.CommunityEvents.Any(e=>YearbookImprint.SourceValid(e,group.Id,_world.CurrentDate)))
            OverviewLabel(desk,BiographyText("Archive a story evening to put a yearbook to the vote.",
                "Соберите истории на встрече, чтобы вынести выпуск на голосование."),17,Ink);
        if(edition!=null && edition.Style!=IndexStyle.Type)
        {
            var when=edition.Day==_world.CurrentDate ? BiographyText("New bookings from tomorrow","Для брони с завтрашнего дня")
                : BiographyText("Local evenings until 31 December","Местные встречи по 31 декабря");
            OverviewLabel(desk,when+"   /   "+PressEffect(edition.Style),18,Ink).Name="press-effect";
        }
        YearbookDesk(desk,group);
        Rule(desk,Burgundy,2);
    }

    private string PressEffect(IndexStyle style)=>style switch
    {
        IndexStyle.BackPage=>BiographyText("A sponsor pays part of the bill. Opponents of ads skip local evenings.",
            "Спонсор покроет часть расходов. Противники рекламы пропустят местные встречи."),
        IndexStyle.Hall=>BiographyText("Hall contribution included. Save 12 per local evening. Break even at three.",
            "Взнос на зал включён. Экономия 12 за местную встречу. Взнос окупится за три встречи."),
        IndexStyle.Appeal=>BiographyText("Two signers at a local evening add two interviews on ticket prices.",
            "Если придут двое подписавших письмо, запишем ещё два интервью о ценах на билеты."),
        _=>BiographyText("No sponsor or commitments.","Без рекламы и обязательств.")
    };

    private string EditionStyle(IndexStyle style)=>style switch
    {
        IndexStyle.Hall=>BiographyText("Shared hall fee","Взнос на зал"),
        IndexStyle.BackPage=>BiographyText("Back-page ad","Реклама на обороте"),
        IndexStyle.Appeal=>BiographyText("Open letter on ticket prices","Письмо о ценах на билеты"),
        IndexStyle.Country=>BiographyText("State flag by the country of publication","Флаг у страны издания"),
        IndexStyle.Artwork=>BiographyText("Historical flag with a caption","Исторический флаг с пояснением"),
        _=>BiographyText("Type only","Только текст")
    };

    private string EditionLine(YearbookImprint item)
    {
        var line=EditionStyle(item.Style)+"   /   "+BiographyText(
            $"{item.Support} of {item.Total} for · need {item.Required}",
            $"за {item.Support} из {item.Total} · нужно {item.Required}");
        if(item.Rule==GovernanceKind.SingleLeader) line+=BiographyText(" · weighted"," · с учётом веса");
        return line+(item.Accepted() ? BiographyText(" · printed"," · напечатано") : BiographyText(" · declined"," · отклонено"));
    }

    private void YearbookDesk(VBoxContainer sheet,Organization group)
    {
        var year=_world.CurrentDate.Year;
        var votes=_world.Imprints.Where(v=>v.Owner==group.Id && v.Day.Year==year).ToArray();
        var offers=Enum.GetValues<IndexStyle>().Select(s=>_simulator.YearbookProposal(group.Id,s))
            .OfType<YearbookImprint>().ToArray();
        if(votes.Length==0 && offers.Length==0) return;
        var area=new VBoxContainer{Name="imprint-desk"};
        sheet.AddChild(area);
        var label=BiographyText("GROUP YEARBOOK","ЕЖЕГОДНИК ГРУППЫ");
        BoldLabel(area,label+"   /   "+year,19,Burgundy);
        foreach(var vote in votes)
            RoomLink(area,EditionLine(vote),()=>OpenArchiveRecord(vote.Entry().Id)).Name="imprint-decision-"+vote.Style;
        if(offers.Length==0)
        {
            RoomLink(area,BiographyText("Read this edition","Открыть выпуск"),()=>OpenAccounts("honours")).Name="imprint-book";
            return;
        }
        var meeting=_world.CommunityEvents.Single(e=>e.Id==offers[0].Source);
        var local=FleetbogenPress.Participates(_world,group.Id);
        var cost=Money(YearbookImprint.Cost);
        if(local)
        {
            var cash=Money(group.Cash);
            var rule=offers[0].Rule switch
            {
                GovernanceKind.Democratic=>BiographyText("Member vote","Голосуют участники"),
                GovernanceKind.CollectiveCouncil=>BiographyText("Council seats","Голосует совет"),
                _=>BiographyText("Editorial consent by weight","Вес голосов по выпуску")
            };
            var quorum=offers[0].Required+" / "+offers[0].Total;
            OverviewLabel(area,rule+BiographyText($" · need {quorum}   /   ",$" · нужно {quorum}   /   ")+BiographyText(
                $"Cash {cash}. One paid issue on approval. Terms start tomorrow and end 31 December.",
                $"В кассе {cash}. Оплата одного выпуска при одобрении. Условия действуют с завтрашнего дня по 31 декабря."),17,Ink);
        }
        else OverviewLabel(area,MatchDate(meeting.EventDate)+BiographyText(
            $" · Story evening. Vote for one edition. Approval spends {cost}. No charge for a refusal.",
            $" · Вечер историй. Выберите один выпуск. При одобрении спишем {cost}. При отказе списаний нет."),17,Ink);
        Container row=local ? new VBoxContainer() : new HFlowContainer();
        area.AddChild(row);
        foreach(var proposal in offers)
        {
            Container actions=row;
            var caption=EditionStyle(proposal.Style);
            if(local)
            {
                actions=new HBoxContainer();
                row.AddChild(actions);
                caption+="   ·   −"+Money(proposal.Price());
            }
            var button=RoomLink(actions,caption,()=>
            {
                RunCultureAction(()=>EditionLine(_simulator.DecideYearbook(proposal)));
                Callable.From(()=> {
                    if(_assemblyRoll.FindChild("imprint-desk",true,false) is Control focus && focus.IsVisibleInTree())
                        _campaignScroll.EnsureControlVisible(focus);
                }).CallDeferred();
            });
            button.Name="imprint-vote-"+proposal.Style;
            button.Disabled=group.Cash<proposal.Price();
            if(local)
            {
                button.CustomMinimumSize=new Vector2(369,0);
                button.SizeFlagsHorizontal=SizeFlags.ShrinkBegin;
                OverviewLabel(actions,PressEffect(proposal.Style),17,Ink).SizeFlagsHorizontal=SizeFlags.ExpandFill;
            }
        }
    }

    private string LetterText(ArchiveLetter letter)
    {
        var day=_world.CommunityEvents.Single(e=>e.Id==letter.Source).EventDate;
        var text=letter.Edition switch
        {
            LetterEdition.FirstCopy=>BiographyText("Nina Rudak filed a copy in Berlin.","Нина Рудак приняла копию в архив Берлина."),
            LetterEdition.SecondCopy=>BiographyText("Ihar Savich and Marta Klim offered to help Nina.",
                "Игорь Савич и Марта Клим предложили Нине помощь с архивом."),
            _=>BiographyText("The readers sent their own Berlin programme to Novopolotsk.",
                "Читатели отправили свою берлинскую программку в Новополоцк.")
        };
        return MatchDate(day)+"   /   "+text;
    }

    private void ArchiveDesk(VBoxContainer sheet,Organization group)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var parent=ArchiveLetter.Home.Group;
        var local=group.Id!=parent;
        var branch=_world.OverseasRoom();
        var count=_world.ArchiveLetters.Count;
        var box=new VBoxContainer{Name="archive-desk"};
        sheet.AddChild(box);
        BoldLabel(box,T("NOVOPOLOTSK   /   BERLIN     ·     Programmes by post",
            "НОВОПОЛОЦК   /   БЕРЛИН     ·     Программки по почте"),19,Burgundy);
        foreach(var letter in _world.ArchiveLetters)
        {
            if(local && letter.Edition!=LetterEdition.Reply) continue;
            var issue=_world.CommunityEvents.Single(e=>e.Id==letter.Source);
            RoomLink(box,LetterText(letter),()=>OpenArchiveRecord(letter.Paper(issue).Id)).Name="archive-edition-"+letter.Edition;
        }
        if(!_simulator.IsPlayerControlled(group.Id)) return;
        var row=new HFlowContainer();
        box.AddChild(row);
        void ActionAtDesk(Func<string> action)
        {
            RunCultureAction(action);
            Callable.From(()=> {
                if(_assemblyRoll.FindChild("archive-desk",true,false) is Control focus && focus.IsVisibleInTree())
                    _campaignScroll.EnsureControlVisible(focus);
            }).CallDeferred();
        }
        if(branch!=null)
        {
            var other=local ? parent : branch.BranchOrganizationId;
            var target=_world.Organizations[other];
            var rate=branch.IsAffiliated ? BranchPolicy.RemittancePercent(branch.Autonomy) : 0;
            OverviewLabel(box,branch.IsAffiliated
                ? T($"Berlin keeps the copies. HQ receives {rate}% of local dues. No match trips.",
                    $"Копии хранятся в Берлине. В штаб идёт {rate}% местных взносов. Выездов на матчи нет.")
                : T("The reading room is independent.","Читальня стала самостоятельной."),17,Ink);
            if(!branch.IsAffiliated) return;
            if(!local && count==2 && target.Cash<35m &&
                _simulator.AllocationUnavailableReason(parent,other,35m,null)==null)
                RoomLink(row,T("Grant 35 to the reading room","Выделить читальне 35"),()=>ActionAtDesk(()=>
                {
                    _simulator.AllocateBranchBudget(parent,other,35m,null);
                    return T("Berlin received 35.","Берлин получил 35.");
                })).Name="desk-grant";
            if(!_world.IsDissolved(other))
                RoomLink(row,local ? T("Run Novopolotsk","Управлять группой в Новополоцке")
                    : T("Run the Berlin room","Управлять читальней в Берлине"),()=>
                {
                    for(int i=0;i<_organizationSelector.ItemCount;i++)
                        if(_organizationSelector.GetItemMetadata(i).AsString()==other.Value.ToString())
                        {
                            OnOrganizationSelected(i);
                            OpenStandMinutes();
                            return;
                        }
                }).Name="desk-switch";
            if(count==3) ReadingVisitDesk(box,group,ActionAtDesk);
            if(!local || count==3) return;
        }
        if(_simulator.NextArchiveLetter(group.Id) is { } offer)
        {
            var issue=_world.CommunityEvents.Single(e=>e.Id==offer.Source);
            var to=local ? T("Send to Novopolotsk","Отправить в Новополоцк") : T("Send to Berlin","Отправить в Берлин");
            var date=MatchDate(issue.EventDate);
            RoomLink(row,to+"   /   "+date,()=>ActionAtDesk(()=>
            {
                _simulator.PostArchiveLetter(group.Id,offer);
                return LetterText(offer);
            })).Name="desk-post";
            OverviewLabel(box,T("A copy only. The original stays here. Send by ","Оригинал останется здесь. Отправить копию до ")+
                MatchDate(DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,issue.EventDate.DayNumber+28))),17,Ink);
        }
        else if(local)
        {
            if(_world.CommunityEvents.FirstOrDefault(e=>e.OrganizationId==group.Id && e.Kind==CommunityEventKind.Culture &&
                e.Outcome==null) is { } pending)
                OverviewLabel(box,T("Berlin story evening","Вечер историй в Берлине")+"    /    "+MatchDate(pending.EventDate),
                    17,Ink).Name="desk-pending";
            else if(_simulator.NextRoomEvening(group.Id) is { } next)
            {
                var date=MatchDate(next.Date);
                var pay=RoomLink(row,T("Berlin story evening","Вечер историй в Берлине")+"   /   "+date+"   /   −"+Money(next.Cost),
                    ()=>ActionAtDesk(()=>
                    {
                        _simulator.ScheduleCommunityEvent(group.Id,CommunityEventKind.Culture,CommunityEventScale.Local,next.Date,null);
                        return date;
                    }));
                pay.Name="desk-book";
                pay.Disabled=next.Funding[0].UnavailableReason!=null;
                OverviewLabel(box,T("Local cash ","Местная касса ")+Money(group.Cash)+T(" · Nina and another reader must attend.",
                    " · Нужны Нина и ещё один читатель."),17,Ink);
            }
        }
        else if(count<2)
            OverviewLabel(box,T("Send copies from two local story evenings with Katsiaryna. Leave a week after the first letter. No return to the stand is required.",
                "Вышлите копии с двух вечеров историй с Кацяриной. После письма нужна неделя. Возвращаться на трибуну необязательно."),17,Ink);
        else
        {
            foreach(var autonomy in new[]{BranchAutonomy.Supervised,BranchAutonomy.SelfGoverning})
            {
                var share=BranchPolicy.RemittancePercent(autonomy);
                var tag=autonomy==BranchAutonomy.Supervised ? T("HQ oversight","Под контролем штаба") : T("Local control","Самоуправление");
                var open=RoomLink(row,tag+" · "+share+"%",()=>ActionAtDesk(()=>
                    _simulator.FoundBranch(parent,ArchiveLetter.Site,ArchiveLetter.Curator,autonomy)
                        ? T("Reading room founded.","Читальня открыта.") : T("No majority or too few founders.","Не хватило голосов или учредителей.")));
                open.Name="desk-"+autonomy;
                open.Disabled=_simulator.FoundingUnavailableReason(parent,ArchiveLetter.Site,ArchiveLetter.Curator,autonomy)!=null;
            }
            OverviewLabel(box,T("Vote on a branch led by Nina. Three readers must agree. Choose the share of dues for HQ.",
                "Голосование за отделение во главе с Ниной. Нужны три читателя. Выберите долю взносов для штаба."),17,Ink);
        }
    }

    private void BindCouncilCredit(TextureRect view,CharacterId id)
    {
        view.SetMeta("portrait_id",id.Value.ToString());
        // The speaker frame is reused when the player moves to another person.
        // Do not leave a previous illustration credit on a photograph or initials.
        view.AccessibilityName=CharacterName(id);
        foreach(var key in new[]{"portrait_sheet","portrait_cell","portrait_kind"})
            if(view.HasMeta(key)) view.RemoveMeta(key);
        if (ChosenIllustration(id) is { } art)
        {
            if (CircuitPortraits.Texture(art.Number,art.Sha256)!=null) ApplyCircuitCredit(view,id,art);
            else MissingPrint(view,id,art.Number);
        }
    }

    private void ReadAssemblyRoll()
    {
        _assemblyParticipants.Folded = false;
        var back = _assemblyParticipants.FindChild("council-return-to-question", true, false) as Button;
        if (back is null) return;
        back.GrabFocus();
        _campaignScroll.EnsureControlVisible(back);
    }

    private void ShowLastCouncilDecision(Organization organization, bool show)
    {
        ClearChildren(_decisionReceipt);
        _receiptPaper.Visible = false;
        if (!show) return;
        var settled = _world.PolicyDisputes.Where(q => q.OrganizationId == organization.Id
            && q.Status == PolicyDisputeStatus.Settled && q.SettledHistoryId.HasValue)
            .OrderByDescending(q => q.SettledOn).FirstOrDefault();
        if (settled?.SettledPosition is not { } position || settled.SettledOn is not { } day
            || settled.SettledHistoryId is not { } record || _simulator.HistoryTextFor(record, organization.Id) is null) return;
        _receiptPaper.Visible = true;
        Rule(_decisionReceipt, Burgundy, 2);
        BoldLabel(_decisionReceipt, BiographyText("LAST SIGNED DECISION", "ПОСЛЕДНЕЕ РЕШЕНИЕ") + " · " + OverviewDate(day), 16, Burgundy);
        EditorialLabel(_decisionReceipt, PolicyPositionTitle(settled.PolicyId, position, settled.Label(position)), 23, Ink);
        if (settled.PolicyId == TerraceMandate.Id)
            OverviewLabel(_decisionReceipt, MandateTerms(position), 18, Ink).Name = "council-neutrality-terms";
        if (settled.PolicyId == GovernancePolicy.ClubFundedMaterials)
        {
            var terms = position == PolicyPosition.For
                ? BiographyText($"No cash on a vote. Pay for a new solo home display first. One complete set of flags or cards can be reimbursed within {ClubMaterials.Days} days of the match.",
                    $"Решение не пополняет кассу. Сначала оплатите новый домашний показ своей группы. Один полный показ флагов или карточек возместят в течение {ClubMaterials.Days} дней с матча.")
                : BiographyText("Self-funded. The group pays when it orders.", "За свой счёт. Группа платит при заказе.");
            var fulfilled = _world.Choreographies.Any(c => c.ClubPayment?.Agreement == settled.Id);
            if (fulfilled) terms = BiographyText("One invoice settled. The offer is closed.", "Расход возмещён. Предложение закрыто.");
            var effect = OverviewLabel(_decisionReceipt, terms, 18, Ink);
            effect.Name = "council-materials-terms";
            effect.SetMeta("history_id", record.Value.ToString("N"));
            var home = _simulator.UpcomingMatchdays(organization.Id).FirstOrDefault(f =>
                f.Kind == FootballFixtureKind.Club && f.HomeClubId == organization.ClubId
                && _simulator.ChoreographyFor(organization.Id, f.Id) is null);
            if (!fulfilled && home is not null)
                RoomLink(_decisionReceipt, BiographyText("Estimate materials", "Рассчитать материалы") +
                    " · " + OverviewDate(home.Date), () => OpenStandWorkshopForFixture(home.Id)).Name = "council-cost-stand";
        }
        var career = _world.Career;
        if (career?.Duties?.Any(d => d.Kind == CareerDutyKind.TableQuestion && d.Group == organization.Id && d.Subject == settled.Id.Value) == true)
        {
            var author = career.CharacterId;
            var proposer = BiographyText("Motion by ", "Вопрос внёс участник · ") + CharacterName(author);
            if (organization.Members.ContainsKey(author))
                RoomLink(_decisionReceipt, proposer, () => OpenMemberProfile(author)).Name = "council-proposer-profile";
            else OverviewLabel(_decisionReceipt, proposer, 17, Ink);
            var issue = _world.FanzineIssues.Where(i => i.OrganizationId == organization.Id && i.EditorId == author && i.PublishedOn > day)
                .OrderBy(i => i.PublishedOn).FirstOrDefault();
            if (issue is not null)
            {
                OverviewLabel(_decisionReceipt, BiographyText("Separate print order", "Отдельный заказ в печать") + " · " + OverviewDate(issue.PublishedOn), 16, MutedInk);
                RoomLink(_decisionReceipt, issue.Title, () => OpenPrintedFanzine(issue.Id)).Name = "council-later-edition";
            }
        }
        RoomLink(_decisionReceipt, Ui("assembly-open-minutes"), () => OpenArchiveRecord(record)).Name = "council-signed-record";
    }

    private Button _memberSignedMotion;
    private EventId? _shownSignedMotion;

    private void ShowMemberSignedMotion(CharacterId member, Organization organization)
    {
        if (_memberSignedMotion is not null) _memberSignedMotion.Visible = false;
        _shownSignedMotion = null;
        if (_world.Career is not { } career || career.CharacterId != member || career.Duties is null) return;
        var proposed = career.Duties.Where(d => d.Kind == CareerDutyKind.TableQuestion && d.Group == organization.Id)
            .Select(d => d.Subject).ToHashSet();
        if (proposed.Count == 0) return;
        var question = _world.PolicyDisputes.Where(q => q.OrganizationId == organization.Id && proposed.Contains(q.Id.Value)
            && q.Status == PolicyDisputeStatus.Settled && q.SettledHistoryId.HasValue)
            .OrderByDescending(q => q.SettledOn).FirstOrDefault();
        if (question?.SettledHistoryId is not { } record || _simulator.HistoryTextFor(record, organization.Id) is null) return;
        _shownSignedMotion = record;
        if (_memberSignedMotion is null)
        {
            _memberSignedMotion = RoomLink(_memberProfile.GetParent<Container>(), "", () =>
            {
                if (_shownSignedMotion is { } id) OpenArchiveRecord(id);
            });
            _memberSignedMotion.Name = "assembly-member-signed-motion";
            _memberSignedMotion.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _memberSignedMotion.Alignment = HorizontalAlignment.Left;
            _memberSignedMotion.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        _memberSignedMotion.Text = BiographyText("Filed motion", "Внесённый вопрос") + " · " + PolicyTitle(question.PolicyId, question.Title);
        _memberSignedMotion.Visible = true;
    }

    private Button DocketAction(string label, string id, Action action)
    {
        var button = AddButton(_policyButtons, label, action);
        button.Name = id;
        button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        button.Alignment = HorizontalAlignment.Left;
        if (_policyButtons.GetChildCount() == 1) StylePrimaryAdvance(button);
        else TerraceDesign.ApplyNavButtonStyles(button, TerraceDesign.ResolveClubTheme(_world.Clubs[GetSelectedOrganization().ClubId]));
        return button;
    }

    private void ShowCouncilMargin(Organization organization, GovernanceView view, PolicyDispute policy)
    {
        var seats = view.BallotSeats;
        if (policy != null)
        {
            _councilMarginTitle.Text = BiographyText("EFFECT OF THE DECISION", "ЧТО ИЗМЕНИТСЯ");
            _councilMargin.Text = MotionTerms(policy.PolicyId);
            return;
        }
        var leadership = _simulator.ViewLeadership(organization.Id);
        if (leadership.Open is null)
        {
            var count = view.Policies.Count(item => item.UnavailableReason is null);
            _councilMarginTitle.Text = BiographyText("BUSINESS OF THE GROUP", "ДЕЛА ГРУППЫ");
            _councilMargin.Text = count > 0
                ? BiographyText($"Motions available: {count}. Put one on the agenda to hear members’ positions.",
                    $"Доступно инициатив — {count}. Внесите вопрос, чтобы узнать позиции участников.")
                : BiographyText("No new motions. Review the roll and the minutes of past decisions.",
                    "Новых инициатив нет. Можно проверить состав и прочитать протоколы.");
            return;
        }
        _councilMarginTitle.Text = BiographyText("LEADERSHIP TERMS", "СОГЛАШЕНИЕ О РУКОВОДСТВЕ");
        if (view.SettlementVotesRequired is { } threshold)
        {
            var spare = seats.Count - threshold;
            _councilMargin.Text = spare == 0
                ? BiographyText("Every seat must agree. One refusal leaves the question open.",
                    "Нужно согласие всех. Даже один отказ оставит вопрос открытым.")
                : BiographyText($"Agreement needs {threshold} votes. At most {spare} can withhold consent.",
                    $"Нужно голосов за соглашение — {threshold}. Без согласия могут остаться не более {spare}.");
            return;
        }
        _councilMargin.Text = organization.Governance == GovernanceKind.SingleLeader
            ? DecidersText(organization, view.Deciders)
            : BiographyText("There are no voting seats in the current group.", "В группе пока нет участников с правом голоса.");
    }

    private void RenderAssemblyDocket(Organization organization, GovernanceView view, PolicyDispute policy,
        PolicyDisputeView dispute, IReadOnlyDictionary<CharacterId, DeclaredStance> stances)
    {
        ShowCouncilMargin(organization, view, policy);
        _assemblyHeading.Text = OrganizationName(organization.Id).ToUpper(UiCulture);
        _assemblyHeading.TooltipText = organization.Name;
        int count = organization.Members.Count(entry => WorldState.IsCurrentMember(entry.Value));
        var heading = organization.Governance switch
        {
            GovernanceKind.SingleLeader => BiographyText("LEADERSHIP", "РУКОВОДСТВО"),
            GovernanceKind.CollectiveCouncil => BiographyText("COUNCIL SESSION", "ЗАСЕДАНИЕ СОВЕТА"),
            _ when count <= 6 => BiographyText("GROUP MEETING", "ВСТРЕЧА ГРУППЫ"),
            _ => BiographyText("GENERAL ASSEMBLY", "ОБЩЕЕ СОБРАНИЕ")
        };
        _assemblyAgendaCaption.Text = heading + " · " + OverviewDate(_world.CurrentDate);
        _assemblyActionCaption.Text = dispute is null ? BiographyText("New business", "Внести вопрос") : BiographyText("On this question", "По этому вопросу");
        _assemblyPolicyTitle.Text = dispute is null ? BiographyText("No open question", "Открытых вопросов нет") : PolicyTitle(policy.PolicyId, dispute.Title);
        _assemblyRecordDate.Visible = dispute is not null;
        if (dispute is not null) _assemblyRecordDate.Text = BiographyText($"Raised {MatchDate(dispute.RaisedOn)} · No deadline", $"Внесено {MatchDate(dispute.RaisedOn)} · Без срока");
        ShowLastCouncilDecision(organization, dispute is null);
        ShowMaterialsOffer(organization);
        _assemblyRollHeading.Text = GovernanceLabel(organization.Governance);
        if (dispute is not null && view.SettlementVotesRequired is { } required)
            _assemblyRollHeading.Text += BiographyText($" · Needs {required} of {view.BallotSeats.Count} votes", $" · Нужно голосов — {required} из {view.BallotSeats.Count}");
        _assemblyDeciders.Text = organization.Governance switch
        {
            GovernanceKind.Democratic => BiographyText("Voting members decide by a majority.", "Решает большинство участников с правом голоса."),
            GovernanceKind.CollectiveCouncil => BiographyText("Two thirds of the council must agree.", "Решение принимают две трети совета."),
            _ => DecidersText(organization, view.Deciders)
        };
        _assemblyDeciders.TooltipText = DecidersText(organization, view.Deciders);
        _assemblyDeciders.MouseFilter = MouseFilterEnum.Pass;
        _assemblyQuestionStatus.Visible = dispute is not null;
        _assemblyQuestionStatus.Text = dispute is null ? string.Empty : BiographyText(
            $"Declarations on file: {stances.Count} of {view.Authority.Count} full members.",
            $"Позицию заявили {stances.Count} из {view.Authority.Count} полноправных участников.");
        var filed = policy is null ? null : _world.Career?.Duties?.LastOrDefault(duty => duty.Kind == CareerDutyKind.CouncilBallot
            && duty.Group == organization.Id && duty.Subject == policy.Id.Value && duty.Ballot is not null);
        _assemblyBallot.Visible = filed is not null && _simulator.HistoryTextFor(filed.Record, organization.Id) is not null;
        if (_assemblyBallot.Visible && filed?.Ballot is { } ballot)
            _assemblyBallot.Text = RecordedBallotText(filed, ballot);
        else if (dispute is not null && view.BallotSeats.Count > 0)
        {
            _assemblyBallot.Visible = true;
            _assemblyBallot.Text = BiographyText("No ballot on file. Statements are separate from votes.",
                "Голосование не записано. Позиции учитываются отдельно.");
        }
        _assemblyParticipants.Title = organization.Governance==GovernanceKind.SingleLeader
            ? BiographyText("Participants and declared positions  ·  policy set by the leader",
                "Участники и заявленные позиции  ·  политику определяет руководитель")
            : BiographyText($"Participants and declared positions  ·  ballot seats: {view.BallotSeats.Count}",
                $"Участники и заявленные позиции  ·  с правом голоса: {view.BallotSeats.Count}");
        ClearChildren(_positionKey);
        _declarationKey.Visible = _positionKey.Visible = dispute is not null;
        if (dispute is not null)
        {
            // These are public declarations. A missing statement is neither an abstention nor a vote.
            var known = view.Authority.Where(a => stances.ContainsKey(a.CharacterId))
                .Select(a => stances[a.CharacterId].Position).ToArray();
            void Column(string id, string title, int count, Color color)
            {
                var cell = new VBoxContainer { Name = "council-public-" + id, SizeFlagsHorizontal = SizeFlags.ExpandFill };
                _positionKey.AddChild(cell);
                cell.SetMeta("count", count);
                // One mark per eligible member. Scale to a continuous strip for a large council.
                var tally = new Control { Name = "declaration-tally", CustomMinimumSize = new Vector2(0, 12),
                    MouseFilter = MouseFilterEnum.Ignore };
                cell.AddChild(tally);
                int seats = view.Authority.Count;
                tally.Draw += () =>
                {
                    if (seats == 0) return;
                    float step = tally.Size.X / seats;
                    tally.DrawRect(new Rect2(Vector2.Zero, tally.Size), new Color("333a3e"));
                    tally.DrawRect(new Rect2(0, 0, count * step, tally.Size.Y), color);
                    if (step < 4) return;
                    for (int i = 1; i < seats; ++i)
                        tally.DrawLine(new Vector2(step * i, 0), new Vector2(step * i, tally.Size.Y), TerraceDesign.Base, 2);
                };
                EditorialLabel(cell, count.ToString(UiCulture), 24, TerraceDesign.Text).AddThemeFontOverride("font", _figureFont);
                OverviewLabel(cell, title, 17, TerraceDesign.Muted);
            }
            Column("for", BiographyText("For", "За"), known.Count(p => p == PolicyPosition.For), TerraceDesign.Success);
            Column("against", BiographyText("Against", "Против"), known.Count(p => p == PolicyPosition.Against), TerraceDesign.Warning);
            Column("undecided", BiographyText("Undecided", "Не решили"), known.Count(p => p != PolicyPosition.For && p != PolicyPosition.Against), TerraceDesign.Focus);
            Column("silent", BiographyText("No statement", "Без заявления"), view.Authority.Count - known.Length, TerraceDesign.Rule);
        }
        _speakerImage.GetParent<Control>().Visible = false;
        var colours = TerraceDesign.ResolveClubTheme(_world.Clubs[organization.ClubId]);
        _assemblyFabric?.SetShaderParameter("dye", colours.Palette.Accent);
        _speakingSeat = null;
        var knownSeats = view.BallotSeats.Count(id => stances.ContainsKey(id));
        _ballotPaper.Text = dispute is null
            ? BiographyText("MEETING","СОБРАНИЕ") + "\n" + MatchDate(_world.CurrentDate) + "\n" +
                BiographyText($"Voting seats  {view.BallotSeats.Count}", $"С голосом  {view.BallotSeats.Count}")
            : view.BallotSeats.Count > 0
                ? BiographyText("VOTING MEMBERS", "С ПРАВОМ ГОЛОСА") + "\n" +
                    BiographyText($"Declared  {knownSeats}", $"Заявили  {knownSeats}") + "\n" +
                    BiographyText($"Silent  {view.BallotSeats.Count-knownSeats}", $"Не ответили  {view.BallotSeats.Count-knownSeats}")
                : BiographyText("NO BALLOT SEATS", "БЕЗ ГОЛОСОВАНИЯ");
        ClearChildren(_assemblyPortraits);
        var voters = view.Authority.ToDictionary(item => item.CharacterId);
        var people = view.Authority.Select(item => item.CharacterId)
            .Concat(organization.Members.Where(entry => WorldState.IsCurrentMember(entry.Value) && !voters.ContainsKey(entry.Key))
                .OrderBy(entry => CharacterName(entry.Key), StringComparer.CurrentCulture).Select(entry => entry.Key));
        // Small meetings seat everyone. Larger assemblies keep the chair and one
        // further participant in view. The complete electorate is on the roll.
        bool assembly = count > 6;
        _findParticipant.Visible = assembly;
        _assemblyRollLink.Text = BiographyText($"All participants ({count})  →", $"Все участники ({count})  →");
        if (assembly)
        {
            var votingSeats = view.BallotSeats.ToHashSet();
            people = people.OrderByDescending(id => id == organization.LeaderId)
                .ThenByDescending(votingSeats.Contains).ThenByDescending(stances.ContainsKey).Take(2);
            if (dispute is null)
                _ballotPaper.Text = BiographyText("REGISTER", "СПИСОК ГРУППЫ") + "\n" +
                    BiographyText($"Members  {count}", $"В составе  {count}") + "\n" +
                    BiographyText($"Voting seats  {votingSeats.Count}", $"С голосом  {votingSeats.Count}");
        }
        foreach (var id in people)
        {
            var person = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
            person.AddThemeConstantOverride("separation", 0);
            var ink = view.BallotSeats.Contains(id) ? colours.Palette.Deep : MutedInk;
            var slip = TerraceDesign.WayfindingStyle(new Color("e9dfc9fa"), ink, 0, 3, 9, 3);

            slip.ShadowColor = new Color("00000088");
            slip.ShadowSize = 4;
            slip.ShadowOffset = new Vector2(2, 5);
            person.AccessibilityName = CharacterName(id);
            person.SetMeta("seat_member", id.Value.ToString());
            person.SetMeta("may_vote", view.BallotSeats.Contains(id));

            _assemblyPortraits.AddChild(person);
            var stance = stances.TryGetValue(id, out var publicPosition) ? publicPosition.Position : (PolicyPosition?)null;
            var pencil = stance switch { PolicyPosition.For => new Color("2c624a"),
                PolicyPosition.Against => Burgundy, _ => ink };

            var frame = new TextureRect
            {
                Texture = SupporterMark(id),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                CustomMinimumSize = new Vector2(96, 104), SizeFlagsVertical = SizeFlags.ShrinkCenter,
                TooltipText = CharacterName(id), AccessibilityName = CharacterName(id)
            };
            BindCouncilCredit(frame,id);
            person.AddChild(frame);
            // A small mounted portrait on the desk. Keep the entire atlas cell and the hit target together.
            person.Draw += () =>
            {
                if (person == _speakingSeat)
                {
                    person.DrawRect(new Rect2(new Vector2(-8,-8), person.Size + new Vector2(16,18)), TerraceDesign.Focus, true);
                    person.DrawColoredPolygon(new Vector2[] { new(19,-8), new(30,-19), new(41,-8) }, TerraceDesign.Focus);
                }
                if (stance.HasValue)
                {
                    person.DrawRect(new Rect2(person.Size.X - 76, -17, 66, 17), pencil);
                    if (stance is PolicyPosition.For or PolicyPosition.Against)
                        person.DrawLine(new Vector2(person.Size.X - 65, -10), new Vector2(person.Size.X - 21, -10), Sheet, 2);
                    else
                        person.DrawCircle(new Vector2(person.Size.X - 43, -9), 4, Sheet);
                    if (stance == PolicyPosition.For)
                        person.DrawLine(new Vector2(person.Size.X - 43, -15), new Vector2(person.Size.X - 43, -5), Sheet, 2);
                }
                person.DrawRect(new Rect2(new Vector2(-4, -3), person.Size + new Vector2(7, 9)), new Color("08090aa8"));
                person.DrawRect(new Rect2(new Vector2(-3, -2), person.Size + new Vector2(3, 4)), new Color("13191c"));
                person.DrawRect(new Rect2(new Vector2(-2, (person.Size.Y - 108) / 2), new Vector2(100, 108)), new Color("c2b9a2"));
            };
            person.Resized += person.QueueRedraw;
            var plate = new PanelContainer();
            TerracePresentation.UseStyle(plate, "panel", slip);
            person.AddChild(plate);
            frame.MouseDefaultCursorShape = CursorShape.PointingHand;
            frame.GuiInput += input =>
            {
                if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
                    OpenCouncilMember(id);
            };
            var longName = CharacterName(id).Length > 30;
            var label = new VBoxContainer { CustomMinimumSize = new Vector2(longName ? 296 : 186, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            label.AddThemeConstantOverride("separation", 0);
            plate.AddChild(label);
            var name = AddButton(label, CharacterName(id), () => OpenCouncilMember(id));
            name.Name = $"council-member-{id.Value}";
            name.Flat = true;
            name.CustomMinimumSize = new Vector2(0, 44);
            name.TooltipText = CharacterName(id);
            name.AccessibilityName = CharacterName(id);
            if (_displayFont is not null) name.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
            name.AddThemeFontSizeOverride("font_size", longName ? 20 : 22);
            name.AddThemeColorOverride("font_color", Ink);
            foreach (var state in new[] { "hover", "pressed", "hover_pressed", "focus" })
                TerracePresentation.UseStyle(name, state, PaperStyle(colours.Palette.Deep, TerraceDesign.Focus, 8, 3));
            name.AddThemeColorOverride("font_hover_color", Colors.White);
            name.AddThemeColorOverride("font_focus_color", Colors.White);
            name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            name.Alignment = HorizontalAlignment.Left;
            voters.TryGetValue(id, out var seat);
            void ShowSpeaker()
            {
                if (person.IsQueuedForDeletion() || !person.IsInsideTree()) return;
                if (_speakingSeat != person)
                {
                    if (IsInstanceValid(_speakingSeat)) _speakingSeat.QueueRedraw();
                    _speakingSeat = person;
                    person.QueueRedraw();
                }
                _speakerImage.GetParent<Control>().Visible = true;
                _speakerImage.Texture = SupporterMark(id);
                BindCouncilCredit(_speakerImage,id);
                _speakerName.Text = CharacterName(id);
                _speakerStanding.Text = seat is null ? MembershipStatusLabel(organization.Members[id])
                    : BiographyText($"Authority {seat.Total}", $"Авторитет {seat.Total}");
                if (stances.TryGetValue(id, out var declaration))
                {
                    var position = declaration.Position switch
                    {
                        PolicyPosition.For => BiographyText("For", "За"),
                        PolicyPosition.Against => BiographyText("Against", "Против"),
                        _ => BiographyText("Undecided", "Пока без решения")
                    };
                    _speakerStanding.Text += "  ·  " + position + "  /  " + MatchDate(declaration.DeclaredOn);
                }
                _speakerStanding.MouseFilter = MouseFilterEnum.Pass;
                _speakerStanding.TooltipText = seat is null ? string.Empty : string.Join("\n",
                    seat.Components.Select(component => $"{component.Label} {component.Points:+0;-0} - {component.Basis}"));
            }
            name.FocusEntered += ShowSpeaker;
            name.MouseEntered += ShowSpeaker;
            frame.MouseEntered += ShowSpeaker;
            if (_assemblyPortraits.GetChildCount() == 1) ShowSpeaker();
            var standing = seat?.HoldsOffice == true ? BiographyText("Group leader", "Руководитель") : MembershipStatusLabel(organization.Members[id]);
            standing += view.BallotSeats.Contains(id) ? BiographyText(" · voting seat", " · с голосом") :
                organization.Governance == GovernanceKind.SingleLeader && organization.LeaderId == id
                    ? BiographyText(" · decides by office", " · решает по должности") : BiographyText(" · no ballot seat", " · без права голоса");
            var office = OverviewLabel(label, standing, 17, Ink);
            office.Name = "assembly-standing";
            name.AccessibilityDescription = standing + ". " + BiographyText("Open supporter profile", "Открыть личное дело");
            // Avoid measuring an autowrapped control at zero width on a freshly rebuilt agenda.
            office.CustomMinimumSize = new Vector2(label.CustomMinimumSize.X, 0);
            name.CustomMinimumSize = new Vector2(label.CustomMinimumSize.X, 44);
            if (dispute is not null && seat is not null)
            {
                var response = stances.TryGetValue(id, out var stated) ? stated.Position switch
                {
                    PolicyPosition.For => BiographyText("Declared for", "Позиция — за"),
                    PolicyPosition.Against => BiographyText("Declared against", "Позиция — против"),
                    _ => BiographyText("Declared undecided", "Позиция — пока не определена")
                } : BiographyText("No declaration", "Нет заявления");
                var note = BoldLabel(label, response, 18, stated?.Position switch
                {
                    PolicyPosition.For => new Color("205141"),
                    PolicyPosition.Against => Burgundy,
                    null => MutedInk,
                    _ => new Color("53451e")
                });
                note.Name = "assembly-declared-position";
                name.AccessibilityDescription = standing + ". " + response + ". " +
                    BiographyText("Open supporter profile", "Открыть личное дело");
                note.CustomMinimumSize = new Vector2(label.CustomMinimumSize.X, 0);
                if (stated is not null)
                {
                    note.MouseFilter = MouseFilterEnum.Pass;
                    note.TooltipText = BiographyText("Declared on ", "Заявление от ") + MatchDate(stated.DeclaredOn);
                }
            }
        }
        Callable.From(ArrangeCouncilSeats).CallDeferred();
    }

    private void ArrangeCouncilSeats()
    {
        if (!IsInstanceValid(_assemblyPortraits) || !_assemblyPortraits.IsInsideTree()) return;
        var seats = _assemblyPortraits.GetChildren().OfType<Control>().ToArray();
        var area = _assemblyPortraits.Size;
        if (area.X < 1 || seats.Length == 0) return;
        var widest = seats.Max(seat => seat.GetCombinedMinimumSize().X);
        var height = seats.Max(seat => seat.GetCombinedMinimumSize().Y);
        const int gutter = 36;
        var columns = Math.Clamp((int)(area.X / (widest + gutter)), 1, 3);
        var rows = (seats.Length + columns - 1) / columns;
        var stage = _assemblyPortraits.GetParent<Control>();
        var rowHeight = height + 42;
        stage.CustomMinimumSize = new Vector2(0, Math.Max(236, rows * rowHeight + 20));
        for (int i = 0; i < seats.Length; i++)
        {
            var seat = seats[i];
            seat.Size = seat.GetCombinedMinimumSize();
            var row = i / columns;
            var count = Math.Min(columns, seats.Length - row * columns);
            var centre = area.X / 2 + (i % columns - (count - 1) / 2f) * (widest + gutter);
            seat.Position = new Vector2(centre - seat.Size.X / 2,
                (area.Y - (rows - 1) * rowHeight - seat.Size.Y) / 2 + row * rowHeight);
        }
    }
}
