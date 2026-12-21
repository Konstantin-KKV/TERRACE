using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Button _goodsButton, _publishedJacket;
    private Guid? _jacketOrder;

    private void BuildPublishedJacket(Container file)
    {
        _publishedJacket = RoomLink(file, "", () =>
        {
            if (_jacketOrder is { } id) OpenGoods(_publishedJacket,false,id);
        });
        _publishedJacket.Name = "goods-jacket";
        _publishedJacket.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _publishedJacket.Alignment = HorizontalAlignment.Left;
        _publishedJacket.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _publishedJacket.Hide();
    }

    private void ShowPublishedJacket(FanzineIssue issue)
    {
        var printed = _world.GoodsRuns.LastOrDefault(r => r.Owner == issue.OrganizationId &&
            r.Proof.Issue == issue.Id && (r.Received > 0 || r.Open));
        _publishedJacket.Visible = printed != null;
        _jacketOrder = printed?.Id;
        if (printed == null) return;
        _publishedJacket.Text = BiographyText($"Jacket · in stock {printed.Stock}  →", $"Обложка · в наличии {printed.Stock}  →");
    }

    private void BuildGoodsEntry(Container job)
    {
        _goodsButton = AddButton(job, BiographyText("Club goods", "Атрибутика"), () => OpenGoods(_goodsButton, false));
        _goodsButton.Name = "goods-open";
        _goodsButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _goodsButton.CustomMinimumSize = new Vector2(0,44);
        _goodsButton.Hide();
    }

    private void RefreshGoodsEntry(Organization group)
    {
        if (_goodsButton == null) return;
        var last = _world.GoodsRuns.LastOrDefault(r => r.Owner == group.Id);
        _goodsButton.Visible = last != null || _world.StandDesigns.Any(d => d.OwnerId == group.Id);
        if (!_goodsButton.Visible) return;
        SetAvailability(_goodsButton, last == null && !group.Members.Values.Any(WorldState.IsCurrentMember)
            ? BiographyText("A current member must sign the proof.","Подписать макет может только участник группы.") : null);
        _goodsButton.Text = BiographyText("Club goods", "Атрибутика") +
            (last == null ? "" : last.Awaiting ? BiographyText(
                $" · {Money(last.Outstanding)} by {MatchDate(last.Deposit.Due)}",
                $" · доплата {Money(last.Outstanding)} по {MatchDate(last.Deposit.Due)}") : last.Open ? $"   ·   {last.Received}/{last.Quantity}"
                : BiographyText($"   ·   in stock {last.Stock}", $"   ·   в наличии {last.Stock}"));
    }

    private void BuildCounterEntry(Container parent)
    {
        if (!_world.GoodsRuns.Any(_simulator.CanSeeCounter)) return;
        Button link = null;
        link = RoomLink(parent, BiographyText("Member counter", "Атрибутика группы"), () => OpenGoods(link,true));
        link.Name = "goods-counter";
    }

    private string GoodsBlock(GoodsLimit limit) => limit switch
    {
        GoodsLimit.Tribute => BiographyText("Choose the edition actually displayed at this match.",
            "Выберите версию, которую действительно показали на матче."),
        GoodsLimit.Bench => BiographyText("Room preparation needs an active lease and must save at least one day.",
            "Нужны арендованное помещение и экономия хотя бы одного дня."),
        GoodsLimit.Busy => BiographyText("The local printer has an unfinished run. See stock for the release date.",
            "Идёт печать другого тиража. Дата готовности указана на складе."),
        GoodsLimit.Funds => BiographyText("Insufficient unrestricted funds.", "Не хватает свободных средств."),
        GoodsLimit.Signature => BiographyText("Pick a current member to sign the proof.", "Выберите участника для подписи макета."),
        _ => BiographyText("Check the artwork, title and two contrasting colours.", "Проверьте эскиз, название и два разных цвета.")
    };

    private void OpenGoods(Button opener, bool personal, Guid? selected = null)
    {
        string T(string en,string ru) => BiographyText(en,ru);
        var group = GetSelectedOrganization();
        var versions = personal ? [] : _simulator.StandDesignsOf(group.Id)
            .SelectMany(d => d.Revisions.Reverse().Select(r => (Design:d, Revision:r))).ToList();
        var makers = personal ? [] : group.Members.Where(m => WorldState.IsCurrentMember(m.Value))
            .Select(m => m.Key).OrderBy(CharacterName,StringComparer.Ordinal).ToList();
        var issues = personal ? [] : _world.FanzineIssues.Where(i => i.OrganizationId == group.Id).Reverse().ToList();
        var matches = personal ? [] : _world.Fixtures.Where(f => f.Result != null && f.Kind != FootballFixtureKind.NationalFriendly &&
            (f.HomeClubId == group.ClubId || f.AwayClubId == group.ClubId))
            .OrderByDescending(f => f.Date).ThenBy(f => f.Id.Value).ToList();
        if (personal ? !_world.GoodsRuns.Any(_simulator.CanSeeCounter) :
            (versions.Count == 0 || makers.Count == 0) && !_world.GoodsRuns.Any(r => r.Owner == group.Id)) return;
        bool changed = false;
        var window = new Window { Name = "goods-desk", Title = opener.Text, Theme = _campaignFrame,
            Transient = true, Exclusive = true, Borderless = true, Visible = false };
        AddChild(window);
        void Close()
        {
            window.Hide();
            window.Name = "closing-goods-" + window.GetInstanceId();
            window.QueueFree();
            if (changed) RefreshAll();
            if (IsInstanceValid(opener) && opener.IsVisibleInTree()) opener.GrabFocus();
        }
        window.CloseRequested += Close;
        var board = new PanelContainer();
        window.AddChild(board);
        board.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TerracePresentation.UseStyle(board, "panel", TerraceDesign.FlatStyle(TerraceDesign.Panel, TerraceDesign.Rule, 18, 14));
        var page = ColumnBody(board);
        page.AddThemeConstantOverride("separation", 13);
        Button Key(Container owner, string id, string label)
        {
            var b = AddButton(owner,label,() => {});
            b.Name = "goods-" + id;
            b.CustomMinimumSize = new Vector2(122,46);
            b.AddThemeFontSizeOverride("font_size",19);
            return b;
        }
        var top = Columns(page);
        var heading = BoldLabel(top,personal ? T("MEMBER COUNTER","АТРИБУТИКА УЧАСТНИКА") :
            T("CLUB GOODS","АТРИБУТИКА ГРУППЫ"),29,TerraceDesign.Text);
        heading.AddThemeFontOverride("font", _displayFont);
        heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        heading.VerticalAlignment = VerticalAlignment.Center;
        WorkshopEntry active = null;
        GoodsProof baseline = null;
        int originalQuantity = 0;
        Action closeProjects = null;
        var projects = Key(top,"projects",T("Drafts","Черновики"));
        var create = Key(top,"create",T("New run","Новый тираж"));
        var orders = Key(top,"orders",T("Orders and stock","Заказы и склад"));
        var close = Key(top,"close",T("Close","Закрыть"));
        close.Pressed += Close;

        var deck = Columns(page,18);
        deck.SizeFlagsVertical = SizeFlags.ExpandFill;
        var left = ColumnBody(deck,1.26f);
        var paper = Panel(deck,PaperStyle(Sheet,RuleInk,22,18),1);
        var mount = new Control { Name = "goods-sample", MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0,412) };
        left.AddChild(mount);
        GoodsProof image = null;
        GoodsRate rate = null;
        GoodsTribute tribute=null;
        mount.Draw += () => PaintGoods(mount,image,rate,tribute);
        var commemorate=new CheckButton { Name="goods-tribute", Visible=false, CustomMinimumSize=new Vector2(0,44),
            Text=T("Reprint the matchday display","Памятная открытка с показа") };
        commemorate.AddThemeFontSizeOverride("font_size",19);
        left.AddChild(commemorate);
        var memorial=OverviewLabel(left,"",18,TerraceDesign.Text);
        memorial.Name="goods-tribute-note";
        memorial.Visible=false;
        var finish=new CheckButton { Name="goods-finish",Visible=false,CustomMinimumSize=new Vector2(0,44) };
        finish.AddThemeFontSizeOverride("font_size",19);
        left.AddChild(finish);
        var deposit=new CheckButton { Name="goods-deposit",Visible=false,CustomMinimumSize=new Vector2(0,44) };
        deposit.AddThemeFontSizeOverride("font_size",19);
        left.AddChild(deposit);
        var source = OverviewLabel(left,"",20,TerraceDesign.Text);
        source.Name = "goods-source";
        var rights = OverviewLabel(left,T("Local campaign only. A copy conveys no artwork or distribution rights.",
            "Только в этой кампании. Покупка вещи не передаёт права на рисунок или его распространение."),18,TerraceDesign.Muted);
        rights.Name = "goods-rights";

        OptionButton Select(Container owner, string id, string label, IEnumerable<string> values)
        {
            var picker = StudyOptions(owner,"goods-"+id,label,values.ToArray());
            picker.ClipText = true;
            return picker;
        }
        var head = BoldLabel(paper,"",25,Burgundy);
        head.AddThemeFontOverride("font",_displayFont);
        Rule(paper,RuleInk,1);
        var edit = ColumnBody(paper);
        edit.AddThemeConstantOverride("separation",9);
        var artwork = Select(edit,"art",T("Saved artwork","Сохранённый эскиз"),
            versions.Select(x => x.Design.Name + "   /   r" + x.Revision.Number));
        if (versions.Count > 0) artwork.Select(Math.Max(0,versions.FindIndex(x => x.Design.Id == _editedDesign)));
        var products = Columns(edit);
        var kind = Select(products,"kind",T("Product","Изделие"),Enum.GetValues<GoodsKind>().Select(GoodsTitle));
        kind.SizeFlagsStretchRatio = 1.35f;
        var large = Select(products,"size",T("Size","Размер"),[T("Standard","Стандарт"),T("Large","Большой")]);
        int[] quantities = [1,3,6,12];
        var quantity = Select(products,"qty",T("Quantity","Количество"),quantities.Select(q => T($"Run · {q}",$"Тираж · {q}")));
        quantity.Select(1);
        var dyes = Columns(edit);
        var field = Select(dyes,"field",T("Ground","Фон"),Enum.GetValues<DesignColour>().Select(c => T("Field · ","Фон · ")+WorkshopColour(c)));
        var band = Select(dyes,"band",T("Band","Полоса"),Enum.GetValues<DesignColour>().Select(c => T("Band · ","Полоса · ")+WorkshopColour(c)));
        field.Select((int)DesignColour.Black);
        if (versions.Count > 0) band.Select((int)GoodsStripe(versions[artwork.Selected].Revision));
        var title = new LineEdit { Name = "goods-title",MaxLength = GoodsProof.TitleLimit,
            CustomMinimumSize = new Vector2(0,44),PlaceholderText = T("Inscription","Надпись") };
        if (versions.Count != 0) title.Text = versions[artwork.Selected].Design.Name;
        title.AddThemeColorOverride("font_uneditable_color",Ink);
        edit.AddChild(title);
        var fixture = Select(edit,"fixture",T("Club match","Матч клуба"),
            new[]{T("Club card · no match","Открытка группы · без матча")}.Concat(matches.Select(f => MatchDate(f.Date)+"   /   "+FixtureLabel(f))));
        var issue = Select(edit,"issue",T("Printed issue","Выпущенный номер"),issues.Select(e => e.Title+"   /   "+MatchDate(e.PublishedOn)));
        var maker = Select(edit,"maker",T("Adaptation","Оформление"),makers.Select(m => T("Adapted by · ","Оформление · ")+CharacterName(m)));
        var agree = new CheckButton { Name = "goods-private", Text = T("I approve this proof for private use","Разрешаю печать внутри кампании"),
            CustomMinimumSize = new Vector2(0,44) };
        edit.AddChild(agree);
        var shelf = ColumnBody(paper);
        var index = Select(shelf,"index",T("Runs","Тиражи"),Array.Empty<string>());
        var items = OverviewLabel(shelf,"",19,Ink);
        items.Name = "goods-items";
        var links = Columns(shelf,8);
        var origin = Key(links,"origin",T("Source","Источник"));
        var receipt = Key(links,"receipt",T("Receipt","Чек"));
        var delay = Key(links,"delay",T("Postponement","Перенос"));
        var refund = Key(links,"refund",T("Refund","Возврат"));
        var transfer = Key(links,"transfer",T("Sale","Продажа"));
        Rule(paper,RuleInk,1);
        var details = OverviewLabel(paper,"",19,Ink);
        details.Name = "goods-details";
        var summary = BoldLabel(paper,"",21,Burgundy);
        summary.Name = "goods-status";
        var settle=Key(paper,"settle",T("Review balance","Проверить доплату"));
        var balanceReceipt=Key(shelf,"balance",T("Final payment","Чек доплаты"));
        bool settling=false;
        decimal balance=0;
        var controls = Columns(paper,8);
        var back = Key(controls,"back",T("Back","Назад"));
        var review = Key(controls,"review",T("Review order","Проверить заказ"));
        var confirm = Key(controls,"commit","");
        StylePrimaryAdvance(confirm);
        confirm.SizeFlagsHorizontal = review.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var jobs = new List<GoodsRun>();
        GoodsRun Job() => jobs[index.Selected];
        void Reindex(Guid? pick)
        {
            jobs = _world.GoodsRuns.Where(r => personal ? _simulator.CanSeeCounter(r) : r.Owner == group.Id).Reverse().ToList();
            index.Clear();
            foreach (var run in jobs)
                index.AddItem($"{GoodsTitle(run.Proof.Kind)}   /   {run.Proof.Caption}   /   {PaperNumber(run.Id)}");
            if (jobs.Count != 0) index.Select(Math.Max(0,jobs.FindIndex(r => r.Id == pick)));
        }
        Reindex(selected);
        EventId? checkedTemplate = null;
        GoodsOffer checkedOrder = null;
        CounterOffer checkedSale = null;
        GoodsStopQuote checkedStop = null;
        bool drafting = selected == null && !personal && versions.Count != 0 && makers.Count != 0 && (jobs.Count == 0 || !jobs[0].Open);
        bool reviewing = false;
        void Draw(bool locked)
        {
            reviewing = locked;
            checkedStop = null;
            if (!locked) settling=false;
            settle.Visible=deposit.Visible=balanceReceipt.Visible=delay.Visible=false;
            if (details.HasMeta("delay_date")) details.RemoveMeta("delay_date");
            deposit.Disabled=locked;
            create.Visible = !personal && !drafting && versions.Count > 0 && makers.Count > 0 && !locked;
            projects.Visible = drafting && !locked;
            projects.Text = active == null ? T("Drafts","Черновики") : T($"Drafts · r{active.Number}",$"Черновики · r{active.Number}");
            orders.Visible = drafting && jobs.Count != 0 && !locked;
            review.Visible = !locked;
            review.Disabled = false;
            back.Visible = confirm.Visible = locked;
            edit.Visible = drafting;
            shelf.Visible = !drafting;
            links.Visible = !personal && !locked;
            foreach (var picker in new[]{artwork,kind,large,quantity,field,band,fixture,issue,maker,index}) picker.Disabled = locked;
            title.Editable = !locked;
            agree.Disabled = locked;
            commemorate.Disabled=locked;
            commemorate.Visible=false;
            tribute=null;
            finish.Disabled=locked;
            finish.Visible=false;
            mount.CustomMinimumSize=new Vector2(0,412);
            if (drafting)
            {
                head.Text = locked ? T("SIGN OFF THE PRINT RUN","ПРОВЕРКА ПЕРЕД ПЕЧАТЬЮ") :
                    T("PROOF   /   SAVED ARTWORK","МАКЕТ   /   СОХРАНЁННЫЙ ЭСКИЗ");
                var (drawing, revision) = versions[artwork.Selected];
                var type = (GoodsKind)kind.Selected;
                fixture.Visible = type == GoodsKind.Card && matches.Count != 0;
                issue.Visible = type == GoodsKind.Cover && issues.Count != 0;
                image = new(drawing.Id,revision.Number,type,large.Selected == 1,(DesignColour)field.Selected,
                    (DesignColour)band.Selected,title.Text.Trim(),makers[maker.Selected],
                    fixture.Visible && fixture.Selected > 0 ? matches[fixture.Selected - 1].Id : null,
                    issue.Visible ? issues[issue.Selected].Id : null);
                rate = GoodsRate.Pilot(image);
                int count = quantities[quantity.Selected];
                if (baseline == null) { baseline = image; originalQuantity = count; }
                var shown=_simulator.TributeFor(group.Id,image);
                commemorate.Visible=shown!=null;
                if (shown==null) commemorate.SetPressedNoSignal(false);
                var mark=commemorate.ButtonPressed;
                var offer = _simulator.QuoteGoods(group.Id,image,count,tribute:mark);
                if (offer.Rate!=null && _simulator.QuoteGoods(group.Id,image,count,finish:true,tribute:mark) is
                    { Bench:{ } room, Rate:{ } accelerated } faster)
                {
                    finish.Visible=true;
                    mount.CustomMinimumSize=new Vector2(0,360);
                    var charge=Money(accelerated.Setup-rate.Setup);
                    var gain=rate.Days(count)-accelerated.Days(count);
                    var place=room.Fit==null ? T("Prep at HQ","Подготовить в штабе") :
                        T("Prep in fitted room","Подготовить в мастерской штаба");
                    finish.Text=place+T($" · +{charge} setup · {gain} d sooner",
                        $" · +{charge} за запуск · на {gain} дн. раньше");
                    finish.TooltipText=T("Sort and cut before handover. The setup charge is final.",
                        "Раскрой и сортировка до передачи в печать. Плата за запуск не возвращается.");
                    if (finish.ButtonPressed)
                    {
                        offer=faster;
                        rate=accelerated;
                    }
                }
                else finish.SetPressedNoSignal(false);
                deposit.Visible=count>=3 && offer.Rate!=null;
                if (!deposit.Visible) deposit.SetPressedNoSignal(false);
                else
                {
                    mount.CustomMinimumSize=new Vector2(0,finish.Visible ? 308 : 360);
                    var initial=Money(rate.Total(1));
                    var rest=Money(rate.Unit*(count-1));
                    var due=MatchDate(_world.CurrentDate.AddDays(GoodsDeposit.Days));
                    deposit.Text=T($"Deposit {initial} · pay {rest} by {due}",$"Аванс {initial} · доплатить {rest} по {due}");
                    if (deposit.ButtonPressed)
                        offer=_simulator.QuoteGoods(group.Id,image,count,finish.ButtonPressed,true,mark);
                }
                tribute=offer.Tribute;
                checkedOrder = locked ? offer : null;
                checkedTemplate = locked && active?.Proof == image && active.Quantity == count ? active.Ticket : null;
                var ready = OverviewDate(_world.CurrentDate.AddDays(rate.Days(count)));
                var start = Money(rate.Setup);
                var material = Money(rate.Material * count);
                var work = Money(rate.Labour * count);
                var total = Money(rate.Total(count));
                details.Text = GoodsMaterial(type) + T($" {material} · labour {work} · setup {start}\n{rate.DailyCapacity}/day · ready {ready} · setup and finished items are final.",
                    $" {material} · работа {work} · запуск {start}\nЗа день — {rate.DailyCapacity} шт. Срок — {ready}. Возврат только за неготовые вещи.");
                summary.Text = T($"Total {total}   /   cash left {Money(offer.CashAfter)}", $"Итого {total}   /   в кассе останется {Money(offer.CashAfter)}");
                if (offer.Deposit is { } hold)
                {
                    var due=MatchDate(hold.Due);
                    var latest=MatchDate(hold.Due.AddDays(rate.Days(count)));
                    details.Text=GoodsMaterial(type)+T($" {material} · labour {work} · setup {start} retained · total {total}\n{rate.DailyCapacity}/day after payment · pay through {due} or get {Money(rate.Unit)} back · ready by {latest}.",
                        $" {material} · работа {work} · запуск {start} без возврата · итого {total}\nПосле оплаты {rate.DailyCapacity} шт./день · по {due} включительно, иначе возврат {Money(rate.Unit)} · готово к {latest}.");
                    summary.Text=T($"Now {Money(rate.Total(1))} · cash left {Money(offer.CashAfter)}",
                        $"Сейчас {Money(rate.Total(1))} · останется {Money(offer.CashAfter)}");
                }
                if (offer is { Limit: GoodsLimit.None, Deposit: null } &&
                    _simulator.GoodsDutyRisk(group.Id,image.Maker,_world.CurrentDate,_world.CurrentDate.AddDays(rate.Days(count))) is { } risk)
                    details.Text += DeliveryWarning(risk);
                if (offer.Limit != GoodsLimit.None) summary.Text = type == GoodsKind.Cover && issues.Count == 0
                    ? T("Publish a fanzine before ordering its jacket.", "Сначала выпустите номер фанзина.") : GoodsBlock(offer.Limit);
                review.Disabled = offer.Limit != GoodsLimit.None || !agree.ButtonPressed;
                review.Text = T("Review order","Проверить заказ");
                confirm.Text = offer.Deposit!=null ?
                    T($"Pay deposit {Money(rate.Total(1))}",$"Внести аванс {Money(rate.Total(1))}") :
                    T($"Pay {total} from club funds",$"Оплатить из кассы · {total}");
            }
            else
            {
                var job = Job();
                tribute=job.Tribute;
                image = job.Proof;
                rate = job.Rate;
                head.Text = personal ? T("ONE COPY PER MEMBER","ОДИН ЭКЗЕМПЛЯР НА УЧАСТНИКА")
                    : T("LOCAL PRINTER   /   DELIVERY","МЕСТНАЯ ТИПОГРАФИЯ   /   ВЫДАЧА");
                items.Text = GoodsItems(job,personal);
                origin.Visible = image.Issue != null || image.Fixture != null;
                origin.Text = image.Issue != null ? T("Issue","Фанзин") : T("Match","Матч");
                receipt.Visible = !personal;
                refund.Visible = job.Stop != null;
                transfer.Visible = job.Sale != null;
                if (personal)
                {
                    var quote = _simulator.QuoteCounter(job.Id);
                    checkedSale = locked ? quote : null;
                    review.Visible = quote != null && !locked;
                    review.Text = T("Review purchase","Проверить покупку");
                    review.Disabled = quote?.CashAfter < 0;
                    if (quote != null)
                    {
                        var price = Money(quote.Price);
                        details.Text = T("One physical copy at material and labour cost. Your personal funds pay the group.",
                            "Один экземпляр по себестоимости. Деньги из личного бюджета поступят в кассу группы.");
                        summary.Text = quote.CashAfter < 0 ? T($"Cost {price} · not enough savings", $"Цена {price} · не хватает личных средств")
                            : T($"Cost {price}   /   savings left {Money(quote.CashAfter)}",$"Цена {price}   /   у вас останется {Money(quote.CashAfter)}");
                        confirm.Text = T($"Buy for {price}",$"Купить за {price}");
                    }
                    else
                    {
                        if (job.Proof.Kind == GoodsKind.Scarf && job.Sale is { } sold &&
                            _world.Career is { } buyer && buyer.CharacterId==sold.Buyer)
                        {
                            int left=ScarfTrip.Condition(buyer,sold.Item);
                            int count=buyer.Trips.Count(t=>t.Scarf is { End.Result:ScarfResult.Worn } cloth && cloth.Item==sold.Item);
                            details.Text=T($"Condition {left}/100 · worn to {count} matches · r{job.Proof.Revision}",
                                $"Состояние {left}/100 · матчей с шарфом {count} · версия {job.Proof.Revision}");
                        }
                        else details.Text = T("Original condition. The print and your receipt stay in this collection.",
                            "Состояние при выдаче. Вещь и чек останутся в личной коллекции.");
                        summary.Text = T("In your collection","В вашей коллекции");
                    }
                }
                else
                {
                    balanceReceipt.Visible=!locked && job.Deposit?.Paid!=null;
                    var stopping = job.Returnable;
                    if (locked && !settling) checkedStop = job.StopQuote;
                    review.Visible = !locked && job.Open;
                    review.Text = T("Stop remaining work","Снять остаток с печати");
                    confirm.Text = T($"Stop and recover {Money(stopping)}",$"Остановить и вернуть {Money(stopping)}");
                    details.Text = GoodsTerms(job);
                    if (job.Delay is { } pause)
                    {
                        delay.Visible = !locked;
                        details.SetMeta("delay_date",pause.Skip.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
                    }
                    summary.Text = job.Open ? T($"If stopped now · refund {Money(stopping)}", $"При отмене сейчас вернётся {Money(stopping)}")
                        : T($"Net production cost {Money(job.NetCost)}", $"Затраты на тираж {Money(job.NetCost)}");
                    if (job.Awaiting)
                    {
                        balance=job.Outstanding;
                        var funds=_world.Organizations[job.Owner].Cash;
                        settle.Visible=!locked;
                        settle.Disabled=funds<balance;
                        var ready=MatchDate(_world.CurrentDate.AddDays(rate.Days(job.Quantity)));
                        settle.Text=T($"Review balance {Money(balance)} · ready {ready}",
                            $"Проверить доплату {Money(balance)} · готовность {ready}");
                        if (settling && _simulator.GoodsDutyRisk(job.Owner,image.Maker,
                            _world.CurrentDate,_world.CurrentDate.AddDays(rate.Days(job.Quantity))) is { } risk)
                            details.Text+=DeliveryWarning(risk);
                        review.Text=T("Cancel hold","Отменить бронь");
                        if (settling)
                        {
                            confirm.Text=T($"Pay balance {Money(balance)}",$"Доплатить {Money(balance)}");
                            summary.Text=T($"Cash left {Money(funds-balance)} · ready {ready}",
                                $"Останется {Money(funds-balance)} · готовность {ready}");
                        }
                        else if (funds<balance)
                            summary.Text=T($"Short {Money(balance-funds)} · refund {Money(stopping)}",
                                $"Не хватает {Money(balance-funds)} · возврат {Money(stopping)}");
                    }
                }
            }
            var original = _simulator.GetStandDesign(image.Design);
            memorial.Visible=tribute!=null;
            if (tribute!=null)
            {
                memorial.Text=MatchDate(tribute.On)+$"   /   {tribute.HomeGoals}–{tribute.AwayGoals}   /   {original.Name}  r{image.Revision}";
                memorial.SetMeta("fixture",tribute.Game.Value.ToString("N"));
                memorial.SetMeta("revision",image.Revision);
            }
            if (tribute!=null || commemorate.Visible)
            {
                int extra=(tribute!=null ? 42 : 0)+(commemorate.Visible ? 52 : 0);
                mount.CustomMinimumSize=new Vector2(0,Math.Max(202,mount.CustomMinimumSize.Y-extra));
            }
            var by = original.DesignerId is { } author ? CharacterName(author) : OrganizationName(original.OwnerId);
            if (_simulator.CommissionCredit(original.Id, image.Revision)?.Contributor is { } jointArtist)
                by += " & " + CharacterName(jointArtist);
            source.Text = $"{original.Name}   /   r{image.Revision}   /   {by}\n" +
                T("Adapted by ","Оформление · ") + CharacterName(image.Maker) + "   /   " + GoodsMaterial(image.Kind);
            var saved = drafting ? active : Job().Template is { } ticket ?
                _world.WorkshopProjects.FirstOrDefault(e => e.Ticket == ticket) : null;
            if (saved != null)
                source.Text += "\n" + (drafting && (image != saved.Proof || quantities[quantity.Selected] != saved.Quantity)
                    ? T("One-off order · unsaved changes","Разовый заказ · есть несохранённые правки")
                    : T("Proof · ","Макет · ")+saved.Name+$"   /   r{saved.Number}");
            mount.SetMeta("source",original.Id.Value.ToString("N"));
            mount.SetMeta("revision",image.Revision);
            mount.SetMeta("kind",image.Kind.ToString());
            mount.SetMeta("mm",new Vector2I(rate.WidthMm,rate.HeightMm));
            mount.QueueRedraw();
        }
        void LoadTemplate(WorkshopEntry draft)
        {
            commemorate.SetPressedNoSignal(false);
            var p = draft.Proof;
            artwork.Select(versions.FindIndex(v => v.Design.Id == p.Design && v.Revision.Number == p.Revision));
            kind.Select((int)p.Kind);
            large.Select(p.Large ? 1 : 0);
            quantity.Select(Array.IndexOf(quantities,draft.Quantity));
            field.Select((int)p.Field);
            band.Select((int)p.Band);
            title.Text = p.Caption;
            fixture.Select(matches.FindIndex(f => f.Id == p.Fixture)+1);
            if (issues.Count > 0) issue.Select(Math.Max(0,issues.FindIndex(i => i.Id == p.Issue)));
            maker.Select(Math.Max(0,makers.IndexOf(p.Maker)));
            active = draft;
            baseline = p;
            originalQuantity = draft.Quantity;
        }
        projects.Pressed += () =>
        {
            var count = quantities[quantity.Selected];
            var prior = _world.WorkshopProjects.Count;
            board.Hide();
            closeProjects = () =>
            {
                closeProjects = null;
                var register = window.GetNode<PanelContainer>("project-frame");
                register.Hide();
                register.Name = "closing-projects-" + register.GetInstanceId();
                register.QueueFree();
                changed |= prior != _world.WorkshopProjects.Count;
                if (active != null && _world.FiledProject(active.Project)) active = null;
                agree.SetPressedNoSignal(false);
                board.Show();
                Draw(false);
                if (active != null && !makers.Contains(active.Proof.Maker))
                    summary.Text = T("The maker left. Choose a new signer before approval.","Автор оформления выбыл. Выберите нового участника перед печатью.");
                projects.GrabFocus();
            };
            ProjectRegister(window,closeProjects,new(image,count,active,baseline != image || originalQuantity != count,LoadTemplate));
        };
        void Archive(EventId record) { Close(); OpenArchiveRecord(record); }
        origin.Pressed += () =>
        {
            var selectedProof = Job().Proof;
            Close();
            if (selectedProof.Issue is { } printed) OpenPrintedFanzine(printed);
            else if (selectedProof.Fixture is { } match) OpenMatchday(match);
        };
        receipt.Pressed += () => Archive(Job().Receipt);
        balanceReceipt.Pressed += () => Archive(Job().Deposit.Paid.Record);
        settle.Pressed += () => { settling=true; Draw(true); back.GrabFocus(); };
        delay.Pressed += () => Archive(Job().Delay.Record);
        refund.Pressed += () => Archive(Job().Stop.Record);
        transfer.Pressed += () => Archive(Job().Sale.Record);
        artwork.ItemSelected += _ =>
        {
            var choice = versions[artwork.Selected];
            title.Text = choice.Design.Name;
            field.Select((int)DesignColour.Black);
            band.Select((int)GoodsStripe(choice.Revision));
        };
        foreach (var picker in new[]{artwork,kind,fixture})
            picker.ItemSelected += _ => commemorate.SetPressedNoSignal(false);
        commemorate.Toggled += _ => { agree.SetPressedNoSignal(false); Draw(false); };
        foreach (var picker in new[]{artwork,kind,large,quantity,field,band,fixture,issue,maker})
            picker.ItemSelected += _ => { agree.SetPressedNoSignal(false); Draw(false); };
        title.TextChanged += _ => { agree.SetPressedNoSignal(false); Draw(false); };
        deposit.Toggled += _ => { agree.SetPressedNoSignal(false); Draw(false); };
        finish.Toggled += _ => { agree.SetPressedNoSignal(false); Draw(false); };
        agree.Toggled += _ => Draw(false);
        index.ItemSelected += _ => Draw(false);
        create.Pressed += () => { commemorate.SetPressedNoSignal(false); deposit.SetPressedNoSignal(false); finish.SetPressedNoSignal(false); drafting = true; agree.SetPressedNoSignal(false); Draw(false); artwork.GrabFocus(); };
        orders.Pressed += () => { drafting = false; Draw(false); index.GrabFocus(); };
        review.Pressed += () => { Draw(true); back.GrabFocus(); };
        void BackToTerms()
        {
            bool pay=settling;
            Draw(false);
            if (pay && settle.Visible && !settle.Disabled) settle.GrabFocus();
            else review.GrabFocus();
        }
        back.Pressed += BackToTerms;
        confirm.Pressed += () =>
        {
            if (!reviewing || !window.Visible || window.IsQueuedForDeletion()) return;
            reviewing = false;
            Guid id;
            try
            {
                if (drafting) id = _simulator.CommissionGoods(checkedOrder,agree.ButtonPressed,checkedTemplate).Id;
                else if (personal) { _simulator.BuyCounterCopy(checkedSale); id = checkedSale.Run; }
                else if (settling) id = _simulator.SettleGoods(Job().Id,balance).Id;
                else if (checkedStop != null && index.Selected >= 0 && index.Selected < jobs.Count &&
                    Job().Id == checkedStop.Run) id = _simulator.StopGoods(checkedStop).Id;
                else throw new InvalidOperationException("Missing reviewed stop terms.");
            }
            catch (InvalidOperationException)
            {
                if (checkedStop != null)
                {
                    Reindex(checkedStop.Run);
                    if (jobs.Count == 0) { Close(); return; }
                }
                Draw(false);
                summary.Text = T("Terms changed. Please review again.","Условия изменились. Проверьте ещё раз.");
                return;
            }
            changed = true;
            drafting = false;
            Reindex(id);
            Draw(false);
            close.GrabFocus();
        };
        window.WindowInput += e =>
        {
            if (e is not InputEventKey { Pressed: true, Echo: false, Keycode: Godot.Key.Escape }) return;
            window.SetInputAsHandled();
            if (closeProjects != null) { closeProjects(); return; }
            if (reviewing) BackToTerms();
            else Close();
        };
        Draw(false);
        window.PopupCentered(new Vector2I(1500,838));
        close.GrabFocus();
    }
}
