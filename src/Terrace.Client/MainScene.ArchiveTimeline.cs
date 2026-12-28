using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private FoldableContainer _chronicleDrawer;
    private ArchiveTimeline _chronicle;
    private TimelineFilter _chronicleFocus=new();
    private OrganizationId? _chronicleOwner;
    private OptionButton _chronicleDomain,_chronicleSubject,_chronicleType;
    private Button _chronicleOrder;
    private Label _chronicleLinks;
    private Button _chronicleObject;
    private LineEdit _chronicleFind;
    private (TimelineSubject Subject,string Text)[] _chronicleChoices=[];
    private TimelineSubject[] _chronicleNames=[];
    private string[] _chronicleTypes=[];

    private string TimelineHeading(TimelineDomain domain)=>domain switch
    {
        TimelineDomain.Person=>BiographyText("Person","Человек"),
        TimelineDomain.Group=>BiographyText("Group","Группа"),
        TimelineDomain.Club=>BiographyText("Club","Клуб"),
        TimelineDomain.Country=>BiographyText("Country","Страна"),
        TimelineDomain.Fixture=>BiographyText("Fixture","Матч"),
        TimelineDomain.Object=>BiographyText("Object","Предмет"),
        _=>BiographyText("City","Город")
    };

    private string TimelineName(TimelineSubject subject)
    {
        if(subject.Domain==TimelineDomain.City) return AtlasCityLabel(subject.Name);
        if(subject.Domain==TimelineDomain.Country) return PassportCountry(subject.Name);
        if(subject.Day is not { } day) return subject.Name;
        var name=subject.Item switch
        {
            ArchiveObjectKind.Ticket when _simulator.MuseumTicketsOf(GetSelectedOrganization().Id)
                .FirstOrDefault(t=>t.Id==subject.Id) is { } ticket=>MuseumStubLabel(ticket),
            ArchiveObjectKind.Plate=>PlateName(_world.OldEnd),
            ArchiveObjectKind.Souvenir when _world.Collectibles.FirstOrDefault(c=>c.Id.Value==subject.Id) is { } piece=>
                CollectibleTitle(piece,_world.CommunityEvents.FirstOrDefault(s=>s.Id==piece.SourceEventId)),
            _=>subject.Name
        };
        return FormatDate(day)+" · "+name;
    }

    private string BranchArchiveNote(VisibleHistoryEntry item)
    {
        if (item.Type == "FinancialReviewFinding" &&
            _world.RelationshipFacts.FirstOrDefault(f => f.SourceHistoryId == item.Id) is { To: { } branchId } notice &&
            _world.FinancialReviews.FirstOrDefault(r => r.ReviewerId == notice.From && r.On == item.Date) is { } ledger)
        {
            var spend = ledger.Findings.Where(f => f.HolderId == notice.To && f.Established).Sum(f => f.Amount);
            if (spend > 0) return $"Ревизия группы «{OrganizationName(notice.From)}» подтвердила нецелевой расход отделения «{OrganizationName(branchId)}» на сумму {Money(spend)}.";
        }
        if (item.Type == "FinancialReview" && _world.FinancialReviews.FirstOrDefault(r => r.HistoryId == item.Id) is { } audit)
        {
            var terms = audit.Mandate is { } m
                ? $"{CharacterName(m.Clerk)} · разовая ревизия по двум сменам в кассе турнира ({MatchDate(m.Started)} и {MatchDate(m.Finished)})."
                : audit.TreasurerId is { } treasurer ? $"Кассу ведёт {CharacterName(treasurer)}." : "Без подписи казначея.";
            var totals = audit.Findings.Count == 0 ? "Нарушений не обнаружено." : string.Join(" ",
                audit.Findings.GroupBy(f => f.HolderId).Select(g =>
                    $"{OrganizationName(g.Key)} · {(g.All(f => f.Established) ? "Подтверждён нецелевой расход" : "Имеются признаки нецелевого расхода")} · {Money(g.Sum(f => f.Amount))}."));
            return $"{OrganizationName(audit.ReviewerId)} · {MatchDate(audit.On)}. {terms} {totals}";
        }
        if(item.Type is OrganizationLifecycle.DissolvedHistoryType or OrganizationLifecycle.RevivedHistoryType &&
            _world.History.FirstOrDefault(e=>e.Id==item.Id)?.RelatedEntityIds.ToArray() is {Length:>=2} refs)
        {
            var group=OrganizationName(new(refs[0]));
            if(item.Type==OrganizationLifecycle.DissolvedHistoryType)
                return $"«{group}» распущена после длительного отсутствия действующих участников. Архив и счёт сохранены.";
            if(refs.Length>=4)
                return $"{CharacterName(new(refs[3]))} вновь созывает «{group}» после местного набора. Всего участников — {refs.Length-3}. Архив и счёт сохранены.";
        }
        if(item.Type=="OrganizationSplit" && _world.RegionalBranches.FirstOrDefault(b=>b.Split?.HistoryId==item.Id) is {Split:{ } split} former)
        {
            var terms=split.SettledAmount==0 ? "Неиспользованных средств не осталось." : split.Settlement switch
            {
                AllocationSettlement.ReturnUnspent=>$"Возвращено {Money(split.SettledAmount)}.",
                AllocationSettlement.RepayLater=>$"Нужно вернуть {Money(split.SettledAmount)} до {LongDate(split.On.AddDays(BranchPolicy.RepaymentDays))}.",
                _=>$"Остаток {Money(split.SettledAmount)} оставлен как безвозмездная помощь."
            };
            var consent=split.Kind==SplitKind.Negotiated ? "Условия согласованы." : "Группа-учредитель возражала.";
            return $"{AtlasCityLabel(former.Locality)} · отделение «{split.FormerName}» вышло из «{OrganizationName(former.ParentId)}». "+
                $"Новое название — «{OrganizationName(former.BranchOrganizationId)}». {consent} {terms}";
        }
        if(item.Type is not ("BranchFounded" or "MemberTransferredToBranch" or "BranchRemittance" or
            "MembershipIncome" or "CommunityEventScheduled" or "CommunityEventResolved" or
            "LeadershipDecisionOpened" or "LeadershipRetained" or "RelationshipChanged" or "BranchBudgetAllocated" or
            "FundRedesignationRefused" or "FundRedesignated" or "BranchIndependenceNotBacked" or "CommunityCollectibleAcquired")) return null;
        if(_world.History.FirstOrDefault(e=>e.Id==item.Id) is not { } entry) return null;
        var ids=entry.RelatedEntityIds.ToArray();
        if (item.Type=="RelationshipChanged" && ids.Length==2 && ids.All(id=>_world.Characters.ContainsKey(new(id))))
            return $"{CharacterName(new(ids[0]))} · изменилось отношение к {CharacterName(new(ids[1]))}.";
        if (item.Type is "LeadershipDecisionOpened" or "LeadershipRetained" && ids.Length>=2 &&
            _world.LeadershipDecisions.FirstOrDefault(d=>d.Id.Value==ids[0] && d.OrganizationId.Value==ids[1]) is { } review)
        {
            var name=OrganizationName(review.OrganizationId);
            if (item.Type=="LeadershipDecisionOpened") return $"«{name}» · участники обсуждают руководство.";
            if (ids.Length>=3) return $"«{name}» · руководитель {CharacterName(new(ids[2]))} сохраняет полномочия.";
        }
        if (item.Type=="CommunityCollectibleAcquired" && _world.Collectibles.FirstOrDefault(c=>c.HistoryId==item.Id) is { } relic)
            return $"{OrganizationName(relic.OwnerId)} · в коллекцию передан предмет «{relic.Name}».";
        if (item.Type is "FundRedesignationRefused" or "FundRedesignated" &&
            _world.RegionalBranches.SelectMany(b=>b.Requests).FirstOrDefault(r=>r.HistoryId==item.Id) is { } request)
            return $"{LedgerPurpose(request.FromPurposeId)} → {LedgerPurpose(request.ToPurposeId)}   /   "+
                (request.Granted?"Штаб согласился.":"Штаб отказал.")+$" За {request.Consent}, требовалось {request.Required}.";
        if(item.Type=="BranchIndependenceNotBacked" && _world.RegionalBranches.SelectMany(b=>b.FailedIndependence)
            .FirstOrDefault(a=>a.HistoryId==item.Id) is { } attempt)
            return $"{SettlementLabel(attempt.Settlement)}   /   За отделение {attempt.LocalSupport}, требовалось {attempt.LocalRequired}.";
        if(item.Type=="MembershipIncome" && ids.Length==2 &&
            _world.Transactions.FirstOrDefault(t=>t.Id==ids[1] && t.Date==entry.Date && t.Amount>0 &&
                t.Destination==ids[0].ToString() && t.Category=="Membership dues") is { } dues)
            return $"{OrganizationName(new(ids[0]))} · поступило взносов на сумму {Money(dues.Amount)}.";
        if(item.Type=="BranchFounded" && ids.Length>=3 &&
            _world.RegionalBranches.FirstOrDefault(b=>b.FoundingHistoryId==item.Id) is { } site)
        {
            var names=ids.Skip(2).Select(key=>CharacterName(new(key)));
            return $"{OrganizationName(site.ParentId)} · новое отделение «{site.Split?.FormerName??OrganizationName(site.BranchOrganizationId)}».\n"+
                $"{AtlasCityLabel(site.Locality)}   /   {MeetingPlaceText(site.Venue)}\nУчредители · {string.Join(", ",names)}";
        }
        if(ids.Length==3 && _world.RegionalBranches.FirstOrDefault(b=>b.BranchOrganizationId.Value==ids[2] &&
            b.ParentId.Value==ids[1]) is { } branch)
        {
            var parent=OrganizationName(branch.ParentId);
            var local=branch.Split?.FormerName??OrganizationName(branch.BranchOrganizationId);
            if(item.Type=="BranchBudgetAllocated")
            {
                var goal=_world.RestrictedFunds.FirstOrDefault(f=>f.Id.Value==ids[0])?.Movements.FirstOrDefault(m=>m.HistoryId==item.Id);
                return goal==null?$"«{parent}» передаёт средства в «{local}» без ограничений на расходы.":
                    $"«{parent}» → «{local}»   /   {Money(goal.Amount)}   ·   "+(goal.FundingPurposeId==null?"целевые средства":LedgerPurpose(goal.FundingPurposeId));
            }
            if(item.Type=="MemberTransferredToBranch")
                return $"{CharacterName(new(ids[0]))} · переход из «{parent}» в отделение «{local}».";
            if(item.Type=="BranchRemittance" && _world.Transactions.FirstOrDefault(t=>t.Date==item.Date &&
                t.Category==BranchPolicy.RemittanceCategory && t.Source==ids[2].ToString() && t.Amount<0) is { } charge)
                return $"{local} · перечислено в «{parent}» из собранных взносов · {Money(-charge.Amount)}.";
        }
        if(item.Type is "CommunityEventScheduled" or "CommunityEventResolved" &&
            _world.CommunityEvents.FirstOrDefault(s=>s.Id.Value==ids.FirstOrDefault()) is { } session &&
            FoundingDay.For(_world,session.OrganizationId)!=null)
        {
            if(AnniversaryOffer.Tagged(entry))
                return $"{CommunityEventName(session.Kind)}   /   {MatchDate(session.EventDate)}\n"+
                    $"Организатор · {CharacterName(new(ids[5]))}   /   Из кассы · {Money(session.Cost)}";
            if(session.Outcome is { } result && result.HistoryId==item.Id)
                return $"{CommunityEventName(session.Kind)}   /   {FiledPlace(session.Venue)}\n"+
                    $"Пришло {result.Participants.Count}   /   "+(result.Result==CommunityEventResult.Completed
                        ? CommunityImpact(session.Kind,result.Impact) : "Нехватка помощников");
        }
        return null;
    }

    private void BuildArchiveTimeline(VBoxContainer parent)
    {
        _chronicleDrawer=new FoldableContainer {Name="archive-timeline",Folded=true,
            Title=BiographyText("Follow a timeline","Хронология")};
        parent.AddChild(_chronicleDrawer);
        var leaf=new VBoxContainer();
        _chronicleDrawer.AddChild(leaf);
        leaf.VisibilityChanged+=()=>
        {
            if(leaf.IsVisibleInTree() && _chronicle==null && _chronicleOwner!=null && !_archiveNeedsRefresh)
                PrepareChronicle();
        };
        var top=Columns(leaf,6);
        _chronicleDomain=StudyOptions(top,"timeline-domain",BiographyText("Subject","Раздел"),
            [BiographyText("All","Все"),..Enum.GetValues<TimelineDomain>().Select(TimelineHeading)]);
        _chronicleSubject=StudyOptions(top,"timeline-subject",BiographyText("Follow","Проследить"));
        _chronicleSubject.SizeFlagsStretchRatio=1.8f;
        _chronicleFind=new LineEdit { Name="timeline-find", Visible=false, ClearButtonEnabled=true,
            PlaceholderText=BiographyText("Narrow the list by name or date","Сократить список по имени или дате") };
        leaf.AddChild(_chronicleFind);
        _chronicleFind.TextChanged+=term=>
        {
            ShowChronicleChoices(term);
            if(_chronicleFocus.Subject!=null && _chronicleSubject.Selected==0)
            {
                _chronicleFocus=_chronicleFocus with { Subject=null };
                ChangeChronicle();
            }
        };
        _chronicleFind.TextSubmitted+=_=>
        {
            if(_chronicleNames.Length==0) return;
            _chronicleSubject.Select(1);
            _chronicleFocus=_chronicleFocus with { Subject=_chronicleNames[0] };
            ChangeChronicle();
            _historyList.GrabFocus();
        };
        var bottom=Columns(leaf,6);
        _chronicleType=StudyOptions(bottom,"timeline-kind",BiographyText("Event type","Вид события"));
        _chronicleOrder=AddButton(bottom,"",()=>
        {
            _chronicleFocus=_chronicleFocus with { Oldest=!_chronicleFocus.Oldest };
            ChangeChronicle();
        });
        _chronicleOrder.Name="timeline-order";
        OverviewLabel(leaf,BiographyText("Date range in search","Период в строке поиска")+"   /   2026-07-01..2027-07-01",16,Ink);
        _chronicleDrawer.FoldingChanged+=folded=>
        {
            if(!folded) PrepareChronicle();
            RefreshChronicleLinks(_archiveShownId);
        };
        _chronicleDomain.ItemSelected+=_=>
        {
            _chronicleFocus=_chronicleFocus with { Subject=null };
            FillChronicleNames();
            ChangeChronicle();
        };
        _chronicleSubject.ItemSelected+=row=>
        {
            _chronicleFocus=_chronicleFocus with { Subject=row>0?_chronicleNames[row-1]:null };
            ChangeChronicle();
        };
        _chronicleType.ItemSelected+=row=>
        {
            _chronicleFocus=_chronicleFocus with { Type=row>0?_chronicleTypes[row-1]:null };
            ChangeChronicle();
        };
    }

    private void FillChronicleNames()
    {
        var index=_chronicleDomain.Selected-1;
        _chronicleChoices=index<0 ? [] : _chronicle.Subjects.Where(s=>(int)s.Domain==index)
            .Select(s=>(Subject:s,Text:TimelineName(s))).OrderByDescending(pair=>pair.Subject.Day)
            .ThenBy(pair=>pair.Text,StringComparer.CurrentCultureIgnoreCase).ThenBy(pair=>pair.Subject.Id).ToArray();
        _chronicleFind.Visible=_chronicleChoices.Length>24;
        _chronicleFind.Text="";
        ShowChronicleChoices("");
    }

    private void ShowChronicleChoices(string term)
    {
        var words=term.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var matches=words.Length==0?_chronicleChoices:_chronicleChoices.Where(pair=>
            words.All(word=>pair.Text.Contains(word,StringComparison.OrdinalIgnoreCase))).ToArray();
        _chronicleNames=matches.Select(pair=>pair.Subject).ToArray();
        _chronicleSubject.Clear();
        _chronicleSubject.AddItem(BiographyText("All names","Все названия"));
        foreach(var (subject,label) in matches)
        {
            _chronicleSubject.AddItem(label);
            _chronicleSubject.SetItemMetadata(_chronicleSubject.ItemCount-1,subject.Id.ToString("N"));
        }
        _chronicleSubject.Disabled=_chronicleNames.Length==0;
        _chronicleSubject.Select(Array.IndexOf(_chronicleNames,_chronicleFocus.Subject)+1);
    }

    private void RefreshChronicle()
    {
        _chronicle=null;
        if(_chronicleOwner!=GetSelectedOrganization().Id)
        {
            _chronicleOwner=GetSelectedOrganization().Id;
            _chronicleFocus=new();
        }
        if(_chronicleFocus.Active || !_chronicleDrawer.Folded) PrepareChronicle();
        else ChronicleTitle();
    }

    private void RestoreChronicle(TimelineFilter selection)
    {
        _chronicleFocus=selection;
        if(selection.Active || !_chronicleDrawer.Folded) PrepareChronicle();
        else ChronicleTitle();
    }

    private void PrepareChronicle()
    {
        if(_chronicle==null)
        {
            _chronicle=_simulator.Timeline(GetSelectedOrganization().Id);
            _chronicleTypes=_archiveEntries.Select(e=>e.Type).Distinct().OrderBy(ArchiveKind).ThenBy(t=>t).ToArray();
            _chronicleType.Clear();
            _chronicleType.AddItem(BiographyText("All events","Все события"));
            foreach(var type in _chronicleTypes) _chronicleType.AddItem(ArchiveKind(type));
        }
        if(_chronicleFocus.Subject is { } subject && !_chronicle.Subjects.Contains(subject))
            _chronicleFocus=_chronicleFocus with { Subject=null };
        if(_chronicleFocus.Type is { } kind && !_chronicleTypes.Contains(kind))
            _chronicleFocus=_chronicleFocus with { Type=null };
        _chronicleDomain.Select(_chronicleFocus.Subject is { } active ? (int)active.Domain+1 : 0);
        FillChronicleNames();
        _chronicleType.Select(Array.IndexOf(_chronicleTypes,_chronicleFocus.Type)+1);
        ChronicleTitle();
    }

    private void ChronicleTitle()
    {
        _chronicleDrawer.Title=BiographyText("Follow a timeline","Хронология")+
            (_chronicleFocus.Active ? BiographyText(" · filtered"," · отбор включён") : "");
        _chronicleOrder.Text=_chronicleFocus.Oldest ? BiographyText("Oldest first","Сначала ранние") :
            BiographyText("Newest first","Сначала новые");
    }

    private void ChangeChronicle()
    {
        _archiveEntryId=null;
        ChronicleTitle();
        ApplyArchiveFilter();
    }

    private void RefreshChronicleLinks(EventId? id)
    {
        _chronicleObject.Visible=false;
        _chronicleLinks.Visible=false;
        if(_chronicleDrawer.Folded || _chronicle==null || id is not { } entry) return;
        if(_chronicleFocus.Subject is {Domain:TimelineDomain.Object} item &&
            _chronicle.Matches(entry,item) && _simulator.IsPlayerControlled(GetSelectedOrganization().Id))
            _chronicleObject.Visible=true;
        var links=_chronicle.Context(entry).OrderByDescending(s=>s==_chronicleFocus.Subject).ThenBy(s=>s.Domain).ThenBy(TimelineName)
            .Select(s=>TimelineHeading(s.Domain)+" · "+TimelineName(s)).ToArray();
        if(links.Length==0) return;
        _chronicleLinks.Text=string.Join("    /    ",links.Take(6))+(links.Length>6 ? "   +"+(links.Length-6) : "");
        _chronicleLinks.TooltipText=string.Join("\n",links);
        _chronicleLinks.MouseFilter=MouseFilterEnum.Pass;
        _chronicleLinks.Visible=true;
    }
}
