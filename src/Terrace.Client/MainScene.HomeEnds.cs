using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void ShowHomeEnds(VBoxContainer parent,VBoxContainer sheet,OrganizationId owner,EndMemory selected,GroundTransfer plan)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var lines=_simulator.HomeEnds(owner);
        if (lines.Length==0) return;
        var old=lines.Single(s=>s.Address.Venue==GroundTransfer.Bank && s.Surface.Id==selected.Sector);
        string NameOf(EndLine line)=>SectorShortName(StandDesignCatalog.FindSector(line.Surface.Id));
        if (plan==null)
        {
            foreach(var other in lines.Where(s=>s!=old && s.Shows.Any(x=>!x.Auxiliary)))
            {
                if (_simulator.ReviewEnd(owner,_endGoal,_endGuarantee,other.Surface.Id)?.First is not {} choice) continue;
                var caption=T("Choose for petition · ","Выбрать для заявки · «")+NameOf(other)+T("","»");
                RoomLink(sheet,caption+" · "+OverviewDate(choice.On),() =>
                {
                    _heritageSource=(owner,choice.Report,choice.Sector);
                    RefreshInstitutions();
                    var button=_institutions.FindChild("end-choose-"+old.Surface.Id,true,false) as Button ??
                        _institutions.FindChild("end-goal-"+_endGoal,true,false) as Button;
                    if(button!=null) FocusIntakeTarget(button);
                }).Name="end-choose-"+other.Surface.Id;
            }
        }
        Rule(sheet,RuleInk,1);
        var n=old.Shows.Length;
        var returning=old.Returning.Length;
        BoldLabel(sheet,NameOf(old)+"   /   "+T($"Displays {n} · returning crew {returning}",
            $"Показов {n} · вернулись на трибуну {returning}"),18,Burgundy).Name="end-line";
        if (old.Tradition() is {} kept)
        {
            var title=_simulator.GetStandDesign(kept.Design).Name+" · r"+kept.Revision;
            var carriers=old.ReturningFor(kept);
            var carried=lines.SingleOrDefault(x=>x.Predecessor==old.Address)?.CarriedFrom(old);
            OverviewLabel(sheet,title+"   /   "+(carried!=null ?
                T("Carried to Wharf Park","Повторили в Wharf Park")+" · "+OverviewDate(carried.Day) :
                T("Returning crew","Повторный показ с прежними участниками")),17,Ink).Name="end-tradition";
            var witnesses=carried==null ? carriers : carriers.Intersect(carried.Holders).ToArray();
            var register=OverviewLabel(sheet,T("Repeat holders · ","Повторно держали · ")+Names(witnesses),17,Ink);
            register.Name="end-witnesses";
            register.SetMeta("holders",witnesses.Select(c=>c.Value.ToString("N")).ToArray());
            if (_simulator.CarryEnd(owner,old.Surface.Id) is {} next)
            {
                var forecast=_simulator.ProjectedMatchdayMembers(owner,next.Destination.Id)
                    .Take(next.Quote.OrganizerParticipants).Intersect(carriers).ToArray();
                var warning=forecast.Length==0;
                var forecastLabel=OverviewLabel(sheet,warning ?
                    T("None of the returning holders is expected. A new print can start its own tradition.",
                      "Прежних держателей в прогнозе нет. Повторный заказ может положить начало новой традиции.") :
                    T("Expected at Wharf Park · ","В Wharf Park ожидаем · ")+Names(forecast),17,warning ? Burgundy : Ink);
                forecastLabel.Name="end-expected";
                forecastLabel.SetMeta("holders",forecast.Select(c=>c.Value.ToString("N")).ToArray());
                var price=Money(next.Quote.OrganizerCost);
                var day=OverviewDate(next.Destination.Date);
                RoomLink(sheet,T($"Review a new print · {day} · {price}",$"Проверить повторный заказ · {day} · {price}"),
                    ()=>ReviewRevisionForFixture(next.Source.Design,next.Source.Revision,next.Destination.Id)).Name="end-carry";
            }
            if (carried!=null)
                RoomLink(sheet,T("At the new ground","На новом стадионе"),()=>OpenMatchday(carried.Match)).Name="end-carried";
        }
        var fold=new FoldableContainer {Name="end-history",Folded=true,Title=T("Sections and display crews","Секторы и участники показов")};
        parent.AddChild(fold);
        var spread=Columns(fold,10);
        var book=DocumentSurface(spread,"ticket",Sheet,1,16,12);
        var proof=DocumentSurface(spread,"material_paper",Newsprint,1,16,12);
        var picker=new OptionButton {Name="end-picker",FitToLongestItem=false,SizeFlagsHorizontal=SizeFlags.ExpandFill};
        book.AddChild(picker);
        foreach(var line in lines)
            picker.AddItem(_world.Venues[line.Address.Venue].Name+"   /   "+NameOf(line)+" · "+line.Shows.Length);
        picker.Select(System.Array.IndexOf(lines,old));
        var details=new VBoxContainer();
        book.AddChild(details);
        void Draw(EndLine line)
        {
            ClearChildren(details);
            ClearChildren(proof);
            var s=line.Surface;
            var dates=line.LastDay is {} end ? T("Through ","По ")+OverviewDate(end) :
                line.Opens is {} start ? T("From ","С ")+OverviewDate(start) : T("In use","Действует");
            PrintLine(details,dates,T($"{s.Columns} × {s.Rows} · {s.Capacity} display positions",$"{s.Columns} × {s.Rows} · мест для показа {s.Capacity}"));
            if (line.Shows.Length==0)
            {
                MemberPrint(proof,"end-address",StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(line.Address.Venue.Value)),
                    _world.Venues[line.Address.Venue].Name,NameOf(line),94,22);
                OverviewLabel(details,T("No display by our group yet.","У нас здесь ещё не было показов."),17,Ink).Name="end-empty";
                return;
            }
            var days=new OptionButton {Name="end-days",FitToLongestItem=false,SizeFlagsHorizontal=SizeFlags.ExpandFill};
            details.AddChild(days);
            var events=line.Shows.Reverse().ToArray();
            foreach(var show in events)
                days.AddItem(OverviewDate(show.Day)+"   /   "+_simulator.GetStandDesign(show.Design).Name+" · r"+show.Revision);
            var caption=OverviewLabel(details,"",17,Ink);
            caption.Name="end-crew";
            int index=0;
            void Select(int i)
            {
                index=i;
                var date=events[i];
                ClearChildren(proof);
                var edition=_simulator.GetStandDesign(date.Design).Revisions.Single(r=>r.Number==date.Revision);
                BoldLabel(proof,_world.Venues[line.Address.Venue].Name+"   /   "+NameOf(line),18,Burgundy);
                DesignImprint(proof,edition.HistoryId,date.Day.Year,"end-imprint","end-imprint-year");
                var role=date.Auxiliary ? T("Second display","Второй показ") : T("Main display","Основной показ");
                caption.Text=role+"   /   "+T($"Our crew {date.Holders.Count} · needed {date.Allocated}",
                    $"От нас {date.Holders.Count} · требовалось {date.Allocated}")+"\n"+
                    string.Join(", ",date.Holders.Select(id=>CharacterName(id)));
            }
            days.ItemSelected+=i=>Select((int)i);
            Select(0);
            RoomLink(details,T("Match report","Отчёт о матче"),()=>OpenMatchday(events[index].Match)).Name="end-day";
        }
        picker.ItemSelected+=i=>Draw(lines[(int)i]);
        Draw(old);
    }
}
