using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private CharacterId? _tripFriend;

    private string ConversationTitle(ClubConversation talk) =>
        _world.Characters[talk.Friend].Name + " · " + (talk.Reply switch
        {
            ClubReply.Invite => BiographyText("An invitation","Приглашение"),
            ClubReply.Decline => BiographyText("Different priorities","Разные приоритеты"),
            _ => BiographyText("After the trip","После выезда")
        });

    private string ConversationWords(ClubConversation talk) => talk.Reply switch
    {
        ClubReply.Decline => BiographyText("“I'd rather leave it. Our side played that day too. That's where I wanted to see you.”",
            "«Давай без меня. В тот день и наши играли. Место на секторе было и для тебя»."),
        ClubReply.Invite => BiographyText("“Bring your ticket. I want to see what the away end looks like from their side.”",
            "«Захвати билет. Интересно, как выглядит выезд глазами их сектора»."),
        _ => BiographyText("You met to talk about the away end and the journey home. You got to know each other better.",
            "Обсудили гостевой сектор и дорогу домой. После встречи вы стали ближе.")
    };

    private void ConversationStory(VBoxContainer note,HFlowContainer links,PersonalCareer career,ClubConversation entry)
    {
        var row = Columns(note);
        AddCareerPortrait(row,_world.Characters[entry.Friend],86);
        var body = ColumnBody(row);
        OverviewLabel(body,ConversationWords(entry),19,Ink);
        var stamp = OtherStamp(career,entry.Admission);
        var missed = _world.Fixtures.Single(f=>f.Id==entry.Missed);
        PrintLine(note,MatchDate(stamp.Date),stamp.Ground);
        PrintLine(note,BiographyText("Missed game","Пропущенный матч"),FixtureLabel(missed));
        RoomLink(links,BiographyText("Away stamp","Штамп выезда"),()=>
        {
            _otherTeam = entry.Team;
            VisitStorySource("travel-book");
            _showStoryStamp?.Invoke(stamp.FixtureId);
        }).Name="talk-stamp";
        if (entry.Invitation is { } source)
            RoomLink(links,BiographyText("Invitation","Приглашение"),()=>OpenLifeSource(source)).Name="talk-invite";
    }

    private void ConversationCard(VBoxContainer paper,PersonalCareer career,ClubId team)
    {
        var offers = _simulator.ClubContacts(team);
        var last = career.Conversations?.LastOrDefault(c=>c.Team==team);
        if (offers.Count==0 && last==null) return;
        Rule(paper,RuleInk,1);
        if (last!=null)
        {
            var row = Columns(paper,10);
            AddCareerPortrait(row,_world.Characters[last.Friend],68);
            var body = ColumnBody(row);
            RoomLink(body,ConversationTitle(last),()=>OpenLifeSource(last.Record)).Name="talk-source";
            OverviewLabel(body,ConversationWords(last),17,Ink).Name="talk-result";
            if (last.Reply==ClubReply.Invite)
            {
                var until=last.Day.AddDays(ClubConversation.Window);
                var time = _world.CurrentDate>until ? BiographyText("Invitation expired","Время встречи прошло")
                    : BiographyText($"Meet from {OverviewDate(last.Day.AddDays(1))} through {OverviewDate(until)}",
                        $"Встреча с {OverviewDate(last.Day.AddDays(1))} по {OverviewDate(until)}");
                OverviewLabel(body,time,17,Burgundy).Name="talk-window";
            }
        }
        if (offers.Count == 0) return;
        var offer = offers.FirstOrDefault(e=>e.Friend==_tripFriend) ?? offers[0];
        if (offers.Count > 1)
        {
            var picker = new OptionButton { Name="talk-choice", SizeFlagsHorizontal=SizeFlags.ExpandFill };
            foreach (var e in offers)
            {
                picker.AddItem(_world.Characters[e.Friend].Name);
                if (e==offer) picker.Select(picker.ItemCount-1);
            }
            picker.ItemSelected += index =>
            {
                _tripFriend=offers[(int)index].Friend;
                RefreshPersonalCareer();
                FocusCareer("talk-choice");
            };
            paper.AddChild(picker);
        }
        var guest = _world.Characters[offer.Friend].Name;
        var compare = offer.Reply==ClubReply.Compare;
        if (!compare)
            OverviewLabel(paper,BiographyText("Your choice. Only one acquaintance will hear about the other away day.",
                "Можно оставить поездку в тайне или рассказать об этом выезде одному знакомому."),17,MutedInk);
        var title = compare ? BiographyText($"Meet · {guest} · 2 h",$"Встретиться · {guest} · 2 ч")
            : BiographyText($"Tell {guest} · 1 h",$"Рассказать · {guest} · 1 ч");
        var button = RoomLink(paper,title,()=>RunCareerAction(()=>
            ConversationTitle(_simulator.DiscussTrip(offer)),"talk-source"));
        button.Name=compare ? "talk-meet" : "talk-ask";
        int free = _simulator.PersonalFreeHours(offer.Day);
        button.Disabled = free < offer.Hours();
        if (button.Disabled)
            OverviewLabel(paper,BiographyText($"Free today · {free} h",$"Сегодня свободно · {free} ч"),17,Burgundy);
    }
}
