using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _eventCrew = null!;

    private (string Text,EventId Source)? MemberShift(OrganizationId owner,CharacterId member)
    {
        if(_world.Career?.IsPersonalMode==true || owner!=_world.SelectedOrganizationId ||
            EventTeam.Credits(_world,owner,_world.CurrentDate).Where(s=>s.Job.Worker==member)
                .MaxBy(s=>s.Day) is not {} last) return null;
        var line=MatchDate(last.Day)+"   /   "+CrewTitle(last.Job.Task)+"   /   "+
            ShiftOutput(last.Meeting.Kind,last.Job.Output());
        var pressure=_simulator.VolunteerPressure(owner,member,_world.CurrentDate);
        if(pressure!=0) line+="\n"+(pressure>0
            ? BiographyText("Three solo shifts in 90 days. Further missed away trips could prompt a departure.",
                "Три смены в одиночку за 90 дней. Если снова не хватит мест на выезд, выше риск ухода.")
            : BiographyText("A regular shift partner helps keep this member involved when away seats run short.",
                "Постоянный напарник помогает остаться в группе, даже когда на выезды не хватает мест."));
        return (line,last.Report);
    }

    private string CrewTitle(CrewTask task)=>task switch
    {
        CrewTask.Artwork=>BiographyText("Artwork","Оформление"),
        CrewTask.Camera=>BiographyText("Photography","Фотосъёмка"),
        CrewTask.Dispatch=>BiographyText("Deliveries","Доставка"),
        CrewTask.Table=>BiographyText("Packing","Сбор наборов"),
        CrewTask.Host=>BiographyText("Coordination","Координация"),
        _=>BiographyText("Accounts","Учёт расходов")
    };

    private string ShiftOutput(CommunityEventKind kind,int amount)=>kind switch
    {
        CommunityEventKind.Culture=>BiographyText("Stories +","Истории +")+amount,
        CommunityEventKind.Charity=>BiographyText("Parcels +","Наборы +")+amount,
        _=>BiographyText("Team performance +","Результат команды +")+amount
    };

    private string CrewLine(CommunityEvent meeting,CrewJob job,bool closed)
    {
        var terms=CrewJob.Terms(job.Task);
        var status=closed && meeting.Outcome is {} result ?
            job.Status(result.Participants,result.Result==CommunityEventResult.Completed) switch
            {
                TaskResult.Delivered=>ShiftOutput(meeting.Kind,job.Output()),
                TaskResult.Absent=>BiographyText("Absent","Пропуск смены"),
                _=>BiographyText("Too few participants","Не хватило людей")
            } : BiographyText("Confirmed","Смена принята");
        return $"{CrewTitle(job.Task)} · {CharacterName(job.Worker)}   /   {terms.Hours}"+
            BiographyText(" h"," ч")+$" · −{Money(job.Cost())}   /   {status}"+
            (job.Supplement is {} sheet ? " · "+SheetTitle(sheet.Theme)+" · "+SheetDates(sheet) : "")+
            (job.Appeal is {} request ? " · "+DivisionCallName(request) : "")+
            (job.FollowUp is not {} follow ? "" : " · "+(closed && follow.WorkedTogether(meeting,job.Worker)
                ? BiographyText("Worked with the chair","Вместе с руководителем")
                : follow.Split ? BiographyText("Packing after the split vote","Сбор наборов после спора")
                : BiographyText("After a compromise","После компромисса")))+
            (job.CameraOnly==null ? "" : " · "+(closed && job.KeptByBoth(meeting)
                ? BiographyText("Worked with the organiser","Общая смена с организатором")
                : BiographyText("Photography only","Только фотосъёмка")));
    }

    private string DivisionCallName(DivisionAppeal request)=>request.Promoted
        ? BiographyText("Promotion photo prints","Фотопечать к повышению")
        : BiographyText("Relegation food appeal","Сбор помощи после вылета");

    private string CrewRecord(VisibleHistoryEntry entry)
    {
        if(_world.History.Find(h=>h.Id==entry.Id) is not {} paper) return null;
        var meeting=_world.CommunityEvents.Find(m=>m.Id.Value==paper.RelatedEntityIds.ElementAt(1));
        var job=meeting?.Team?.Jobs.FirstOrDefault(j=>j.Materials==paper.RelatedEntityIds.ElementAt(5));
        return job==null ? null : MatchDate(meeting!.EventDate)+"   /   "+CrewLine(meeting,job,paper.Type==CrewJob.Closed);
    }

    private string RecordingRecord(VisibleHistoryEntry entry)
    {
        if(_world.History.Find(h=>h.Id==entry.Id) is not {} paper ||
            _world.CommunityEvents.Find(e=>e.Id.Value==paper.RelatedEntityIds.ElementAt(1)) is not {} meeting ||
            meeting.Team?.Recording is not {} vote) return null;
        return RecordingStatement(vote)+"   /   "+RecordingReceipt(meeting,entry.Type==RecordingMotion.Closed);
    }

    private string RecordingReceipt(CommunityEvent meeting,bool closing)
    {
        var vote=meeting.Team.Recording;
        var line=MatchDate(vote.On)+BiographyText($" · For {vote.Yes()} · ",$" · За {vote.Yes()} · ")+RecordingVerdict(vote);
        if(vote.Reading is {} reading)
        {
            line+=" · "+GroupReadingName(reading);
            if(closing && meeting.Outcome is {} report)
                line+=report.Result==CommunityEventResult.Completed && vote.ReadAloud(meeting.Team,report.Participants)
                    ? BiographyText(" · Reading archived +1"," · Чтение в архиве +1")
                    : BiographyText(" · Reading did not take place"," · Чтение не состоялось");
        }
        if(closing && meeting.Outcome is {} held)
        {
            var count=held.Result==CommunityEventResult.Completed ? vote.Delivered(meeting.Team,held.Participants) : 0;
            return line+BiographyText($" · Recorded {count}/{vote.Stories()}",$" · Записано {count}/{vote.Stories()}");
        }
        return line+BiographyText($" · Requested {vote.Stories()}",$" · Заявка на {vote.Stories()}");
    }

    private string RecordingStatement(RecordingMotion vote)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var rule=vote.Rule switch
        {
            RecordingRule.Circle=>T("Organiser and crew · unanimous","Организатор и волонтёры · единогласно"),
            RecordingRule.Members=>T("All members · majority","Общее собрание · большинство"),
            RecordingRule.Council=>T("Council · two thirds","Совет · две трети"),
            _=>T("Trust · majority and delegate","Попечители · большинство и делегат")
        };
        return rule+" · "+CharacterName(vote.Delegate)+
            T($"   /   Present {vote.Present()}/{vote.Roll.Length} · required {vote.Quorum()}",
                $"   /   Явка {vote.Present()}/{vote.Roll.Length} · нужно {vote.Quorum()}");
    }

    private string RecordingVerdict(RecordingMotion vote)=>vote.Result() switch
    {
        RecordingResult.NoQuorum=>BiographyText("No quorum · no charge","Нет кворума · без списания"),
        RecordingResult.Declined=>BiographyText("Declined · no charge","Отклонено · без списания"),
        _=>BiographyText("Approved · paid ","Одобрено · оплачено ")+Money(vote.Cost())
    };

    private void RecordingDecision(CommunityEvent meeting)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var decided=meeting.Team?.Recording;
        var one=decided==null ? _simulator.PreviewRecording(meeting.Id,false) : null;
        if(decided==null && one==null) return;
        var motion=decided ?? one.Motion;
        var terms=CultureLabel(_eventCrew);
        terms.Name="recording-terms";
        terms.AddThemeColorOverride("font_color",TerraceDesign.Text);
        terms.Text=T("Extra interviews · ","Дополнительные интервью · ")+RecordingStatement(motion);
        foreach(var pair in new[]{motion.Archive,motion.Aid})
        {
            if(pair==null) continue;
            bool archive=pair.Work==CommunityEventKind.Culture;
            var question=Columns(_eventCrew);
            var wording=CultureLabel(question);
            wording.Name=archive ? "recording-archive-pair" : "recording-aid-pair";
            wording.AddThemeColorOverride("font_color",TerraceDesign.Text);
            wording.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            wording.Text=CharacterName(pair.First)+" + "+CharacterName(pair.Second)+" · "+
                (archive ? T("Archive team proposes two interviews","Архивисты предлагают два интервью")
                : T("One interview to save funds for food parcels","Одно интервью, чтобы сберечь деньги на помощь"));
            RoomLink(question,T("First shift","Первая смена"),()=>OpenArchiveRecord(pair.Earlier))
                .Name=archive ? "recording-archive-first" : "recording-aid-first";
            RoomLink(question,T("Next shift","Вторая смена"),()=>OpenArchiveRecord(pair.Later))
                .Name=archive ? "recording-archive-last" : "recording-aid-last";
        }
        if(decided!=null)
        {
            var result=CultureLabel(_eventCrew);
            result.Name="recording-outcome";
            result.Text=RecordingReceipt(meeting,decided.Payment!=null && meeting.Outcome!=null);
            if(decided.Reading is {} reading) ReadingSources(Columns(_eventCrew),()=>reading);
            var records=Columns(_eventCrew);
            RoomLink(records,T("Minutes","Протокол"),()=>OpenArchiveRecord(decided.Paper(meeting,false).Id))
                .Name="recording-minutes";
            if(decided.Payment!=null && meeting.Outcome!=null)
                RoomLink(records,T("Delivery","Отчёт"),()=>OpenArchiveRecord(decided.Paper(meeting,true).Id))
                    .Name="recording-result-link";
            result.AddThemeColorOverride("font_color",TerraceDesign.Focus);
            return;
        }
        terms.Text+=T("\nOne vote. Approval spends group cash now. Both volunteers must turn up. No refunds.",
            "\nОдно голосование. При одобрении платим из кассы сразу. Нужны оба волонтёра. Возврата нет.");
        var line=Columns(_eventCrew);
        foreach(var offer in new[]{one,_simulator.PreviewRecording(meeting.Id,true)})
        {
            if(offer==null) continue;
            var proposal=offer.Motion;
            var caption=T($"Vote · {proposal.Stories()} {(proposal.Both ? "interviews" : "interview")} · {Money(proposal.Cost())} · {proposal.Yes()} in favour",
                $"Голосовать · {proposal.Stories()} интервью · цена {Money(proposal.Cost())} · за {proposal.Yes()}");
            if(motion.Archive!=null && motion.Aid!=null)
                caption=T(proposal.Both ? "Original" : "Compromise",proposal.Both ? "Заявка" : "Компромисс")+
                    T($" · {proposal.Stories()} for {Money(proposal.Cost())} · {proposal.Yes()} votes",
                      $" · интервью {proposal.Stories()} · цена {Money(proposal.Cost())} · за {proposal.Yes()}");
            var action=RoomLink(line,caption,()=>RunCultureAction(()=>RecordingVerdict(_simulator.DecideRecording(offer))));
            action.Name="recording-call-"+proposal.Stories();
            if(proposal.Both) action.TooltipText=T("The larger order needs prior work, cultural experience or trust in the organiser to win support.",
                "Для второй записи важны опыт прошлых смен, работа с культурой или доверие к организатору.");
            if(!offer.Affordable) SetAvailability(action,T("Not enough group cash","Недостаточно денег в кассе"));
        }
        ReadingProposal(one);
    }

    private string GroupReadingName(GroupReading reading)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var label=reading.Subject switch
        {
            ReadingSubject.Food=>T("Food drives","Сборы помощи"),
            ReadingSubject.Heritage=>T("Oral history","Память трибуны"),
            ReadingSubject.Art=>T("Artwork and photos","Оформление и фото"),
            ReadingSubject.Stewardship=>T("Keeping commitments","Обязательства группы"),
            _=>T("Supporters’ cups","Турниры болельщиков")
        };
        return label+" · "+CharacterName(reading.Witness);
    }

    private void ReadingSources(Container row,Func<GroupReading> current)
    {
        RoomLink(row,BiographyText("First record","Первая запись"),()=>OpenArchiveRecord(current().Earlier)).Name="reading-first";
        RoomLink(row,BiographyText("Second record","Вторая запись"),()=>OpenArchiveRecord(current().Later)).Name="reading-last";
    }

    private void ReadingProposal(RecordingOffer offer)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var choices=_simulator.ReadingChoices(offer);
        if(choices.Length==0) return;
        var note=CultureLabel(_eventCrew);
        note.AddThemeColorOverride("font_color",TerraceDesign.Text);
        var row=Columns(_eventCrew);
        var choice=StudyOptions(row,"reading-choice",T("Group history","История группы"),choices.Select(GroupReadingName).ToArray());
        var selected=_simulator.PreviewRecording(offer.Evening,false,choices[0]);
        var action=RoomLink(row,"",()=>RunCultureAction(()=>RecordingVerdict(_simulator.DecideRecording(selected))));
        action.Name="reading-vote";
        void Refresh()
        {
            var motion=selected.Motion;
            action.Text=T($"Vote · {Money(motion.Cost())} · {motion.Yes()} in favour",$"Голосовать · {Money(motion.Cost())} · за {motion.Yes()}");
            var changed=motion.Roll.Where(v=>v.Vote==RecordingVoice.Support &&
                offer.Motion.Roll.Any(old=>old.Person==v.Person && old.Vote==RecordingVoice.KeepFunds));
            var names=string.Join(", ",changed.Select(v=>CharacterName(v.Person)));
            note.Text=T("One interview and a reading. The witness must attend. The second record can be used once.",
                "Интервью и чтение. Нужен свидетель. Вторая запись используется один раз.")+
                (names.Length==0 ? "" : T(" Both dates matter to "," На обоих событиях были и поддержат чтение — ")+names);
        }
        choice.ItemSelected+=_=>{
            selected=_simulator.PreviewRecording(offer.Evening,false,choices[choice.Selected]);
            Refresh();
        };
        Refresh();
        if(!selected.Affordable) SetAvailability(action,T("Not enough group cash","Недостаточно денег в кассе"));
        ReadingSources(row,()=>choices[choice.Selected]);
    }

    private string GiftHeading(GoodsRun run) => GoodsLabel(run)+"   ·   "+PaperNumber(run.Lots[0].Items[0]);

    private string VolunteerCredit(GoodsRun run)
    {
        var gift=run.Thanks;
        var source=_world.CommunityEvents.Single(e=>e.Id==gift.Drive);
        return GiftHeading(run)+"\n"+BiographyText("Food drive · ","Раздача продуктов · ")+MatchDate(source.EventDate)+
            "   /   "+CharacterName(gift.Recipient)+"\n"+BiographyText("Artist · ","Рисунок · ")+CharacterName(run.Stall.Artist)+
            BiographyText("   /   Maker · ","   /   Тираж · ")+CharacterName(run.Proof.Maker);
    }

    private void DrawVolunteerGift(CommunityEvent meeting)
    {
        if(meeting.Kind!=CommunityEventKind.Charity || meeting.Outcome is not {Result:CommunityEventResult.Completed} outcome ||
            !_simulator.IsPlayerControlled(meeting.OrganizationId)) return;
        var given=_world.GoodsRuns.Find(r=>r.Thanks?.Drive==meeting.Id);
        var stock=_simulator.VolunteerCopies(meeting.Id);
        if(given==null && stock.Count==0) return;
        _eventCrew.Visible=true;
        var box=DocumentSurface(_eventCrew,"receipt",Sheet,1,16,10);
        CareerKicker(box,BiographyText("Thank a volunteer · ","Поблагодарить добровольца · ")+MatchDate(meeting.EventDate),Burgundy);
        if(given!=null)
        {
            OverviewLabel(box,VolunteerCredit(given),18,Ink).Name="drive-given";
            SeasonLink(box,BiographyText("Handover record","Запись о передаче"),"drive-transfer",
                ()=>OpenArchiveRecord(given.Thanks.Record));
            SeasonLink(box,BiographyText("Shop statement","Отчёт лавки"),"drive-shop",
                ()=>OpenArchiveRecord(given.Stall.Receipt));
            return;
        }
        var picks=Columns(box,8);
        var piece=new OptionButton {Name="drive-copy",FitToLongestItem=false,SizeFlagsHorizontal=SizeFlags.ExpandFill};
        var name=new OptionButton {Name="drive-recipient",FitToLongestItem=false,SizeFlagsHorizontal=SizeFlags.ExpandFill};
        picks.AddChild(piece);
        picks.AddChild(name);
        foreach(var run in stock) piece.AddItem(GiftHeading(run));
        foreach(var id in outcome.Participants) name.AddItem(CharacterName(id));
        var details=OverviewLabel(box,"",17,Ink);
        var give=SeasonLink(box,"","drive-give",()=>RunCultureAction(()=>
        {
            var run=stock[piece.Selected];
            var gift=_simulator.ThankVolunteer(meeting.Id,run.Id,run.Lots[0].Items[0],outcome.Participants[name.Selected]);
            return BiographyText("Copy given to ","Экземпляр передан · ")+CharacterName(gift.Recipient);
        }));
        void Refresh()
        {
            var run=stock[piece.Selected];
            details.Text=BiographyText($"The member copy leaves the counter. No sale for {Money(run.Rate.Unit)}. One gift per drive.",
                $"Экземпляр со стойки уйдёт в подарок. Продать его за {Money(run.Rate.Unit)} уже не получится. На раздачу — один подарок.");
            give.Text=BiographyText("Give ","Передать ")+PaperNumber(run.Lots[0].Items[0])+"   →   "+CharacterName(outcome.Participants[name.Selected]);
        }
        piece.ItemSelected+=_=>Refresh();
        name.ItemSelected+=_=>Refresh();
        Refresh();
    }

    private void DrawEventCrew(CommunityEventId? selected)
    {
        ClearChildren(_eventCrew);
        _eventCrew.Visible=false;
        if(selected is not {} id || _world.CommunityEvents.Find(e=>e.Id==id &&
            e.OrganizationId==GetSelectedOrganization().Id) is not {} meeting) return;
        DrawVolunteerGift(meeting);
        var offers=_simulator.CrewOffers(id);
        if(offers.Length==0 && meeting.Team==null) return;
        _eventCrew.Visible=true;
        string T(string en,string ru)=>BiographyText(en,ru);
        var lead=meeting.Team?.Lead ?? offers[0].Lead;
        var heading=CultureLabel(_eventCrew);
        heading.Text=T("Volunteer shifts","Волонтёры")+"   /   "+MatchDate(meeting.EventDate)+
            T("   ·   Organiser ","   ·   Организатор ")+CharacterName(lead)+
            (offers.Length==0 ? "" : T("   /   Pay now for supplies","   /   Оплата сразу"));
        heading.AddThemeColorOverride("font_color",TerraceDesign.Text);
        foreach(var job in meeting.Team?.Jobs ?? [])
        {
            if(job.FollowUp is {} follow)
                RoomLink(_eventCrew,T("Earlier interview vote","Голосование по записи интервью")+" · "+CharacterName(job.Worker),
                    ()=>OpenArchiveRecord(follow.Ballot)).Name="crew-aid-"+job.Task;
            if(job.CameraOnly is {} ruling)
                RoomLink(_eventCrew,T("Earlier decision on signing work","Решение о подписи от имени трибуны"),
                    ()=>OpenArchiveRecord(ruling)).Name="crew-stand-rule";
            if(job.Appeal is {} request)
            {
                var links=Columns(_eventCrew);
                RoomLink(links,T("Division ruling","Смена дивизиона"),()=>OpenArchiveRecord(request.Decision)).Name="appeal-ruling";
                RoomLink(links,T("Earlier shift","Прошлая смена"),()=>OpenArchiveRecord(request.PriorShift)).Name="appeal-previous";
            }
            if(job.Supplement is { } sheet)
            {
                void DateLink(FixtureId key,string name)
                {
                    var game=_world.Fixtures.Single(f=>f.Id==key);
                    RoomLink(_eventCrew,MatchDate(game.Date)+" · "+FixtureLabel(game),()=>OpenAtlasFixture(key)).Name=name;
                }
                DateLink(sheet.First,"sheet-first");
                if(sheet.Second is { } second) DateLink(second,"sheet-second");
            }
            var closed=meeting.Outcome!=null;
            var line=Columns(_eventCrew);
            var note=CultureLabel(line);
            note.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            note.Text=CrewLine(meeting,job,closed);
            note.AddThemeColorOverride("font_color",TerraceDesign.Text);
            note.Name="crew-result-"+job.Task;
            RoomLink(line,T("Record","Запись"),()=>OpenArchiveRecord(job.Paper(meeting,lead,closed).Id))
                .Name="crew-paper-"+job.Task;
        }
        RecordingDecision(meeting);
        if(offers.Length==0) return;
        var assignment = new VBoxContainer { Name = "crew-assignment" };
        _eventCrew.AddChild(assignment);
        var row=Columns(assignment);
        var roles=offers.Select(o=>o.Job.Task).Distinct().ToArray();
        var people=offers.Select(o=>o.Job.Worker).Distinct().ToArray();
        var role=StudyOptions(row,"crew-role",T("Work","Задача"),roles.Select(CrewTitle).ToArray());
        var person=StudyOptions(row,"crew-worker",T("Member","Участник"),people.Select(p=>CharacterName(p)).ToArray());
        var detail=CultureLabel(assignment);
        detail.Name="crew-details";
        detail.AddThemeColorOverride("font_color",TerraceDesign.Text);
        CrewOffer Offer()=>offers.Single(o=>o.Job.Worker==people[person.Selected] && o.Job.Task==roles[role.Selected]);
        var take=RoomLink(row,"",()=>
        {
            var offered=Offer();
            RunCultureAction(()=>
            {
                var job=_simulator.AssignCrew(offered);
                return CrewLine(meeting,job,false);
            });
        });
        take.Name="crew-book";
        // A new task can add a wrapped travel warning after the first layout pass.
        // Pan only for the active picker, never when the table refreshes in the background.
        async void RevealTerms()
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (IsInstanceValid(assignment) && assignment.IsVisibleInTree() && GetViewport().GuiGetFocusOwner() is { } focus &&
                assignment.IsAncestorOf(focus))
                _campaignScroll.EnsureControlVisible(_programmeLedger.Size.Y <= _campaignScroll.Size.Y
                    ? _programmeLedger : assignment);
        }
        assignment.Resized += RevealTerms;
        role.FocusEntered += RevealTerms;
        person.FocusEntered += RevealTerms;
        take.FocusEntered += RevealTerms;
        void Refresh()
        {
            var option=Offer();
            var job=option.Job;
            var terms=CrewJob.Terms(job.Task);
            var why=option.Block switch
            {
                CrewBlock.Player=>T("Personal time stays with the player","Своим временем распоряжается игрок"),
                CrewBlock.AvailableElsewhere=>T("Unavailable this day","В этот день занят"),
                CrewBlock.AlreadyWorking=>T("Already on duty","Уже есть смена"),
                CrewBlock.FullWeek=>T("Weekly limit exceeded","Смена превысит недельный лимит"),
                CrewBlock.Rest=>T("Taking a break","Отдыхает от дежурств"),
                CrewBlock.Declined=>T("Declined this task","Отказ от задания"),
                CrewBlock.DeclinedDispatch=>T("After the split vote, will pack but won't run dispatch.",
                    "После спора об интервью — только сбор наборов. Доставку возьмёт другой."),
                null when job.FollowUp is {Split:true}=>T("Will pack. Sharing the shift with the chair can restore trust.",
                    "Сбор наборов. Общая смена с руководителем поможет вернуть доверие."),
                null when job.FollowUp!=null=>T("After the compromise, willing to work either shift alongside the chair.",
                    "После компромисса подходит любая смена. Работа с руководителем укрепит доверие."),
                CrewBlock.DeclinedArtwork=>T("Declined artwork after the vote. Check the camera shift.",
                    "После голосования не берётся за оформление. Предложите фотосъёмку."),
                null when job.CameraOnly!=null=>T("Photography only. A shared shift with the organiser can rebuild trust.",
                    "Только съёмка. Общая смена с организатором поможет вернуть доверие."),
                CrewBlock.Cost=>T("Insufficient funds","В кассе не хватает денег"),
                _=>T("If delivered · ","При выполнении · ")+ShiftOutput(meeting.Kind,job.Output())
            };
            var skill=job.Skilled ? LocalizedSkill(terms.Skill) : T("Practice","Практика");
            detail.Text=T($"Booked {option.Assigned}/{CrewJob.Limit} h in 7 days · shift {terms.Hours} h",
                $"Занято {option.Assigned}/{CrewJob.Limit} ч за 7 дней · смена {terms.Hours} ч")+
                $"   /   {skill} · "+T($"{job.Experience} in role · {job.Missed} missed",
                    $"по задаче {job.Experience} · пропусков {job.Missed}")+"   /   "+why;
            if (_simulator.TravelEffect(option) is {} effect)
            {
                string date = OverviewDate(effect.Departure.Date);
                detail.Text += "\n" + (effect.Before > effect.After
                    ? T($"Away on {date} · expected to travel {effect.Before} → {effect.After}. Pick another volunteer or change the coordinator in Council.",
                        $"Выезд {date} · по прогнозу поедут {effect.Before} → {effect.After}. Выберите другого волонтёра или смените координатора в совете.")
                    : T($"Away on {date} · expected to travel {effect.After}. Places the team can confirm {effect.PriorLimit} → {effect.NextLimit}.",
                        $"Выезд {date} · по прогнозу поедут {effect.After}. Лимит подтверждений {effect.PriorLimit} → {effect.NextLimit}."));
            }
            take.AccessibilityDescription = detail.Text;
            take.Text=T("Assign −","Поручить −")+Money(terms.Materials);
            take.TooltipText=T("Assign this shift and pay now. Supplies are spent even if the event falls through.",
                "Поручить смену и оплатить сейчас. Если встреча сорвётся, затраты на материалы не вернутся.");
            take.Disabled=option.Block!=null;
        }
        void PickWorker()
        {
            var next=offers.FirstOrDefault(o=>o.Job.Task==roles[role.Selected] && o.Block==null);
            person.Select(next==null ? 0 : Array.IndexOf(people,next.Job.Worker));
            Refresh();
        }
        role.ItemSelected+=_=>PickWorker();
        person.ItemSelected+=_=>Refresh();
        role.Select(Array.IndexOf(roles,(offers.FirstOrDefault(o=>o.Block==null) ?? offers[0]).Job.Task));
        PickWorker();
    }
}
