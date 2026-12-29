using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private enum CatalogueKind { Everything, Tickets, Event, KnownHome, Package, Sound, Worn, Unassessed, Headquarters, Exhibition, Shelved }
    private LineEdit _museumQuery;
    private OptionButton _museumCriterion;
    private VBoxContainer _museumCase;
    private string _museumTerm = "";
    private CatalogueKind _museumKind;

    private void BuildCollectionSearch(VBoxContainer register)
    {
        var tools = Columns(register,5);
        _museumQuery = new LineEdit
        {
            Name = "museum-query",MaxLength = 100,ClearButtonEnabled = true,Text = _museumTerm,
            PlaceholderText = BiographyText("Title, maker or #","Название, автор или №"),
            TooltipText = BiographyText("Title, number, maker, date, venue or opponent. Gift donors stay private.",
                "Название, номер, автор, дата, место или соперник. Имена дарителей скрыты."),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        tools.AddChild(_museumQuery);
        _museumQuery.TextChanged += term => { _museumTerm = term; RefreshMuseum(); };
        _museumCriterion = new OptionButton { Name = "museum-criterion",FitToLongestItem = false,ClipText = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        tools.AddChild(_museumCriterion);
        foreach (var label in new[] {
            BiographyText("Any record","Все записи"), BiographyText("Gift tickets","Билеты в дар"),
            BiographyText("Event souvenirs","С мероприятий"), BiographyText("Home orders","Домашние билеты"),
            BiographyText("Issuer uncertain","Эмитент неизвестен"), BiographyText("Condition 80+","Сохранность 80+"),
            BiographyText("Condition <80","Сохранность <80"), BiographyText("Unassessed","Без оценки"),
            BiographyText("HQ case","В штабе"), BiographyText("On exhibition","На выставке"),
            BiographyText("Stored souvenirs","В хранилище") })
            _museumCriterion.AddItem(label);
        _museumCriterion.Select((int)_museumKind);
        _museumCriterion.ItemSelected += index => { _museumKind = (CatalogueKind)index; RefreshMuseum(); };
    }

    private void ClearMuseumSearch()
    {
        _museumTerm = "";
        _museumKind = CatalogueKind.Everything;
        if (IsInstanceValid(_museumQuery)) _museumQuery.Text = "";
        if (IsInstanceValid(_museumCriterion)) _museumCriterion.Select(0);
    }

    private void FilterMuseum(OrganizationId owner, List<MuseumEntry> shown, int total)
    {
        _museumQuery.GetParent<Control>().Visible = total > 0;
        var query = _museumTerm.Trim().TrimStart('#','№').Trim();
        if (query == "" && _museumKind == CatalogueKind.Everything) return;
        var installed = _simulator.CurrentHeadquartersCase(owner)?.Item;
        var exhibits = _simulator.MuseumExhibitionsOf(owner).Where(e => e.ClosedOn == null)
            .SelectMany(e => e.ArtifactIds).ToHashSet();
        bool Match(MuseumEntry entry)
        {
            int? condition = entry.Banner?.Condition ?? entry.Gift?.Condition(_world.CurrentDate);
            bool category = _museumKind switch
            {
                CatalogueKind.Tickets => entry.Gift != null,
                CatalogueKind.Event => entry.Souvenir != null,
                CatalogueKind.KnownHome => entry.Gift is { Away: false },
                CatalogueKind.Package => entry.Gift is { Away: true },
                CatalogueKind.Sound => condition >= 80,
                CatalogueKind.Worn => condition < 80,
                CatalogueKind.Unassessed => !condition.HasValue,
                CatalogueKind.Headquarters => entry.Id == installed,
                CatalogueKind.Exhibition => exhibits.Contains(entry.Id),
                CatalogueKind.Shelved => !entry.IsBanner && entry.Id != installed && !exhibits.Contains(entry.Id),
                _ => true
            };
            if (!category || query.Length == 0) return category;
            bool Has(string value) => value?.Contains(query,StringComparison.OrdinalIgnoreCase) == true;
            if (Has(entry.Id.ToString("N")) || Has(entry.Id.ToString()) || Has(entry.Name) ||
                Has(entry.AccessionedOn.ToString("yyyy-MM-dd")) || Has(MatchDate(entry.AccessionedOn)) ||
                Has(entry.Banner?.Slogan) || Has(entry.Souvenir?.Name) || Has(entry.Source?.Name) ||
                Has(entry.Source?.Venue) || Has(entry.Source?.Locality)) return true;
            if (entry.Banner is { } cloth)
            {
                if (Has(CharacterName(cloth.CreatorId))) return true;
                if (cloth.Cut is { } cut && _world.Banners.FirstOrDefault(b=>b.OwnerId==owner &&
                    b.Cut is { Revision:1, Parent:null } edition && edition.Design==cut.Design) is { } original &&
                    Has(CharacterName(original.CreatorId))) return true;
                return cloth.Appearances.Any(a=>Has(a.City) || Has(a.Ground) || Has(AtlasCityLabel(a.City)) ||
                    Has(a.Date.ToString("yyyy-MM-dd")) || Has(MatchDate(a.Date)) ||
                    _world.Fixtures.Find(f=>f.Id==a.FixtureId) is { } fixture && Has(FixtureLabel(fixture)));
            }
            if (entry.Gift is not { } ticket) return false;
            var game = _world.Fixtures.Single(f => f.Id == ticket.Fixture);
            var (ground,city) = _world.VenueOf(game);
            return Has(FixtureLabel(game)) || Has(ground) || Has(city) || Has(AtlasCityLabel(city)) ||
                Has(game.Date.ToString("yyyy-MM-dd"));
        }
        shown.RemoveAll(e => !Match(e));
        _museumCount.Text = BiographyText($"Found   {shown.Count} / {total}",$"Найдено   {shown.Count} / {total}");
    }

    private void OpenCaseObject(OrganizationId owner, Guid id)
    {
        if (!_simulator.IsPlayerControlled(owner) || MuseumEntries(owner).All(e => e.Id != id)) return;
        ClearMuseumSearch();
        _museumOwner = owner;
        _accessionYear = 0;
        _museumShelf = MuseumShelf.All;
        _museumSelection = id;
        ShowWorkspace(Workspace.Museum);
        RefreshMuseum();
        FocusIntakeTarget(_museumTitle);
    }

    private VBoxContainer _holdingRows;
    private Button _holdingSwitch;

    private string CollectionLabel(CollectionType type)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        return type switch
        {
            CollectionType.Ticket=>T("Ticket","Билет"),
            CollectionType.Shirt=>T("Shirt","Футболка"),
            CollectionType.Photograph=>T("Photograph","Фотография"),
            CollectionType.Fanzine=>T("Fanzine issue","Выпуск фанзина"),
            CollectionType.Banner=>T("Banner","Баннер"),
            CollectionType.Flag=>T("Hand flag","Флаг"),
            CollectionType.Programme=>T("Programme","Программка"),
            CollectionType.Badge=>T("Badge","Значок"),
            CollectionType.Keepsake=>T("Memento","Памятная вещь"),
            CollectionType.Patch=>GoodsTitle(GoodsKind.Patch),
            CollectionType.Scarf=>GoodsTitle(GoodsKind.Scarf),
            CollectionType.Postcard=>GoodsTitle(GoodsKind.Card),
            CollectionType.Jacket=>GoodsTitle(GoodsKind.Cover),
            CollectionType.Poster=>GoodsTitle(GoodsKind.Poster),
            CollectionType.PrintedShirt=>GoodsTitle(GoodsKind.Shirt),
            CollectionType.Sticker=>GoodsTitle(GoodsKind.Sticker),
            CollectionType.PinBadge=>GoodsTitle(GoodsKind.PinBadge),
            _=>throw new ArgumentOutOfRangeException(nameof(type))
        };
    }

    private void CollectionBrowser(VBoxContainer parent,bool personal)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var key=personal ? "personal-holdings" : "group-holdings";
        var tab=new Button { Name=key,ToggleMode=true,
            Text=personal ? T("My collection","Моя коллекция") : T("Objects and print stock","Предметы и тиражи") };
        parent.AddChild(tab);
        var pane=new VBoxContainer { Name=key+"-pane", Visible=false };
        parent.AddChild(pane);
        if (!personal) { _holdingRows=pane; _holdingSwitch=tab; }
        tab.Toggled+=opened=>
        {
            ClearChildren(pane);
            pane.Visible=opened;
            if (!opened) return;
            var id=_world.SelectedOrganizationId;
            var person=_world.Career?.CharacterId;
            IReadOnlyList<CollectionEntry> Index()
            {
                if (personal) return _world.Career is {IsPersonalMode:true} career && career.CharacterId==person
                    ? _simulator.PrivateCollection() : Array.Empty<CollectionEntry>();
                return id is { } group && group==_world.SelectedOrganizationId
                    ? _simulator.GroupCollection(group) : Array.Empty<CollectionEntry>();
            }
            var entries=Index();
            pane.SetMeta("count",entries.Count);
            var paper=DocumentSurface(pane,"receipt",Newsprint);
            if (entries.Count==0)
            {
                OverviewLabel(paper,T("No items held.","Предметов пока нет."),17,Ink);
                return;
            }
            var types=new OptionButton { Name=key+"-type", FitToLongestItem=false, ClipText=true };
            paper.AddChild(types);
            types.AddItem(T("All entries","Все записи")+"   ·   "+entries.Count);
            var groupings=entries.GroupBy(e=>e.Kind).OrderBy(g=>g.Key).ToArray();
            foreach(var set in groupings) types.AddItem(CollectionLabel(set.Key)+"   ·   "+set.Count());
            var items=new ItemList { Name=key+"-items", CustomMinimumSize=new Vector2(0,156),
                SelectMode=ItemList.SelectModeEnum.Single };
            paper.AddChild(items);
            var detail=OverviewLabel(paper,"",17,Ink);
            detail.Name=key+"-detail";
            Button open=null;
            IReadOnlyList<CollectionEntry> shown=entries;
            void Reveal()
            {
                if (items.GetSelectedItems() is not [var index] || index>=shown.Count) return;
                var entry=shown[index];
                if (!Index().Contains(entry))
                {
                    tab.ButtonPressed=false;
                    return;
                }
                if (entry.Run is { } job) { OpenGoods(open,personal,job); return; }
                if (!personal && id is { } owner)
                {
                    if (entry.Kind==CollectionType.Fanzine) OpenPrintedFanzine(new(entry.Serial));
                    else OpenCaseObject(owner,entry.Serial);
                }
                else if (entry.Kind==CollectionType.Programme) OpenProgrammeFair(entry.Serial);
                else if (entry.Kind==CollectionType.Photograph && entry.Game is { } game)
                {
                    SelectReporter(_world.Career);
                    _pressFixture=game;
                    ReadPaper(_journalDesk,"reporting");
                }
                else if (entry.Kind==CollectionType.Shirt && entry.Claim is { } claim && entry.Ticket is { } stub)
                {
                    _shirtClaim=claim;
                    _ticketChoice=stub;
                    ReadPaper(_journalDesk,"shirt-counter");
                }
                else if (entry.Kind==CollectionType.Ticket)
                {
                    _ticketChoice=entry.Serial;
                    ReadPaper(_journalDesk,"ticket-box");
                }
            }
            open=RoomLink(paper,T("Inspect","Открыть предмет"),Reveal);
            open.Name=key+"-open";
            void Describe(int selected)
            {
                var item=shown[selected];
                detail.Text=(item.Title??CollectionLabel(item.Kind))+"   /   № "+item.Serial.ToString("N")[..10].ToUpperInvariant();
                detail.SetMeta("serial",item.Serial.ToString("D"));
                detail.SetMeta("kind",item.Kind.ToString());
            }
            void Populate(int selected)
            {
                shown=selected==0 ? entries : groupings[selected-1].ToArray();
                items.Clear();
                foreach (var item in shown)
                    items.AddItem(MatchDate(item.Acquired)+"   /   "+CollectionLabel(item.Kind)+"   ·   "+item.Serial.ToString("N")[..8].ToUpperInvariant());
                items.Select(0);
                Describe(0);
            }
            types.ItemSelected+=index=>Populate((int)index);
            items.ItemSelected+=index=>Describe((int)index);
            items.ItemActivated+=_=>Reveal();
            Populate(0);
            types.GrabFocus();
        };
    }

    private void ShowCaseTrail(MuseumEntry entry)
    {
        if (entry.Gift == null && entry.Souvenir == null) return;
        var owner=GetSelectedOrganization().Id;
        var trail=_simulator.MuseumMovement(owner,entry.Id);
        if (trail.Count<2) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        string Caption(CollectionMove move)=>move switch
        {
            CollectionMove.Received => T("Entered the collection","Принято в музей"),
            CollectionMove.Headquarters => T("Placed in the HQ case","Выставлено в штабе"),
            CollectionMove.Removed => T("Returned to storage","Возвращено в хранилище"),
            CollectionMove.LeaseReturned => T("Room given up · returned to storage","Аренду завершили · возврат в музей"),
            CollectionMove.RentLost => T("Rent overdue · returned to storage","Долг за аренду · возврат в музей"),
            CollectionMove.Dissolved => T("Group closed · case emptied","Группа распущена · витрина снята"),
            CollectionMove.Exhibition => T("Moved to the exhibition","Передано на выставку"),
            CollectionMove.ShowClosed => T("Exhibition closed","Выставка закрылась"),
            _ => throw new ArgumentOutOfRangeException(nameof(move))
        };
        var head=Columns(_museumBody,8);
        var heading=BoldLabel(head,T("Object history","История предмета"),18,Burgundy);
        heading.Name="museum-itinerary";
        heading.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        heading.SetMeta("count",trail.Count);
        heading.SetMeta("object_id",entry.Id.ToString("N"));
        const int pageSize=4;
        int offset=0;
        var rows=ColumnBody(_museumBody);
        Button earlier=null, later=null;
        earlier=RoomLink(head,T("Earlier","Раньше"),()=>{offset+=pageSize; DrawPage();},arrow:false);
        later=RoomLink(head,T("Later","Позже"),()=>{offset-=pageSize; DrawPage();},arrow:false);
        earlier.Name="museum-move-earlier";
        later.Name="museum-move-later";
        earlier.Visible=later.Visible=trail.Count>pageSize;
        void DrawPage()
        {
            earlier.Disabled=offset+pageSize>=trail.Count;
            later.Disabled=offset==0;
            ClearChildren(rows);
            for (int i=0;i<pageSize && offset+i<trail.Count;i++)
            {
                var move=trail[trail.Count-1-offset-i];
                var link=SeasonLink(rows,MatchDate(move.Date)+"   /   "+Caption(move.Action),"museum-move-"+i,
                    ()=>OpenArchiveRecord(move.Source,museumObject:entry.Id));
                link.Alignment=HorizontalAlignment.Left;
                link.SetMeta("kind",move.Action.ToString());
                link.SetMeta("source",move.Source.Value.ToString("D"));
            }
        }
        DrawPage();
    }

    private void ShowCaseLocation(MuseumEntry entry)
    {
        ClearChildren(_museumCase);
        _museumCase.Visible = entry is { IsBanner: false };
        if (!_museumCase.Visible) return;
        var owner = GetSelectedOrganization().Id;
        var display = _simulator.CurrentHeadquartersCase(owner);
        var block = _simulator.HeadquartersCaseBlock(owner,entry.Id);
        if (display?.Item == entry.Id)
        {
            _museumCustody.Text = OrganizationName(owner) + BiographyText("   /   HQ case","   /   Витрина штаба");
            RoomLink(_museumCase,BiographyText("Return to storage","Вернуть в хранилище"),() => RunCultureAction(() =>
            {
                _simulator.ReturnToMuseumStorage(owner,display.Record);
                ClearMuseumSearch();
                return BiographyText("Returned to museum storage.","Предмет вернулся в хранилище музея.");
            })).Name = "museum-unpin";
            RoomLink(_museumCase,BiographyText("Display record · ","Запись о выдаче · ") + OverviewDate(display.Since),
                () => OpenArchiveRecord(display.Record,museumObject:entry.Id)).Name = "museum-case-proof";
            return;
        }
        if (block == CaseBlock.Displayed || entry.Gift == null)
        {
            bool open = _simulator.MuseumExhibitionsOf(owner).Any(e => e.ClosedOn == null && e.ArtifactIds.Contains(entry.Id));
            _museumCustody.Text = OrganizationName(owner) + (open ? BiographyText("   /   On display","   /   На выставке")
                : BiographyText("   /   In storage","   /   В хранилище"));
            if (open) return;
        }
        if (display != null)
        {
            RoomLink(_museumCase,BiographyText("See occupied HQ case","Что в витрине штаба"),() =>
                OpenCaseObject(owner,display.Item)).Name = "museum-show-case";
            return;
        }
        var lease = _world.HeadquartersTenancyOn(owner,_world.CurrentDate);
        if (block == null && lease != null)
        {
            RoomLink(_museumCase,BiographyText("Display at HQ","Выставить в штабе"),() => RunCultureAction(() =>
            {
                _simulator.PlaceInHeadquarters(owner,entry.Id,lease.Id);
                ClearMuseumSearch();
                return BiographyText("Moved to the headquarters case.","Предмет выставлен в штабе.");
            })).Name = "museum-pin";
        }
        else if (block is CaseBlock.Informal or CaseBlock.Unfitted or CaseBlock.Work)
        {
            var reason = block == CaseBlock.Work && _world.HeadquartersImprovementOf(lease.Id) is { } work
                ? BiographyText("HQ case ready ","Витрина штаба с ") + MatchDate(work.ReadyOn)
                : BiographyText("HQ case needs a fitted room.","Для витрины в штабе нужна обустроенная комната.");
            OverviewLabel(_museumCase,reason,17,MutedInk).Name = "museum-case-terms";
        }
    }
}
