using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private readonly List<Guid> _exhibitionDraft = new();
    private EventId? _shownExhibitionId;
    private VBoxContainer _exhibitionLabels;
    private Label _exhibitionState;
    private Label _exhibitionCaption = null!;
    private Label _exhibitionObjects = null!;
    private Label _exhibitionContact = null!;
    private Button _exhibitionProgramme = null!;
    private Button _exhibitionQuestion = null!;
    private TriggeredEventId? _letterQuestion;
    private CollectibleId? _replyProgramme;
    private Button _exhibitionPick = null!;
    private Button _exhibitionOpen = null!;
    private Button _exhibitionClose = null!;
    private OptionButton _exhibitionRegister = null!;

    private void BuildMuseumExhibition(VBoxContainer parent)
    {
        var caseFile = DocumentSurface(parent, "museum_label", Sheet);
        _exhibitionState = InnerMast(caseFile, "exhibition-door", "material_wood", ExhibitionUi("heading"), "", 94);
        _exhibitionCaption = OverviewLabel(caseFile, string.Empty, 20, Ink);
        _exhibitionCaption.Name = "museum-exhibition-record";
        _exhibitionLabels = new VBoxContainer { Name = "exhibition-accessions" };
        caseFile.AddChild(_exhibitionLabels);
        _exhibitionObjects = OverviewLabel(caseFile, string.Empty, 18, MutedInk);
        _exhibitionObjects.Name = "museum-exhibition-objects";
        _exhibitionContact = OverviewLabel(caseFile, string.Empty, 18, MutedInk);
        _exhibitionContact.Name = "museum-exhibition-contact";
        _exhibitionQuestion=RoomLink(caseFile,BiographyText("Review the invitation in council","Обсудить приглашение в совете"),()=>
        {
            if (_letterQuestion is not {} id || _simulator.PendingPlayerEvents().FirstOrDefault(e=>e.Id==id &&
                e.DefinitionId==MuseumCollaborationPolicy.Invitation) is not {} question) return;
            OpenDecision(new(DecisionTopic.Council,DecisionPriority.Opportunity,_world.CurrentDate,
                Group:question.OrganizationId,Event:id));

        });
        _exhibitionQuestion.Name="museum-letter-council";
        _exhibitionQuestion.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        _exhibitionQuestion.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        _exhibitionProgramme=RoomLink(caseFile,BiographyText("Open the shared evening programme","Открыть программку вечера"),()=>
        {
            if (_replyProgramme is not {} id) return;
            _museumShelf=MuseumShelf.All;
            OpenMuseumCollectible(id);
            FocusIntakeTarget(_museumTitle);
        });
        _exhibitionProgramme.Name="museum-letter-programme";
        _exhibitionProgramme.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        _exhibitionProgramme.SizeFlagsHorizontal=SizeFlags.ExpandFill;

        var actions = new HFlowContainer();
        caseFile.AddChild(actions);
        _exhibitionPick = AddButton(actions, ExhibitionUi("add"), EditMuseumExhibitionDraft);
        _exhibitionPick.Name = "museum-exhibition-pick";
        _exhibitionOpen = AddButton(actions, ExhibitionUi("open"), OpenMuseumExhibition);
        _exhibitionOpen.Name = "museum-exhibition-open";
        PrimaryStyle(_exhibitionOpen);
        _exhibitionClose = AddButton(actions, ExhibitionUi("close"), CloseMuseumExhibition);
        _exhibitionClose.Name = "museum-exhibition-close";

        _exhibitionRegister = new OptionButton { Name = "museum-exhibition-register", FitToLongestItem = false,
            AccessibilityName = ExhibitionUi("register"), ClipText = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _exhibitionRegister.ItemSelected += _ =>
        {
            _shownExhibitionId = Guid.TryParse(DraftField(_exhibitionRegister), out var id) ? new EventId(id) : null;
            RefreshMuseum();
        };
        caseFile.AddChild(_exhibitionRegister);
    }

    private void ResetMuseumExhibitionDraft()
    {
        _exhibitionDraft.Clear();
        _shownExhibitionId = null;
    }

    private void ShowExhibitionLetter(OrganizationId owner,MuseumExhibition shown)
    {
        var letters=_simulator.MuseumExhibitionContactsOf(owner);
        var contact=shown==null ? letters.LastOrDefault() :
            letters.LastOrDefault(letter=>letter.OwnerId==owner && letter.ExhibitionId==shown.Id);
        _exhibitionContact.Visible=contact!=null;
        _exhibitionProgramme.Visible=false;
        _replyProgramme=null;
        _exhibitionQuestion.Visible=false;
        _letterQuestion=null;
        if (contact==null) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var other=contact.OwnerId==owner ? contact.PartnerId : contact.OwnerId;
        var reply=contact.InvitationId is {} id ? _world.TriggeredEvents.FirstOrDefault(e=>e.Id==id) : null;
        if (contact.OwnerId==owner && contact.Status==MuseumContactStatus.Invited &&
            reply is {ResolvedOn:null} && _simulator.IsPlayerControlled(owner))
        {
            _letterQuestion=reply.Id;
            _exhibitionQuestion.Visible=true;
        }
        var meeting=contact.CommunityEventId is {} date ?
            _world.CommunityEvents.FirstOrDefault(e=>e.Id==date && e.OrganizationId==contact.OwnerId) : null;
        var on=contact.Status switch
        {
            MuseumContactStatus.Held or MuseumContactStatus.Missed or MuseumContactStatus.Agreed=>meeting?.EventDate,
            MuseumContactStatus.Invited=>reply?.TriggeredOn,
            MuseumContactStatus.Declined=>reply?.ResolvedOn,
            MuseumContactStatus.NoReply=>contact.ReplyDueOn,
            _=>(DateOnly?)null
        };
        var status=contact.Status switch
        {
            MuseumContactStatus.AwaitingReply=>T("awaiting reply","ждём ответа"),
            MuseumContactStatus.NoReply=>T("no reply","ответа нет"),
            MuseumContactStatus.Invited=>T("invitation","приглашение"),
            MuseumContactStatus.Declined=>T("invitation declined","от приглашения отказались"),
            MuseumContactStatus.Agreed=>T("evening agreed","вечер согласован"),
            MuseumContactStatus.Held=>T("evening held","вечер состоялся"),
            _=>T("evening missed","вечер не состоялся")
        };
        _exhibitionContact.Text=OrganizationName(other)+" · "+CharacterName(contact.ContactId)+"\n"+
            T("Letter of ","Письмо от ")+MatchDate(contact.On)+"\n"+
            (on.HasValue ? MatchDate(on.Value)+" · " : "")+status;
        if (contact.OwnerId!=owner || contact.Status!=MuseumContactStatus.Held ||
            meeting?.Outcome?.CollectibleId is not {} programme ||
            !_world.Collectibles.Any(c=>c.Id==programme && c.OwnerId==owner && c.SourceEventId==meeting.Id)) return;
        _replyProgramme=programme;
        _exhibitionProgramme.Visible=true;
    }

    private void RefreshMuseumExhibition(IReadOnlyList<MuseumEntry> collection)
    {
        var owner = GetSelectedOrganization().Id;
        var exhibitions = _simulator.MuseumExhibitionsOf(owner);
        var active = exhibitions.FirstOrDefault(entry => entry.ClosedOn is null);
        var shown = exhibitions.FirstOrDefault(entry => entry.Id == _shownExhibitionId);
        var entries = collection.ToDictionary(item => item.Id);
        var caseItem = _simulator.CurrentHeadquartersCase(owner)?.Item;
        _exhibitionDraft.RemoveAll(id => !entries.ContainsKey(id) || caseItem == id);
        if (active is not null) _exhibitionDraft.Clear();

        string RegisterDate(DateOnly first, DateOnly last)
        {
            if (first == last) return MatchDate(first);
            var format = _russian ? "dd.MM.yyyy" : "dd MMM yyyy";
            return ExhibitionUi("register-date", first.ToString(format, UiCulture), last.ToString(format, UiCulture));
        }

        Fill(_exhibitionRegister, new[] { (ExhibitionUi("current"), string.Empty) }
            .Concat(exhibitions.Select((entry,index)=>(entry,number:index+1)).Reverse()
                .Where(e=>e.entry.ClosedOn!=null)
                .Select(e=>($"№ {e.number}   /   "+RegisterDate(e.entry.OpenedOn,e.entry.ClosedOn!.Value),
                    e.entry.Id.Value.ToString()))), shown?.Id.Value.ToString() ?? string.Empty);
        _exhibitionRegister.Visible = _exhibitionRegister.ItemCount > 1;
        shown ??= active;
        ShowExhibitionLetter(owner,shown);
        var drafting = shown is null;
        var remove = _museumSelection is { } selected && _exhibitionDraft.Contains(selected);
        _exhibitionPick.Visible = drafting && collection.Count > 0;
        _exhibitionPick.Text = ExhibitionUi(remove ? "remove" : "add");
        bool Promised(Guid item) => entries.GetValueOrDefault(item)?.Banner?.Bookings.Count > 0;
        var reserved = !remove && _museumSelection is { } pick && Promised(pick);
        var conflict = _exhibitionDraft.Any(Promised);
        var reservedNote = BiographyText("This cloth is promised for matchday. Hang it after the game.",
            "Полотно заявлено на матч. Его можно выставить после игры.");
        _exhibitionPick.Disabled = _museumSelection is null || caseItem == _museumSelection || reserved
            || (!remove && _exhibitionDraft.Count == CampaignSimulator.MaximumExhibitionArtifacts);
        _exhibitionPick.TooltipText = reserved ? reservedNote : string.Empty;
        _exhibitionOpen.Visible = drafting && collection.Count > 0;
        _exhibitionOpen.Disabled = _exhibitionDraft.Count == 0 || conflict;
        _exhibitionOpen.TooltipText = conflict ? reservedNote : string.Empty;
        _exhibitionClose.Visible = shown is { ClosedOn: null };
        _exhibitionCaption.Text = shown is null ? ExhibitionUi(collection.Count == 0 ? "empty" : "draft", _exhibitionDraft.Count,
                CampaignSimulator.MaximumExhibitionArtifacts)
            : shown.ClosedOn is { } closed
                ? shown.OpenedOn == closed ? ExhibitionUi("one-day", MatchDate(closed))
                    : ExhibitionUi("closed-date", MatchDate(shown.OpenedOn), MatchDate(closed))
                : ExhibitionUi("open-date", MatchDate(shown.OpenedOn));
        if (drafting && (reserved || conflict)) _exhibitionCaption.Text += "\n" + reservedNote;
        else if (drafting && _exhibitionDraft.Any(id=>entries[id].IsBanner))
            _exhibitionCaption.Text += "\n" + BiographyText("Cloth on display cannot travel or be restored until the show closes.",
                "Пока идёт выставка, полотно нельзя взять на матч или отдать на реставрацию.");
        _exhibitionObjects.Text = string.Join("\n", (shown?.ArtifactIds ?? _exhibitionDraft)
            .Select(id => entries.TryGetValue(id, out var item)
                ? ExhibitionUi("object", item.Name, MatchDate(item.AccessionedOn))
                : ExhibitionUi("not-held")));
        var objects = shown?.ArtifactIds ?? _exhibitionDraft;
        _exhibitionState.Text = drafting ? BiographyText("Hanging plan", "План развески")
            : shown.ClosedOn is null ? BiographyText("On display", "В зале") : BiographyText("Past exhibition", "Прошедшая выставка");
        ClearChildren(_exhibitionLabels);
        var receipts = shown == null ? null : _simulator.ExhibitionLabelsOf(owner,shown.Id).ToDictionary(r=>r.Item);
        var order = 0;
        foreach (var id in objects)
        {
            var label = DocumentSurface(_exhibitionLabels, "museum_label", Sheet, marginX: 12, marginY: 7);
            var line = Columns(label);
            var number = BoldLabel(line, (++order).ToString("00"), 20, Burgundy);
            number.AutowrapMode = TextServer.AutowrapMode.Off;
            if (!entries.TryGetValue(id, out var item))
            {
                OverviewLabel(line, ExhibitionUi("not-held"), 18, MutedInk).SizeFlagsHorizontal = SizeFlags.ExpandFill;
                continue;
            }
            var link = RoomLink(line, item.Name, () =>
            {
                ClearMuseumSearch();
                _museumShelf = MuseumShelf.All;
                _accessionYear = 0;
                _museumSelection = id;
                RefreshMuseum();
                FocusIntakeTarget(_museumTitle);
            });
            link.Name = $"exhibition-open-{id:N}";
            link.SetMeta("object_id", id.ToString("N"));
            link.Icon = TerraceKitArt.Photo(item.IsBanner ? "icon_banner" : "icon_museum");
            link.AddThemeConstantOverride("icon_max_width", 26);
            link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            link.Alignment = HorizontalAlignment.Left;
            var stamp = BoldLabel(line, MatchDate(item.AccessionedOn), 17, Ink);
            stamp.AutowrapMode = TextServer.AutowrapMode.Off;
            stamp.AddThemeFontOverride("font", _figureFont);
            stamp.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            if (receipts?.GetValueOrDefault(id) is { } record)
                AddExhibitReceipt(label,item,record,shown.Id);
        }
        _exhibitionObjects.Visible = false;
        _exhibitionLabels.AccessibilityDescription = _exhibitionObjects.Text;
    }

    private void AddExhibitReceipt(VBoxContainer card, MuseumEntry item, ExhibitRecord record, EventId show)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var state = record.Condition is { } grade
            ? T($"At opening   {grade}/100",$"При открытии   {grade}/100")
            : T("Condition not recorded","Оценки состояния нет");
        var now = item.Banner?.Condition ?? item.Gift?.Condition(_world.CurrentDate);
        if (now is { } current && record.Condition.HasValue && current != record.Condition)
            state += "   ·   " + T($"Now {current}/100",$"Сейчас {current}/100");
        if (item.Banner is { } cloth) state += "   ·   "+T("Made by ","Изготовитель · ")+CharacterName(cloth.CreatorId);
        // A ticket already carries its original match date in the object title.
        var receipt = OverviewLabel(card,state,17,Ink);
        receipt.Name = $"exhibition-grade-{item.Id:N}";
        var actions = Columns(card,10);
        void Source(EventId source,string key,string text)
        {
            var link = RoomLink(actions,text,()=>OpenArchiveRecord(source,museumObject:item.Id));
            link.Name = $"exhibition-{key}-{item.Id:N}";
            link.SetMeta("source",source.Value.ToString("N"));
            link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        if (item.Banner is { } original && _simulator.ExhibitionWorkOf(original,show) is { } work)
        {
            var amount = Money(work.Bill?.Cost ?? RepairLining.WithLining(work.Price));
            var status = work.Bill is { } bill
                ? T($"Repaired {MatchDate(bill.On)} · paid {amount}",$"Ремонт {MatchDate(bill.On)} · оплачено {amount}")
                : work.Fits ? T($"Repair before the next display · {Money(work.Price)} → {amount}",
                    $"Ремонт до следующего показа · {Money(work.Price)} → {amount}")
                : T("The lining no longer fits.","Подкладка уже не подходит.");
            OverviewLabel(card,status,17,Burgundy).Name = $"exhibition-bench-{item.Id:N}";
            Source(work.Source,"lining",T("Lining cut here","Раскрой на выставке"));
        }
        Source(record.Acquisition,"origin",T("Accession record","Как поступил в музей"));
        if (record.PreviousUse is { } match) Source(match,"use",T("Last display before opening","Последний показ до выставки"));
    }

    private void EditMuseumExhibitionDraft()
    {
        if (_museumSelection is not { } id) return;
        if (!_exhibitionDraft.Remove(id) && _exhibitionDraft.Count < CampaignSimulator.MaximumExhibitionArtifacts)
            _exhibitionDraft.Add(id);
        RefreshMuseum();
    }

    private void OpenMuseumExhibition()
    {
        RunCultureAction(() =>
        {
            _simulator.OpenMuseumExhibition(GetSelectedOrganization().Id, _exhibitionDraft);
            ResetMuseumExhibitionDraft();
            return ExhibitionUi("just-opened");
        });
    }

    private void CloseMuseumExhibition()
    {
        var owner = GetSelectedOrganization().Id;
        var active = _simulator.MuseumExhibitionsOf(owner).FirstOrDefault(entry => entry.ClosedOn is null);
        if (active is null) return;
        RunCultureAction(() =>
        {
            _simulator.CloseMuseumExhibition(owner, active.Id);
            _shownExhibitionId = active.Id;
            return ExhibitionUi("just-closed");
        });
    }

    private string ExhibitionUi(string key, params object[] args) => LocalText(ExhibitionText, key, args);

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> ExhibitionText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["heading"] = ("Exhibition", "Выставка"),
            ["add"] = ("Add selected object", "Добавить выбранный предмет"),
            ["remove"] = ("Remove selected object", "Убрать выбранный предмет"),
            ["open"] = ("Open exhibition", "Открыть выставку"),
            ["close"] = ("Close exhibition", "Закрыть выставку"),
            ["current"] = ("Current exhibition", "Текущая выставка"),
            ["register"] = ("Exhibition register", "Реестр выставок"),
            ["one-day"] = ("Displayed on {0}", "Прошла {0}"),
            ["register-date"] = ("{0} – {1}", "{0} – {1}"),
            ["empty"] = ("Add to your collection to put on an exhibition.", "Пополните коллекцию, чтобы устроить выставку."),
            ["draft"] = ("Objects selected · {0} of {1}", "Выбрано предметов · {0} из {1}"),
            ["open-date"] = ("Open since {0}", "Открыта с {0}"),
            ["closed-date"] = ("Displayed from {0} to {1}", "Прошла с {0} по {1}"),
            ["object"] = ("{0} · accessioned {1}", "{0} · поступление {1}"),
            ["not-held"] = ("Object no longer held", "Предмет больше не хранится в коллекции"),
            ["just-opened"] = ("Exhibition opened.", "Выставка открыта."),
            ["just-closed"] = ("Exhibition closed and filed.", "Выставка закрыта и внесена в архив.")
        };
}
