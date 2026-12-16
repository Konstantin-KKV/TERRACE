using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string ClubReasonText(ClubReason why) => why switch
    {
        ClubReason.Hometown => BiographyText("My hometown club","Клуб родного города"),
        ClubReason.Chosen => BiographyText("My own choice","Личный выбор"),
        _ => BiographyText("A family tradition","Семейная традиция")
    };

    private void OriginCard(VBoxContainer holder,PersonalCareer career)
    {
        if (!career.IsPersonalMode) return;
        if (career.Origin is { } recorded)
        {
            RoomLink(holder,ClubReasonText(recorded.Reason)+" · "+OverviewDate(recorded.On),
                ()=>OpenLifeSource(recorded.Record)).Name="origin-source";
            return;
        }
        if (_simulator.PreviewClubOrigin(ClubReason.Chosen) == null) return;
        var options = new VBoxContainer { Visible=false };
        var opener = RoomLink(holder,BiographyText("Why this club?","Почему этот клуб?"),()=>
        {
            options.Visible=!options.Visible;
            if (options.Visible) FocusCareer("origin-reason");
        });
        opener.Name="origin-open";
        holder.AddChild(options);
        var actor = _world.Characters[career.CharacterId];
        var city = _world.Clubs[actor.ClubAffinity].City;
        PrintLine(options,BiographyText("Club city","Город клуба"),AtlasCityLabel(city));
        PrintLine(options,BiographyText("Living in","Место жительства"),AtlasCityLabel(actor.Locality ?? city));
        var offers = new[]{ClubReason.Hometown,ClubReason.Chosen,ClubReason.Family}
            .Select(_simulator.PreviewClubOrigin).Where(e=>e!=null).ToArray();
        var reasons = new OptionButton { Name="origin-reason", SizeFlagsHorizontal=SizeFlags.ExpandFill };
        options.AddChild(reasons);
        reasons.AddItem(BiographyText("Choose a memory","Выбрать воспоминание"));
        foreach (var claim in offers) reasons.AddItem(ClubReasonText(claim.Reason));
        var free = _simulator.PersonalFreeHours(_world.CurrentDate);
        var words = OverviewLabel(options,"",17,MutedInk);
        var save = RoomLink(options,BiographyText("Record once · 1 h","Записать один раз · 1 ч"),()=>
        {
            if (reasons.Selected<=0 || reasons.Selected>offers.Length) return;
            var picked=offers[reasons.Selected-1];
            RunCareerAction(()=>ClubReasonText(_simulator.RecordClubOrigin(picked).Reason),"origin-source");
        });
        save.Name="origin-save";
        void Preview(long index)
        {
            save.Disabled=index==0 || free<1;
            var why = index == 0 ? (ClubReason?)null : offers[(int)index-1].Reason;
            words.Text = why switch
            {
                ClubReason.Family => BiographyText("Spending an away match at home can open up another family interest.",
                    "Если провести выездной матч дома, можно узнать о другой семейной симпатии."),
                ClubReason.Hometown => BiographyText($"My hometown is {AtlasCityLabel(city)}. My address stays the same.",
                    $"Мой родной город — {AtlasCityLabel(city)}. Место жительства останется прежним."),
                ClubReason.Chosen => BiographyText("I chose this side myself, wherever I live.",
                    "Место жительства не влияет на мой выбор клуба."),
                _ => BiographyText("Private entry. Your main club stays the same.",
                    "Личная запись. Основной клуб останется прежним.")
            };
            if (offers.Length<3) words.Text += BiographyText(" A family visit unlocks a family memory.",
                " Для семейной истории сначала проведите время с близкими.");
            if (free<1) words.Text += BiographyText(" No free hour today."," Сегодня нет свободного часа.");
        }
        reasons.ItemSelected+=Preview;
        Preview(0);
    }

    private void OriginStory(VBoxContainer note,HFlowContainer links,PersonalCareer career,ClubOrigin origin)
    {
        var team = _world.Clubs[origin.Primary];
        var row=Columns(note,10);
        ClubPrint(row,team,60);
        var body=ColumnBody(row);
        BoldLabel(body,team.Name,20,Ink);
        OverviewLabel(body,ClubReasonText(origin.Reason),18,Burgundy);
        var actor = _world.Characters[career.CharacterId];
        PrintLine(note,origin.Reason==ClubReason.Hometown ? BiographyText("Hometown","Родной город") :
            BiographyText("Club city","Город клуба"),AtlasCityLabel(team.City));
        PrintLine(note,BiographyText("Living in now","Сейчас живу"),AtlasCityLabel(actor.Locality ?? team.City));
        var stamp=OtherStamp(career,origin.Home);
        RoomLink(links,BiographyText("Home stamp","Домашний штамп"),()=>
        {
            VisitStorySource("travel-book");
            _showStoryStamp?.Invoke(stamp.FixtureId);
        }).Name="origin-stamp";
        if (origin.Visit is { } visit)
        {
            var date=MatchDate(career.Activities.Single(a=>a.RecordId==visit).On);
            RoomLink(links,BiographyText("Family visit · ","Встреча с близкими · ")+date,()=>OpenLifeSource(visit)).Name="origin-family";
        }
    }
}
