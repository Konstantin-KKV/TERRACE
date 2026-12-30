using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;
using Terrace.Application;

public partial class MainScene
{
    /// <summary>
    /// Shell wording for the Relationship Iceberg. Only interface text lives here: subject names, record lines,
    /// claim statements, sources and simulator reasons are player records and are shown as recorded.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> RelationshipText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            // ---- top line ----
            ["subject.lead"] = ("Our standing with", "Отношения с группой"),
            ["subject.hint"] = ("Choose the organization to assess", "Выберите группу для оценки"),

            ["network.title"] = ("Known connections", "Известные связи"),
            ["network.search"] = ("Find a known group", "Найти знакомую группу"),
            ["network.all-tiers"] = ("All tiers", "Все тиры"),
            ["network.all-depths"] = ("All depths", "Все источники"),
            ["network.public"] = ("Public record", "Открытые сведения"),
            ["network.confirmed"] = ("Confirmed privately", "Подтверждено группой"),
            ["network.unverified"] = ("Source reports", "Сообщения источников"),
            ["network.zoom-in"] = ("Zoom in", "Приблизить"),
            ["network.zoom-out"] = ("Zoom out", "Отдалить"),
            ["network.reset"] = ("Reset view", "Вернуть вид"),
            ["network.list"] = ("List view", "Показать списком"),
            ["network.open"] = ("Open dossier", "Открыть досье"),
            ["network.empty"] = ("No known connections match these filters.", "Известных связей по этим условиям нет."),
            ["network.timeline"] = ("Dated evidence", "Хронология сведений"),
            ["network.no-history"] = ("No dated evidence yet.", "Датированных сведений пока нет."),

            // ---- tiers: same meanings as RelationshipTierPolicy.Label ----
            ["tier.S"] = ("S · Brotherhood", "S · Братство"),
            ["tier.A"] = ("A · Strong alliance", "A · Крепкий союз"),
            ["tier.B"] = ("B · Sympathy", "B · Симпатия"),
            ["tier.C"] = ("C · Neutrality", "C · Нейтралитет"),
            ["tier.D"] = ("D · Antipathy", "D · Неприязнь"),
            ["tier.E"] = ("E · Active conflict", "E · Открытый конфликт"),
            ["tier.F"] = ("F · Historical hostility", "F · Давняя вражда"),
            ["tier.Unknown"] = ("? · Insufficient information", "? · Недостаточно сведений"),

