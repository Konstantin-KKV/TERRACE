using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string RecruitmentRecord(string record) => !_russian ? record : record switch
    {
        "Has stood in the home stand since 2022 and travelled to two away matches last season." =>
            "На домашней трибуне с 2022 года. В прошлом сезоне дважды ездил на выезд.",
        "Runs the supporters' food collection outside the ground on matchdays." =>
            "Ведёт сбор продуктов у стадиона в дни матчей.",
        "A season-ticket holder who paints banners at home; nobody in the groups knows him well." =>
            "Владелец абонемента. Рисует баннеры дома. В группах его почти не знают.",
        "Keeps the accounts of a student supporters' society." =>
            "Ведёт кассу студенческого объединения.",
        "Drives the Kalinovka supporters' minibus to every home match and runs a youth football session at the rail depot." =>
            "Возит болельщиков из Калиновки на каждый домашний матч. В депо тренирует ребят.",
        "Has travelled in from Kalinovka for home matches for fifteen years; paints the minibus flags." =>
            "Пятнадцать лет ездит из Калиновки на домашние матчи. Расписывает флаги для микроавтобуса.",
        "Keeps the minibus kitty in a school exercise book that balances to the kopeck." =>
            "Ведёт кассу микроавтобуса в школьной тетради. Всё сходится до копейки.",
        _ => record
    };

    // Only translate already disclosed statements. No lookup of private attitudes or relationships.
    private string CouncilCopy(string text)
    {
        if (!_russian || string.IsNullOrEmpty(text)) return text;
        return text switch
        {
            CampaignSimulator.BusySponsor => "У поручителя много смен на этой неделе. Обратитесь после ближайшей смены.",
            "Not nominated. Nominating opens a bid; it does not admit." => "Заявка не подана. Выдвижение открывает рассмотрение.",
            "no known tie; may not vouch" => "Знакомство не подтверждено. Возможен отказ.",
            "known to think well of them; likely to vouch" => "Хорошо отзывается о кандидате. Вероятно, поручится.",
            "knows them, but not closely; may not vouch" => "Знакомы поверхностно. Возможен отказ.",
            _ when text.Contains(" was asked on ", StringComparison.Ordinal)
                => text.Replace(" was asked on ", " · ").Replace(" and was not prepared to vouch.", " · отказ в поручительстве."),
            _ when text.Contains(" has already recommended ", StringComparison.Ordinal)
                => text.Replace(" has already recommended ", " уже поручился за "),
            "How they came to us: a regular in the stand." => "Постоянно ходит на трибуну.",
            "How they came to us: through a student supporters' society." => "Из студенческого объединения болельщиков.",
            "How they came to us: a friend of a member." => "Знакомство через участника группы.",
            "How they came to us: a young supporter." => "Из молодёжи на трибуне.",
            "How they came to us: through community work around the ground." => "Помогает в общих делах у стадиона.",
            "How they came to us: a former member." => "Раньше состоял в группе.",
            "How they came to us: from another organization." => "Из другой организации.",
            _ when text.StartsWith("On record: ", StringComparison.Ordinal) => RecruitmentRecord(text["On record: ".Length..]),
            "What they say: \"Aida keeps telling me to stop watching from the side. I can help organise the away travel.\"" =>
                "«Аида всё зовёт меня в дело. Я мог бы заняться выездами».",
            "What they say: \"The collection needs a group behind it, and the group could use what it brings in.\"" =>
                "«Сбору нужна поддержка группы. Да и группе пригодятся люди, которые к нам приходят».",
            "What they say: \"Kalinovka has enough of us now for a group of its own, if North Stand will have us.\"" =>
                "«В Калиновке уже хватит народу для своего отделения. Лишь бы нас приняли на Северной».",
            "What they say: \"I go where Vera's minibus goes.\"" =>
                "«Куда Вера на своём микроавтобусе, туда и я».",
            "What they say: \"Someone has to count the money.\"" =>
                "«Должен же кто-то считать деньги».",
            "What they say: \"The stand deserves better displays than it gets.\"" => "«Наша трибуна заслуживает более ярких выступлений».",
            "What they say: \"I only want to put a group's books in order.\"" => "«Я просто хочу привести в порядок кассовые книги».",
            "Known for: cultural work, mentorship." => "Опыт · культурная работа и наставничество.",
            "Known for: finance, logistics." or "Known for: logistics, finance." => "Опыт · финансы и логистика.",
            "Openly says: supporter groups should stay independent of the club." => "За независимость от клуба.",
            "Openly says: the old ways of the stand should be kept." => "За сохранение традиций трибуны.",
            "Openly says: the stand should change with its newcomers." => "Считает, что новички должны менять трибуну.",
            "Openly says: working with the club is fine if the stand gains." => "За сотрудничество с клубом, если оно полезно трибуне.",
            "Openly says: institutions can mostly be trusted." => "В целом доверяет официальным организациям.",
            "Openly says: institutions are not to be trusted." => "Не доверяет официальным организациям.",
            "Openly says: a group should take public stands." => "За публичное выражение позиции группы.",
            "Openly says: a group should keep out of public causes." => "Против участия группы в общественных кампаниях.",
            "Nothing is on record about how they came to the stand." => "Как попали на трибуну — неизвестно.",
            _ when text.StartsWith("Learned from ", StringComparison.Ordinal) => text.Replace("Learned from ", "Наставник · ").Replace(" on ", " · "),
            _ when text.StartsWith("Known for: ", StringComparison.Ordinal) => text.Replace("Known for: ", "Опыт · ")
                .Replace("cultural work", "культурная работа").Replace("community work", "общественная работа")
                .Replace("finance", "финансы").Replace("logistics", "логистика").Replace("strategy", "стратегия")
                .Replace("mentorship", "наставничество"),
            _ when text.StartsWith("Known tie: ", StringComparison.Ordinal) => text.Replace("Known tie: ", "Связь · ")
                .Replace(" thinks well of ", " хорошо отзывается о ").Replace(" trusts ", " доверяет ")
                .Replace(" knows ", " лично знает ").Replace(" is wary of ", " с осторожностью относится к "),
            _ when text.Contains(" vouched on ", StringComparison.Ordinal) => text.Replace(" vouched on ", " · поручительство от ")
                .Replace("If admitted, the recruit will owe them.", "После приёма новичок будет в долгу у поручителя."),
            _ when text.StartsWith("Home visit on ", StringComparison.Ordinal)
                => text.Replace("Home visit on ", "Домашний матч · ").Replace(". Awaiting away places.", ". Ждём места на выезд."),
            _ when text.StartsWith("One trial place opens when the group attends a booked home fixture. Next home match: ", StringComparison.Ordinal)
                => text.Replace("One trial place opens when the group attends a booked home fixture. Next home match: ",
                    "На домашний матч с участием группы есть одно пробное место. Ближайшая игра · ").Replace(" on ", " · "),
            _ when text.StartsWith("Stood with the group at ", StringComparison.Ordinal)
                => text.Replace("Stood with the group at ", "").Replace(" on ", " · ").Replace("Owes nobody.", "Без поручителя."),
            "Not possible: no further matches are scheduled." => "Новых матчей в календаре пока нет.",
            "No tie between them and any of our members is known." => "Связей с участниками группы пока не выявлено.",
            "No member's regard for them is known." => "Отношение других участников неизвестно.",
            "Raised the challenge." => "Инициатор пересмотра.",
            "No policy question is open." => "На повестке нет открытого вопроса.",
            "Stands for: Stay self-funded." => "За самостоятельное финансирование.",
            "Has not said where they stand on the open question." => "Позиция по вопросу не заявлена.",
            "The office is vacant, so there is no leader to settle it alone." => "Пост свободен. Назначить руководителя единолично некому.",
            "A single-leader organization holds no leadership vote while the office is filled. Change the governance first, or settle it by office or negotiation." =>
                "Пока пост занят, голосование по этому уставу закрыто. Доступны назначение, переговоры или смена устава.",
            "Every candidate on the ballot must be a member currently eligible to lead." => "Проверьте право каждого кандидата возглавить группу.",
            "The proposed leader is not a member currently eligible to lead." => "Выбранный участник пока не может возглавить группу.",
            "A policy commitment must take one side." => "Выберите позицию по вопросу.",
            "There is no open policy question to make a commitment on." => "Нет открытого вопроса для обязательства.",
            "The role must be offered to someone other than the proposed leader." => "Предложите роль организатора другому участнику.",
            "An organizer's role can only be offered to an active member." => "Организатором может стать только активный участник.",
            _ when text.EndsWith(" already has an open leadership decision.", StringComparison.Ordinal) => "Руководство уже обсуждается.",
            _ when text.EndsWith(" has no open leadership decision.", StringComparison.Ordinal) => "Откройте обсуждение руководства.",
            _ when text.EndsWith(" has no member currently eligible to lead.", StringComparison.Ordinal) => "Пока некому возглавить группу.",
            _ when text.EndsWith(" has nobody but its leader eligible to lead, so there is nothing to decide.", StringComparison.Ordinal) => "Пока нет других кандидатов на пост.",
            _ when text.StartsWith("The leadership was decided on ", StringComparison.Ordinal)
                && DateOnly.TryParseExact(text[^11..^1], "yyyy-MM-dd", out var nextReview)
                => "Вернуться к вопросу о руководстве можно с " + MatchDate(nextReview) + ".",
            "A vote needs at least two different candidates." => "Отметьте минимум двух разных кандидатов.",
            "A vote needs at least two eligible candidates." => "Для голосования нужны хотя бы два подходящих кандидата.",
            "Nobody has vouched yet. A member vouches only for someone they personally trust; a refusal stays on record." =>
                "Поручителя пока нет. Участники ручаются за тех, кому доверяют. Отказы фиксируются.",
            _ when text.StartsWith("Under ", StringComparison.Ordinal) && text.EndsWith(" rules nobody may settle the leadership alone.", StringComparison.Ordinal)
                => "Устав запрещает единоличное назначение.",
            _ when text.StartsWith("Candidate since ", StringComparison.Ordinal) => text.Replace("Candidate since ", "Заявка от ").Replace("; the bid is undecided.", ". Решение пока не принято."),
            _ when text.StartsWith("Not yet. The next match is ", StringComparison.Ordinal) => text.Replace("Not yet. The next match is ", "Ближайший матч · ").Replace(" on ", " · ").Replace("; until then the bid waits.", ". До матча заявка остаётся открытой."),
            _ when text.StartsWith("Immediate, but costs ", StringComparison.Ordinal) => $"Сразу, но доверие снизится на {GovernancePolicy.WaiverConfidenceCost}. Авторитет руководителя тоже пострадает.",
            _ => text
        };
    }

    private string AdmissionTerms(GovernanceKind kind, AdmissionArticle article = null)
    {
        var sponsor = kind switch
        {
            GovernanceKind.SingleLeader => "руководителя",
            GovernanceKind.CollectiveCouncil => "члена совета",
            _ => "любого полноправного участника"
        };
        if (!_russian) return GovernancePolicy.AdmissionRule(kind, article);
        var trial = article?.Rule switch
        {
            PolicyPosition.Against => "Матч не заменяет поручителя.",
            PolicyPosition.For => "Можно пройти без неё. На каждом оплаченном домашнем матче с участием группы есть одно пробное место для уже подавших заявку.",
            _ => "Вместо неё можно посетить матч с группой после выдвижения."
        };
        return $"Нужна рекомендация {sponsor}. {trial} Исключение стоит руководителю {GovernancePolicy.WaiverConfidenceCost} единиц доверия.";
    }

    private string ApproachCaption(LeadershipApproachView approach)
    {
        if (!_russian) return $"{approach.Label} · {approach.UnavailableReason ?? approach.Tradeoff}";
        var (label, effect) = approach.Approach switch
        {
            LeadershipApproach.DecideByOffice => ("Назначение", "Сразу, без согласования. Несогласные останутся в оппозиции."),
            LeadershipApproach.Negotiate => ("Переговоры", "Нужна поддержка. Отказ снижает доверие, принятые условия обязательны."),
            _ => ("Голосование", "Итог определяют голосующие. Отменить результат нельзя.")
        };
        return label + "   /   " + (approach.UnavailableReason == null ? effect : CouncilCopy(approach.UnavailableReason));
    }

    private string SettlementForecast(Organization group, LeadershipSettlementTerms terms, LeadershipProjection forecast)
    {
        if (!_russian) return forecast.Summary;
        var conditions = CharacterName(terms.CandidateId) + (terms.CandidateId == group.LeaderId
            ? " сохранит пост" : " возглавит группу");
        if (terms.PolicyCommitment is { } position && _simulator.OpenDispute(group.Id) is { } question)
            conditions += " · " + PolicyPositionTitle(question.PolicyId, position, question.Label(position));
        if (terms.RoleOfferedTo is { } offered)
            conditions += " · организатор — " + CharacterName(offered);
        return conditions + $"\nПрогноз поддержки · {forecast.EstimatedWeight(terms.CandidateId)} из {forecast.TotalWeight}   /   нужно {forecast.RequiredConsent}" +
            "\nПри отказе вопрос останется открытым. Уступки действуют только после принятия.";
    }

    private string VoteForecast(Organization group, LeadershipProjection projection)
    {
        if (!_russian) return projection.Summary;
        var names = CurrentBallot().Select(id => $"{CharacterName(id)} — {projection.EstimatedWeight(id)}");
        return GovernanceLabel(group.Governance) + " · прогноз голосов · " + string.Join(", ", names)
            + $"\nПод вопросом · {projection.UncertainWeight} из {projection.TotalWeight}. Итог голосования нельзя отменить.";
    }

    private string[] PredictionLines(LeadershipProjection projection, LeadershipApproach approach)
    {
        if (!_russian) return projection.Lines.Select(line => "  " + line).ToArray();
        return projection.Predictions.Select(p =>
        {
            var weight = p.Weight > 1 ? $" × {p.Weight}" : "";
            var choice = approach switch
            {
                LeadershipApproach.DecideByOffice => p.ExpectedChoice.HasValue ? "возражений не ожидается" : "вероятно, возразит",
                LeadershipApproach.Vote when p.ExpectedChoice is { } id => "вероятный выбор — " + CharacterName(id),
                _ => p.ExpectedChoice.HasValue ? "вероятно, поддержит" : "вероятно, не поддержит"
            };
            return "  " + CharacterName(p.Voter) + weight + " · " + choice + (p.Uncertain ? " · мало сведений" : "");
        }).ToArray();
    }
}
