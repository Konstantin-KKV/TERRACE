using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string WharfFinding(WharfHearing paper)
    {
        var date=OverviewDate(paper.Opens);
        var label=paper.Verdict switch
        {
            WharfPlan.Gallery=>BiographyText("Gallery approved · leave the bottom row clear",
                "Вернули фотогалерею · нижний ряд свободен"),
            WharfPlan.Ramp=>BiographyText("Wider ramp · leave the right two columns clear",
                "Расширили пандус · два правых столбца свободны"),
            _=>paper.Request==WharfPreference.Gallery ?
                BiographyText("Gallery declined · no repeat with a returning witness",
                    "Галерею не вернули · нет повторного показа с участником первой акции") :
                BiographyText("Extra ramp declined · no group arrival at the farewell",
                    "Пандус не расширили · на прощальном матче не было группового входа")
        };
        return "Wharf Park · "+date+"   /   "+label;
    }

    private void WharfConsultationDesk(VBoxContainer sheet,GroundTransfer site)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if(site.Hearing is {} paper)
        {
            Rule(sheet,RuleInk,1);
            BoldLabel(sheet,WharfFinding(paper),18,Burgundy).Name="wharf-result";
            var stock=paper.Inventory();
            PrintLine(sheet,T("Public · gallery · level access","Общий · галерея · без ступеней"),
                $"{stock.Public}   /   {stock.Gallery}   /   {stock.Level}");
            var links=Columns(sheet);
            RoomLink(links,T("Opening match","Первый матч"),()=>OpenMatchday(paper.Match)).Name="wharf-opening";
            RoomLink(links,T("Decision","Решение"),()=>OpenArchiveRecord(paper.Paper(site.First.Group).Id)).Name="wharf-record";
            return;
        }
        var owner=site.First.Group;
        if(_simulator.ConsultWharf(owner,WharfPreference.Gallery) is not {} gallery ||
            _simulator.ConsultWharf(owner,WharfPreference.Ramp) is not {} ramp) return;
        var drawer=new FoldableContainer {Name="wharf-hearing",Folded=true,
            Title=T("Wharf Park · opening layout","Wharf Park · размещение на открытии")};
        sheet.AddChild(drawer);
        var view=new VBoxContainer();
        drawer.AddChild(view);
        var date=OverviewDate(gallery.Opens);
        var deadline=OverviewDate(gallery.Opens.AddDays(-WharfHearing.Days));
        PrintLine(view,T("Apply by ","Заявка до ")+deadline,T("For ","На ")+date);
        OverviewLabel(view,T("One request before the first seat exchange or art order. The venue can keep the original two step-free places and no gallery.",
            "До первого обмена мест или заказа рисунка можно подать одну заявку. Стадион вправе оставить два места без ступеней и не открывать галерею."),17,Ink);
        string author=gallery.Printer is {} printer ? CharacterName(printer) : T("Workshop","Мастерская");
        string party=ramp.Delegate is {} guest ? CharacterName(guest) : T("Arrivals","Встреча группы");
        OverviewLabel(view,author+"   /   "+T("A place to photograph the display. One step-free place left, bottom row kept clear. We need the farewell display and our original witness.",
            "Нужна точка для съёмки. Останется одно место без ступеней. Нижний ряд займёт галерея. Нужен прощальный показ и участник первой акции."),17,Ink);
        OverviewLabel(view,party+"   /   "+T("Keep the way in wide. Three step-free places. Leave two columns clear on the right. Show our group entry at the farewell.",
            "Расширим проход. Будет три места без ступеней, освободим два столбца справа. Нужно подтвердить групповой вход на прощальный матч."),17,Ink);
        var choices=Columns(view);
        foreach(var offer in new[]{gallery,ramp})
        {
            var label=offer.Request==WharfPreference.Gallery ? T("Request gallery","За галерею") : T("Request ramp","За пандус");
            RoomLink(choices,label,()=>RunCultureAction(()=>WharfFinding(_simulator.FileWharf(offer)))).Name="wharf-"+offer.Request;
        }
    }
}
