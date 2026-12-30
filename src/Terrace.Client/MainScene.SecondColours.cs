using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private ClubId? _otherTeam;
    private string OtherClubTitle(ClubFollowing side) => ClubTableName(side.Other) + " · " +
        (side.Response switch
        {
            ClubResponse.Follow => BiographyText("A second club","Ещё один клуб"),
            ClubResponse.Pause => BiographyText("On hold","Пауза"),
            _ => BiographyText("Following again","Снова болею")
        });

    private PassportStamp OtherStamp(PersonalCareer career,EventId source) =>
        _world.PassportStamps.Single(s => s.HistoryId == source && s.CharacterId == career.CharacterId);

    private void ClubStory(VBoxContainer note,HFlowContainer links,PersonalCareer career,ClubFollowing side)
    {
        PrintLine(note,BiographyText("Main club","Основной клуб"),ClubTableName(side.Primary));
        PrintLine(note,BiographyText("Also following","Дополнительная симпатия"),ClubTableName(side.Other));
        foreach (var home in new[]{true,false})
        {
            if (!home && side.FamilyStory is { } family)
            {
                var day = career.AwayDays.Single(d=>d.Outcome==side.Away);
                PrintLine(note,MatchDate(day.Day),BiographyText("At home · no admission","С семьёй дома · без билета"));
                RoomLink(links,BiographyText("Family day","День с семьёй"),()=>OpenLifeSource(side.Away)).Name="other-day";
                RoomLink(links,BiographyText("Club memory","История клуба"),()=>OpenLifeSource(family)).Name="other-origin";
                continue;
            }
            var stamp = OtherStamp(career,home ? side.Home : side.Away);
            PrintLine(note,MatchDate(stamp.Date),stamp.Ground);
            var name = home ? BiographyText("Home stamp","Домашний штамп") : BiographyText("Away stamp","Штамп выезда");
            RoomLink(links,name,() =>
            {
                _otherTeam = side.Other;
                VisitStorySource("travel-book");
                _showStoryStamp?.Invoke(stamp.FixtureId);
            }).Name = home ? "other-home" : "other-away";
        }
        if (side.Prior is { } prior)
            RoomLink(links,BiographyText("Previous entry","Предыдущая запись"),()=>OpenLifeSource(prior)).Name="other-prior";
    }

    private void BuildOtherClubs(VBoxContainer holder,PersonalCareer career)
    {
        if (!career.IsPersonalMode) return;
        var options = _simulator.OtherClubChoices();
        if (options.Count == 0) return;
        var item = options.FirstOrDefault(c => c.Team == _otherTeam) ?? options[0];
        var team = _world.Clubs[item.Team];
        var paper = DocumentSurface(holder,"ticket",Sheet,1,14,9);
        if (options.Count > 1)
        {
            var clubs = new OptionButton { Name="other-options", SizeFlagsHorizontal=SizeFlags.ExpandFill };
            foreach (var option in options)
            {
                clubs.AddItem(ClubTableName(option.Team));
                if (option.Team == item.Team) clubs.Select(clubs.ItemCount-1);
            }
            clubs.ItemSelected += index =>
            {
                _otherTeam = options[(int)index].Team;
                RefreshPersonalCareer();
                FocusCareer("other-options");
            };
            paper.AddChild(clubs);
        }
        var heading = Columns(paper,10);
        ClubPrint(heading,team,44);
        var side = item.Current ?? item.Choice;
        var title = BoldLabel(heading,item.Current == null ? ClubTableName(team.Id) : OtherClubTitle(side),21,Ink);
        title.Name = "other-team";
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var first = MatchDate(OtherStamp(career,side.Home).Date);
        var family = side.FamilyStory.HasValue;
        var second = MatchDate(family ? career.AwayDays.Single(d=>d.Outcome==side.Away).Day : OtherStamp(career,side.Away).Date);
        var primary = ClubTableName(side.Primary);
        if (family && career.Origin?.FormerTown?.Address(career) is { } past)
            OverviewLabel(paper,BiographyText($"Former home · {past.City}, {past.Country} · {past.From}–{past.Until}",
                $"Прежний дом · {past.City}, {past.Country} · {past.From}–{past.Until}"),17,Burgundy).Name="other-town";
        if (family)
            OverviewLabel(paper,BiographyText($"With {primary} · home stamp {first}. Followed the return with family on {second}.",
                $"За «{primary}» · штамп {first}. Ответный матч {second} провели дома с близкими."),17,Ink);
        else OverviewLabel(paper,BiographyText($"With {primary} · home {first}, away {second}",
            $"За «{primary}» · дома {first}, на выезде {second}"),17,Ink);
        if (item.Current == null)
            OverviewLabel(paper,BiographyText($"You can follow both. {primary} stays your main club. Your group stays the same.",
                $"Можно болеть за оба клуба. Ваш основной клуб — «{primary}». Состав группы не изменится."),17,MutedInk);
        else
        {
            var date = OverviewDate(side.On);
            BoldLabel(paper,primary+"   /   "+ClubTableName(team.Id)+" · "+FollowingLabel(career.OtherInterest(item.Team)),
                17,Burgundy).Name="other-strength";
            RoomLink(paper,BiographyText($"Diary · {date} · trips together {item.Visits}",
                $"Дневник · {date} · выездов за клуб {item.Visits}"),()=>OpenLifeSource(side.Record)).Name="other-source";
        }
        if (item.Pending is { } pending)
        {
            var match = _world.Fixtures.Single(f => f.Id == pending.FixtureId);
            BoldLabel(paper,MatchDate(match.Date)+" · "+FixtureLabel(match),18,Ink);
            OverviewLabel(paper,BiographyText($"Paid {Money(pending.Cost)} · day reserved",
                $"Оплачено {Money(pending.Cost)} · день занят"),17,Burgundy).Name="other-paid";
            TicketReturnControl(paper,pending.FixtureId,"other-return");
        }
        if (item.Next is { } next && item.Offer is { } offer)
        {
            Rule(paper,RuleInk,1);
            BoldLabel(paper,MatchDate(next.Date)+" · "+FixtureLabel(next),18,Ink);
            var rival = _simulator.UpcomingPersonalFixtures().FirstOrDefault(f => f.Date == next.Date);
            if (rival != null)
                OverviewLabel(paper,BiographyText("You will miss ","Придётся пропустить ")+FixtureLabel(rival),17,Burgundy);
            var cost = Money(offer.Cost);
            if (offer.UnavailableReason != null)
                OverviewLabel(paper,cost+" · "+CareerRestrictionText(offer.UnavailableReason),17,Burgundy);
            else RoomLink(paper,BiographyText($"Book express · {cost} · {offer.Hours} h",
                    $"Купить билет на экспресс · {cost} · {offer.Hours} ч"),
                ()=>RunCareerAction(()=>
                {
                    _simulator.VisitOtherClub(item);
                    return BiographyText($"Ticket paid · {cost}",$"Билет оплачен · {cost}");
                },"other-return")).Name="other-buy";
        }
        if (item.Visits > 0)
        {
            ConversationCard(paper,career,item.Team);
            ClubPost(paper,career,item.Team);
        }
        if (item.Choice is { } action)
        {
            var label = action.Response switch
            {
                ClubResponse.Follow when family && career.Origin?.FormerTown!=null =>
                    BiographyText("Follow the club from my old town","Болеть и за клуб из прежнего города"),
                ClubResponse.Follow when family => BiographyText("Share this family interest","Разделить семейную симпатию"),
                ClubResponse.Follow => BiographyText("Follow this club too","Болеть и за этот клуб"),
                ClubResponse.Pause => BiographyText("Take a break","Сделать перерыв"),
                _ => BiographyText("Follow again","Снова болеть за клуб")
            };
            RoomLink(paper,label,()=>RunCareerAction(()=>OtherClubTitle(_simulator.RecordClubChoice(action)),
                "other-source")).Name=action.Active() ? "other-follow" : "other-pause";
        }
        else if (!side.Active() && !career.IsRetired)
            OverviewLabel(paper,BiographyText("See the two clubs play again to reconsider.",
                "После новой очной встречи можно пересмотреть решение."),17,MutedInk);
    }
}
