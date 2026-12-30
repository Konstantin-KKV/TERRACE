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
        GoodsLimit.Edition => BiographyText("A limited issue must be the first and only run of this product and artwork revision.",
            "Лимитированный тираж должен быть единственным для этого изделия и версии рисунка."),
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

    private string MarkCaption(GroupMark mark) =>
        (mark.ClubPrint is {} series ? ClubTableName(series.Club)+" · " : "")+mark.Name+$"   /   v{mark.Version}   /   "+WorkshopColour(mark.Field)+" · "+WorkshopColour(mark.Ink);

    private string MarkReport(GroupMark mark)
    {
        var count=BiographyText($"Support {mark.Support} · required {mark.Required}",
            $"За {mark.Support} · нужно {mark.Required}");
        return BiographyText(mark.Accepted ? "Adopted" : "Declined",mark.Accepted ? "Принято" : "Отклонено")+
            "   /   "+MarkCaption(mark)+"\n"+GovernanceLabel(mark.Rule)+"   /   "+count;
    }

    private void BuildGroupMarkEditor(Container page, Organization group, Action changed, Action back, Action<GroupMark> use)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var body=Columns(page,16);
        body.SizeFlagsVertical=SizeFlags.ExpandFill;
        var plate=ColumnBody(body);
        var form=Panel(body,PaperStyle(Sheet,RuleInk,22,18),1);
        var left=BoldLabel(plate,T("PRINTING MARK","ЗНАК ДЛЯ ПЕЧАТИ"),30,TerraceDesign.Text);
        left.AddThemeFontOverride("font",_displayFont);
        var sample=new Control { Name="goods-sign-proof", SizeFlagsVertical=SizeFlags.ExpandFill,
            CustomMinimumSize=new Vector2(0,236),MouseFilter=Control.MouseFilterEnum.Ignore };
        plate.AddChild(sample);
        GoodsProof card=null;
        GroupMark impression=null;
        sample.Draw+=()=>
        {
            if (card!=null) PaintGoods(sample,card,GoodsRate.Pilot(card),ballot:impression);
        };
        var account=OverviewLabel(plate,"",19,TerraceDesign.Text);
        account.Name="goods-sign-outcome";
        var apply=AddButton(plate,"",()=> {});
        apply.Name="goods-sign-apply";
        apply.CustomMinimumSize=new Vector2(0,44);
        StylePrimaryAdvance(apply);
        var scope=new CheckButton{Name="goods-sign-club",Text=T("Club edition · ","Клубная серия · ")+ClubTableName(group.ClubId)};
        plate.AddChild(scope);
        plate.MoveChild(scope,1);
        void Active()
        {
            var club=scope.ButtonPressed;
            var current=_world.CurrentMark(group.Id,club);
            var last=_world.LastMark(group.Id,club);
            left.Text=club ? T("CLUB EDITION","КЛУБНАЯ СЕРИЯ") : T("PRINTING MARK","ЗНАК ДЛЯ ПЕЧАТИ");
            account.Text=last==null ? (club ? T("No club edition yet.","Клубной серии пока нет.") :
                T("The group has no printing mark yet.","У группы пока нет своего знака.")) :
                MatchDate(last.On)+"   /   "+MarkReport(last);
            account.AddThemeColorOverride("font_color",last==null ? TerraceDesign.Text :
                TerraceDesign.StatusInk(last.Accepted ? TerraceDesign.Signal.Success : TerraceDesign.Signal.Error));
            account.SetMeta("accepted",last?.Accepted==true);
            account.SetMeta("version",current?.Version ?? 0);
            apply.Visible=current!=null;
            if (current!=null)
            {
                apply.Text=T("Use on proof","Применить к макету")+$"   /   {current.Name}  v{current.Version}";
                apply.ClipText=true;
                apply.TooltipText=MarkCaption(current);
            }
        }
        apply.Pressed+=()=> { if (_world.CurrentMark(group.Id,scope.ButtonPressed) is { } mark) use(mark); };
        Active();
        var header=Columns(form);
        var title=BoldLabel(header,GovernanceLabel(group.Governance),22,Burgundy);
        title.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        var close=AddButton(header,T("Back to proof","К макету"),back);
        close.Name="goods-sign-back";
        Rule(form,RuleInk,1);
        var sources=_simulator.MarkSources(group.Id);
        if (sources.Count==0)
        {
            OverviewLabel(form,T("Save an original drawing in one or two colours first. Copies, stencils, commissions and imported images cannot become the group mark.",
                "Сначала сохраните собственный рисунок в один или два цвета. Копии, трафареты, заказы и импортированные картинки для знака не подходят."),20,Ink);
            close.GrabFocus();
            return;
        }
        var source=StudyOptions(form,"goods-sign-source",T("Original","Оригинал"),sources.Select(d=>d.Name+$"   /   r{d.Latest.Number}").ToArray());
        var name=new LineEdit { Name="goods-sign-name", MaxLength=GroupMark.NameLimit,
            CustomMinimumSize=new Vector2(0,44),PlaceholderText=T("Printed name","Название для печати") };
        form.AddChild(name);
        var colours=Columns(form);
        OptionButton Dye(string id,string label, DesignColour initial)
        {
            var input=StudyOptions(colours,"goods-sign-"+id,label,
                Enum.GetValues<DesignColour>().Select(c=>label+" · "+WorkshopColour(c)).ToArray());
            input.Select((int)initial);
            return input;
        }
        var field=Dye("field",T("Ground","Фон"),DesignColour.White);
        var ink=Dye("ink",T("Ink","Краска"),DesignColour.Red);
        var poll=OverviewLabel(form,"",19,Ink);
        var sourceInfo=OverviewLabel(form,"",18,Burgundy);
        poll.Name="goods-sign-count";
        var explanation=OverviewLabel(form,"",18,MutedInk);
        var declaration=new CheckButton { Name="goods-sign-rights", Text=T("We created this original","Это наша собственная работа"),
            CustomMinimumSize=new Vector2(0,44) };
        form.AddChild(declaration);
        var vote=AddButton(form,T("Hold vote","Провести голосование"),()=> {});
        vote.Name="goods-sign-vote";
        vote.CustomMinimumSize=new Vector2(0,46);
        StylePrimaryAdvance(vote);
        GroupMark proposal=null;
        void Sketch()
        {
            declaration.SetPressedNoSignal(false);
            vote.Disabled=true;
            var drawing=sources[source.Selected];
            var cut=drawing.Latest;
            var credit=drawing.DesignerId is { } id ? CharacterName(id) : OrganizationName(group.Id);
            sourceInfo.Text=T("Original by ","Автор оригинала · ")+credit+"   /   "+MatchDate(cut.SavedOn);
            var paper=(DesignColour)field.Selected;
            var colour=(DesignColour)ink.Selected;
            var label=name.Text.Trim();
            bool club=scope.ButtonPressed;
            var home=club ? _world.ClubSource(group.Id,_world.CurrentDate) : null;
            explanation.Text=club ? T("Fans vote for a separate club print. The official badge and earlier stock stay unchanged.",
                "Голосование за клубную серию для болельщиков. Официальный герб и прежние тиражи сохранятся.") :
                T("Local group mark. Apply it only to the proofs you choose.","Знак группы для этой кампании. Выберите макеты для него сами.");
            if(home!=null)
            {
                var occasion=_world.Fixtures.Single(f=>f.Id==home.Home);
                sourceInfo.Text+="\n"+MatchDate(occasion.Date)+" · "+GroundName(occasion);
            }
            proposal=_simulator.ProposeMark(group.Id,drawing.Id,cut.Number,label,paper,colour,club);
            declaration.Disabled=proposal==null;
            poll.AddThemeColorOverride("font_color",Ink);
            sample.AccessibilityName=T("Sample postcard","Пробная открытка")+" · "+drawing.Name;
            var print=proposal ?? _world.GroupMarks.LastOrDefault(m=>m.Owner==group.Id && (m.ClubPrint!=null)==club && m.Edition==cut.HistoryId &&
                m.Field==paper && m.Ink==colour && string.Equals(label,m.Name,StringComparison.OrdinalIgnoreCase));
            impression=print;
            card=new GoodsProof(drawing.Id,cut.Number,GoodsKind.Card,false,paper,colour,
                label.Length==0 ? drawing.Name : label,drawing.DesignerId ?? group.Members.First(m=>WorldState.IsCurrentMember(m.Value)).Key);
            sample.QueueRedraw();
            if (proposal==null)
            {
                poll.Text=club && home==null ? T("Attend a home match with the group in the last year first.","Группе нужно посетить домашний матч за последние 365 дней.") :
                    !_world.SeparatePrint(group.Id,drawing.Id,cut,label,club) ?
                        T("Use a separate drawing and name for each mark.","Для каждого знака нужны отдельный рисунок и своё название.") :
                    print!=null ? T("Already put to a vote. Change the name, inks or edition.","По этому знаку уже голосовали. Измените надпись, цвета или версию.") :
                    paper==colour ? T("Choose different colours.","Выберите разные цвета.") :
                    T("Choose a printed name distinct from the club name.","Введите название, отличное от названия клуба.");
                return;
            }
            poll.AddThemeColorOverride("font_color",TerraceDesign.StatusInk(proposal.Accepted ?
                TerraceDesign.Signal.Pending : TerraceDesign.Signal.Warning,true));
            var backing=proposal.Support;
            var required=proposal.Required;
            var people=proposal.Votes.Count;
            poll.Text=T($"Voters {people}   /   Support {backing}   /   Required {required}",
                $"Участников {people}   /   За {backing}   /   Нужно {required}");
            if (!GroupMark.Contrasts(paper,colour))
                poll.Text+=T("\nThe mark needs a light and a dark ink.","\nДля контраста нужны светлая и тёмная краски.");
            else if (proposal.Votes.Any(v=>!v.Backs))
                poll.Text+=T("\nSome members want to keep the name or colours.","\nЧасть группы хочет сохранить прежнее имя или цвета.");
        }
        foreach (var picker in new[]{source,field,ink}) picker.ItemSelected+=_=>Sketch();
        name.TextChanged+=_=>Sketch();
        scope.Toggled+=_=>{ Active(); Sketch(); };
        declaration.Toggled+=ok=>vote.Disabled=!ok || proposal==null;
        vote.Pressed+=()=>
        {
            if (proposal==null || !declaration.ButtonPressed) return;
            try
            {
                _simulator.DecideMark(proposal,true);
                changed();
                Active();
                Sketch();
                (apply.Visible ? apply : close).GrabFocus();
            }
            catch (InvalidOperationException)
            {
                Sketch();
                poll.Text=T("Terms changed. Review the mark again.","Условия изменились. Проверьте знак ещё раз.");
            }
        };
        Sketch();
        name.GrabFocus();
    }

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
        var identity = Key(top,"identity",T("Group mark","Знак группы"));
        EventId? signature=null;
        Action closeIdentity=null;
        var projects = Key(top,"projects",T("Drafts","Черновики"));
        var create = Key(top,"create",T("New run","Новый тираж"));
        var limited=new CheckButton {Name="goods-limited",Text=T("Limited run","Без допечатки"),
            TooltipText=T("Only one run of this product and drawing revision, even if stopped.",
                "Один тираж изделия с этой версией рисунка, даже при отмене.")};
        limited.AddThemeFontSizeOverride("font_size",19);
        top.AddChild(limited);
        var reprint=Key(top,"reprint",T("Reorder","Допечатать"));
        var stall=Key(top,"stall",T("Local shop","Лавка"));
        Action leaveShop=null;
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
        var compare = new Button { Name="goods-blank", ToggleMode=true, Visible=false,
            MouseDefaultCursorShape=CursorShape.PointingHand, FocusMode=FocusModeEnum.All,
            TooltipText=T("Only size and cut enter this sample. Your lettering and mark stay in the campaign.",
                "Образец учитывает только вид и размер изделия. Надпись и знак остаются в кампании.") };
        compare.AddThemeFontSizeOverride("font_size",17);
        mount.AddChild(compare);
        compare.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        compare.OffsetLeft=-203;
        compare.OffsetRight=-4;
        compare.OffsetTop=3;
        compare.OffsetBottom=38;
        void SetPlate(bool neutral)
        {
            compare.Text = neutral ? T("Back to my proof","Вернуть макет") : T("Plain sample","Чистый образец");
            mount.SetMeta("blank",neutral);
            mount.QueueRedraw();
        }
        compare.Toggled+=SetPlate;
        mount.Draw += () =>
        {
            if (compare.ButtonPressed && image!=null) DrawCataloguePlate(mount,GoodsBlank.From(image));
            else PaintGoods(mount,image,rate,tribute);
        };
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
        // These are links to posted documents. Payment and cancellation use the
        // review controls below the rule and must not look like repeat actions.
        var links = new HFlowContainer { Name = "goods-records" };
        links.AddThemeConstantOverride("h_separation", 8);
        links.AddThemeConstantOverride("v_separation", 5);
        shelf.AddChild(links);
        var origin = Key(links,"origin",T("Source","Источник"));
        var receipt = Key(links,"receipt",T("Receipt","Чек"));
        var delay = Key(links,"delay",T("Postponement","Перенос"));
        var refund = Key(links,"refund",T("Refund slip","Чек возврата"));
        refund.TooltipText = T("View the recorded refund. No funds will move.",
            "Открыть чек уже проведённого возврата. Остаток не изменится.");
        var transfer = Key(links,"transfer",T("Sale","Продажа"));
        Rule(paper,RuleInk,1);
        var details = OverviewLabel(paper,"",19,Ink);
        details.Name = "goods-details";
        var summary = BoldLabel(paper,"",21,Burgundy);
        summary.Name = "goods-status";
        var settle=Key(paper,"settle",T("Review balance","Проверить доплату"));
        var balanceReceipt=Key(shelf,"balance",T("View final payment receipt","Открыть чек доплаты"));
        balanceReceipt.TooltipText = T("Show the payment already made to the printer.",
            "Посмотреть доплату, которую типография уже получила.");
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
        MemberOrder prepay=null;
        MemberReservation release=null;
        GoodsStopQuote checkedStop = null;
        bool drafting = selected == null && !personal && versions.Count != 0 && makers.Count != 0 && (jobs.Count == 0 || !jobs[0].Open);
        bool reviewing = false;
        void Draw(bool locked)
        {
            reviewing = locked;
            var status=TerraceDesign.Signal.Pending;
            checkedStop = null;
            compare.SetPressedNoSignal(false);
            compare.Visible=false;
            SetPlate(false);
            if (!locked) settling=false;
            settle.Visible=deposit.Visible=balanceReceipt.Visible=delay.Visible=false;
            if (details.HasMeta("delay_date")) details.RemoveMeta("delay_date");
            deposit.Disabled=locked;
            create.Visible = !personal && !drafting && versions.Count > 0 && makers.Count > 0 && !locked;
            identity.Visible = drafting && !locked;
            prepay=null;
            release=null;
            limited.Visible=drafting;
            limited.Disabled=locked;
            reprint.Visible=!personal && !drafting && !locked && jobs.Count>0 && !jobs[0].Open &&
                !Job().Limited && versions.Any(pair=>pair.Design.Id==Job().Proof.Design &&
                    pair.Revision.Number==Job().Proof.Revision) && makers.Contains(Job().Proof.Maker);
            stall.Visible=!personal && !drafting && !locked && jobs.Count>0 && !Job().Open &&
                Job().Received>=2 && (Job().Stall!=null || _simulator.IsPlayerControlled(Job().Owner));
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
                if (limited.ButtonPressed)
                    head.Text=T("ONE RUN   /   NO REPRINTS","ОДИН ТИРАЖ   /   БЕЗ ДОПЕЧАТКИ");
                var (drawing, revision) = versions[artwork.Selected];
                var type = (GoodsKind)kind.Selected;
                large.SetItemText(0,type==GoodsKind.Shirt ? "M" : T("Standard","Стандарт"));
                large.SetItemText(1,type==GoodsKind.Shirt ? "XL" : T("Large","Большой"));
                for (int i=0;i<quantities.Length;i++)
                    quantity.SetItemDisabled(i,!GoodsProof.FitsRun(type,quantities[i]));
                if (!GoodsProof.FitsRun(type,quantities[quantity.Selected]))
                    quantity.Select(type==GoodsKind.Shirt ? 2 : 1);
                fixture.Visible = type == GoodsKind.Card && matches.Count != 0;
                issue.Visible = type == GoodsKind.Cover && issues.Count != 0;
                image = new(drawing.Id,revision.Number,type,large.Selected == 1,(DesignColour)field.Selected,
                    (DesignColour)band.Selected,title.Text.Trim(),makers[maker.Selected],
                    fixture.Visible && fixture.Selected > 0 ? matches[fixture.Selected - 1].Id : null,
                    issue.Visible ? issues[issue.Selected].Id : null) { Imprint=signature };
                rate = GoodsRate.Pilot(image);
                int count = quantities[quantity.Selected];
                if (baseline == null) { baseline = image; originalQuantity = count; }
                var shown=_simulator.TributeFor(group.Id,image);
                commemorate.Visible=shown!=null;
                if (shown==null) commemorate.SetPressedNoSignal(false);
                var mark=commemorate.ButtonPressed;
                var offer = _simulator.QuoteGoods(group.Id,image,count,tribute:mark,limited:limited.ButtonPressed);
                if (offer.Rate!=null && _simulator.QuoteGoods(group.Id,image,count,finish:true,tribute:mark,limited:limited.ButtonPressed) is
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
                        offer=_simulator.QuoteGoods(group.Id,image,count,finish.ButtonPressed,true,mark,limited.ButtonPressed);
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
                if (offer.Limit!=GoodsLimit.None) status=TerraceDesign.Signal.Error;
                else if (offer.Deposit!=null) status=TerraceDesign.Signal.Warning;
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
                if (job.Limited) head.Text=T($"LIMITED RUN   /   {job.Quantity} COPIES",$"БЕЗ ДОПЕЧАТКИ   /   {job.Quantity} ШТ.");
                items.Text = GoodsItems(job,personal);
                origin.Visible = image.Issue != null || image.Fixture != null;
                origin.Text = image.Issue != null ? T("Issue","Фанзин") : T("Match","Матч");
                receipt.Visible = !personal;
                refund.Visible = job.Stop != null;
                transfer.Visible = job.Sale != null || job.Thanks!=null && !personal;
                transfer.Text=job.Thanks==null ? T("Sale","Продажа") : T("Volunteer gift","Подарок");
                if (personal)
                {
                    var quote = _simulator.QuoteCounter(job.Id);
                    checkedSale = locked ? quote : null;
                    review.Visible = quote != null && !locked;
                    review.Text = T("Review purchase","Проверить покупку");
                    review.Disabled = quote?.CashAfter < 0;
                    if (review.Disabled) status=TerraceDesign.Signal.Error;
                    else if (quote==null) status=TerraceDesign.Signal.Success;
                    if (job.Received==0 && _simulator.QuoteMemberOrder(job.Id) is { } preorder)
                    {
                        prepay=locked?preorder:null;
                        review.Visible=!locked;
                        review.Disabled=preorder.CashAfter<0;
                        status=review.Disabled?TerraceDesign.Signal.Error:TerraceDesign.Signal.Pending;
                        review.Text=T("Check preorder","Проверить предзаказ");
                        details.Text=preorder.NeedsBalance
                            ? T("The group still owes the printer. Your copy is refundable until delivery. If printing lapses the money returns automatically.",
                                "Группе предстоит доплата. До выдачи можно вернуть деньги. При срыве печати возврат автоматический.")
                            : T($"First copy due {MatchDate(preorder.Earliest)}. Cancel for a full refund before delivery.",
                                $"Первый экземпляр к {MatchDate(preorder.Earliest)}. До выдачи деньги можно вернуть полностью.");
                        summary.Text=review.Disabled?T("Insufficient savings","Не хватает личных средств"):
                            T($"Pay {Money(preorder.Price)} · left {Money(preorder.CashAfter)}",
                                $"К оплате {Money(preorder.Price)} · останется {Money(preorder.CashAfter)}");
                        confirm.Text=T("Pay for first copy","Оплатить предзаказ");
                    }
                    else if (job.Received==0 && job.Reservation is {Refund:null} pending)
                    {
                        release=locked?pending:null;
                        review.Visible=!locked;
                        review.Text=T("Cancel preorder","Отменить предзаказ");
                        details.Text=T("The first copy goes into your collection when delivered. No second charge.",
                            "Первый экземпляр попадёт в коллекцию при выдаче. Повторной оплаты нет.");
                        summary.Text=T($"Prepaid · {Money(pending.Price)}",$"Внесено · {Money(pending.Price)}");
                        status=TerraceDesign.Signal.Pending;
                        if (locked)
                            details.Text=T("You will give up the first copy. You can buy at the counter after delivery if still eligible.",
                                "Вы откажетесь от первого экземпляра. Участники смогут купить его после выдачи.");
                        confirm.Text=T($"Return {Money(pending.Price)}",$"Вернуть {Money(pending.Price)}");
                    }
                    else if (quote != null)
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
                        if (job.Sale==null && job.Reservation is {Refund:{ } returned} cancelled)
                        {
                            details.Text=T($"Refunded {Money(cancelled.Price)} on {MatchDate(returned.On)}.",
                                $"Возвращено {Money(cancelled.Price)} · {MatchDate(returned.On)}.");
                            summary.Text=T("Preorder cancelled","Предзаказ отменён");
                        }
                        else if (job.Proof.Kind == GoodsKind.Scarf && job.Transfer() is { } sold &&
                            _world.Career is { } buyer && buyer.CharacterId==sold.Holder)
                        {
                            int left=ScarfTrip.Condition(buyer,sold.Item);
                            int count=buyer.Trips.Count(t=>t.Scarf is { End.Result:ScarfResult.Worn } cloth && cloth.Item==sold.Item);
                            details.Text=T($"Condition {left}/100 · worn to {count} matches · r{job.Proof.Revision}",
                                $"Состояние {left}/100 · матчей с шарфом {count} · версия {job.Proof.Revision}");
                        }
                        else if (job.Thanks!=null)
                            details.Text=T("From the group’s own stock. No charge.","Из тиража группы. Передано без оплаты.");
                        else details.Text = T("Original condition. The print and your receipt stay in this collection.",
                            "Состояние при выдаче. Вещь и чек останутся в личной коллекции.");
                        if (job.Transfer()!=null) summary.Text = T("In your collection","В вашей коллекции");
                    }
                }
                else
                {
                    balanceReceipt.Visible=!locked && job.Deposit?.Paid!=null;
                    var stopping = job.Returnable;
                    if (locked && !settling) checkedStop = job.StopQuote;
                    review.Visible = !locked && job.Open;
                    status=job.Stop!=null || job.Open && (job.Outstanding>0 || job.Delay!=null)
                        ? TerraceDesign.Signal.Warning : job.Open ? TerraceDesign.Signal.Pending : TerraceDesign.Signal.Success;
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
            summary.AddThemeColorOverride("font_color",TerraceDesign.StatusInk(status,true));
            summary.SetMeta("meaning",status.ToString().ToLowerInvariant());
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
            if (image.Imprint is { } stamp && _world.GroupMarks.LastOrDefault(m=>m.Record==stamp) is { } markOnItem)
                source.Text+="\n"+MarkCaption(markOnItem);
            var saved = drafting ? active : Job().Template is { } ticket ?
                _world.WorkshopProjects.FirstOrDefault(e => e.Ticket == ticket) : null;
            if (saved != null)
                source.Text += "\n" + (drafting && (image != saved.Proof || quantities[quantity.Selected] != saved.Quantity)
                    ? T("One-off order · unsaved changes","Разовый заказ · есть несохранённые правки")
                    : T("Proof · ","Макет · ")+saved.Name+$"   /   r{saved.Number}");
            compare.Visible=drafting && !locked;
            mount.SetMeta("source",original.Id.Value.ToString("N"));
            mount.SetMeta("revision",image.Revision);
            mount.SetMeta("kind",image.Kind.ToString());
            mount.SetMeta("mm",new Vector2I(rate.WidthMm,rate.HeightMm));
            mount.QueueRedraw();
        }
        void LoadTemplate(WorkshopEntry draft) => SetProof(draft.Proof,draft.Quantity,draft);
        void SetProof(GoodsProof p,int count,WorkshopEntry draft)
        {
            limited.SetPressedNoSignal(false);
            commemorate.SetPressedNoSignal(false);
            signature=p.Imprint;
            artwork.Select(versions.FindIndex(v => v.Design.Id == p.Design && v.Revision.Number == p.Revision));
            kind.Select((int)p.Kind);
            large.Select(p.Large ? 1 : 0);
            quantity.Select(Array.IndexOf(quantities,count));
            field.Select((int)p.Field);
            band.Select((int)p.Band);
            title.Text = p.Caption;
            fixture.Select(matches.FindIndex(f => f.Id == p.Fixture)+1);
            if (issues.Count > 0) issue.Select(Math.Max(0,issues.FindIndex(i => i.Id == p.Issue)));
            maker.Select(Math.Max(0,makers.IndexOf(p.Maker)));
            active = draft;
            baseline = p;
            originalQuantity = count;
        }
        identity.Pressed += () =>
        {
            top.Visible=deck.Visible=false;
            var panel=ColumnBody(page);
            panel.Name="goods-sign-desk";
            panel.SizeFlagsVertical=SizeFlags.ExpandFill;
            void Leave()
            {
                closeIdentity=null;
                page.RemoveChild(panel);
                panel.QueueFree();
                top.Visible=deck.Visible=true;
                identity.GrabFocus();
            }
            closeIdentity=Leave;
            BuildGroupMarkEditor(panel,group,()=>changed=true,Leave,mark=>
            {
                var place=versions.FindIndex(v=>v.Design.Id==mark.Design && v.Revision.Number==mark.Revision);
                if (place<0) return;
                artwork.Select(place);
                title.Text=mark.Name;
                field.Select((int)mark.Field);
                band.Select((int)mark.Ink);
                signature=mark.Record;
                active=null;
                baseline=null;
                commemorate.SetPressedNoSignal(false);
                agree.SetPressedNoSignal(false);
                Leave();
                Draw(false);
                kind.GrabFocus();
            });
        };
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
        stall.Pressed+=()=>
        {
            var job=Job();
            var pane=Panel(deck,PaperStyle(Sheet,RuleInk,22,18),1);
            var frame=pane.GetParent<PanelContainer>();
            var original=paper.GetParent<PanelContainer>();
            original.Hide();
            stall.Hide();
            reprint.Hide();
            create.Hide();
            heading.Text=T("DISTRIBUTION","ПЕРЕДАЧА В ЛАВКУ");
            void Leave()
            {
                if (leaveShop==null) return;
                leaveShop=null;
                frame.Hide();
                deck.RemoveChild(frame);
                frame.QueueFree();
                original.Show();
                heading.Text=T("CLUB GOODS","АТРИБУТИКА ГРУППЫ");
                Reindex(job.Id);
                Draw(false);
                stall.GrabFocus();
            }
            leaveShop=Leave;
            FillStall(pane,job,()=>{ changed=true; Leave(); },Leave,Archive);
        };
        receipt.Pressed += () => Archive(Job().Receipt);
        balanceReceipt.Pressed += () => Archive(Job().Deposit.Paid.Record);
        settle.Pressed += () => { settling=true; Draw(true); back.GrabFocus(); };
        delay.Pressed += () => Archive(Job().Delay.Record);
        refund.Pressed += () => Archive(Job().Stop.Record);
        transfer.Pressed += () => Archive(Job().Transfer().Value.Record);
        artwork.ItemSelected += _ =>
        {
            var choice = versions[artwork.Selected];
            title.Text = choice.Design.Name;
            field.Select((int)DesignColour.Black);
            band.Select((int)GoodsStripe(choice.Revision));
        };
        foreach (var picker in new[]{artwork,field,band})
            picker.ItemSelected += _ => signature=null;
        foreach (var picker in new[]{artwork,kind,fixture})
            picker.ItemSelected += _ => commemorate.SetPressedNoSignal(false);
        commemorate.Toggled += _ => { agree.SetPressedNoSignal(false); Draw(false); };
        foreach (var picker in new[]{artwork,kind,large,quantity,field,band,fixture,issue,maker})
            picker.ItemSelected += _ => { agree.SetPressedNoSignal(false); Draw(false); };
        title.TextChanged += _ => { signature=null; agree.SetPressedNoSignal(false); Draw(false); };
        deposit.Toggled += _ => { agree.SetPressedNoSignal(false); Draw(false); };
        finish.Toggled += _ => { agree.SetPressedNoSignal(false); Draw(false); };
        agree.Toggled += _ => Draw(false);
        limited.Toggled+=_=>{ agree.SetPressedNoSignal(false); Draw(false); };
        reprint.Pressed+=()=>
        {
            var previous=Job();
            drafting=true;
            SetProof(previous.Proof,previous.Quantity,null);
            agree.SetPressedNoSignal(false);
            finish.SetPressedNoSignal(false);
            deposit.SetPressedNoSignal(false);
            commemorate.SetPressedNoSignal(previous.Tribute!=null);
            Draw(false);
            quantity.GrabFocus();
        };
        index.ItemSelected += _ => Draw(false);
        create.Pressed += () => { limited.SetPressedNoSignal(false); commemorate.SetPressedNoSignal(false); deposit.SetPressedNoSignal(false); finish.SetPressedNoSignal(false); drafting = true; agree.SetPressedNoSignal(false); Draw(false); artwork.GrabFocus(); };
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
                else if (personal && prepay!=null) { _simulator.ReserveMemberCopy(prepay); id=prepay.Run; }
                else if (personal && release!=null) { id=Job().Id; _simulator.CancelMemberCopy(id,release); }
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
                summary.AddThemeColorOverride("font_color",TerraceDesign.StatusInk(TerraceDesign.Signal.Error,true));
                summary.SetMeta("meaning","error");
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
            if (closeIdentity != null) { closeIdentity(); return; }
            if (leaveShop!=null) { leaveShop(); return; }
            if (closeProjects != null) { closeProjects(); return; }
            if (reviewing) BackToTerms();
            else Close();
        };
        Draw(false);
        window.PopupCentered(new Vector2I(1500,838));
        close.GrabFocus();
    }
}
