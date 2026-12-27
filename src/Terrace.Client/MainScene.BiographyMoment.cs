using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void ShowBiographyMoment(VBoxContainer card,BiographyMoment moment)
    {
        ClearChildren(card);
        if (card.HasMeta("source")) card.RemoveMeta("source");
        if (moment==null) return;
        card.SetMeta("source",moment.Source.Value.ToString());
        string T(string en,string ru)=>BiographyText(en,ru);
        CareerKicker(card,T("PRIVATE   /   ","ЛИЧНОЕ   /   ")+LongDate(moment.Day)
            +T("   /   Age ","   /   Возраст · ")+moment.Age,Burgundy).Name="biography-date";
        Rule(card,RuleInk,1);
        var city=AtlasCityLabel(moment.Residence);
        var matches=_world.Cities.Values.Where(c=>c.Name==moment.Residence).Take(2).ToArray();
        if (matches.Length==1 && _world.Countries.TryGetValue(matches[0].CountryId,out var country))
            city+=", "+PassportCountry(country.Name);
        var home=OverviewLabel(card,city+"   /   "+_world.Clubs[moment.Club].Name,19,Ink);
        home.Name="biography-residence";
        home.SetMeta("address",moment.Residence);
        home.SetMeta("club",moment.Club.Value.ToString());
        var work=CareerUi($"job-{moment.Employment}");
        if (moment.Retired) work+="   /   "+T("Stepped back","Вне активной работы группы");
        OverviewLabel(card,work,17,Ink).Name="biography-job";
        if (moment.Nickname.Length>0)
            OverviewLabel(card,(moment.PublicName?T("Signature · ","Подпись · "):T("Private nickname · ","Личное прозвище · "))+moment.Nickname,
                17,Ink).Name="biography-alias";
        if (moment.Birthplace.Length>0)
            OverviewLabel(card,T("Born in · ","Место рождения · ")+moment.Birthplace,17,Ink).Name="biography-birth";
        if (moment.Portrait!=0)
            OverviewLabel(card,PortraitCaption(moment.Portrait),17,Ink).Name="biography-portrait";
        if (moment.Goal!=CareerAim.None)
            OverviewLabel(card,T("Goal · ","Цель · ")+AimTitle(moment.Goal),17,Burgundy).Name="biography-goal";
        if (_world.Career is not { } career || _simulator.PrivateProfileAt(career.CharacterId,moment) is not { } profile ||
            profile is {Legal:null,Description:null,PublicStatements.Count:0}) return;
        var fold=new FoldableContainer { Name="biography-particulars",Folded=true,
            Title=T("Profile at this point","Профиль на тот момент") };
        card.AddChild(fold);
        var body=new VBoxContainer {SizeFlagsHorizontal=SizeFlags.ExpandFill};
        fold.AddChild(body);
        void Row(string key,string heading,string value)
        {
            if(value.Length>0) OverviewLabel(body,heading+" · "+value,17,Ink).Name="biography-"+key;
        }
        if (profile.Legal?.Particulars is { } filed)
        {
            OverviewLabel(body,LongDate(profile.Legal.Day),17,Burgundy);
            Row("papers",T("Citizenships","Гражданства"),string.Join(", ",filed.Citizenships));
            CitizenshipLines(body,"biography-official",profile.Legal.Day,filed.Citizenships);
            Row("roots",T("Ancestry","Происхождение"),string.Join(", ",filed.Ancestries));
            if (filed.Citizenships.Length+filed.Ancestries.Length==0)
                OverviewLabel(body,T("Citizenship and ancestry unspecified","Гражданство и происхождение не указаны"),17,Ink);
        }
        if (profile.Description?.Description is { } cardAtDate)
        {
            OverviewLabel(body,LongDate(profile.Description.Day),17,Burgundy);
            Row("nation",T("National identity","Национальная идентичность"),cardAtDate.Nationality);
            Row("cultures",T("Cultures","Культуры"),string.Join(", ",cardAtDate.Cultures));
            Row("region",T("Regional ties","Связь с регионом"),cardAtDate.Region);
            if (cardAtDate.Politics!=PoliticalLife.Unspecified)
                Row("engagement",T("Political participation","Участие в политике"),Politics()[(int)cardAtDate.Politics]);
        }
        if (profile.PublicStatements.Count>0)
            BoldLabel(body,T("OPEN VIEWS AT THE TIME","ОТКРЫТЫЕ ПОЗИЦИИ НА ТОТ МОМЕНТ"),17,Burgundy);
        foreach (var position in profile.PublicStatements)
            Row("view-"+position.View.Topic,LongDate(position.Day),SelfSummary(position));
    }
}