            // ---- above and below the waterline ----
            ["public.title"] = ("Public record", "Публичные записи"),
            ["private.title"] = ("Below the surface", "Под поверхностью"),
            ["private.scope"] = ("Our group's records", "Записи нашей группы"),
            ["private.tier-reasons"] = ("Basis for the tier", "Основания оценки"),
            ["claims.title"] = ("Claims to check", "Сведения на проверку"),
            ["claims.all-statuses"] = ("All levels of confidence", "Любая достоверность"),
            ["claims.search"] = ("Search known claims", "Поиск по известным сведениям"),
            ["claims.learned"] = ("Learned {0}", "Получено {0}"),
            ["claims.checked"] = ("Last checked {0}", "Последняя проверка {0}"),
            ["claims.unchecked"] = ("No verification recorded", "Проверок пока нет"),
            ["claims.method-Inquiry"] = ("Inquiry", "Справка"),
            ["claims.method-SecondSource"] = ("Independent source", "Независимый источник"),
            ["claims.method-DirectQuestion"] = ("Direct question", "Прямой вопрос"),
            ["claims.finding-Supports"] = ("Supports the report", "Подтверждает"),
            ["claims.finding-Contradicts"] = ("Contradicts the report", "Опровергает"),
            ["claims.finding-Inconclusive"] = ("Inconclusive", "Без определённого ответа"),
            ["claims.no-match"] = ("None of your known claims match the filters.", "Среди известных группе сведений совпадений нет."),
            ["entry.shared-club"] = ("Both organizations support {0} and share its home stand.", "Обе группы поддерживают {0} на одной трибуне."),
            ["entry.club"] = ("{0} supports {1}.", "Группа «{0}» поддерживает {1}."),
            ["entry.principles"] = ("Stated principles: {0}.", "Заявленные принципы: {0}."),
            ["entry.leader"] = ("Led by {0}.", "Лидер группы — {0}."),
            ["entry.exchange"] = ("Supporter exchange at {0}.", "Обмен болельщиков на матче «{0}»."),
            ["entry.assessment"] = ("Our own assessment of {0}: trust {1:+0;-0;0}, affinity {2:+0;-0;0}, reliability {3:+0;-0;0}.",
                "Наша оценка группы «{0}»: доверие {1:+0;-0;0}, близость {2:+0;-0;0}, надёжность {3:+0;-0;0}."),
            ["basis.Programme"] = ("Signed minutes","Протокол двух групп"),
            ["basis.Cup register"] = ("Cup register","Реестр кубка"),
            ["entry.cup-hold"] = ("Two bookings. New cup entries suspended for {0}.","Две заявки на одну дату. Приём заявок на кубок от «{0}» приостановлен."),
            ["entry.cup-expiry"] = ("{0} can enter the cup again after 28 days.","Срок в 28 дней истёк. «{0}» снова может участвовать в кубке."),
            ["entry.exhibition-declined"] = ("{0} declined the invitation to a shared evening.","Группа «{0}» отказалась от совместного вечера."),
            ["entry.cup-reviewed"] = ("{0} can enter again after a volunteer shift and a joint review.","Смена и встреча подтверждены. «{0}» снова может участвовать в кубке."),
            ["basis.Letters"] = ("Letters between stands","Письма между трибунами"),
            ["entry.letters-vote-lost"] = ("Motion on future letters lost · {0} · {1}","Предложение о переписке отклонено · {0} · {1}"),
            ["entry.letters-end"] = ("Editorial partnership ended · {0} · {1}","Обмен письмами завершён · {0} · {1}"),
            ["entry.letters-reopen"] = ("Consent to new letters restored · {0} · {1}","Согласие на переписку восстановлено · {0} · {1}"),
            ["entry.letters-done"] = ("Both texts read · {0} / {1}","Оба текста прочитаны · {0} / {1}"),
            ["entry.letters-agreed"] = ("Reading agreed · {0} / {1}","Чтения назначены · {0} / {1}"),
            ["entry.letters-missed"] = ("Incomplete exchange · {0} / {1}","Обмен не состоялся · {0} / {1}"),
            ["basis.Public"] = ("Public", "Публично"),
            ["basis.Public statement"] = ("Public statement", "Публичное заявление"),
            ["basis.Public partnership"] = ("Public partnership", "Совместное дело"),
            ["basis.Visible disagreement"] = ("Visible disagreement", "Открытое разногласие"),
            ["basis.Public meeting"] = ("Public meeting", "Открытая встреча"),
            ["basis.Our records"] = ("Our records", "Записи нашей группы"),
            ["basis.Obligation"] = ("Obligation", "Обязательство"),
            ["basis.Grievance"] = ("Grievance", "Претензия"),
            ["their.view"] = ("How {0} regards us is not directly observable.", "Об отношении группы «{0}» к нам судим по её поступкам."),
            ["their.no-signs"] = ("There are no signs to read yet.", "Пока у нас нет таких наблюдений."),
            ["their.proposals"] = ("accepted {0} joint display offers and declined {1}", "совместные перформансы: принято {0}, отклонено {1}"),
            ["their.answers"] = ("answered {0} direct questions frankly and evaded {1}", "прямые вопросы: получено ответов {0}, ушли от ответа {1}"),
            ["their.repayments"] = ("repaid {0} and missed {1} repayments", "возврат долга: выплачено в {0} случаях, пропущено в {1}"),

