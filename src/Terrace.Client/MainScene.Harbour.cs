using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Fixture PortResult(EventId id)
    {
        if (_world.CircuitOrigin?.Key!=SymbolRegistry.Pilot ||
            _world.History.FirstOrDefault(e=>e.Id==id) is not { Type:"FixtureResult" } result ||
            result.RelatedEntityIds.Count!=3) return null;
        var match=new FixtureId(result.RelatedEntityIds.First());
        return _world.Fixtures.FirstOrDefault(f=>f.Id==match && f.Date==result.Date && f.Result!=null);
    }

    private void PortMasthead(Container sheet,PortImprint print,string key,bool full,bool dark=false)
    {
        if (print==null) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var line=Columns(sheet,7);
        line.Name=key;
        string authority=print.Administration switch
        {
            ProgrammeOffice.Regional=>T("Regional register","Реестр региона"),
            ProgrammeOffice.Municipal=>T("City register","Реестр города"),
            _=>T("Port district register","Реестр портового округа")
        };
        SymbolBlock.Set(SymbolBlock.Box(line,key+"-flag"),print.Flag,_russian,print.Date);
        var label=OverviewLabel(line,print.Flag.Name(_russian)+" · "+authority,17,dark ? TerracePlanView.Stock : Ink);
        label.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        label.SizeFlagsVertical=SizeFlags.ShrinkCenter;
        label.TooltipText=SymbolBlock.Caption(print.Flag,_russian);
        if (!full) return;
        var agencies=Columns(sheet,8);
        foreach (var (name,stamp) in new[]{("region",print.Pennant),("union",print.Seal)})
        {
            SymbolBlock.Set(SymbolBlock.Box(agencies,key+"-"+name),stamp,_russian,print.Date);
            var legend=OverviewLabel(agencies,stamp.Name(_russian),17,Ink);
            legend.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            legend.SizeFlagsVertical=SizeFlags.ShrinkCenter;
        }
    }

    private void PortSources(VisibleHistoryEntry entry,Action<EventId,string,string> cite)
    {
        if (_world.CircuitOrigin?.Key!=SymbolRegistry.Pilot) return;
        var owner=GetSelectedOrganization().Id;
        if (entry.Type=="FixtureResult" && PortResult(entry.Id) is {} match &&
            _world.PortOn(match) is {} imprint)
        {
            PortMasthead(_archivePaymentLinks,imprint,"port-issue",true);
            if (_world.PassportStamps.Any(v=>v.OrganizationId==owner && v.FixtureId==match.Id))
                SeasonLink(_archivePaymentLinks,BiographyText("Ticket and stand print","Билет и рисунок трибуны"),
                    "port-stub",()=>OpenVisit(match.Id));
            return;
        }
        if (_world.Harbour is not {} file || owner!=file.Owner ||
            entry.Type is not (HarbourCharter.Evidence or PortDistrict.Evidence)) return;
        var display=entry.Type==HarbourCharter.Evidence ? file.Show :
            _world.PortDistricts.FirstOrDefault(d=>d.Effective==entry.Date)?.Display;
        if (display is {} id && _world.Choreographies.FirstOrDefault(c=>c.Outcome?.HistoryId==id) is {} carried &&
            _world.History.FirstOrDefault(h=>h.Type=="FixtureResult" && h.RelatedEntityIds.FirstOrDefault()==carried.FixtureId.Value) is {} result)
            cite(result.Id,"port-match",BiographyText("Match report · ","Матч · ")+MatchDate(result.Date));
    }

    private string DistrictTerms(PortDistrict review, DateOnly day)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var name=T("Puerto Calandra · Fictional campaign","Пуэрто-Каландра · Вымышленная кампания");
        string action = (review.Before==review.City.Value,review.Extended()) switch
        {
            (true,true) => T("The port district takes over programme filing.","Программки перешли в ведение портового округа."),
            (false,true) => T("The port district kept its mandate.","Портовый округ сохранил полномочия."),
            (false,false) => T("Programme filing returned to the city.","Программки вернулись в ведение города."),
            _ => T("The city kept its original remit.","У города остались прежние полномочия.")
        };
        bool pending=day<review.RecognitionDay();
        bool active=_world.DistrictOn(review.City,day,true)?.Extended()==true;
        var timing=pending && (review.Before!=review.After || review.Extended())
            ? T($"Union update on {review.RecognitionDay():dd.MM.yyyy}. ",$"Решение союза с {review.RecognitionDay():dd.MM.yyyy}. ") : "";
        var terms=active
            ? T("Same-day filing for the original and the registered revision.","В день подачи принимают оригинал и закреплённую правку.")
            : T("Same-day filing for the original only.","В день подачи принимают только оригинал.");
        return $"{name} · {review.Effective:dd.MM.yyyy}\n{action} {timing}{terms}";
    }

    private string DistrictEvidence(PortDistrict review,HarbourCharter file)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var country=_world.Cities[file.City].CountryId;
        var flag=SymbolRegistry.Official(country,review.Effective);
        var union=SymbolRegistry.Union(file.Union,review.Effective);
        var proof=review.Edition is { } art &&
            _world.StandDesigns.SelectMany(d=>d.Revisions).FirstOrDefault(r=>r.HistoryId==art) is {} edition
            ? T($"Qualifying display · revision {edition.Number}",$"Показ засчитан · версия {edition.Number}")
            : T("No qualifying revised display in five years.","За пять лет подходящего показа с правками не было.");
        return DistrictTerms(review,review.Effective)+"\n"+proof+
            (flag==null ? "" : "\n"+SymbolBlock.Caption(flag,_russian))+
            (union==null ? "" : "\n"+union.Name(_russian));
    }

    private string HarbourReport(HarbourCharter file, DateOnly day)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if (_world.DistrictOn(file.City,day) is { } review) return DistrictTerms(review,day);
        var town = T("Puerto Calandra · Fictional campaign","Пуэрто-Каландра · Вымышленная кампания");
        var office = file.On(_world,day) switch
        {
            HarbourStage.Filed => T($"Regional office. The city takes over on {MatchDate(file.MunicipalDay())}.",
                $"Ведает регион. Город примет дела {MatchDate(file.MunicipalDay())}."),
            HarbourStage.Delegated => T($"The city checks programmes. Union approval takes effect on {MatchDate(file.FootballDay())}.",
                $"Программки проверяет город. Решение союза вступит в силу {MatchDate(file.FootballDay())}."),
            HarbourStage.Recognized => T($"Local filing accepted. Repeat the registered artwork without the appeal before {MatchDate(file.ReviewDay())} to keep it.",
                $"Союз признаёт местную регистрацию. Чтобы сохранить её, повторите показ без обращения до {MatchDate(file.ReviewDay())}."),
            HarbourStage.Retained => T("The city kept its programme desk after a repeat display.",
                "После повторного показа регистрацию оставили городу."),
            _ => T("No qualifying repeat. Programme checks have returned to the region.",
                "Повторного показа не было. Проверку программок вернули региону.")
        };
        var seat = file.SupporterSeat && file.On(_world,day) is HarbourStage.Delegated or HarbourStage.Recognized or HarbourStage.Retained
            ? T("Supporters have an advisory seat.","У болельщиков совещательный голос.") : "";
        return town+" · "+office+(seat.Length>0 ? " "+seat : "");
    }

    private bool HarbourDesk(VBoxContainer host, Organization group, Fixture game, StandDesignRevision cut, MotifReview last)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if (_world.Harbour is { } file && file.Owner == group.Id &&
            (file.Artwork==cut.HistoryId || _world.DistrictEdition(cut.HistoryId,_world.CurrentDate)))
        {
            OverviewLabel(host,HarbourReport(file,_world.CurrentDate),17,Ink).Name="port-status";
            if (file.SupporterSeat && file.On(_world,_world.CurrentDate)==HarbourStage.Recognized)
                OverviewLabel(host,T("A delegate can also report a signed revision with an original holder. Revised artwork takes the full preparation time.",
                    "Представитель может зачесть и новую подписанную версию с участником первого показа. Срок для новой версии обычный."),17,Ink);
            var local = file.On(_world,_world.CurrentDate) is HarbourStage.Recognized or HarbourStage.Retained &&
                file.Ground == _world.GroundIdOf(game) &&
                _world.RegisterFor(file.Club)?.AssociationOn(file.Club,_world.CurrentDate)?.Id == file.Union;
            if (local && last is not {Motion:MotifMotion.Civic,Verdict:MotifVerdict.Accepted})
            {
                OverviewLabel(host,T("Local history only · no extra day. An appeal still needs one extra day.",
                    "Рисунок с местной историей · без лишнего дня. Для обращения по-прежнему нужен ещё день."),17,Burgundy).Name="port-deadline";
                return true;
            }
            return false;
        }
        if (_simulator.PortApplication(group.Id,cut.HistoryId) is not { } offer) return false;
        OverviewLabel(host,T(
            $"Puerto Calandra · fictional trial. One revision only. From {MatchDate(offer.FootballDay())} its local history note can be filed on the same day. Price unchanged.",
            $"Пуэрто-Каландра · вымышленный проект. Одна версия на весь город. С {MatchDate(offer.FootballDay())} местную историю можно согласовать в день подачи. Цена прежняя."),
            17,Ink).Name="port-offer";
        RoomLink(host,offer.SupporterSeat
            ? T("File the appeal and register this edition · free","Подать обращение и закрепить эту версию · бесплатно")
            : T("Register this edition without an appeal · free","Закрепить эту версию без обращения · бесплатно"),()=>
        {
            RunCultureAction(()=>
            {
                if (_simulator.PortApplication(group.Id,cut.HistoryId)!=offer)
                    return T("Recheck this edition.","Проверьте версию рисунка.");
                _simulator.FilePortApplication(offer);
                return T("Application filed. No money moved.","Заявка принята без списаний.");
            });
            if (_homeOrderFixtureId==game.Id)
            {
                ShowChoreography(game);
                _homeOrderSheet.GrabFocus();
            }
        }).Name="port-file";
        return false;
    }

    // Issuing bodies and a cultural source have different meanings. A local
    // pennant is identified as such even while small illustrations are hidden.
    private void AtlasJurisdictions(CountryId country,CityId city)
    {
        if (_world.CircuitOrigin?.Key is not (SymbolRegistry.Pilot or StandCompact.Circuit or SymbolRegistry.Ibai) ||
            SymbolRegistry.Official(country,_world.CurrentDate) is not { } flag) return;
        var district=_world.RegionFor(city);
        var club=_world.Clubs.Values.Where(c=>c.HomeVenueId is { } site && _world.Venues[site].CityId==city)
            .OrderBy(c=>c.Id.Value).FirstOrDefault();
        var union=club==null ? null : _world.RegisterFor(club.Id)?.AssociationOn(club.Id,_world.CurrentDate);
        string T(string en,string ru)=>BiographyText(en,ru);
        var strip=new HFlowContainer {Name="atlas-issuers",SizeFlagsHorizontal=SizeFlags.ExpandFill};
        strip.AddThemeConstantOverride("h_separation",22);
        _atlasLeagueSheet.AddChild(strip);
        void Plate(string key,string label,SymbolRecord plate,DateOnly date)
        {
            if (plate==null) return;
            var cell=Columns(strip,6);
            SymbolBlock.Set(SymbolBlock.Box(cell,"atlas-"+key),plate,_russian,date);
            var text=OverviewLabel(cell,label+"\n"+plate.Name(_russian),17,TerracePlanView.Pencil);
            text.AutowrapMode=TextServer.AutowrapMode.Off;
            text.TooltipText=SymbolBlock.Caption(plate,_russian);
            text.Name="atlas-"+key+"-caption";
        }
        Plate("official",T("Country","Страна"),flag,_world.CurrentDate);
        if(country==SymbolRegistry.Spain && SymbolRegistry.IbaiArea(city) is { } area)
            Plate("region",T("Region","Регион"),
                SymbolRegistry.Plates.Single(p=>p.Country==country && p.Kind==SymbolKind.Regional && p.Subject==area),_world.CurrentDate);
        else if (district!=null) Plate("region",T("Regional pennant","Вымпел региона"),
            SymbolRegistry.Plates.SingleOrDefault(p=>p.Country==country && p.Kind==SymbolKind.Regional &&
                p.Subject==district.Id && p.Current(_world.CurrentDate) && p.Available(SymbolUse.Archive,_world.CurrentDate)),_world.CurrentDate);
        if (union!=null) Plate("association",T("Football","Футбол"),SymbolRegistry.Union(union.Id,_world.CurrentDate),_world.CurrentDate);
        if (_world.Harbour is not { } file || city!=file.City || file.Owner!=_world.SelectedOrganizationId ||
            _world.Career?.IsPersonalMode==true) return;
        if (_world.DistrictOn(city,_world.CurrentDate) is { } review)
        {
            var decision=RoomLink(_atlasLeagueSheet,T("Programme ruling · ","Решение о программках · ")+MatchDate(review.Effective),
                ()=>OpenArchiveRecord(review.Paper(file).Id));
            decision.Name="port-ruling";
            OverviewLabel(_atlasLeagueSheet,T("Every five years the district reviews the latest signed revision shown here. To open a district, bring a holder from the first display.",
                "Раз в пять лет учитывают последний показ подписанной правки. Чтобы открыть округ, нужен участник первого показа."),17,TerracePlanView.Pencil);
        }
        var cut=_world.StandDesigns.Where(d=>d.OwnerId==file.Owner).SelectMany(d=>d.Revisions)
            .FirstOrDefault(r=>r.HistoryId==file.Artwork);
        if (cut==null) return;
        Rule(_atlasLeagueSheet,TerracePlanView.Dim,1);
        var source=Columns(_atlasLeagueSheet,12);
        var mark=MotifReview.Visible(cut).FirstOrDefault(p=>p.Kind is SymbolKind.Historical or SymbolKind.Cultural);
        if (mark!=null)
        {
            SymbolBlock.Set(SymbolBlock.Box(source,"atlas-memory"),mark,_russian,file.Filed);
            OverviewLabel(source,T("Cultural source · ","Культурный источник · ")+mark.Name(_russian),17,TerracePlanView.Stock)
                .SizeFlagsHorizontal=SizeFlags.ExpandFill;
        }
        RoomLink(source,T("Application · ","Заявка · ")+MatchDate(file.Filed),
            ()=>OpenArchiveRecord(file.Paper(_world,file.Filed).Id)).Name="port-application";
    }
}
