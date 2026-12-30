using Godot;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string GroupDutyCaption(CareerDuty duty)
    {
        if (duty.Kind == CareerDutyKind.EditIssue &&
            _world.FanzineIssues.FirstOrDefault(i => i.Id.Value == duty.Subject) is { } issue)
            return BiographyText("Editor · ","Редактура · ") + issue.Title;
        if (duty.Kind == CareerDutyKind.ArrangeTravel &&
            _world.MatchdayPlans.FirstOrDefault(p => p.Id.Value == duty.Subject) is { } plan &&
            _world.Fixtures.FirstOrDefault(f => f.Id == plan.FixtureId) is { } game)
        {
            var ground = GroundName(game);
            var outcome = plan.Cancellation != null ? BiographyText("Cancelled","Отменено")
                : plan.Outcome != null ? BiographyText($"Travelled {plan.Outcome.Attendance}",$"Поехали {plan.Outcome.Attendance}")
                : BiographyText("Booked","Бронь");
            return $"{ground}  /  {outcome}";
        }
        return duty.Kind switch
        {
            CareerDutyKind.TableQuestion => BiographyText("Council motion","Вопрос в совет"),
            CareerDutyKind.CouncilBallot => BiographyText("Council ballot","Голосование"),
            _ => BiographyText("Payment review","Проверка платежа")
        };
    }

    private string ContributionSubject(PersonalCareer career, ContributionSource source)
    {
        if (!_russian || source.Kind != ContributionKind.Journey ||
            career.Duties?.Find(item => item.Record == source.Evidence) is not { } booking ||
            _world.MatchdayPlans.Find(plan => plan.Id.Value == booking.Subject) is not { } trip ||
            _world.Fixtures.Find(f => f.Id == trip.FixtureId) is not { } game) return source.Title;
        return Terrace.Application.PilotNames.Ground(_world.GroundIdOf(game), source.Title).In(true);
    }

    private string ContributionTitle(ContributionKind kind) => kind switch
    {
        ContributionKind.Edition => BiographyText("A first byline", "Первая заметка"),
        ContributionKind.Archive => BiographyText("A memory for the archive", "Матч для архива"),
        _ => BiographyText("Planning the first trip", "Первый выезд")
    };

    private string ContributionText(PersonalCareer career, CareerCommitment item)
    {
        var source = career.ContributionSources(_world,item.OrganizationId.Value,item.On)
            .First(s => s.Evidence.Value == item.Subject);
        return $"{CharacterName(item.Counterpart.Value)}   /   {ContributionTitle(source.Kind)}   /   {ContributionSubject(career, source)} · {source.Date:dd.MM.yyyy}";
    }

    private void BuildContributions(VBoxContainer desk, PersonalCareer career, Organization group)
    {
        if (_world.Compact(group.Id) is { } compact && !compact.Permits())
            OverviewLabel(desk,TerracePresentation.StandTitle(compact.Result,_russian)+"   /   "+
                BiographyText("Private tickets and community work remain your choice.","Личный билет и работа в группе остаются вашим выбором."),18,Burgundy);
        var work = _simulator.PersonalContributions(group.Id);
        if (work.Count == 0)
        {
            var last = career.Commitments.LastOrDefault(c => c.Kind == CareerCommitmentKind.Contribute
                && c.OrganizationId == group.Id && c.On == _world.CurrentDate);
            if (last == null) return;
            var pair = Columns(desk,14);
            AddCareerPortrait(pair,_world.Characters[last.Counterpart.Value],82);
            var note = ColumnBody(pair);
            BoldLabel(note,BiographyText("Session complete · 2h","Занятие проведено · 2 ч"),20,Burgundy);
            OverviewLabel(note,ContributionText(career,last),19,Ink).Name = "contribution-receipt";
            Rule(desk, RuleInk, 1);
            return;
        }

        var invitation = _simulator.PendingTeachingInvitation();
        if (invitation?.Letter.Group != group.Id) invitation = null;
        if (invitation != null) work = work.OrderByDescending(c => c == invitation.Lesson).ToArray();
        var guest = _world.Characters[work[0].Guest];
        var spread = Columns(desk,18);
        spread.Name = "contribution-desk";
        var photograph = work[0].Source.Kind switch
        {
            ContributionKind.Archive => PhaseSixArt.Environment("gallery"),
            ContributionKind.Edition => PhaseSixArt.Environment("print-workshop"),
            _ => TerraceKitArt.Photo("world_station_platform")
        };
        MemberPrint(spread,"contribution-photo",photograph,
            invitation != null ? BiographyText("Introduction","Рекомендация") :
            work[0].Requested ? BiographyText("A request from the stand","Просьба с трибуны")
                : BiographyText("Offer your help","Ваша инициатива"),
            ContributionTitle(work[0].Source.Kind),178,32,.8f);
        var copy = ColumnBody(spread,1.65f);
        var head = Columns(copy,14);
        AddCareerPortrait(head,guest,96);
        var contact = ColumnBody(head);
        BoldLabel(contact,CharacterName(guest.Id),23,Burgundy);
        var contactDate = _world.History.First(h => h.Id == work[0].Contact).Date.ToString("dd.MM.yyyy",UiCulture);
        var request = work[0].Source.Kind switch
        {
            ContributionKind.Archive => BiographyText("Could you show me how to document an old match?",
                "Покажете, как оформить запись о давнем матче?"),
            ContributionKind.Edition => BiographyText("Can we go through a piece before it goes to print?",
                "Разберём вместе заметку перед печатью?"),
            _ => BiographyText("How did you organise that trip?", "Как у вас получилось собрать людей на выезд?")
        };
        var who = work[0].Requested
            ? BiographyText($"You met on {contactDate}. “{request}”", $"Встреча {contactDate} · «{request}»")
            : BiographyText($"Your home visit on {contactDate} lets you offer help to a newcomer.",
                $"Вы были на домашнем матче {contactDate}. Можно предложить помощь новичку.");
        if (invitation != null)
        {
            var from = CharacterName(invitation.Letter.Sender);
            who = invitation.Letter.Topic switch
            {
                ContributionKind.Edition => BiographyText($"{from} asks you to help with a first article.",
                    $"{from} просит вас помочь с первой заметкой."),
                ContributionKind.Journey => BiographyText($"{from} asks you to explain how to plan a trip.",
                    $"{from} просит вас разобрать с новичком подготовку выезда."),
                _ => BiographyText($"{from} asks you to show how to preserve a match memory.",
                    $"{from} просит вас показать, как сохранить историю матча.")
            };
        }
        OverviewLabel(contact,who,18,Ink).Name = "contribution-contact";
        foreach (var task in work)
        {
            var example = task.Source;
            var label = example.Kind switch
            {
                ContributionKind.Edition => BiographyText("Edit a short piece","Разобрать заметку"),
                ContributionKind.Archive => BiographyText("Show how to document a match","Научить вести архив"),
                _ => BiographyText("Review a trip","Разобрать поездку")
            };
            var origin = example.Kind switch
            {
                ContributionKind.Edition => BiographyText("Your issue", "Ваш выпуск"),
                ContributionKind.Archive => BiographyText("Your passport", "Ваш паспорт"),
                _ => BiographyText("Trip you arranged", "Ваш выезд")
            };
            var source = $"{origin}  /  {ContributionSubject(career, example)}  /  {example.Date:dd.MM.yyyy}";
            BoldLabel(copy,source,18,Ink);
            var action = Columns(copy,14);
            var button = AddButton(action,label + BiographyText(" · 2h", " · 2 ч"),() => RunCareerAction(() =>
            {
                if (invitation?.Lesson == task) _simulator.AnswerTeachingInvitation(invitation,true);
                else _simulator.CompleteContribution(group.Id,task);
                return ContributionText(career,career.Commitments[^1]);
            }));
            button.Name = "contribution-" + example.Kind;
            button.SetMeta("source",example.Evidence.Value.ToString());
            button.SetMeta("guest",guest.Id.Value.ToString());
            button.SetMeta("requested",task.Requested);
            button.SetMeta("skill",(int)example.Skill);
            var until = OverviewDate(invitation?.Lesson == task ? invitation.Letter.Until : task.Until);
            var detail = BiographyText($"By {until} · Skill gained by the learner","До " + until + " · Навык для ученика")
                + " · " + LocalizedSkill(example.Skill);
            OverviewLabel(action,detail,17,Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var block = task.Block switch
            {
                ContributionBlock.Time => BiographyText("Set aside two free hours.","Нужны два свободных часа."),
                ContributionBlock.Trust => BiographyText("There is not enough trust to work together.","Не хватает доверия для совместной работы."),
                ContributionBlock.Unavailable => BiographyText("Another commitment or application takes priority.",
                    "Участник занят в другой группе или ждёт решения по заявке."),
                _ => null
            };
            SetAvailability(button,block);
            if (block != null) OverviewLabel(copy,block,17,Burgundy);
            if (invitation?.Lesson == task)
                SeasonLink(copy,BiographyText("Decline this invitation","Отказаться от приглашения"),"teaching-pass",() =>
                    RunCareerAction(() =>
                    {
                        _simulator.AnswerTeachingInvitation(invitation,false);
                        return BiographyText("Invitation declined. You can still volunteer.",
                            "Вы отказались. Предложить помощь самостоятельно по-прежнему можно.");
                    },"read-membership"));
        }
        Rule(desk, RuleInk, 1);
    }
}
