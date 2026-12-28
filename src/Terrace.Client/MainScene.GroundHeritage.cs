using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private HeritageGoal _endGoal;
    private (OrganizationId Group, EventId Report, string Sector)? _heritageSource;
    private bool _endGuarantee;

    private string EndGoal(HeritageGoal goal) => goal == HeritageGoal.MuseumPlate
        ? BiographyText("Acquire the sector plate","Табличка для музея")
        : BiographyText("Keep the public gate","Сохранить ворота");

    private string EndName(EndMemory first) => SectorShortName(StandDesignCatalog.FindSector(first.Sector));
    private string PlateName(GroundTransfer plan) =>
        BiographyText("North Bank · enamel plate","North Bank · табличка") + "   /   " + EndName(plan.First);

    private string EndFinding(HeritageDecision decision) => decision switch
    {
        HeritageDecision.Acquired => BiographyText("Transfer approved. The museum holds the plate.",
            "Передача одобрена. Табличка хранится в музее."),
        HeritageDecision.Protected => BiographyText("The trust kept the gate on site for public access.",
            "Попечители сохранили ворота для общего пользования."),
        HeritageDecision.NoReturningWitness => BiographyText("No returning witness at the farewell. The trust refused the proposal.",
            "Свидетель не вернулся на прощальный матч. Попечители отклонили заявку."),
        HeritageDecision.NoSectorDisplay => BiographyText("No repeat display in the original sector. The gate was not protected.",
            "В исходном секторе не повторили показ. Ворота не получили охранного статуса."),
        HeritageDecision.Unfunded => BiographyText("Funding fell short at handover. Only the application was paid.",
            "К сроку передачи денег не хватило. Оплачен только сбор за заявку."),
        _ => BiographyText("The group closed before handover.","Группа распалась до передачи.")
    };

    private void BuildGroundHeritage(VBoxContainer parent, Organization group)
    {
        if (group.ClubId != GroundTransfer.Club || !GroundTransfer.Pilot(_world)) return;
        var id = group.Id;
        var plan = _world.OldEnd;
        var quote = _simulator.ReviewEnd(id,_endGoal,_endGuarantee);
        if (quote!=null && _heritageSource is {} pick && pick.Group==id &&
            _simulator.ReviewEnd(id,_endGoal,_endGuarantee,pick.Sector) is {First:{} memory} chosen &&
            memory.Report==pick.Report) quote=chosen;
        var first = plan?.First ?? quote?.First;
        if (first == null || first.Group != id) return;
        var row = Columns(parent,10);
        var record = DocumentSurface(row,"ticket",Sheet,1,16,12);
        var actions = DocumentSurface(row,"receipt",Newsprint,1.1f,16,12);
        var old = _world.Fixtures.Single(f => f.Id == first.Fixture);
        var photo = StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(GroundTransfer.Bank.Value));
        MemberPrint(record,"end-ground",photo,"NORTH BANK GROUND   /   " + EndName(first),
            BiographyText("The old end","Старая трибуна"),112,26);
        PrintLine(record,BiographyText("First recorded display","Первый показ в секторе"),LongDate(first.On));
        PrintLine(record,BiographyText("Original participant","Участник показа"),CharacterName(first.Witness));
        if ((plan?.Delegate ?? quote?.Delegate) is { } officer)
            PrintLine(record,BiographyText("Group delegate","Делегат группы"),CharacterName(officer));
        Rule(record,RuleInk,1);
        var date = plan?.LastMatch ?? quote?.LastMatch;
        if (date != null)
        {
            PrintLine(record,BiographyText("Final home match","Прощальный матч"),LongDate(date.Value));
            PrintLine(record,GroundTransfer.Wharf.Name,LongDate(date.Value.AddDays(1)));
        }
        ShowHomeEnds(parent,record,id,first,plan);
        var links = Columns(record);
        RoomLink(links,BiographyText("First display","Первый показ"),() => OpenMatchday(old.Id)).Name = "end-source";
        if (plan != null)
            RoomLink(links,BiographyText("Farewell match","Прощальный матч"),() => OpenMatchday(plan.Farewell)).Name = "end-last";
        if (plan == null)
        {
            EndConsultation(actions,quote);
            return;
        }

        EditorialLabel(actions,EndGoal(plan.Goal),24,Ink).Name = "end-filed";
        PrintLine(actions,BiographyText("Filed","Заявка подана"),LongDate(plan.Filed));
        PrintLine(actions,BiographyText("Dues collected / target","Собрано взносами / цель"),
            Money(plan.Raised(_world)) + " / " + Money(plan.Target()));
        if (plan.Settlement is not { } close)
        {
            OverviewLabel(actions,EndCriteria(plan.Goal,plan.Guarantee),18,Ink);
            OverviewLabel(actions,BiographyText("The trust rules on ","Решение попечителей · ") + LongDate(plan.ClosedOn()),18,Burgundy);
            return;
        }

        BoldLabel(actions,EndFinding(close.Review.Decision),20,Burgundy).Name = "end-decision";
        PrintLine(actions,BiographyText("Fee / final debit","Сбор / итоговая оплата"),
            Money(GroundTransfer.FilingFee) + " / " + Money(close.Debit == null ? 0 : plan.Target()));
        var receipts = Columns(actions);
        RoomLink(receipts,BiographyText("Decision record","Решение"),() => OpenArchiveRecord(close.Record)).Name = "end-receipt";
        if (plan.FarewellRecord is { } letter)
            RoomLink(receipts,BiographyText("Farewell record","Последняя игра"),() => OpenArchiveRecord(letter)).Name = "end-farewell-record";
        if (plan.OwnsPlate(id,plan.Plate()))
            RoomLink(receipts,BiographyText("Museum plate","Табличка в музее"),() =>
            {
                OpenCaseObject(id,plan.Plate());
                Callable.From(() =>
                {
                    if (_museumBody.FindChild("museum-end-last",true,false) is Button target && target.IsVisibleInTree())
                        FocusIntakeTarget(target);
                }).CallDeferred();
            }).Name = "end-plate";
        GateDesk(record,plan);
        WharfConsultationDesk(actions,plan);
        Rule(actions,RuleInk,1);
        var today = _world.CurrentDate;
        if (_simulator.EndAnniversaryFor(id) is { } day)
        {
            OverviewLabel(actions,BiographyText("Publish the story of this sector by ","Опубликовать историю сектора до ") +
                LongDate(day.AddDays(13)),18,Ink);
            RoomLink(actions,BiographyText("Anniversary issue","Выпуск к годовщине") + " / " + Money(plan.EditionPrice(today)),
                () => RunCultureAction(() =>
                {
                    _simulator.PublishEndAnniversary(id,today);
                    return BiographyText("Sector history filed.","История сектора передана в архив.");
                })).Name = "end-anniversary";
        }
        else
        {
            var next = first.On.AddYears(today.Year-first.On.Year);
            if (next < today || next == first.On) next = next.Year == 9999 ? next : next.AddYears(1);
            PrintLine(actions,BiographyText("Next anniversary","Следующая годовщина"),LongDate(next));
        }
        if (plan.Editions.LastOrDefault() is { } issue)
            RoomLink(actions,BiographyText("Archive issue","Архивный выпуск") + " · " + LongDate(issue.On),
                () => OpenArchiveRecord(issue.Record)).Name = "end-publication";
    }

    private string EndCriteria(HeritageGoal goal, bool guarantee)
    {
        string condition = goal == HeritageGoal.MuseumPlate
            ? BiographyText("The original witness must attend the farewell. The trust then releases its plate against payment.",
                "На прощальном матче нужен участник первого показа. Тогда попечители передадут табличку за плату.")
            : BiographyText("The witness must return and the group must stage another design in the same sector at the farewell.",
                "На прощальный матч должен вернуться свидетель. Группе нужно провести ещё один показ в том же секторе.");
        return condition + " " + (guarantee
            ? BiographyText("The group will cover any dues shortfall.","Группа покроет нехватку взносов из кассы.")
            : BiographyText("Only dues collected by the final match count towards the target.",
                "В зачёт идут только взносы, собранные до прощального матча включительно."));
    }

    private void EndConsultation(VBoxContainer actions, EndProposal quote)
    {
        EditorialLabel(actions,BiographyText("Ground relocation   /   optional scenario",
            "Переезд стадиона   /   сюжет по выбору"),23,Ink).Name = "end-open";
        if (quote.Block != null)
        {
            OverviewLabel(actions,quote.Block switch
            {
                EndBlock.PriorBooking => BiographyText("An existing order already names the old ground after that date. Check again after the next home match.",
                    "На более позднюю игру уже есть заказ на старом стадионе. Вернитесь после ближайшего домашнего матча."),
                EndBlock.NoFixture => BiographyText("Wait for a home fixture at least two weeks away.",
                    "Нужен домашний матч не раньше чем через две недели."),
                EndBlock.Funds => BiographyText("The group cannot afford the application.","В кассе не хватает денег на заявку."),
                _ => BiographyText("A current group delegate must file.","Заявку подаёт действующий делегат группы.")
            },18,Ink);
            return;
        }
        var options = ColumnBody(actions);
        var toggles = Columns(options,4);
        void Change(string key)
        {
            RefreshInstitutions();
            FocusIntakeTarget(_institutions.FindChild(key,true,false) as Control);
        }
        foreach (var goal in Enum.GetValues<HeritageGoal>())
        {
            var key = "end-goal-" + goal;
            var button = RoomLink(toggles,EndGoal(goal) + " / " + Money(GroundTransfer.TargetFor(goal)),
                () => { _endGoal = goal; Change(key); },arrow:false);
            button.Name = key;
            button.ToggleMode = true;
            button.SetPressedNoSignal(quote.Goal == goal);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            StyleIndexEntry(button);
        }
        OverviewLabel(options,EndCriteria(quote.Goal,quote.Guarantee),18,Ink);
        if (quote.Today.Year < 9999 && quote.LastMatch is { } deadline)
        {
            var nextMonth = new DateOnly(quote.Today.Year,quote.Today.Month,1).AddMonths(1);
            decimal estimate = nextMonth <= deadline ? _world.MonthlyDues(GetSelectedOrganization(),nextMonth) : 0;
            PrintLine(options,BiographyText("Next dues before handover · estimate","Ближайшие взносы до переезда · оценка"),Money(estimate));
        }
        RoomLink(options,quote.Guarantee ? BiographyText("Use dues only","Только взносы") :
            BiographyText("Cover a shortfall from the treasury","Покрыть нехватку из кассы"),() =>
            { _endGuarantee = !quote.Guarantee; Change("end-guarantee"); }).Name = "end-guarantee";
        var check = ColumnBody(actions);
        check.Hide();
        var review = RoomLink(options,BiographyText("Review the move","Проверить условия переезда"),() =>
        {
            options.Hide();
            check.Show();
            FocusIntakeTarget(check.FindChild("end-cancel",true,false) as Control);
        });
        review.Name = "end-review";
        OverviewLabel(check,BiographyText(
            "Filing activates the permanent move to Wharf Park even if preservation fails. No refund. Earlier matches stay at North Bank.",
            "Подача заявки запускает необратимый переезд в Wharf Park даже при отказе. Сбор не возвращается. Старые игры останутся на North Bank."),18,Burgundy);
        PrintLine(check,EndGoal(quote.Goal),Money(GroundTransfer.TargetFor(quote.Goal)));
        PrintLine(check,BiographyText("Funding","Финансирование"),quote.Guarantee ?
            BiographyText("Dues and treasury","Взносы и касса") : BiographyText("Dues only","Только взносы"));
        PrintLine(check,BiographyText("Balance after filing","После подачи заявки"),Money(quote.Cash-GroundTransfer.FilingFee));
        var row = Columns(check);
        var send = RoomLink(row,BiographyText("File and pay","Подать и оплатить") + " / " + Money(GroundTransfer.FilingFee),
            () => RunCultureAction(() =>
            {
                _simulator.FileEnd(quote);
                return BiographyText("Handover scheduled.","Дата переезда назначена.");
            }),arrow:false);
        send.Name = "end-submit";
        PrimaryStyle(send);
        RoomLink(row,BiographyText("Cancel","Отмена"),() =>
        {
            check.Hide();
            options.Show();
            review.GrabFocus();
        },arrow:false).Name = "end-cancel";
    }

    private void ShowGroundPlate(GroundTransfer plan)
    {
        _museumTitle.Text = PlateName(plan);
        _museumKicker.Text = BiographyText("SITE ARCHIVE","АРХИВ СТАДИОНА");
        _museumProvenance.Text = BiographyText("North Bank trust · paid transfer","Попечители North Bank · выкуп");
        var enamel = DocumentSurface(_museumPlate,"ticket",Sheet);
        CareerKicker(enamel,"NORTH BANK GROUND",Burgundy).Name = "museum-ground-plate";
        Rule(enamel,Burgundy,2);
        EditorialLabel(enamel,EndName(plan.First),34,Ink);
        PrintLine(enamel,BiographyText("Operator inventory","Инвентарный номер"),plan.Plate().ToString("N")[..10].ToUpperInvariant());
        PrintLine(enamel,LongDate(plan.ClosedOn()),Money(plan.Target()));
        SetMuseumPaper(plan.First.Group,plan.Settlement!.Record,plan.ClosedOn(),BiographyText("Transfer deed","Акт передачи"));
        MuseumHeading(BiographyText("Last match at North Bank","Последняя игра на North Bank"));
        OverviewLabel(_museumBody,BiographyText("The venue trust transferred the original sector sign after the witness returned on ",
            "Попечители передали подлинную табличку сектора после возвращения свидетеля на матч ") + LongDate(plan.LastMatch),18,Ink);
        RoomLink(_museumBody,CharacterName(plan.First.Witness) + "   /   " + LongDate(plan.First.On),
            () => OpenMatchday(plan.First.Fixture)).Name = "museum-end-first";
        RoomLink(_museumBody,BiographyText("Farewell match","Прощальный матч"),() => OpenMatchday(plan.Farewell)).Name = "museum-end-last";
    }
}
