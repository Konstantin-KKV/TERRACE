using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private ReadingDesk _councilDesk;

    private void StandPracticeNote(VBoxContainer sheet,OrganizationId owner)
    {
        var practice=_simulator.StandRecordOf(owner);
        string T(string en,string ru)=>BiographyText(en,ru);
        if (practice.Divided)
            OverviewLabel(sheet,T("Members have spoken on both sides.","Среди участников есть и сторонники, и противники."),17,Burgundy).Name="stand-division";
        if (practice.Divided && practice.Practice is StandPractice.Neutral or StandPractice.Campaigning)
            OverviewLabel(sheet,T("When several people miss out on away seats for three seasons, a trusted friend can help a dissenter stay.",
                "Если нескольким участникам три сезона не хватало мест на выездах, несогласного с группой может удержать доверие к товарищу."),17,Ink).Name="stand-retention";
        if (practice.Latest is { } last)
        {
            var line=practice.Practice switch
            {
                StandPractice.Campaigning=>CivicAppeal(),
                StandPractice.Neutral=>T("Neutrality is in force.","Сейчас действует нейтралитет."),
                _=>T("Each appeal goes to a vote.","Каждое обращение выносят на голосование.")
            };
            BoldLabel(sheet,line,17,Ink).Name="stand-practice";
            OverviewLabel(sheet,T($"Shown in 365 days · appeals {practice.Appeals} · compromises {practice.Compromises}",
                $"За 365 дней на трибуне · обращений {practice.Appeals} · компромиссов {practice.Compromises}"),17,Ink).Name="stand-displays";
            var title=last.Kind switch
            {
                DisplayStatement.Appeal=>T("Signed appeal","С обращением"),
                DisplayStatement.Artwork=>T("Reissued without the appeal","Повторный показ без обращения"),
                _=>T("Artwork alone","Только рисунок")
            };
            RoomLink(sheet,MatchDate(last.Day)+" · "+title,()=>OpenArchiveRecord(last.Record)).Name="stand-display-source";
        }
        foreach(var topic in System.Enum.GetValues<CivicTopic>())
        {
            if (topic==CivicTopic.PoliticalActivism) continue;
            var count=_simulator.MemberViews(owner,topic);
            if(count.For+count.Against+count.Neutral==0) continue;
            OverviewLabel(sheet,Subjects()[(int)topic]+T($" · for {count.For}, against {count.Against}, neutral {count.Neutral}, undisclosed {count.Unknown}",
                $" · за {count.For}, против {count.Against}, нейтрально {count.Neutral}, без заявления {count.Unknown}"),17,Ink).Name="stand-view-"+topic;
        }
    }

    private void OpenCouncilMember(CharacterId member)
    {
        // Borrow the live roster. Closing the charter returns to this exact seat or roll entry.
        ReadPaper(_councilDesk, "constitution");
        ResetMemberFilters();
        _shownMember = member;
        RefreshMembers();
        _memberList.EnsureCurrentIsVisible();
        _memberList.GrabFocus();
        _campaignScroll.EnsureControlVisible(_memberList);
    }

    private void LeadershipAgreementNote(Container protocol)
    {
        var paper = DocumentSurface(protocol, "document", Sheet, 1, 16, 10);
        BoldLabel(paper, BiographyText("CURRENT AGREEMENT RULE", "КАК ПРИНИМАЮТ СОГЛАШЕНИЕ"), 17, Burgundy);
        var note = OverviewLabel(paper, "", 19, Ink);
        note.Name = "leadership-consent-terms";
        void Update()
        {
            var group = GetSelectedOrganization();
            var view = _simulator.ViewGovernance(group.Id);
            var count = view.BallotSeats.Count;
            note.Text = view.SettlementVotesRequired is { } required
                ? required == count
                    ? BiographyText($"All {count} voting members must consent. A refusal leaves the agreement open.",
                        $"Требуется единогласие — {required} из {count}. При отказе соглашение останется открытым.")
                    : BiographyText($"Consent required from {required} of {count} voting members. A policy statement is not consent.",
                        $"Нужно согласие {required} из {count} участников с правом голоса. Заявление по вопросу не означает согласия с условиями.")
                : DecidersText(group, view.Deciders);
        }
        _refreshFront += Update;
        Update();
    }

    private string RecordedBallotText(CareerDuty duty, CareerBallot ballot)
    {
        var result = BiographyText(
            $"Ballot filed {MatchDate(duty.Day)} · For {ballot.For} · Against {ballot.Against} · Abstained {ballot.Abstentions}",
            $"Голосование {MatchDate(duty.Day)} · За {ballot.For} · Против {ballot.Against} · Воздержались {ballot.Abstentions}");
        if (ballot.Decision is null)
            result += BiographyText($"\nNeither side reached {ballot.Required} in that round.",
                $"\nВ этом туре ни одна сторона не набрала нужных голосов ({ballot.Required}).");
        return result;
    }

    private void InterviewDocket(VBoxContainer register, Organization group)
    {
        if (!_simulator.IsPlayerControlled(group.Id)) return;
        var nights = _world.CommunityEvents.Where(e=>e.OrganizationId==group.Id &&
                e.Kind==CommunityEventKind.Culture && e.Team?.Jobs.Length==2 &&
                (e.Team.Recording!=null || e.Outcome==null && _simulator.PreviewRecording(e.Id,false)!=null))
            .OrderBy(e=>e.Outcome!=null).ThenBy(e=>e.Outcome==null?e.EventDate.DayNumber:-e.EventDate.DayNumber).ToArray();
        if (nights.Length==0) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var heading=Columns(register,10);
        var title=BoldLabel(heading,T("INTERVIEW REQUESTS","ЗАЯВКИ НА ИНТЕРВЬЮ"),18,Burgundy);
        title.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        var selector=new OptionButton{Name="interview-register",AccessibilityName=title.Text};
        heading.AddChild(selector);
        foreach (var e in nights)
            selector.AddItem(MatchDate(e.EventDate)+(e.Team.Recording==null?T(" · open"," · открыто"):""));
        var body=new VBoxContainer{Name="interview-file"};
        register.AddChild(body);
        Rule(register,Burgundy,2);
        void Draw(int n)
        {
            ClearChildren(body);
            var night=nights[n];
            if (_simulator.InterviewFor(group.Id,night.Id) is not {} item) return;
            var vote=item.Terms;
            var roster=string.Join(", ",night.Team.Jobs.Select(job=>CharacterName(job.Worker)));
            var author=CharacterName(vote.Chair);
            body.SetMeta("stage",item.Stage.ToString());
            body.SetMeta("meeting",night.Id.Value.ToString());
            var dates=MatchDate(item.Opens)+" – "+MatchDate(item.Deadline);
            OverviewLabel(body,T($"Proposed by {author}   /   Voting window   ",$"Заявка от {author}   /   Срок голосования   ")+dates,
                18,Ink).Name="interview-terms";
            OverviewLabel(body,RecordingStatement(vote),17,MutedInk);
            OverviewLabel(body,T("Assigned to   ","Исполнители   ")+roster,17,Ink);
            if(item.Stage==InterviewStage.Open)
            {
                var two=_simulator.PreviewRecording(night.Id,true);
                var rates=T("One interview   ","Одно интервью   ")+Money(vote.Cost())+
                    (two==null?"":T("     /     Two   ","     /     Два   ")+Money(two.Motion.Cost()));
                BoldLabel(body,rates,18,Burgundy);
                RoomLink(body,T("Review the terms and vote","К условиям и голосованию"),()=>
                {
                    ShowWorkspace(Workspace.Culture);
                    ReadPaper(_workshopBook,"programme");
                    _communityEventSelection=night.Id;
                    RefreshCommunitySections();
                    _communityArchive.EnsureCurrentIsVisible();
                    if(_eventCrew.FindChild("recording-call-1",true,false) is Button action)
                        FocusIntakeTarget(action);
                }).Name="interview-vote";
                return;
            }
            var verdict=RecordingVerdict(vote);
            if(vote.Payment==null) verdict+=T(" · requested "," · запрашивали ")+Money(vote.Cost());
            BoldLabel(body,MatchDate(vote.On)+T($"   ·   For {vote.Yes()}/{vote.Present()}   ·   ",
                $"   ·   За {vote.Yes()} из {vote.Present()}   ·   ")+verdict,18,Burgundy).Name="interview-verdict";
            var status=item.Stage switch
            {
                InterviewStage.AwaitingCrew=>T($"Due on {MatchDate(night.EventDate)} · interviews ordered {vote.Stories()}",
                    $"К {MatchDate(night.EventDate)} · заказано интервью {vote.Stories()}"),
                InterviewStage.Delivered=>T($"Recorded {item.Recorded}/{vote.Stories()}",$"Записано {item.Recorded}/{vote.Stories()}"),
                InterviewStage.Missed=>T($"Recorded 0/{vote.Stories()} · supplies spent, no refund",
                    $"Записано 0/{vote.Stories()} · материалы оплачены без возврата"),
                _=>T("No order placed","Заказ не оформлен")
            };
            OverviewLabel(body,status,18,Ink).Name="interview-status";
            var links=new HFlowContainer();
            body.AddChild(links);
            RoomLink(links,T("Minutes","Протокол"),()=>OpenArchiveRecord(item.Minutes.Value)).Name="interview-minutes";
            if(vote.Payment is {} charge)
                RoomLink(links,T("Receipt","Чек"),()=>{OpenAccounts("receipts");FocusPayment(charge);}).Name="interview-receipt";
            if(item.Delivery is {} report)
                RoomLink(links,T("Delivery","Исполнение"),()=>OpenArchiveRecord(report)).Name="interview-delivery";
        }
        selector.ItemSelected+=index=>Draw((int)index);
        Draw(0);
    }

    private void CouncilMinuteBook(VBoxContainer page)
    {
        var row = Columns(page, 12);
        var binding = ColumnBody(row, .7f);
        Frontispiece(binding, "hq_native", BiographyText("Minutes", "Протоколы"), OrganizationName(GetSelectedOrganization().Id), 225);
        var index = DocumentSurface(binding, "archive_folder", Sheet);
        var right = ColumnBody(row, 1.65f);
        GroupColours(right, GetSelectedOrganization(), "minutes-binding", BiographyText("Motion book", "Книга решений"));
        var register = DocumentSurface(right, "document", Sheet, 1f, 20, 14);
        void Update()
        {
            ClearChildren(index);
            ClearChildren(register);
            var group = GetSelectedOrganization();
            var records = _world.PolicyDisputes.Where(q => q.OrganizationId == group.Id &&
                _simulator.HistoryTextFor(q.SettledHistoryId ?? q.RaisedHistoryId, group.Id) is not null)
                .OrderByDescending(q => q.SettledOn ?? q.RaisedOn).ThenByDescending(q => q.IsOpen).ToArray();
            BoldLabel(index, BiographyText("POLICY MOTIONS", "ПРАВИЛА ГРУППЫ"), 18, Burgundy);
            Rule(index, Burgundy, 2);
            var open = records.Count(q => q.IsOpen);
            int lapsed = records.Count(q => q.Status == PolicyDisputeStatus.Lapsed);
            int adopted = records.Length - open - lapsed;
            OverviewLabel(index, BiographyText($"Open  {open}    /    Signed  {adopted}",
                $"Открыто  {open}    /    Принято  {adopted}"), 20, Ink);
            if (lapsed > 0) OverviewLabel(index, BiographyText($"Lapsed  {lapsed}", $"Снято  {lapsed}"), 18, MutedInk);
            var opinions = _simulator.StandOpinionOf(group.Id);
            if (opinions.OpposeCampaigning + opinions.FavourCampaigning + opinions.Undecided > 0 ||
                records.Any(TerraceMandate.IsPolicy))
            {
                Rule(index,Burgundy,1);
                BoldLabel(index,BiographyText("TODAY’S STAND", "ТРИБУНА СЕГОДНЯ"),17,Burgundy);
                var rule = opinions.Rule is { } current
                    ? PolicyPositionTitle(TerraceMandate.Id, current, string.Empty)
                    : BiographyText("No rule adopted", "Правило не принято");
                OverviewLabel(index, BiographyText("Group rule · ","Правило группы · ") + rule, 18, Ink).Name="stand-rule";
                var positions = OverviewLabel(index, BiographyText(
                    $"Members with a vote · {opinions.Members}\nOpenly for campaigning · {opinions.FavourCampaigning}\nOpenly against · {opinions.OpposeCampaigning}\nUndecided · {opinions.Undecided}\nNo public view · {opinions.Undisclosed}",
                    $"С правом голоса · {opinions.Members}\nОткрыто за агитацию · {opinions.FavourCampaigning}\nОткрыто против · {opinions.OpposeCampaigning}\nНе определились · {opinions.Undecided}\nНет открытой позиции · {opinions.Undisclosed}"), 17, Ink);
                positions.Name="stand-public-views";
                positions.TooltipText=BiographyText("Only views shared openly in the current membership. See the dated ballot for the actual vote.",
                    "Только открытые позиции нынешних участников. Итог голосования указан в протоколе за день заседания.");
            }
            StandPracticeNote(index,group.Id);
            RoomLink(index, BiographyText("Back to the agenda", "К повестке"), () =>
            {
                CloseReading();
                (_policyButtons.GetChildren().OfType<Button>().FirstOrDefault() ?? _assemblyRollLink).GrabFocus();
                _campaignScroll.ScrollVertical = 0;
            }).Name = "minutes-to-agenda";
            InterviewDocket(register,group);
            var governance = _simulator.ViewGovernance(group.Id);
            if (records.Length == 0)
            {
                EditorialLabel(register, BiographyText("No policy motions on file", "Вопросов о правилах пока нет"), 29, Ink);
                OverviewLabel(register, BiographyText("Propose a motion at the meeting. Its date, filed ballots and decision will appear here.",
                    "Внесите вопрос на собрании. В реестре появятся дата внесения, протоколы голосования и решение."), 19, MutedInk);
                var available = governance.Policies.Where(m => m.UnavailableReason is null).ToList();
                if (available.Count == 0) return;
                Rule(register, Burgundy, 2);
                BoldLabel(register, BiographyText("ELIGIBLE MOTIONS", "МОЖНО ВНЕСТИ НА СОБРАНИИ"), 17, Burgundy);
                foreach (var item in available)
                {
                    var action = _policyButtons.GetNodeOrNull<Button>("assembly-raise-" + item.PolicyId);
                    if (action is null) continue;
                    var link = RoomLink(register, PolicyTitle(item.PolicyId, item.Title), () =>
                    {
                        CloseReading();
                        action.GrabFocus();
                        _campaignScroll.EnsureControlVisible(action);
                    });
                    link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                    link.Alignment = HorizontalAlignment.Left;
                    link.Name = "minutes-review-" + item.PolicyId;
                }
            }
            foreach (var motion in records)
            {
                var status = motion.IsOpen ? BiographyText("OPEN", "ОТКРЫТ")
                    : motion.Status == PolicyDisputeStatus.Lapsed ? BiographyText("LAPSED", "СНЯТ") : BiographyText("DECIDED", "РЕШЕНО");
                BoldLabel(register, MatchDate(motion.SettledOn ?? motion.RaisedOn) + "   /   " + status, 17, Burgundy);
                EditorialLabel(register, PolicyTitle(motion.PolicyId, motion.Title), 26, Ink);
                OverviewLabel(register, motion.IsOpen
                    ? BiographyText("No fixed closing date", "Срок решения не установлен")
                    : motion.Status == PolicyDisputeStatus.Lapsed
                        ? BiographyText("No majority. Existing policy stands.", "Голосов не хватило. Правила прежние.")
                        : PolicySettlementText(motion), 19, Ink);
                if(motion.Petition is { } pair)
                {
                    OverviewLabel(register,PetitionText(pair),18,Burgundy).Name=$"petition-{motion.Id.Value:N}";
                    RoomLink(register,BiographyText("Previous decision","Прежнее решение"),
                        ()=>OpenArchiveRecord(pair.Previous)).Name=$"petition-first-{motion.Id.Value:N}";
                }
                if (motion.IsOpen)
                {
                    Rule(register, RuleInk, 1);
                    BoldLabel(register, BiographyText("DECLARED POSITIONS", "ЗАЯВЛЕННЫЕ ПОЗИЦИИ"), 17, Burgundy);
                    var declarations = motion.DeclaredStances.ToDictionary(d => d.CharacterId);
                    foreach (var member in governance.Authority.Take(6))
                    {
                        var receipt = Columns(register, 10);
                        AddSupporterMark(receipt, member.CharacterId, 48);
                        var copy = ColumnBody(receipt);
                        BoldLabel(copy, CharacterName(member.CharacterId), 19, Ink);
                        var text = declarations.TryGetValue(member.CharacterId, out var item)
                            ? MatchDate(item.DeclaredOn) + "   /   " + (item.Position == PolicyPosition.Uncommitted
                                ? BiographyText("Declared undecided", "Позиция пока не определена")
                                : PolicyPositionTitle(motion.PolicyId, item.Position, motion.Label(item.Position)))
                            : BiographyText("No declaration on file", "Заявления нет");
                        OverviewLabel(copy, text, 17, MutedInk);
                    }
                    if (governance.Authority.Count > 6)
                        RoomLink(register, BiographyText("Read all declarations", "Все заявления"), () =>
                        {
                            CloseReading();
                            ReadAssemblyRoll();
                        });
                }
                if (_world.Career?.Duties is { } duties)
                    foreach (var duty in duties.Where(d => d.Kind == CareerDutyKind.CouncilBallot &&
                        d.Group == group.Id && d.Subject == motion.Id.Value && d.Ballot is not null &&
                        _simulator.HistoryTextFor(d.Record, group.Id) is not null).OrderByDescending(d => d.Day))
                        OverviewLabel(register, RecordedBallotText(duty, duty.Ballot), 18, MutedInk);
                if (motion.SettledHistoryId is { } record)
                    RoomLink(register, Ui("assembly-open-minutes"), () => OpenArchiveRecord(record))
                        .Name = $"minutes-record-{record.Value:N}";
                Rule(register, RuleInk, 1);
            }
        }
        _refreshFront += Update;
        Update();
    }
}
