using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string IntroductionText(CareerCommitment item,bool withResult=true)
    {
        var claim=item.Lead;
        var source=CharacterName(item.Counterpart.Value);
        var who=CharacterName(claim.Target);
        var original=claim.Expected
            ? BiographyText($"{source} thinks {who} will come.",$"{source} считает, что {who} придёт.")
            : BiographyText($"{source} thinks {who} may miss it.",$"{source} сомневается, что {who} придёт.");
        var basis=claim.Basis==null ? BiographyText("Unconfirmed · heard in passing","Слух · без подтверждения") :
            BiographyText("Estimate based on the previous outing","По опыту прошлой встречи");
        if(!withResult || claim.Attended(_world,item.Subject.Value) is not { } here)
            return basis+" · "+original;
        var result=here==claim.Expected ? BiographyText("Confirmed","Подтвердилось") : BiographyText("Correction","Уточнение");
        return original+"  "+result+" · "+(here ? BiographyText("on the roll","в списке пришедших") :
            BiographyText("absent from the roll","среди пришедших нет"));
    }

    private void IntroductionDesk(VBoxContainer board, CityBulletin notice)
    {
        var key=notice.Outing.Announcement().Id.Value;
        if(_world.Career.Commitments.LastOrDefault(m=>m.Lead!=null && m.Subject==key) is { } note)
        {
            var line=OverviewLabel(board,IntroductionText(note),18,Ink);
            line.Name="outing-source";
            if(note.Lead.Attended(_world,key) is { } actual)
                line.SetMeta("confirmed",actual==note.Lead.Expected);
            return;
        }
        if(notice.Present!=null) return;
        var offers=_simulator.IntroductionRequests();
        if(offers.Count==0) return;
        var row=Columns(board,8);
        var picker=new OptionButton{Name="outing-contacts",ClipText=true,FitToLongestItem=false,
            SizeFlagsHorizontal=SizeFlags.ExpandFill};
        row.AddChild(picker);
        foreach(var pair in offers)
            picker.AddItem(CharacterName(pair.Source)+" → "+CharacterName(pair.Target));
        RoomLink(row,BiographyText("Ask for an introduction · 1 h","Попросить познакомить · 1 ч"),()=>
        {
            var request=offers[picker.Selected];
            RunCareerAction(()=>IntroductionText(_simulator.AskForIntroduction(request)),"read-city-life");
        }).Name="outing-ask";
        OverviewLabel(board,BiographyText("One call before the meeting. Introductions depend on who actually comes.",
            "До встречи можно сделать один звонок. Знакомство зависит от того, кто придёт."),17,MutedInk);
    }
}
