using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private VBoxContainer _institutions = null!;

    private string HomeReason(StandCause cause)=>cause switch
    {
        StandCause.Ownership=>BiographyText("Ownership transfer","Смена владельца"),
        StandCause.TicketPrice=>BiographyText("Ticket discount refused","Отказ снизить цену билета"),
        StandCause.GroundMove=>BiographyText("Home ground moved","Переезд стадиона"),
        StandCause.Federation=>BiographyText("International licence suspended","Приостановка международной лицензии"),
        _=>BiographyText("Identification at the gate","Проверка документов на входе")
    };
    private string HomeQuestion(HomeMandate v)=>v.Term switch
    {
        HomeTerm.SixWeeks=>BiographyText("Boycott through ","Бойкот по ")+MatchDate(v.On.AddDays(HomeMandate.Duration-1)),
        HomeTerm.UntilReview=>BiographyText("Boycott until a new vote","Бойкот до нового решения"),
        _=>BiographyText("Resume home bookings","Возобновить заявки на домашние матчи")
    };
    private string HomeMinutes(HomeMandate v)
    {
        var verdict=v.Passed()?BiographyText("Carried","Принято"):BiographyText("Declined","Отклонено");
        return HomeReason(v.Grounds.Cause)+" · "+HomeQuestion(v)+" · "+verdict+" · "+
            BiographyText($"Support {v.Support()}, needed {v.Required()}.",
                $"За {v.Support()}, нужно {v.Required()}.");
    }

    private void HomeCall(Container sheet,OrganizationId owner)
    {
        if(_simulator.HomeInvitation(owner) is not {} contact) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var note=OverviewLabel(sheet,T($"Those who waited · ready {contact.Ready}, still away {contact.Waiting}",
            $"После паузы · готовы вернуться {contact.Ready}, пока остаются дома {contact.Waiting}"),18,Ink);
        note.Name="home-call-count";
        note.SetMeta("waiting",contact.Waiting);
        note.SetMeta("returned",contact.Ready);
        if(contact.Waiting==0) return;
        OverviewLabel(sheet,T("Meet someone from the returning party at a story evening. One shared night with a trusted reader or two with the same new contact. A booking alone does not count.",
            "Нужна встреча с тем, кто возвращается на сектор. Один вечер историй с давним знакомым или два с одним новым. Учитывается личное участие."),17,Ink);
        if(contact.Booked is {} day)
            OverviewLabel(sheet,T("Story evening booked · ","Вечер историй назначен · ")+MatchDate(day),17,Burgundy).Name="home-call-date";
        else if(contact.Offer is {} offer)
        {
            var pay=offer.Funding.FundId==null?T("group cash","касса"):T("community fund","целевой фонд");
            SeasonLink(sheet,T("Book evening · ","Назначить вечер · ")+MatchDate(offer.Preview.Date)+" · "+
                Money(offer.Preview.Cost)+" · "+pay,"home-call-book",()=>RunCultureAction(()=>
                {
                    _simulator.InviteAfterMandate(offer);
                    return T("Story evening booked · ","Вечер историй назначен · ")+MatchDate(offer.Preview.Date);
                }));
        }
        else OverviewLabel(sheet,T("No joint invitation available. Check contacts and funds.",
            "Сейчас общая встреча недоступна. Проверьте связи и средства."),17,Burgundy).Name="home-call-empty";
    }

    private void HomeMandatesDesk(OrganizationId owner)
    {
        var active=_world.HomePause(owner,_world.CurrentDate);
        var last=_world.HomeMandates.LastOrDefault(v=>v.Owner==owner);
        var offers=_simulator.HomeQuestions(owner).ToList();
        if(last==null && offers.Count==0) return;
        var sheet=DocumentSurface(_institutions,"document",Sheet,1,16,10);
        BoldLabel(sheet,BiographyText("HOME END   /   GROUP BOOKINGS","ДОМАШНИЙ СЕКТОР   /   ЗАЯВКИ ГРУППЫ"),18,Burgundy).Name="home-order-title";
        OverviewLabel(sheet,BiographyText("Only new domestic home bookings and displays. Paid plans, personal tickets and away days are separate.",
            "Только новые заявки и оформление дома во внутренних турнирах. Оплаченные заказы, личные билеты и выезды сохраняются."),17,Ink);
        if(last!=null)
        {
            var text=OverviewLabel(sheet,MatchDate(last.On)+" · "+HomeMinutes(last),18,Ink);
            text.Name="home-order-result";
            text.SetMeta("active",active!=null);
            var row=Columns(sheet);
            SeasonLink(row,BiographyText("Minutes","Протокол"),"home-order-vote",()=>OpenArchiveRecord(last.Paper().Id));
            SeasonLink(row,HomeReason(last.Grounds.Cause)+" · "+MatchDate(last.Grounds.Since),"home-order-source",
                ()=>OpenArchiveRecord(last.Grounds.Source));
            if(last.Hearing is {} hearing)
                SeasonLink(row,BiographyText("Story evening","Вечер историй"),"home-order-hearing",()=>OpenArchiveRecord(hearing));
            if(active!=null)
            {
                var since=MatchDate(active.On.AddDays(HomeMandate.ReviewDays));
                OverviewLabel(sheet,(active!=last ? HomeQuestion(active)+" · " : "")+BiographyText($"Review from {since}. Hold a paid story evening with two participants after the vote. Return within 42 days of the evening. Leadership confidence 40 or more.",
                    $"Пересмотр с {since}. После решения нужен оплаченный вечер историй с двумя участниками. Обратитесь в течение 42 дней после вечера. Доверие к руководству от 40."),17,Burgundy);
            }
            else OverviewLabel(sheet,BiographyText("No current group boycott of home bookings.","Сейчас бойкота домашних заявок нет."),17,Ink);
        }
        HomeCall(sheet,owner);
        if(offers.Count==0) return;
        var options=offers.GroupBy(v=>v.Grounds).ToArray();
        int chosen=0;
        bool consent=false;
        var actions=new VBoxContainer();
        if(options.Length>1)
        {
            var pick=new OptionButton{Name="home-order-reason"};
            sheet.AddChild(pick);
            foreach(var item in options) pick.AddItem(HomeReason(item.Key.Cause)+" · "+MatchDate(item.Key.Since));
            pick.ItemSelected+=index=>{ consent=false; Draw((int)index); };
        }
        sheet.AddChild(actions);
        void Draw(int which)
        {
            ClearChildren(actions);
            chosen=which;
            var item=options[chosen];
            if(active==null)
                SeasonLink(actions,(options.Length==1?HomeReason(item.Key.Cause)+" · "+MatchDate(item.Key.Since):BiographyText("Read the club notice","Открыть основание")),"home-order-grounds",
                    ()=>OpenArchiveRecord(item.Key.Source));
            var personal=_simulator.HasHomeVote(item.First());
            if(personal)
            {
                var sign=RoomLink(actions,consent?BiographyText("Including my vote · withdraw","Учитывается мой голос · отозвать"):
                    BiographyText("Without my vote · add my support","Без моего голоса · поддержать лично"),()=>
                    {
                        consent=!consent;
                        Draw(chosen);
                        actions.FindChild("home-order-personal",true,false)?.CallDeferred("grab_focus");
                    });
                sign.Name="home-order-personal";
            }
            var buttons=Columns(actions);
            var ballot=consent ? _simulator.HomeQuestions(owner,true).Where(m=>m.Grounds==item.Key) : item.AsEnumerable();
            foreach(var proposal in ballot)
            {
                var count=BiographyText($"Vote · {proposal.Support()} in favour, {proposal.Required()} needed",
                    $"Голосовать · за {proposal.Support()}, нужно {proposal.Required()}");
                var action=RoomLink(buttons,HomeQuestion(proposal)+"\n"+count,()=>RunCultureAction(()=>
                    HomeMinutes(_simulator.DecideHomeMandate(proposal,consent))));
                action.Name="home-order-"+proposal.Term;
                action.SetMeta("cause",proposal.Grounds.Cause.ToString());
                action.SetMeta("passed",proposal.Passed());
            }
        }
        Draw(0);
    }

    private void BuildInstitutions(VBoxContainer container)
    {
        _institutions = new VBoxContainer();
        container.AddChild(_institutions);
    }

    private string RegionalEvidence(ClubTransition policy, RegionalReview file) =>
        BiographyText($"Relegations in six seasons · {file.Relegations}. Last season at home · {file.HomeVisits} attendances on {file.HomeBookings} group bookings. Transfer on {MatchDate(policy.TransferOn)}.",
            $"Вылеты за шесть сезонов · {file.Relegations}. Дома за прошлый сезон · {file.HomeVisits} посещений по {file.HomeBookings} групповым заявкам. Смена владельца · {MatchDate(policy.TransferOn)}.");

    private void ExchangeLicenceDates(VBoxContainer sheet, OrganizationId owner, bool fromExchange)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var risks=_simulator.ExchangeLicences(owner);
        if(risks.Count==0) return;
        var policy=_simulator.DomesticInstitutionOf(owner)!;
        var prefix=fromExchange ? "exchange-licence" : "rules-licence";
        Rule(sheet,Ink,1);
        BoldLabel(sheet,T("CLUB EXCHANGES · LICENCE","КЛУБНЫЙ ОБМЕН · ЛИЦЕНЗИЯ"),18,Burgundy).Name=prefix+"-heading";
        var first=true;
        foreach(var risk in risks)
        {
            var key=prefix+(first ? "" : "-"+risk.Match.Id.Value.ToString("N"));
            first=false;
            var game=risk.Match;
            SeasonLink(sheet,MatchDate(game.Date)+"   /   "+FixtureLabel(game),key+"-plan",()=>OpenMatchday(game.Id));
            var amount=Money(risk.Invitation);
            var paid=T($"Invitation paid · {amount}. ",$"Приглашение оплачено · {amount}. ");
            if(risk.Booking is {} cost)
                paid+=T($"Booking paid · {Money(cost)}. ",$"Бронь оплачена · {Money(cost)}. ");
            else paid+=T("Still to book by ","Оформить бронь до ")+MatchDate(risk.NeededBy)+". ";
            if(risk.Cancellation is {CanCancel:true} refund)
            {
                var value=Money(refund.Refund);
                paid+=refund.Refund>0 && refund.HalfRefundUntil is {} until
                    ? T($"Withdraw through {MatchDate(until)} for {value} back.",$"Отмена по {MatchDate(until)} · вернут {value}.")
                    : T("No travel refund remains.","Срок возврата за проезд истёк.");
            }
            OverviewLabel(sheet,paid,17,Ink).Name=key+"-cost";
            if(risk.Booking!=null && _world.CoastTravelBlock(_world.Organizations[owner].ClubId,game,_world.CurrentDate)!=null)
                OverviewLabel(sheet,T("Travel documents remain valid. Club eligibility is separate.",
                    "Документы на поездку действуют. Допуск клуба проверяют отдельно."),17,Ink);
            if(_world.StadiumIdentificationOn(game)!=null)
                OverviewLabel(sheet,T("Stadium entry also requires Fan ID.","На стадионе также нужен паспорт болельщика."),17,Burgundy);
            var last=MatchDate(risk.LastFiling);
            var ruling=risk.Hearing is {} date ? MatchDate(date) : "—";
            var time=risk.Pending
                ? T("Decision due ","Решение комиссии · ")+ruling
                : T($"Apply by {last}. Earliest decision · {ruling}",$"Последний день подачи · {last}. Решение не раньше {ruling}");
            if(!risk.InTime)
                time+=T(". Too late for this match. The group cannot attend.",". К этому матчу уже не успеть. Группа не попадёт на трибуну.");
            else if(!risk.Pending && policy.TransferId==null)
                time+=T(". Filing opens ",". Начало приёма · ")+MatchDate(policy.TransferOn);
            var note=OverviewLabel(sheet,time,18,risk.InTime ? Ink : Burgundy);
            note.Name=key+"-timing";
            note.SetMeta("in_time",risk.InTime);
            note.SetMeta("pending",risk.Pending);
            if(fromExchange && risk.CanFile)
                SeasonLink(sheet,T("File now · group pays ","Подать сейчас · из кассы ")+Money(risk.Fee),key+"-file",()=>
                    RunCultureAction(()=>
                    {
                        _simulator.FileExchangeLicence(risk);
                        return T("Licence review paid. Decision due ","Проверка оплачена. Решение комиссии · ")+ruling;
                    }));
        }
        Rule(sheet,Ink,1);
    }

    private void RefreshInstitutions()
    {
        ClearChildren(_institutions);
        var organization = GetSelectedOrganization();
        var id = organization.Id;
        var policy = _simulator.DomesticInstitutionOf(id);
        var home = _world.Clubs[organization.ClubId];
        BuildTrust(_institutions,organization);
        BuildGroundHeritage(_institutions,organization);
        HomeMandatesDesk(id);
        var address = home.Id == GroundTransfer.Club && _world.OldEnd?.Settlement != null ? GroundTransfer.Wharf.Name : home.Ground;
        var spread = Columns(_institutions, 9);
        var gate = WorldPhotograph(spread, "club-notice", "world_ground_gate", .88f, 468,
            BiographyText("Club notice", "Объявление клуба") + "   /   " + MatchDate(_world.CurrentDate), home.Name);
        OverviewLabel(gate, string.Join("   ·   ", new[] { AtlasCityLabel(home.City), address }
            .Where(item => !string.IsNullOrWhiteSpace(item))), 19, Sheet);
        var homeGames = _simulator.UpcomingMatchdays(id).Where(item => item.HomeClubId == home.Id)
            .OrderBy(item => item.Date).Take(4).ToList();
        var next = homeGames.FirstOrDefault();
        if (next != null)
        {
            Rule(gate, TerracePlanView.Pencil, 1);
            BoldLabel(gate, BiographyText("Next home game", "Ближайший домашний матч") + "   /   " + MatchDate(next.Date), 18, Sheet);
            SeasonLink(gate, FixtureLabel(next), "club-home-plan", () => OpenMatchday(next.Id));
        }
        if (home.Id == GroundTransfer.Club && _world.OldEnd == null && GroundTransfer.Pilot(_world) &&
            _institutions.FindChild("end-open",true,false) == null)
            OverviewLabel(gate,BiographyText("Ground heritage opens after your group stages a paid workshop design at home.",
                "Проект сохранения стадиона откроется после домашнего показа оплаченного эскиза из мастерской."),17,Sheet);
        if (homeGames.Count > 1)
        {
            var dates = DocumentSurface(_institutions, "ticket", Sheet);
            BoldLabel(dates, BiographyText("LATER HOME GAMES", "СЛЕДУЮЩИЕ ДОМАШНИЕ МАТЧИ"), 17, Burgundy);
            var row = Columns(dates);
            foreach (var date in homeGames.Skip(1))
            {
                var slip = ColumnBody(row);
                BoldLabel(slip, MatchDate(date.Date), 18, Ink);
                SeasonLink(slip, FixtureLabel(date), "club-home-" + date.Id.Value, () => OpenMatchday(date.Id));
            }
        }
        var notice = DocumentSurface(spread, "document", Sheet, 1.12f, 21, 18);
        var desk = Columns(notice);
        ClubPrint(desk, _world.Clubs[organization.ClubId], 52);
        var statusPage = ColumnBody(desk);
        EditorialLabel(statusPage, BiographyText("Ownership, access and licensing", "Владелец, пропуск и лицензия"), 25, Ink);
        if (policy is null)
        {
            Rule(notice, Ink, 2);
            PrintLine(notice, BiographyText("Standing with the club", "Отношения с администрацией"),
                _world.AdministrationStanding(id, home.Id).ToString("+0;-0;0"));
            Rule(notice, RuleInk, 1);
            EditorialLabel(notice, BiographyText("Ownership file", "Дело о смене владельца"), 27, Burgundy);
            if (_world.RegisterFor(organization.ClubId)?.Schedule != null)
            {
                OverviewLabel(notice, BiographyText(
                    "No takeover announced. In this fictional league, repeated relegation can bring new owners. The association reviews entry rules independently.",
                    "Смены владельца пока нет. В этом игровом сценарии повторный вылет из высшего дивизиона может привести к продаже клуба. Правила прохода пересматривает ассоциация."), 19, Ink).Name = "regional-watch";
                return;
            }
            OverviewLabel(notice, BiographyText("Follow the transfer to see the date, admission conditions and federation decision.",
                "Откройте дело о смене владельца. Здесь появятся сроки, условия прохода и решение федерации."), 19, MutedInk);
            var climate = StudyOptions(notice, "access-climate", BiographyText("Review frequency", "Частота пересмотра правил"),
                BiographyText("Stable · rare reviews", "Стабильный сценарий · редкий пересмотр"),
                BiographyText("Usual review frequency", "Обычная частота пересмотра"),
                BiographyText("Volatile · frequent reviews", "Переменчивый сценарий · частый пересмотр"));
            climate.Select((int)AccessClimate.Standard);
            climate.Disabled = _simulator.ClubTransitionUnavailableReason(id) != null;
            var follow = AddButton(notice, BiographyText("Follow the club ownership transfer", "Следить за сменой владельца клуба"), () => RunCultureAction(() =>
            {
                var transfer = _simulator.FollowClubTransition(id, (AccessClimate)climate.Selected);
                return BiographyText($"Ownership transfer announced for {FormatDate(transfer.TransferOn)}.", $"Смена владельца назначена на {MatchDate(transfer.TransferOn)}.");
            }));
            follow.Name = "ownership-follow";
            SetAvailability(follow, _simulator.ClubTransitionUnavailableReason(id));
            return;
        }

        string OwnerName(string key) => !_russian ? key : key switch
        {
            RegionalReview.Trust or "Club members' trust" => "Объединение членов клуба",
            RegionalReview.Cooperative => "Кооператив стадиона",
            RegionalReview.Consortium => "Товарищество управляющих стадионом",
            _ => key
        };
        var owner = policy.TransferId is null ? policy.PreviousOwner : policy.IncomingOwner;
        if (policy.Regional is { } file)
        {
            var affected = _world.Clubs[policy.ClubId].Name;
            EditorialLabel(statusPage, affected + BiographyText(" · fictional scenario", " · игровой сценарий"), 19, Burgundy)
                .Name = "regional-club";
            OverviewLabel(notice, RegionalEvidence(policy, file), 18, Ink).Name = "regional-evidence";
            SeasonLink(notice, BiographyText("Read the club announcement", "Читать заявление клуба"),
                "regional-file", () => OpenArchiveRecord(policy.AnnouncementId));
        }
        OverviewLabel(statusPage, BiographyText("Owner · ", "Владелец · ") + OwnerName(owner), 19, Ink);
        if (policy.TransferId is null)
            OverviewLabel(statusPage, MatchDate(policy.TransferOn) + "   /   " + OwnerName(policy.IncomingOwner), 18, Burgundy);
        var access = policy.TransferId is null ? BiographyText("Trial announced", "Анонсирован пробный режим")
            : AccessScopeLabel(_world.AccessOn(policy, _world.CurrentDate), policy);
        var international = policy.TransferId is null ? BiographyText("Review announced", "Назначена проверка")
            : _world.TrustCleared(policy,_world.CurrentDate) || policy.Federation?.ClearanceId is not null ? BiographyText("International club licence restored", "Лицензия восстановлена")
            : BiographyText("International club licence suspended. National friendlies continue.", "Лицензия приостановлена. Товарищеские матчи сборных продолжаются.");
        Rule(notice, Ink, 2);
        OverviewLabel(notice, BiographyText("Stadium access", "Проход на стадион") + "   /   " + access, 19, Ink);
        OverviewLabel(notice, BiographyText("Federation", "Федерация") + "   /   " + international, 19, Ink);
        PrintLine(notice, BiographyText("Standing with the club", "Отношения с администрацией"),
            _world.AdministrationStanding(id, policy.ClubId).ToString("+0;-0;0"));
        TrialAfterMove(notice,policy);
        AccessNotice(notice, policy, id);
        var orders = Columns(_institutions, 8);
        _institutions.MoveChild(orders, 1);
        Button Decision(string label, System.Action action)
        {
            var button = AddButton(orders, label, action);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            return button;
        }
        var pending = _simulator.PendingCredentials(id).Count;
        var credentials = Decision(BiographyText($"Sponsor Fan ID registration ({pending * ClubTransition.CredentialPrice:0.00} units)", $"Оплатить паспорта болельщиков · {pending} шт. · {Money(pending * ClubTransition.CredentialPrice)}"), () =>
            RunCultureAction(() =>
            {
                var count = _simulator.RequestSupporterCredentials(id);
                return BiographyText($"{count} Fan ID registrations approved.", $"Оформлено паспортов болельщика · {count}.");
            }));
        credentials.Name = "trust-credentials";
        credentials.Visible = pending > 0 && _world.RegistrationRelevant(policy);
        SetAvailability(credentials,
            _simulator.RequestCredentialsUnavailableReason(id) == "Registration is closed while identification is inactive."
                ? BiographyText("Registration closed while Fan ID is inactive.", "Пока Fan ID не требуется, оформление закрыто.")
                : _simulator.RequestCredentialsUnavailableReason(id));
        var cover=_simulator.LicenceContribution(policy);
        var due=ClubTransition.ClearanceFee-cover;
        if (_world.ClubTrust is { Ruling.Decision:TrustDecision.NoDelegation or TrustDecision.Shortfall } failed &&
            failed.Transfer==policy.Id && organization.ClubId==policy.ClubId)
        {
            var paid=policy.Federation!=null;
            BoldLabel(notice,paid ? BiographyText("Licence application · paid","Заявка на лицензию · оплачено")
                : BiographyText("Funding the licence after the refund","Как оплатить лицензию после возврата"),19,Burgundy).Name="licence-gap";
            PrintLine(notice,BiographyText("Review fee","Сбор федерации"),Money(ClubTransition.ClearanceFee));
            PrintLine(notice,BiographyText("Club ticket income","Из выручки клуба"),Money(cover)).Name="licence-club";
            PrintLine(notice,BiographyText("Group funds","Из кассы группы"),Money(due)).Name="licence-group";
            if (!paid)
            {
                var since=MatchDate(failed.Match);
                OverviewLabel(notice,cover>=GateContribution.Limit*GateContribution.PerAdmission
                    ? BiographyText("Club limit reached. Waiting will not lower the fee.","Клуб внёс максимум. Сумма к оплате больше не снизится.")
                    : BiographyText($"Apply now or wait. For home games from {since}, the club pays 10 per personal ticket bought under the new owner and used. Limit 30. No second charge.",
                        $"Можно подать сейчас или подождать. За личные билеты, купленные при новом владельце и использованные дома с {since}, клуб платит по 10 из выручки. Предел 30. Повторных списаний нет."),17,Ink);
            }
        }
        ExchangeLicenceDates(notice,id,false);
        var fileReview=Decision(BiographyText($"Request federation licensing review ({due:0.00} units)", $"Подать документы в федерацию · {Money(due)}"), () =>
            RunCultureAction(() =>
            {
                _simulator.RequestFederationReview(id);
                return BiographyText("The federation accepted the licensing documents for review.", "Федерация приняла документы на рассмотрение.");
            }));
        fileReview.Name="licence-file";
        if (_world.TrustCleared(policy,_world.CurrentDate))
            fileReview.Text=BiographyText("Licence through the cooperative · ","Лицензия через совет · ")+MatchDate(_world.ClubTrust.Hearing());
        else if (policy.Federation is {} lodged)
            fileReview.Text=(lodged.ClearanceId!=null
                ? BiographyText("Licence restored · ","Лицензия восстановлена · ")
                : BiographyText("Paid · decision due ","Оплачено · решение "))+MatchDate(lodged.DecisionOn);
        else if (_simulator.ExchangeLicences(id).FirstOrDefault() is {InTime:false})
            fileReview.Text=BiographyText("Later matches only · ","Только на будущие матчи · ")+Money(due);
        if(policy.Federation is {} receipt)
        {
            SeasonLink(notice,BiographyText("Application · ","Заявка · ")+MatchDate(receipt.SubmittedOn),
                "licence-submission",()=>OpenArchiveRecord(receipt.SubmissionId));
            if(receipt.ClearanceId is {} restored)
                SeasonLink(notice,BiographyText("Federation decision · ","Решение федерации · ")+MatchDate(receipt.DecisionOn),
                    "licence-restored",()=>OpenArchiveRecord(restored));
        }
        SetAvailability(fileReview,_simulator.FederationReviewUnavailableReason(id) switch
            {
                "The organization cannot afford the licensing review." => BiographyText("Insufficient group funds.","В кассе группы не хватает денег."),
                "Only supporters of the club under new ownership can sponsor this review." => BiographyText("Only the affected club’s supporters can apply.","Заявку может подать только группа этого клуба."),
                "Licensing opens after the transfer." => BiographyText("Apply after the handover.","Заявки принимаются после смены владельца."),
                string _ when policy.Federation is {ClearanceId:null} filing => BiographyText("Decision due ","Решение комиссии · ")+MatchDate(filing.DecisionOn),
                "Community review pending." => BiographyText("Community review pending.","Комиссия рассматривает заявку объединения."),
                "International club eligibility has been restored." => BiographyText("Licence restored.","Лицензия восстановлена."),
                var reason => reason
            });
        var fixture = _simulator.NextBoycottFixture(id);
        var voteAction=Decision(
            BiographyText("Put a peaceful boycott to a vote", "Голосовать за мирный бойкот") + (fixture is null ? "" : " · " + MatchDate(fixture.Date)), () =>
            RunCultureAction(() =>
            {
                var vote = _simulator.ProposeBoycott(id);
                return vote.Approved
                    ? BiographyText($"Boycott approved. {vote.Pledged.Count} supporters pledged to stay away.", $"Бойкот одобрен. Отказались от посещения матча · {vote.Pledged.Count}.")
                    : BiographyText($"Boycott declined. Consent {vote.Consent}, required {vote.Required}.", $"Бойкот отклонён. За · {vote.Consent}, требуется · {vote.Required}.");
            }));
        voteAction.Visible = fixture != null;
        SetAvailability(voteAction,_simulator.BoycottUnavailableReason(id) switch
        {
            "No members currently support a boycott." => BiographyText("No members currently support a boycott.","Пока никто не поддержал бойкот."),
            "The members have already voted on this fixture with this support." =>
                BiographyText("A vote has already taken place.","Голосование по этому матчу уже прошло."),
            var reason => reason
        });
        foreach (var vote in policy.Boycotts.Where(item => item.OrganizationId == id))
        {
            var match = _world.Fixtures.Single(item => item.Id == vote.FixtureId);
            var status = vote.Approved && _world.StadiumIdentificationOn(match) == null
                ? BiographyText("Called off · Fan ID no longer required", "Отменён · Fan ID уже не требуется")
                : vote.Result is { } result
                ? BiographyText($"{result.Participation.Count} took part | {result.Influence} influence | ",
                    $"Участников · {result.Participation.Count} | Влияние · {result.Influence} | ")
                    + (result.AccessSimplified ? BiographyText("Club suspended the trial", "Пробный режим приостановлен")
                        : WorldState.AdoptedAccessOn(policy, match.Date) != null
                            ? BiographyText("Association rules apply", "Решает ассоциация")
                            : BiographyText("Club retained Fan ID", "Паспорта болельщика сохранены"))
                : vote.Approved ? BiographyText($"{vote.Pledged.Count} pledged", $"Заявлено участников · {vote.Pledged.Count}")
                    : BiographyText($"Declined ({vote.Consent} of {vote.Required} needed)", $"Отклонено · {vote.Consent} из {vote.Required}");
            CultureLabel(_institutions).Text = BiographyText("Boycott", "Бойкот") + $" | {MatchDate(match.Date)} | {status}";
        }
    }
}
