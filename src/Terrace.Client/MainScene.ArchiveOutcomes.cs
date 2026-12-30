using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private FoldableContainer _archiveOriginal;
    private Label _archiveOriginalText;

    private void BuildOriginalWording(Container record)
    {
        _archiveOriginal = new FoldableContainer
        {
            Name = "archive-original", Title = BiographyText("Original wording", "Исходная формулировка"),
            Folded = true, Visible = false
        };
        record.AddChild(_archiveOriginal);
        _archiveOriginalText = OverviewLabel(_archiveOriginal, string.Empty, 19, Ink);
    }

    private void RefreshOriginalWording(VisibleHistoryEntry entry)
    {
        _archiveOriginal.Visible = entry is not null && _archiveDetail.Text != entry.Text;
        // A refresh of the same selected record should not close an open disclosure.
        var text = _archiveOriginal.Visible ? entry.Text : string.Empty;
        if (_archiveOriginalText.Text == text) return;
        _archiveOriginal.Folded = true;
        _archiveOriginalText.Text = text;
    }

    // Public season results may be read by any observer. For group records, reconstruct only
    // the observer's own dated facts; otherwise retain the existing visibility-filtered wording.
    private string RussianOutcomeText(VisibleHistoryEntry entry)
    {
        var group = GetSelectedOrganization().Id;
        switch (entry.Type)
        {
            case CampaignSimulator.MuseumExhibitionContactHistoryType:
            case CampaignSimulator.MuseumCollaborationInvitedHistoryType:
            case CampaignSimulator.MuseumCollaborationAgreedHistoryType:
            case CampaignSimulator.MuseumCollaborationHeldHistoryType:
            case CampaignSimulator.MuseumCollaborationMissedHistoryType:
                return _simulator.ExhibitionMailFor(group,entry.Id) is {} note ? ExhibitionMailText(note) : null;
            case var key when SeasonOffice.IsOrder(key) || SeasonOffice.IsReview(key) || SeasonOffice.IsOutcome(key):
                var rotaEntry = _world.History.FirstOrDefault(h => h.Id == entry.Id && h.RestrictedTo?.Contains(group) == true);
                if (rotaEntry != null) return OfficeText(rotaEntry);
                break;
            case "ChantPerformance":
            case "ChantTraditionEstablished":
            case "ChantTraditionRevived":
            case "ChantRehearsalConfirmed":
                var chantPlan = _world.ChantPlans.FirstOrDefault(c => c.OrganizationId == group &&
                    (c.Outcome?.HistoryId == entry.Id || c.ConfirmationHistoryId == entry.Id
                        || c.Outcome?.TraditionHistoryId == entry.Id));
                if (chantPlan == null) break;
                var song = ChantName(chantPlan.MotifId,chantPlan.MotifName);
                if (entry.Type == "ChantRehearsalConfirmed")
                    return $"«{song}» · Репетиции оплачены на сумму {Money(chantPlan.Cost)}. Нужно голосов · {chantPlan.RequiredVoices}.";
                if (entry.Type == "ChantTraditionEstablished") return $"«{song}» стал традицией трибуны.";
                if (entry.Type == "ChantTraditionRevived") return $"На трибуне снова звучит «{song}».";
                if (chantPlan.Outcome is { } performance) return DescribeChant(chantPlan,performance);
                break;
            case StandHandover.Invitation:
            case StandHandover.Followup:
            case StandHandover.Taught:
            case StandHandover.Proposed:
            case StandHandover.Lapsed:
                return HandoverReceipt(entry,group);
            case GroupService.Source:
            case GroupService.Paid:
            case GroupService.Taught:
                return ServiceReceipt(entry, group);
            case AssociationMinute.RoomWarning:
                return "Группа потеряла помещение и не собиралась весь сезон. Ещё одно выселение без общего дела грозит расколом.";
            case AssociationMinute.RoomWalkout:
            case AssociationMinute.RoomVacancy:
                var minute = _world.History.FirstOrDefault(h => h.Id == entry.Id && h.RestrictedTo?.Contains(group) == true);
                if (minute == null) break;
                var officer = CharacterName(new CharacterId(minute.RelatedEntityIds.ElementAt(3)));
                return entry.Type == AssociationMinute.RoomWalkout
                    ? $"После очередного выселения группу покидает {officer}."
                    : $"После нового выселения {officer} уходит с поста. Принять дела некому.";
            case AssociationMinute.RoomRecovery:
                return "К очередному собранию группа вернулась к совместной работе.";
            case AssociationMinute.DuesBreak:
                return "Сбор взносов приостановлен. Свободных средств в кассе хватит на 18 месяцев взносов.";
            case AssociationMinute.DuesReturn:
                return "С учётом остатка в кассе и обязательств группы сбор взносов возобновлён.";
            case StandReturn.Source:
            case StandReturn.Trained:
            case StandReturn.Closer:
            case StandReturn.Missed:
                var evidence = _world.History.FirstOrDefault(h => h.Id == entry.Id && h.RestrictedTo?.Contains(group) == true);
                if (evidence == null) break;
                var origin = entry.Type == StandReturn.Source;
                var firstPerson = CharacterName(new CharacterId(evidence.RelatedEntityIds.ElementAt(origin ? 4 : 3)));
                var secondPerson = CharacterName(new CharacterId(evidence.RelatedEntityIds.ElementAt(origin ? 5 : 4)));
                if (origin)
                {
                    var earlier = _world.TriggeredEvents.First(e => e.Id.Value == evidence.RelatedEntityIds.ElementAt(1));
                    return $"{firstPerson} и {secondPerson} снова встретились после матча {MatchDate(earlier.TriggeredOn)}.";
                }
                if (entry.Type == StandReturn.Missed) return $"{firstPerson} и {secondPerson} не выполнили общее поручение.";
                var response = _world.TriggeredEvents.First(e => e.Id.Value == evidence.RelatedEntityIds.First());
                if (entry.Type == StandReturn.Closer) return response.SelectedChoiceId == StandReturn.Reconcile
                    ? $"{firstPerson} и {secondPerson} возобновили общение." : $"{firstPerson} и {secondPerson} решили работать вместе.";
                var role = response.SelectedChoiceId == StandReturn.Route ? "логистика" : "культурная работа";
                return $"{secondPerson} · Новый навык «{role}» после совместной работы с {firstPerson}.";
            case ArchiveCustody.Paid:
                return $"За копию программки заплатили {Money(ArchiveCustody.Cost)}.";
            case ArchiveCustody.Found:
            case ArchiveCustody.Taught:
            case ArchiveCustody.Lost:
                var trace = _world.History.FirstOrDefault(h => h.Id == entry.Id && h.RestrictedTo?.Contains(group) == true);
                if (trace == null || trace.RelatedEntityIds.Count != 5) break;
                var elder = CharacterName(new CharacterId(trace.RelatedEntityIds.ElementAt(3)));
                var apprentice = CharacterName(new CharacterId(trace.RelatedEntityIds.Last()));
                if (entry.Type == ArchiveCustody.Found)
                {
                    var programme = _world.Collectibles.FirstOrDefault(c => c.OwnerId == group && c.Id.Value == trace.RelatedEntityIds.ElementAt(1));
                    if (programme == null) break;
                    return $"{elder} и {apprentice} нашли программку вечера историй от {MatchDate(programme.AcquiredOn)}.";
                }
                if (entry.Type == ArchiveCustody.Lost) return $"Занятие сорвалось. {elder} и {apprentice} не завершили работу с программкой.";
                var offer = _world.TriggeredEvents.FirstOrDefault(e => e.Id.Value == trace.RelatedEntityIds.First() && e.OrganizationId == group);
                if (offer == null) break;
                var lesson = offer.SelectedChoiceId == ArchiveCustody.Copy ? "культурная работа" : "наставничество";
                return $"{elder} и {apprentice} разобрали архивную программку. Новый навык ученика — {lesson}.";
            case "EventTriggered":
            case "EventResolved":
            case "EventSuperseded":
                return RussianArchiveEvent(entry);
            case "BannerCreated":
            case "BannerBooked":
            case "BannerDisplayed":
            case "BannerNotDisplayed":
            case "BannerRetired":
            case BannerRestoration.HistoryType:
                return RussianBannerRecord(entry, group);
            case MuseumWish.Requested:
            case MuseumWish.Withdrawn:
                var request = _world.History.FirstOrDefault(h => h.Id == entry.Id && h.RestrictedTo?.Contains(group) == true);
                if (request?.RelatedEntityIds.Count >= 2 &&
                    _world.Fixtures.FirstOrDefault(f => f.Id.Value == request.RelatedEntityIds.ElementAt(1)) is { } sought)
                    return entry.Type == MuseumWish.Requested
                        ? $"Музей ищет использованный билет на матч {FixtureLabel(sought)} от {LongDate(sought.Date)}. Приём в дар до {LongDate(sought.Date.AddDays(MuseumWish.CollectionDays))}."
                        : $"Музей отозвал заявку на билет с матча {FixtureLabel(sought)} от {LongDate(sought.Date)}.";
                break;
            case HeadquartersCase.Placed:
                return "Из музейного хранилища в витрину штаба передан предмет коллекции.";
            case HeadquartersCase.Removed:
                return "Предмет из витрины штаба вернулся в музейное хранилище.";
            case ReadingRoom.FiledType:
            case ReadingRoom.AwardType:
                if (_world.NorthRoom is not { } roomPlan || roomPlan.Group != group) return null;
                if (entry.Id == roomPlan.Application)
                    return $"Обследование · 8. Резерв на ремонт · 42. Решение · {LongDate(roomPlan.ReviewOn())}.";
                return roomPlan.Outcome is { } choice ? ReadingDecision(choice.Decision) : null;
            case SupporterTrust.Ballot:
            case SupporterTrust.Judgement:
                if (_world.ClubTrust is not { } trust || trust.Founder != group) return null;
                if (entry.Id == trust.Minutes) return TrustVote(trust) + (trust.Approved() ? " Одобрено." : " Отклонено.");
                return trust.Ruling is { } ruling ? TrustOutcome(ruling.Decision) : null;
            case WharfHearing.Decision:
                return _world.OldEnd?.Hearing is {} hearing && _world.OldEnd.First.Group==group ?
                    WharfFinding(hearing) : null;
            case GroundTransfer.FiledKind:
            case GroundTransfer.FarewellKind:
            case GroundTransfer.ClosedKind:
            case GroundTransfer.AnniversaryKind:
                if (_world.OldEnd is not { } site || site.First.Group != group) return null;
                if (entry.Id == site.Notice) return $"Цель · {EndGoal(site.Goal)}. Последняя игра на North Bank · {LongDate(site.LastMatch)}.";
                if (entry.Id == site.FarewellRecord) return $"На прощальном матче побывали {site.ReturningParty(_world).Length} участников группы. Сектор · {EndName(site.First)}.";
                if (site.Settlement?.Record == entry.Id) return EndFinding(site.Settlement.Review.Decision);
                return $"Годовщина первого показа. Сектор · {EndName(site.First)}. Первый показ · {LongDate(site.First.On)}.";
            case MuseumTicket.Received:
                var ticket = _simulator.MuseumTicketsOf(group).FirstOrDefault(t => t.Accession == entry.Id);
                return ticket == null ? null : $"Музей принял в дар билет с матча {LongDate(ticket.Used)}. Сохранность {ticket.Condition(ticket.Acquired)}/100. Без оплаты.";
            case CampaignSimulator.MuseumExhibitionOpenedHistoryType:
            case CampaignSimulator.MuseumExhibitionClosedHistoryType:
                return RussianExhibitionRecord(entry, group);
            case "MembershipIncome":
                const string ending = " in membership dues.";
                if (!entry.Text.EndsWith(ending, System.StringComparison.Ordinal)) break;
                var dues = entry.Text[..^ending.Length].Split(" received ", 2);
                if (dues.Length == 2) return $"Группа «{dues[0]}» получила членские взносы на сумму {dues[1]}.";
                break;
            case PilotPyramid.DecisionHistoryType:
            case SerrandiaPyramid.DecisionHistoryType:
            case LeagueCalendar.MoveRecord:
                if (_world.History.FirstOrDefault(e=>e.Id==entry.Id) is not { } movement) break;
                var links=movement.RelatedEntityIds.ToArray();
                if (links.Length<2 || _world.Seasons.FirstOrDefault(s=>s.Id.Value==links[0]) is not { } finished) break;
                var promoted=new System.Collections.Generic.List<string>();
                var relegated=new System.Collections.Generic.List<string>();
                foreach(var id in links.Skip(entry.Type==LeagueCalendar.MoveRecord ? 2 : 8))
                {
                    if (!_world.Clubs.TryGetValue(new ClubId(id),out var side) ||
                        DivisionAppeal.Direction(_world,movement,side.Id) is not { } up) break;
                    (up ? promoted : relegated).Add(side.Name);
                }
                if(promoted.Count>0 && relegated.Count>0)
                    return $"Итоги сезона {finished.Name}   /   Повышение — {string.Join(", ",promoted)}. " +
                        $"Вылет — {string.Join(", ",relegated)}.";
                if(links.Length==8 && entry.Type!=LeagueCalendar.MoveRecord)
                    return $"Сезон {finished.Name} · Спорное место в таблице. Состав дивизионов остался прежним.";
                break;
            case "CommunityEventScheduled":
                if (_world.CommunityEvents.Find(e=>e.OrganizationId==group && e.SchedulingHistoryId==entry.Id) is not { } booking) break;
                var host=entry.Text.Split($" scheduled {booking.Name} for ",2);
                if (host.Length!=2) break;
                return $"{host[0]} · {CommunityEventName(booking.Kind)} · {booking.EventDate:dd.MM.yyyy}. Оплачено {Money(booking.Cost)}.";
            case "CommunityTraditionEstablished":
                if (_world.CommunityEvents.Find(e=>e.Outcome?.TraditionHistoryId==entry.Id) is not { } custom) break;
                var phrase=$"{custom.Name} became a tradition of ";
                if (!entry.Text.StartsWith(phrase,StringComparison.Ordinal)) break;
                var signed=entry.Text[phrase.Length..].Split(". Repeat gatherings",2);
                if(signed.Length!=2) break;
                return $"{signed[0]} · {CommunityEventName(custom.Kind)}. Новая традиция позволит записывать ещё три истории при следующей встрече.";
            case "CommunityEventResolved":
                var meeting = _world.CommunityEvents.FirstOrDefault(e => e.Outcome?.HistoryId == entry.Id);
                if (meeting?.Outcome is not { } meetingResult) break;
                var template = CommunityEventCatalog.Find(meeting.Kind);
                var titleLine = template.Name == meeting.Name ? CommunityEventName(meeting.Kind) : meeting.Name;
                // Keep the published host and venue. Never disclose participant names or private notes.
                var headline = entry.Text.Split($": {meeting.Name} at {meeting.Venue} ", 2);
                if (headline.Length != 2) break;
                var venue = meeting.Venue switch
                {
                    "the meeting room by Millbridge Park" => "зал у стадиона Millbridge Park",
                    "the netmakers' workroom" => "мастерская вязальщиков сетей",
                    "the upstairs room above the ferry office" => "комната над кассой парома",
                    _ => FiledPlace(meeting.Venue)
                };
                var outcomeLine = meetingResult.Result == CommunityEventResult.Completed
                    ? $"Участников — {meetingResult.Participants.Count}. {CommunityImpact(meeting.Kind, meetingResult.Impact)}"
                        + (meetingResult.TournamentPlace is { } rank ? CommunityUi("place", rank) : "")
                    : $"Не хватило участников. Пришло {meetingResult.Participants.Count} из {meeting.RequiredParticipants}.";
                return $"{headline[0]} · {titleLine} · {venue}. {outcomeLine}";
            case "LeadershipSuccession":
                // Use only the published wording, never a later appointment or a private voter list.
                var report = entry.Text.TrimEnd('.');
                var change = report.Split(" succeeded to leadership of ", 2);
                if (change.Length == 2)
                {
                    var club = change[1];
                    var method = "";
                    foreach (var (suffix, translation) in new[]
                    {
                        (" by the outgoing leader's own decision", " по решению прежнего руководителя"),
                        (" by a negotiated settlement", " по итогам переговоров"),
                        (" after a members' vote", " по итогам голосования участников"),
                        (" after a council vote", " по итогам голосования совета"),
                        (" after a vote of senior members", " по итогам голосования старших участников")
                    })
                    {
                        if (!club.EndsWith(suffix, System.StringComparison.Ordinal)) continue;
                        club = club[..^suffix.Length];
                        method = translation;
                        break;
                    }
                    if (_world.Organizations.Values.Any(item => item.Name == club))
                        return $"Новый руководитель группы «{club}»{method} — {change[0]}.";
                }
                var founding = report.Split(" became the first leader of ", 2);
                if (founding.Length == 2) return $"Первый руководитель группы «{founding[1]}» — {founding[0]}.";
                break;
            case "StandDesignCreated":
            case "StandDesignRevised":
                foreach (var design in _simulator.StandDesignsOf(group))
                {
                    if (design.Revisions.FirstOrDefault(r => r.HistoryId == entry.Id) is not { } revision) continue;
                    var section = StandDesignCatalog.FindSector(revision.SectorId);
                    var name = section is null ? revision.SectorLabel : WorkshopSector(section);
                    return $"«{design.Name}» · версия {revision.Number}. {name}. Слоёв: {revision.Layers.Count}. "
                        + $"Сетка {revision.Rows} × {revision.Columns}. Мест для держателей в эскизе: {revision.Capacity}.";
                }
                break;
            case "PolicyLapsed":
                var lapsed = _world.PolicyDisputes.FirstOrDefault(q => q.SettledHistoryId == entry.Id && q.OrganizationId == group);
                if (lapsed is not null)
                    return $"Вопрос «{PolicyTitle(lapsed.PolicyId, lapsed.Title)}» снят. Голосов не хватило. Правила остались прежними.";
                break;
            case "PersonalGroupDuty":
                var duty = _world.Career?.Duties?.FirstOrDefault(d => d.Record == entry.Id && d.Group == group);
                if (duty?.Kind is not (CareerDutyKind.CouncilBallot or CareerDutyKind.TableQuestion)) break;
                var question = _world.PolicyDisputes.FirstOrDefault(q => q.Id.Value == duty.Subject && q.OrganizationId == group);
                if (question is null) break;
                var title = PolicyTitle(question.PolicyId, question.Title);
                if (duty.Kind == CareerDutyKind.TableQuestion) return $"На рассмотрение группы внесён вопрос «{title}».";
                if (duty.Ballot is { } ballot)
                    return $"Голосование по вопросу «{title}». За — {ballot.For}, против — {ballot.Against}, воздержались — {ballot.Abstentions}.";
                break;

            case "ChoreographyOutcome":
                // This is the already-visible public result. Observers outside
                // the performing group receive the same localized facts.
                var display = _world.Choreographies.FirstOrDefault(d => d.Outcome?.HistoryId == entry.Id);
                if (display?.Outcome is not { } result) break;
                var home = _world.Fixtures.FirstOrDefault(f => f.Id == display.FixtureId);
                if (home is null) break;
                var groups=OrganizationName(display.OrganizationId)+(display.Partner is {} otherGroup ?
                    " и "+OrganizationName(otherGroup.OrganizationId) : "");
                var grade=result.Quality is {} achieved ? $" Оценка показа: {achieved}/100." : "";
                return $"{groups} · {FixtureLabel(home)} · {MatchDate(result.ResolvedOn)}. «{LayoutName(display.LayoutId, display.LayoutLabel)}». "
                    + $"{ResultLabel(result.Result)}. Участвовали: {result.Participants}, требовалось: {display.MinimumParticipants}."+grade;

            case "MatchdayOutcome":
                var plan = _world.MatchdayPlans.FirstOrDefault(p => p.OrganizationId == group && p.Outcome?.HistoryId == entry.Id);
                if (plan?.Outcome is not { } match) break;
                var fixture = _world.Fixtures.FirstOrDefault(f => f.Id == plan.FixtureId);
                if (fixture is null) break;
                var verb = plan.Venue == MatchdayVenue.Away ? "На выезд приехали" : "На матче присутствовали";
                var shortList = _world.History.FirstOrDefault(h => h.Type == SeasonOffice.Short
                    && h.RelatedEntityIds.First() == group.Value && h.RelatedEntityIds.ElementAt(1) == match.HistoryId.Value);
                return $"{FixtureLabel(fixture)} · {MatchDate(match.ResolvedOn)}. {OptionLabel(plan.OptionId)}. "
                    + $"{verb}: {match.Attendance} из {match.EligibleRoster}."
                    + (shortList == null ? "" : $" Не подтвердили оплаченных мест — {shortList.RelatedEntityIds.Count - 2}.");

            case HeadquartersCatalog.RentPaidHistoryType:
                var rent = _world.HeadquartersCharges.Where(c => c.OrganizationId == group && c.HistoryId == entry.Id
                    && c.Kind == HeadquartersChargeKind.WeeklyRent).OrderBy(c => c.DueOn).ToArray();
                if (rent.Length == 0) break;
                var period = rent.Length == 1 ? $"за неделю с {MatchDate(rent[0].DueOn)}"
                    : $"за {rent.Length} нед. с {MatchDate(rent[0].DueOn)}";
                return $"Группа «{OrganizationName(group)}» оплатила аренду {period}. Из кассы списано {Money(rent.Sum(c => c.Amount))}.";

            case HeadquartersCatalog.RoomLostHistoryType:
                var loss = _world.HeadquartersDecisions.FirstOrDefault(d => d.OrganizationId == group && d.HistoryId == entry.Id);
                if (loss is null) break;
                return $"Аренда прекращена. К {MatchDate(loss.EffectiveOn)} группа не внесла {Money(loss.WeeklyRent)}. "
                    + $"Владелец помещения удержал залог {Money(loss.Deposit)}.";

            case WorldState.SeasonCompletedHistoryType:
                var season = _world.Seasons.FirstOrDefault(s => s.CompletionHistoryId == entry.Id);
                if (season is null) break;
                var leaders = _simulator.SeasonStatus(season.Id).Standings.Where(row => row.Position == 1).ToArray();
                if (leaders.Length == 0) break;
                var clubs = string.Join(", ", leaders.Select(row => _world.Clubs[row.ClubId].Name));
                if(season.CompetitionId==NationsCup.Competition)
                    return NationsName()+"   /   "+MatchDate(entry.Date)+"   ·   "+
                        (leaders.Length>1 ? "Общий титул — " : "Победитель — ")+clubs+"\n"+NationsTable();
                if(season.CompetitionId==InvitationShield.Competition)
                    return ShieldTitle()+"   /   "+MatchDate(entry.Date)+"   ·   "+
                        (leaders.Length>1 ? "Общий титул — " : "Победитель — ")+clubs;
                return $"{LeagueEdition(season)} · сезон завершён {MatchDate(entry.Date)}. "
                    + $"{(leaders.Length == 1 ? "Первое место" : "Первое место разделили")}: {clubs}. Очки: {leaders[0].Points}.";
        }
        return null;
    }

    // Records keep the original English wording. Localize only the published fact, with the
    // same text available in the original-wording foldout and searchable in either language.
    private static string RussianArchiveEvent(VisibleHistoryEntry entry)
    {
        var parts = entry.Text.TrimEnd('.').Split(entry.Type == "EventTriggered" ? " was triggered for " : ": ", 2);
        if (parts.Length != 2) return null;
        foreach (var id in new[] { StandHandover.Lesson, StandHandover.Review })
        {
            var definition = StandHandover.Terms(id);
            if (parts[0] != definition.Title) continue;
            var heading = HandoverTitleRu(id);
            if (entry.Type == "EventTriggered") return $"Группа «{parts[1]}» · {heading}";
            if (entry.Type == "EventSuperseded") return $"{heading}. Время истекло.";
            if (definition.Choices.FirstOrDefault(c => c.Label == parts[1]) is { } choice)
                return $"{heading} · {HandoverChoiceRu(choice.Id)}.";
        }
        if (parts[0] == GroupService.Title)
        {
            if (entry.Type == "EventTriggered") return $"Группа «{parts[1]}» · {ServiceTitleRu}";
            if (entry.Type == "EventSuperseded") return $"{ServiceTitleRu}. Время истекло.";
            return GroupService.Definition().Choices.FirstOrDefault(c => c.Label == parts[1])?.Id switch
            {
                GroupService.Print => "Годы на трибуне. Юбилейный выпуск.",
                GroupService.Teach => "Годы на трибуне. Передача опыта.",
                GroupService.Decline => "Годы на трибуне. Запись в архиве.",
                _ => null
            };
        }
        foreach (var id in new[] { StandReturn.Home, StandReturn.Trip, StandReturn.Repair })
        {
            var terms = StandReturn.Definition(id);
            if (terms.Title != parts[0]) continue;
            if (entry.Type == "EventTriggered") return $"Группа «{parts[1]}» · {StandTitle(id)}";
            if (entry.Type == "EventSuperseded") return $"{StandTitle(id)}. Время истекло.";
            var answer = terms.Choices.FirstOrDefault(c => c.Label == parts[1]);
            return answer == null ? null : $"{StandTitle(id)}. {StandChoiceRu(answer.Id)}.";
        }
        if (parts[0] == ArchiveCustody.Title)
        {
            if (entry.Type == "EventTriggered") return $"Группа «{parts[1]}» · {ArchiveCustody.Ru}";
            return parts[1] switch
            {
                "Print a facsimile" => "Заказали копию программки для занятия по культурной работе.",
                "Teach by word of mouth" => "Выбрали устную передачу воспоминаний для занятия по наставничеству.",
                "Leave it in the files" => "Программку оставили в архиве.",
                "The invitation expired" => "Срок решения по программке истёк.",
                _ => null
            };
        }
        var project = TraditionProject.Current;
        if (parts[0] == project.En)
        {
            if (entry.Type == "EventTriggered") return $"Группа «{parts[1]}» · {project.Ru}.";
            if (parts[1] == TraditionProject.Expiry) return $"{project.Ru}. Срок истёк, решение не принято.";
            var selection = project.Choices.FirstOrDefault(c => c.En == parts[1]);
            return selection == null ? null : $"{project.Ru}. {selection.Ru}.";
        }
        var subject = parts[0] switch
        {
            "A fixture brings members together" => "Встреча после матча",
            "Members discuss the monthly contribution" => "Обсуждение ежемесячных взносов",
            "The organization considers its leadership" => "Вопрос о руководстве группы",
            "A request for an advance" => "Просьба об авансе",
            MuseumCollaborationPolicy.Title => EveningInvitationRu,
            _ => null
        };
        if (subject == null) return null;
        if (entry.Type == "EventTriggered") return $"Группа «{parts[1]}» · {subject}.";
        if (parts[0]==MuseumCollaborationPolicy.Title)
        {
            if (parts[1]==MuseumCollaborationPolicy.Acceptance) return $"{subject}. Приглашение принято.";
            var offer=MuseumCollaborationPolicy.InvitationDefinition().Choices.FirstOrDefault(c=>c.Label==parts[1]);
            if (offer?.Id==MuseumCollaborationPolicy.FundFromCash) return $"{subject}. Принято, оплата из кассы.";
            if (offer?.Id==MuseumCollaborationPolicy.FundFromCommunityFund) return $"{subject}. Принято, оплата из целевого фонда.";
        }
        var decision = parts[1] switch
        {
            "Share the experience" => "Поделиться впечатлениями",
            "Keep to familiar circles" => "Остаться в кругу знакомых",
            "Keep the contribution transparent" => "Открыто обсудить взносы",
            "Record the payment and move on" => "Просто записать платёж",
            "Renew confidence" => "Подтвердить доверие",
            "Choose a successor" => "Выбрать преемника",
            "Decline the request" => "Отклонить просьбу",
            "Decline with thanks" => "Поблагодарить и отказаться",
            "closed without a decision because the vacant office was filled" => "Вопрос снят после назначения руководителя",
            _ => null
        };
        return decision == null ? null : $"{subject}. {decision}.";
    }

    private string RussianExhibitionRecord(VisibleHistoryEntry entry, OrganizationId group)
    {
        var record = _world.History.FirstOrDefault(e => e.Id == entry.Id);
        if (record == null || record.RelatedEntityIds.FirstOrDefault() != group.Value) return null;
        var exhibitions = _simulator.MuseumExhibitionsOf(group);
        if (entry.Type == CampaignSimulator.MuseumExhibitionClosedHistoryType)
        {
            var openingId = record.RelatedEntityIds.ElementAtOrDefault(1);
            var closed = exhibitions.FirstOrDefault(e => e.Id.Value == openingId && e.ClosedOn == entry.Date);
            return closed == null ? null
                : $"Группа «{OrganizationName(group)}» закрыла выставку, открытую {MatchDate(closed.OpenedOn)}.";
        }
        var exhibition = exhibitions.FirstOrDefault(e => e.Id == entry.Id);
        if (exhibition == null) return null;
        var collection = MuseumEntries(group).ToDictionary(item => item.Id);
        if (exhibition.ArtifactIds.Any(id => !collection.ContainsKey(id))) return null;
        var objects = exhibition.ArtifactIds.Select(id => collection[id])
            .Select(item => item.IsBanner ? $"баннер «{item.Name}»" : $"памятная вещь «{item.Name}»");
        return $"Группа «{OrganizationName(group)}» открыла выставку в музее. Порядок экспонатов — {string.Join(", ", objects)}.";
    }

    private string RussianBannerRecord(VisibleHistoryEntry entry, OrganizationId group)
    {
        var banner = _world.Banners.FirstOrDefault(b => b.OwnerId == group
            && (b.CreationHistoryId == entry.Id || b.Trail.Any(step => step.HistoryId == entry.Id)));
        if (banner == null) return null;
        var subject = $"Баннер «{banner.Name}» группы «{OrganizationName(group)}»";
        switch (entry.Type)
        {
            case "BannerCreated":
                var lettering = string.IsNullOrEmpty(banner.Slogan) ? "" : $" Надпись «{banner.Slogan}».";
                return $"{subject}. Автор — {CharacterName(banner.CreatorId)}. "
                    + $"{banner.WidthMetres} × {banner.HeightMetres} м, {MuseumMaterial(banner.Material)}.{lettering} "
                    + $"Стоимость — {Money(banner.Cost)}.";
            case BannerRestoration.HistoryType:
                var repair = banner.Restorations.FirstOrDefault(r => r.HistoryId == entry.Id);
                return repair == null ? null : $"{subject}. "
                    + WorkshopUi("banner-repair-record", repair.PreviousCondition, repair.RestoredCondition, Money(repair.Cost));
            case "BannerDisplayed":
                var appearance = banner.Appearances.FirstOrDefault(a => a.HistoryId == entry.Id);
                if (appearance == null) return null;
                var game = _world.Fixtures.FirstOrDefault(f => f.Id == appearance.FixtureId);
                if (game == null) return null;
                var note = BannerAppearanceNote(appearance, group);
                return $"{subject}. {(appearance.HandFlag ? "Ручной флаг. " : "")}{FixtureLabel(game)} · {appearance.Ground}, {AtlasCityLabel(appearance.City)}. "
                    + $"Несли: {appearance.Carriers}. Состояние после матча — {appearance.ConditionAfter} из 100."
                    + (string.IsNullOrEmpty(note) ? "" : " " + MuseumUi("notable", note) + ".");
            case "BannerBooked":
            case "BannerNotDisplayed":
                // A played fixture has already left the live bookings. Read its immutable link instead.
                var record = _world.History.FirstOrDefault(e => e.Id == entry.Id);
                if (record == null || record.RelatedEntityIds.FirstOrDefault() != banner.Id.Value) return null;
                var fixtureId = record.RelatedEntityIds.ElementAtOrDefault(2);
                var match = _world.Fixtures.FirstOrDefault(f => f.Id.Value == fixtureId);
                if (match == null) return null;
                var carriers = BannerCatalog.CarriersFor(banner.WidthMetres);
                var date = $"{FixtureLabel(match)} · {MatchDate(match.Date)}";
                if (entry.Type == "BannerBooked")
                    return record.RelatedEntityIds.Count==4
                        ? $"{subject}. Заявлен как ручной флаг на матч {date}. Нужен один человек."
                        : $"{subject}. Назначен на матч {date}. Нужно человек: {carriers}.";
                if (record.RelatedEntityIds.Count>=5)
                {
                    bool handheld=_world.History.Any(e=>e.Id.Value==record.RelatedEntityIds.ElementAt(4)
                        && e.Type=="BannerBooked" && e.RelatedEntityIds.Count==4);
                    return handheld && banner.ConditionBefore(record.Id)<BannerBooking.FlagMinimum
                        ? $"{subject}. {date}. Полотно не подняли, нужен ремонт."
                        : $"{subject}. {date}. Полотно осталось свёрнутым. Не хватило свободных участников.";
                }
                var attendance = entry.Text.Split(", but ", 2).Last().Split(" member(s) attended", 2);
                if (attendance.Length != 2 || !int.TryParse(attendance[0], out var count)) return null;
                return $"{subject}. {date}. Баннер остался свёрнутым. Пришло {count} из необходимых {carriers}.";
            case "BannerRetired":
                return $"{subject}. Показов — {banner.Appearances.Count}. "
                    + (banner.Condition == 0 ? "Полотно изношено." : $"Состояние — {banner.Condition} из 100.")
                    + $" Место хранения — {FiledPlace(banner.StorageLocation)}.";
        }
        return null;
    }

    private string BannerAppearanceNote(BannerAppearance appearance, OrganizationId group)
    {
        if (!_russian || string.IsNullOrEmpty(appearance.NotableFor)) return appearance.NotableFor;
        string Translate(string note)
        {
            if (note == "its first appearance") return "первый показ";
            if (note == $"its first away trip, to {appearance.City}") return $"первый выезд · {AtlasCityLabel(appearance.City)}";
            if (note.StartsWith("it flew over the complete ", StringComparison.Ordinal)
                && _world.Choreographies.FirstOrDefault(d => d.Involves(group) && d.FixtureId == appearance.FixtureId) is { } display
                && note == $"it flew over the complete {display.LayoutLabel} display")
                return $"баннер поднят над полностью оформленной трибуной «{LayoutName(display.LayoutId, display.LayoutLabel)}»";
            return note;
        }
        return string.Join(", ", appearance.NotableFor.Split("; ").Select(Translate));
    }
}