            // ---- actions ----
            ["action.inquiry"] = ("Make discreet inquiries ({0:0} units)", "Навести справки без огласки ({0:0} ед.)"),
            ["action.meeting"] = ("Hold an open meeting ({0:0} units)", "Провести открытую встречу ({0:0} ед.)"),
            ["action.request"] = ("Open decision · {0}", "Открыть решение · {0}"),
            ["action.no-new-lead"] = ("Our contacts have no new information about this group.", "У знакомых пока нет новых сведений об этой группе."),
        };

    private string RelationshipUi(string key, params object[] args) => LocalText(RelationshipText, key, args);

    private string EvidenceResult(EvidenceMethod method,EvidenceFinding finding) =>
        method==EvidenceMethod.Inquiry ? BiographyText("First account · unconfirmed","Первое сообщение · не проверено") :
        RelationshipUi($"claims.finding-{finding}");

    private string EvidenceCaption(VisibleClaimEvidence record)
    {
        var line=RelationshipUi($"claims.method-{record.Method}")+" · "+EvidenceResult(record.Method,record.Finding);
        if (record.Source is { } source && _world.Characters.ContainsKey(source))
            line+=" · "+CharacterName(source);
        return line;
    }

    private string ClaimEvidenceCaption(VisibleClaimEvidence record) =>
        MatchDate(record.Date)+" · "+EvidenceCaption(record)+(_russian ? "" : "\n"+record.Summary);

    private static string MeetingRu(string host,string visitor) =>
        $"Группа «{host}» пригласила «{visitor}» на открытую встречу. Обсудили совместную работу на трибуне.";

    private string PublicProgrammeLine(MeetingResponse note)
    {
        if(note==null) return "";
        return "\n"+CommunityEventName(note.Kind)+" · "+MatchDate(note.On)+" · "+
            (note.Repair!=null ? BiographyText("A later delivery made up for the shortfall","Позже собрали полный состав") :
             note.Delivered ? BiographyText("Full team","Полный состав") : BiographyText("Too few volunteers","Не хватило людей"));
    }

    private string IcebergEvidenceWording(IcebergEntry entry)
    {
        if (entry.WordingKey == "leader" && entry.PublicLeader is { } leader)
            return RelationshipUi("entry.leader", CharacterName(leader));
        if (entry.PublicGroup is { } group && _world.Organizations.TryGetValue(group, out var speaker))
        {
            if (entry.WordingKey == "shared-club") return RelationshipUi("entry.shared-club", ClubTableName(speaker.ClubId));
            if (entry.WordingKey == "club") return RelationshipUi("entry.club", OrganizationName(group), ClubTableName(speaker.ClubId));
        }
        if (entry.WordingKey=="exhibition-mail" && entry.WordingValues is [ExhibitionMail mail])
            return ExhibitionMailText(mail);
        if (entry.WordingKey=="byline" && entry.WordingValues is [StandReply reply,int people,bool local])
            return (local && reply==StandReply.Accept ? BiographyText("Compare eyewitness letters","Сверка писем очевидцев") :
                DebateTitle(reply))+(people>0 ? " · "+people : "");
        var wording = entry.WordingKey is { } key ? RelationshipUi("entry." + key, entry.WordingValues.ToArray()) : entry.Text;
        if (entry.Basis=="Letters" && entry.WordingValues is [string,string,EditorialAccord accord])
            return wording+" · "+(accord switch
            {
                EditorialAccord.Matching => BiographyText("Rules on appeals matched","Правила об обращениях совпали"),
                EditorialAccord.Different => BiographyText("Different rules on appeals","Разные правила об обращениях"),
                _ => BiographyText("No common rule on appeals","Нет общего решения об обращениях")
            });
        if (_russian && entry.Basis=="Obligation" && entry.WordingValues is
            [string debtor,string lender,decimal amount,DateOnly due,DateOnly late,DateOnly paid])
        {
            var status=paid!=default ? "Долг погашен "+MatchDate(paid) :
                late!=default ? "Просрочка с "+MatchDate(late)+". Долг остаётся открытым" : "Срок возврата — "+MatchDate(due);
            return $"«{debtor}» получили от «{lender}» аванс {Money(amount)}. {status}.";
        }
        if (_russian && entry.Basis=="Grievance" && entry.WordingValues is [string creditor,string borrower,bool open])
            return $"«{borrower}» пропустили срок возврата аванса. Претензия группы «{creditor}» "+(open ? "открыта." : "закрыта.");
        if (entry.Basis=="Public meeting" && entry.WordingValues is [string host,string visitor])
            return (_russian ? MeetingRu(host,visitor) : wording)+PublicProgrammeLine(entry.Response);
        if (_russian && entry.WordingKey == "principles" && entry.WordingValues is [string publishedPrinciples])
        {
            wording = RelationshipUi("entry.principles", RegionalPrinciples.RenderList(publishedPrinciples,true));
        }
        if (_russian && entry.Basis == "Public statement")
            wording = wording switch
            {
                "Railway Terrace Group: \"Our treasury is healthy, and we welcome joint projects with every group in the Red Stars home stand.\"" =>
                    "Железнодорожная трибуна. «С кассой у нас порядок. Готовы работать со всеми на домашней трибуне клуба „Красные звёзды“».",
                "North Stand Collective: \"Members decide together, and the stand is big enough for every group that respects it.\"" =>
                    "Северная трибуна. «Решения принимаем вместе. На трибуне хватит места каждой группе, которая её уважает».",
                _ => wording
            };
        return wording;
    }

    private string IcebergEvidenceBasis(IcebergEntry entry)
    {
        var basis = "basis." + entry.Basis;
        return RelationshipText.ContainsKey(basis) ? RelationshipUi(basis) : entry.Basis;
    }

    private string IcebergEvidenceLine(IcebergEntry entry)
    {
        var wording = IcebergEvidenceWording(entry);
        var caption = IcebergEvidenceBasis(entry);
        return $"- {(entry.Date is { } date ? MatchDate(date) + " · " : string.Empty)}{wording} ({caption})";
    }

    private string ObservedRelationshipText(RelationshipIcebergView view)
    {
        var observations = view.Observations;
        var lines = new List<string>();
        if (observations.Accepted + observations.Declined > 0) lines.Add(RelationshipUi("their.proposals", observations.Accepted, observations.Declined));
        if (observations.Answered + observations.Evaded > 0) lines.Add(RelationshipUi("their.answers", observations.Answered, observations.Evaded));
        if (observations.Repaid + observations.Missed > 0) lines.Add(RelationshipUi("their.repayments", observations.Repaid, observations.Missed));
        return RelationshipUi("their.view", OrganizationName(view.SubjectId)) + "\n" + (lines.Count == 0
            ? RelationshipUi("their.no-signs") : string.Join("\n", lines.Select(line => "- " + line)));
    }

    /// <summary>
    /// Localized tier name in the active language, e.g. "B · Sympathy" / "B · Симпатия". Meanings follow
    /// <see cref="RelationshipTierPolicy.Label"/>; use this instead of the policy label wherever a tier is shown.
    /// </summary>
    private string TierName(RelationshipTier tier) => RelationshipUi(tier switch
    {
        RelationshipTier.S => "tier.S",
        RelationshipTier.A => "tier.A",
        RelationshipTier.B => "tier.B",
        RelationshipTier.C => "tier.C",
        RelationshipTier.D => "tier.D",
        RelationshipTier.E => "tier.E",
        RelationshipTier.F => "tier.F",
        _ => "tier.Unknown"
    });

    /// <summary>The short mark for the tier scale: the letter, or "?" when there is not enough to go on.</summary>
    private static string TierMark(RelationshipTier tier) => tier == RelationshipTier.Unknown ? "?" : tier.ToString();
}
