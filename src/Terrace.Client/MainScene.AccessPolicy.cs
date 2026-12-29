using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string TrialVenueName(ClubTransition policy) =>
        _world.TrialVenue(policy) is {} site && _world.Venues.TryGetValue(site,out var ground)
            ? ground.Name : _world.Clubs[policy.ClubId].Ground;

    private void TrialAfterMove(Container page,ClubTransition policy)
    {
        if(policy.ClubId!=GroundTransfer.Club || _world.OldEnd?.Settlement is not {} move) return;
        var scope=_world.AccessOn(policy,_world.CurrentDate);
        var atCurrent=_world.RegistrationCoversHome(policy,scope,_world.CurrentDate);
        var venue=GroundTransfer.Wharf.Name;
        var title=TrialVenueName(policy);
        var term=policy.TransferId==null ? BiographyText("Trial announced at ","Пробный режим объявлен на ")+title :
            atCurrent ? BiographyText($"Fan ID applies at {venue}.",$"На {venue} действует Fan ID.") :
            scope is AccessScope.Ground or AccessScope.HomeLeague
            ? BiographyText($"The rule at {title} does not extend to {venue}.",
                $"Правило на {title} не распространяется на {venue}.")
            : BiographyText($"No Fan ID required at {venue}.",$"На {venue} Fan ID не требуется.");
        var line=OverviewLabel(page,MatchDate(move.On)+" · "+BiographyText("New home ground","Переезд команды")+"\n"+term,18,Burgundy);
        line.Name="trial-ground";
        line.SetMeta("current",atCurrent);
        line.SetMeta("site",title);
        var row=Columns(page);
        SeasonLink(row,BiographyText("Ground record","Дело о переезде"),"trial-ground-move",()=>OpenArchiveRecord(move.Record));
        SeasonLink(row,BiographyText("Trial notice","Объявление клуба"),"trial-ground-terms",()=>OpenArchiveRecord(policy.AnnouncementId));
    }

    private string AccessScopeLabel(AccessScope scope, ClubTransition policy)
    {
        var venue = TrialVenueName(policy);
        return scope switch
        {
            AccessScope.Ground => BiographyText($"Fan ID · {venue}, club games", $"Fan ID · {venue}, клубные матчи"),
            AccessScope.HomeLeague => BiographyText($"Fan ID · league at {venue}", $"Fan ID · чемпионат на {venue}"),
            AccessScope.DomesticLeague => BiographyText("Fan ID · domestic league games", "Fan ID · все матчи чемпионата"),
            AccessScope.DomesticClubEvents => BiographyText("Fan ID · all club games in the country", "Fan ID · все клубные матчи страны"),
            AccessScope.Repealed => BiographyText("Fan ID requirement repealed", "Требование Fan ID отменено"),
            _ => BiographyText("Fan ID requirement suspended", "Требование Fan ID приостановлено")
        };
    }

    private string AccessRulingLabel(AccessRuling choice) => choice switch
    {
        AccessRuling.Relax => BiographyText("Scope reduced", "Условия смягчены"),
        AccessRuling.Expand => BiographyText("Scope extended", "Охват расширен"),
        AccessRuling.Suspend => BiographyText("Suspension", "Приостановка"),
        AccessRuling.Repeal => BiographyText("Repeal", "Отмена"),
        AccessRuling.Replace => BiographyText("Replacement", "Новый регламент"),
        AccessRuling.Restore => BiographyText("Return under new terms", "Возврат с изменениями"),
        _ => BiographyText("No change", "Без изменений")
    };

    private string AttendanceBrief(ClubTransition policy,AccessInquiry review,AccessIndicators data)
    {
        var days=review.DecisionOn.DayNumber-policy.TransferOn.DayNumber;
        var line=BiographyText(
            $"Last year · visits {data.Attendance} · missed group places {data.Unserved} · group costs {Money(data.Spent)}",
            $"За год · проходов {data.Attendance} · не пришли с группой {data.Unserved} · расходы групп {Money(data.Spent)}");
        line+=BiographyText(
            $"\nDays since introduction {days} · boycott participants {data.Protests} · submissions {data.Submissions}",
            $"\nС начала проверки {days} дн. · участников бойкота {data.Protests} · обращений {data.Submissions}");
        if(data.Gate is { } g)
        {
            line+=BiographyText(
                $"\nHome tickets on record · alone {g.Independent} · with a group {g.Shared} · unused {g.Unused} · returned {g.Returned}",
                $"\nУчтённые домашние билеты · отдельно {g.Independent} · с группой {g.Shared} · не использовано {g.Unused} · сдано {g.Returned}");
            line+=BiographyText(
                $"\nPaid {Money(g.Charged)} · refunded {Money(g.Credits)} · retained {Money(g.Retained())}",
                $"\nОплачено {Money(g.Charged)} · возвращено {Money(g.Credits)} · осталось у клуба {Money(g.Retained())}");
            if(g.Credits>0)
                line+=BiographyText("\nRefunds strengthened the case for easing the rules.",
                    "\nВозвраты стали доводом в пользу смягчения правил.");
        }
        if(_world.CivicOn(policy.CountryId,review.OpenedOn) is { } agenda)
            line+="\n"+CivicAgenda(agenda);
        return line;
    }

    private string RulingText(ClubTransition policy, AccessDecision decision) =>
        AccessRulingLabel(decision.Ruling) + "   /   " + MatchDate(decision.EffectiveOn) + "   ·   " +
        AccessScopeLabel(decision.After, policy);

    // The paper of record is unchanged. Read it against decisions known on
    // this campaign date, including an announced change that has not begun.
    private string AccessAsOf(ClubTransition policy, AccessDecision selected)
    {
        var today = _world.CurrentDate;
        var current = AccessScopeLabel(_world.AccessOn(policy, today), policy);
        var now = BiographyText("Today · ", "Сегодня · ") + MatchDate(today) + "   /   " + current;
        if (selected.Implemented == null) return now;
        var next = AccessContext.At(policy, selected.Record, today)?.NextChange;
        if (next == null) return BiographyText("Still applies on ", "Без изменений на ") + MatchDate(today);
        var line = (next.Implemented == null ? BiographyText("Will change on ", "Изменится с ") :
            BiographyText("Changed on ", "Изменено с ")) + MatchDate(next.EffectiveOn) + "   /   " + AccessRulingLabel(next.Ruling);
        return line + "\n" + now;
    }

    private string AccessRecord(EventId record)
    {
        foreach (var policy in _world.ClubTransitions)
        foreach (var entry in policy.AccessReviews ?? [])
        {
            var heading = BiographyText("Association · fictional scenario", "Ассоциация · игровой сценарий") + "   /   ";
            if (entry.Record == record)
                return heading + BiographyText("Stadium rules under review. Comments through ", "Пересмотр правил входа. Приём обращений по ")
                    + MatchDate(entry.DecisionOn.AddDays(-1));
            if (entry.Submissions.FirstOrDefault(s => s.Record == record) is { } statement)
            {
                var plan = _world.MatchdayPlans.First(p => p.Id == statement.Plan);
                if (statement.Testimony != null)
                    return heading + BiographyText("The cooperative seat filed a boycott report. Registered supporters chose to stay away.",
                        "Представитель болельщиков передал отчёт о бойкоте. Зарегистрированные болельщики отказались от посещения.") +
                        "\n" + MatchDate(plan.Outcome.ResolvedOn) + "   /   " + Money(plan.Cost);
                return heading + BiographyText("Attendance report submitted", "Ведомость посещения направлена") +
                    "   ·   " + MatchDate(plan.Outcome.ResolvedOn) + "   ·   " + Money(plan.Cost);
            }
            if (entry.Decision is not { } ruling) continue;
            if (ruling.Record == record) return heading + RulingText(policy, ruling) + "\n" +
                AccessAsOf(policy, ruling) + "\n" + AttendanceBrief(policy,entry,ruling.Indicators);
            if (ruling.Implemented == record)
                return heading + BiographyText("From ", "С ") + MatchDate(ruling.EffectiveOn) + "   /   " +
                    AccessScopeLabel(ruling.After, policy) + "\n" + AccessAsOf(policy, ruling);
        }
        return string.Empty;
    }

    private void ShowSeatEvidence(VBoxContainer sheet,StandTestimony proof)
    {
        OverviewLabel(sheet,BiographyText(
            "Under the consultation mandate your cooperative seat can report a voluntary boycott. Only the association can change entry rules.",
            "На этих слушаниях место в совете даёт право сообщить о добровольном бойкоте. Решение о входе принимает ассоциация."),
            17,Ink).Name="stand-testimony";
        SeasonLink(sheet,BiographyText("Cooperative seat","Место в совете"),"stand-seat-source",()=>OpenArchiveRecord(proof.Seat));
        SeasonLink(sheet,BiographyText("Recorded boycott","Итоги бойкота"),"stand-vote-source",()=>OpenArchiveRecord(proof.Boycott));
    }

    private void GateReadingRoom(VBoxContainer sheet, OrganizationId owner)
    {
        if(_simulator.GateReaders(owner) is not {} room) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        Rule(sheet,Ink,1);
        var heading=BoldLabel(sheet,T("HOW THE NEWS TRAVELLED · ESTIMATE","КАК УЗНАЛИ О РЕШЕНИИ · ОЦЕНКА"),17,Burgundy);
        heading.Name="gate-room";
        var brief=OverviewLabel(sheet,T(
            $"First-hand · {room.Witnesses}   /   Press and council · {room.Readers}   /   Trusted contact · {room.Contacts}   /   No word · {room.Unreached}",
            $"Очевидцы · {room.Witnesses}   /   Редакция и совет · {room.Readers}   /   Через знакомых · {room.Contacts}   /   Не слышали · {room.Unreached}"),18,Ink);
        brief.Name="gate-audience";
        brief.SetMeta("direct",room.Witnesses);
        brief.SetMeta("newcomers",room.LaterIntake);
        if(room.Offer is {} offer)
        {
            OverviewLabel(sheet,T(
                $"New since the protests · {room.LaterIntake}. Read the decision with a newcomer before it takes effect. A shared evening can count as one meeting toward a return.",
                $"После бойкотов пришли · {room.LaterIntake}. Обсудите решение с новичком до вступления в силу. Если он придёт вместе с участниками бойкота, зачтётся одна встреча."),17,Ink);
            var day=MatchDate(offer.Preview.Date);
            var price=Money(offer.Preview.Cost);
            var source=offer.Funding.FundId==null ? T("group cash","касса") : T("community fund","целевой фонд");
            SeasonLink(sheet,T("Book a reading · ","Обсудить решение · ")+day+"   /   "+price+" · "+source,
                "gate-read",()=>RunCultureAction(()=>
                {
                    _simulator.ReadGateRuling(room);
                    return T("Reading booked · ","Вечер назначен · ")+day;
                }));
        }
        else if(room.Receipt is {} paper)
        {
            SeasonLink(sheet,T("Reading · ","Обсуждение · ")+MatchDate(room.Meeting.EventDate),
                "gate-reading-proof",()=>OpenArchiveRecord(paper.Id));
            if(room.Meeting.Outcome is {} result)
                SeasonLink(sheet,T("Attendance · ","Пришли · ")+result.Participants.Count,
                    "gate-reading-turnout",()=>OpenArchiveRecord(result.HistoryId));
        }
    }

    private string GateEditorial(VisibleHistoryEntry article)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if(article.Type is not (AccessInquiry.Opened or AccessInquiry.Adopted or AccessInquiry.Applied)) return null;
        foreach(var policy in _world.ClubTransitions)
        foreach(var item in policy.AccessReviews ?? [])
        {
            var name=_world.Clubs[policy.ClubId].Name;
            if(item.Record==article.Id)
            {
                if (item.Decision is { } known)
                    return name + " · " + T("Hearing concluded ", "Слушания завершены ") + MatchDate(known.AdoptedOn) +
                        " · " + RulingText(policy, known) + "\n" + AccessAsOf(policy, known);
                var day=MatchDate(item.DecisionOn);
                return T($"{name} · The hearing is open. No result has been announced. Check the decision on {day} before changing plans.",
                    $"{name} · Слушания открыты. Итог пока неизвестен. Перед сменой планов проверьте решение {day}.");
            }
            if(item.Decision is not {} ruling) continue;
            if(ruling.Record==article.Id)
            {
                var day=MatchDate(ruling.EffectiveOn);
                if(GateDiscussion.Opening(ruling))
                    return T($"{name} · The turnstile rules change on {day}. People who stayed away may need time to come back.",
                        $"{name} · Правила прохода меняются {day}. Тем, кто не ходил на матчи, может понадобиться время, чтобы вернуться.");
                return ruling.After==ruling.Before
                    ? T($"{name} · The review kept the same admission rules. Existing bookings still need the same checks.",
                        $"{name} · Порядок прохода сохранили. Для оплаченных билетов проверки остаются прежними.")
                    : T($"{name} · Check the scope of the ruling against the venue and tournament for bookings from {day}.",
                        $"{name} · Для матчей с {day} сверьте новые условия со стадионом и турниром в билете.");
            }
            if(ruling.Implemented==article.Id)
                return name + " · " + RulingText(policy, ruling) + "\n" + AccessAsOf(policy, ruling) +
                    T("\nPayment alone does not establish who attended.", "\nПо оплате билетов ещё нельзя судить о явке.");
        }
        return null;
    }

    private void AccessNotice(VBoxContainer notice, ClubTransition policy, OrganizationId id)
    {
        BuildPaidAccessNotice(notice,id);
        BuildStandReturn(notice,id);
        if (policy.AccessReviews?.LastOrDefault() is not { } hearing) return;
        Rule(notice, Ink, 2);
        var marker = BoldLabel(notice, BiographyText("ASSOCIATION   /   FICTIONAL SCENARIO", "АССОЦИАЦИЯ   /   ИГРОВОЙ СЦЕНАРИЙ"),
            17, Burgundy);
        marker.Name = "access-inquiry";
        marker.SetMeta("source", hearing.Record.Value.ToString());
        BuildAccessRegister(notice,policy);
        var publication=hearing.Decision?.Record ?? hearing.Record;
        SeasonLink(notice,hearing.Decision==null
            ? BiographyText("Read the open call","Объявление о слушаниях")
            : BiographyText("The ruling in the paper","Газета о решении"),"gate-paper",()=>
            {
                ShowWorkspace(Workspace.Records);
                ShowInNewsDesk(publication);
            });
        GateReadingRoom(notice,id);
        if (_world.CivicOn(policy.CountryId,hearing.OpenedOn) is { } report)
            SeasonLink(notice,BiographyText("Mandate at opening · ","Курс на момент открытия · ") + MatchDate(report.On),
                "civic-hearing-source",() => SeeCivicPaper(report)).SetMeta("source",report.Record.Value.ToString());
        if (hearing.Decision is not { } decision)
        {
            OverviewLabel(notice, BiographyText("Comments through ", "Приём обращений по ") + MatchDate(hearing.DecisionOn.AddDays(-1))
                + BiographyText("   ·   Decision ", "   ·   Решение ") + MatchDate(hearing.DecisionOn), 18, Ink);
            if (hearing.Submissions.FirstOrDefault(s => s.Organization == id) is { } submitted)
            {
                var title=submitted.Testimony!=null ? BiographyText("Boycott report filed","Отчёт о бойкоте принят") :
                    BiographyText("Attendance report filed","Ведомость принята");
                SeasonLink(notice, title + "   /   " + MatchDate(submitted.On),
                    "access-evidence-receipt", () => OpenArchiveRecord(submitted.Record));
            }
            else if (_simulator.AccessEvidence(id) is { } evidence)
            {
                var testimony=_world.CouncilEvidence(policy,hearing,evidence,_world.CurrentDate);
                if (testimony!=null) ShowSeatEvidence(notice,testimony);
                if(_simulator.PreviewAccessReport(id) is {} comparison)
                {
                    decimal Chance(AccessReview.Options o)=>o.Percent(AccessRuling.Relax,AccessRuling.Repeal,AccessRuling.Suspend);
                    var a=Chance(comparison.Current);
                    var b=Chance(comparison.WithReport);
                    OverviewLabel(notice,BiographyText(
                        $"Easing, suspension or repeal · {a:0.0}% now, {b:0.0}% if filed. The estimate can change until the vote.",
                        $"Смягчение, приостановка или отмена · сейчас {a:0.0}%, с ведомостью {b:0.0}%. До решения оценка может измениться."),
                        17,Ink).Name="access-estimate";
                }
                var paid = MatchDate(evidence.Outcome.ResolvedOn) +
                    BiographyText("   ·   already paid ","   ·   уже оплачено ")+Money(evidence.Cost);
                var action=testimony!=null ? BiographyText("File boycott report · ","Подать отчёт о бойкоте · ") :
                    BiographyText("Submit paid match report · ", "Направить ведомость матча · ");
                var submit = AddButton(notice, action + paid,
                    () => RunCultureAction(() =>
                    {
                        _simulator.SubmitAccessEvidence(id, evidence.Id);
                        return BiographyText("Report filed. The association has the final say.",
                            "Ведомость принята. Решение остаётся за ассоциацией.");
                    }));
                submit.Name = "access-submit";
                submit.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                OverviewLabel(notice, BiographyText("Only attendance totals are shared. Submission is free.",
                    "Передаются только итоги посещения. Подача бесплатна."), 16, MutedInk);
            }
            else
            {
                OverviewLabel(notice, BiographyText("A group can report a paid outing where someone lacked Fan ID in the past year.",
                    "Можно сообщить об оплаченном матче за последний год, куда кто-то не попал без Fan ID."), 17, MutedInk);
                if (_world.ClubTrust is {} seat && seat.Founder==id && seat.Transfer==policy.Id &&
                    _world.CivicOn(policy.CountryId,hearing.OpenedOn) is {} body &&
                    policy.Boycotts.Any(b=>b.OrganizationId==id && b.Result is {Participation.Count:>0}))
                {
                    var explanation=seat.Ruling?.Decision!=TrustDecision.Seated ?
                        BiographyText("No cooperative seat for a boycott report.","У группы нет места в совете для подачи отчёта о бойкоте.") :
                        body.Priority()!=PublicPriority.Consultation ?
                        BiographyText("This hearing accepts access refusals only.","На этих слушаниях принимают только отказы во входе.") :
                        BiographyText("A delegate needs a paid protest within the past year while holding the seat.",
                            "Представитель может подать отчёт об оплаченном матче за последний год в период своего мандата.");
                    OverviewLabel(notice,explanation,17,Ink).Name="stand-testimony-reason";
                }
            }
        }
        else
        {
            var link = SeasonLink(notice, RulingText(policy, decision), "access-ruling", () => OpenArchiveRecord(decision.Record));
            link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            link.SetMeta("source", decision.Record.Value.ToString());
            link.SetMeta("effective", decision.Implemented != null);
            OverviewLabel(notice, AttendanceBrief(policy,hearing,decision.Indicators), 17, Ink).Name="access-attendance";
            if (decision.Implemented == null)
                OverviewLabel(notice, BiographyText("Until then, current rules apply. Check your paid outings.",
                    "До этой даты действуют прежние правила. Проверьте оплаченные матчи."), 17, Burgundy);
            else if (decision.RevisitOn is { } next)
                OverviewLabel(notice, BiographyText("Next consultation · ", "Новое обсуждение · ") + MatchDate(next), 17, Ink);
        }
    }
}
