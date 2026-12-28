using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string FollowingLabel(ClubInterest interest) => interest switch
    {
        ClubInterest.Paused=>BiographyText("On hold","На паузе"),
        ClubInterest.Travelling=>BiographyText("First trip with this club","Первый выезд за клуб"),
        ClubInterest.Regular=>BiographyText("Regular supporter","Постоянный интерес"),
        _=>BiographyText("Following results","Слежу за результатами")
    };

    private string LetterByline(ClubLetter post,bool reply)
    {
        var name=CharacterName(post.Reader);
        if (!reply) return BiographyText($"My notes for {name}",$"Мои записи для {name}");
        return post.Cutting?.Returned==true ? BiographyText($"A cutting from {name}",$"Вырезка от {name}") :
            BiographyText($"Correspondence with {name} ended",$"Переписка с {name} завершилась");
    }

    private void LetterDetails(VBoxContainer note,HFlowContainer links,ClubLetter mail,bool reply)
    {
        var club=_world.Clubs[mail.Team].Name;
        PrintLine(note,BiographyText("Main club","Основной клуб"),_world.Clubs[_world.Characters[mail.Reader].ClubAffinity].Name);
        PrintLine(note,BiographyText("Other club","Второй клуб"),club);
        if (reply && mail.Cutting is {} cut)
        {
            if (cut.Returned)
            {
                var game=_world.Fixtures.Single(f=>f.Id==cut.Match);
                PrintLine(note,FixtureLabel(game),$"{game.Result.Value.HomeGoals}–{game.Result.Value.AwayGoals}");
                OverviewLabel(note,BiographyText("This result came by post. The letter adds no passport stamp.",
                    "Результат пришёл по почте. В паспорт этот матч не попадёт."),17,Ink);
            }
            else OverviewLabel(note,BiographyText("You lost touch before the next game.","До следующей игры связь прервалась."),17,Ink);
            RoomLink(links,BiographyText("My letter","Моё письмо"),()=>OpenLifeSource(mail.Record)).Name="cutting-original";
        }
        else OverviewLabel(note,BiographyText("I sent a copy of my notes from the away end. A reply depends on the next result against a third club.",
            "Копия заметок с гостевой трибуны отправлена. Теперь ждём матча с третьей командой."),17,Ink);
        RoomLink(links,BiographyText("Our meeting","Наша встреча"),()=>OpenLifeSource(mail.Meeting)).Name="cutting-meeting";
    }

    private void ClubPost(VBoxContainer paper,PersonalCareer career,ClubId team)
    {
        if (career.Conversations==null) return;
        foreach (var meeting in career.Conversations.Where(m=>m.Team==team && m.Reply==ClubReply.Compare))
        {
            if (career.ClubLetters?.Find(p=>p.Meeting==meeting.Record) is {} mail)
            {
                var id=mail.Cutting?.Record ?? mail.Record;
                var day=mail.Cutting?.On ?? mail.Sent;
                var title=LetterByline(mail,mail.Cutting!=null)+"   /   "+OverviewDate(day);
                RoomLink(paper,title,()=>OpenLifeSource(id)).Name="club-post-source";
                var name=CharacterName(mail.Reader);
                var state=mail.Interest(_world.CurrentDate);
                var status=state==ClubInterest.Paused ? BiographyText("No longer following","Больше не следит") :
                    state==ClubInterest.Regular ? BiographyText("Follows the club regularly","Регулярно следит за клубом") :
                    BiographyText("Waiting for the next result","Ждёт следующего результата");
                OverviewLabel(paper,name+"  ·  "+status,17,Ink).Name="club-post-reader";
                continue;
            }
            if (_simulator.PreviewClubLetter(meeting.Record) is not {} choice) continue;
            var recipient=CharacterName(meeting.Friend);
            var until=MatchDate(meeting.Day.AddDays(System.Math.Min(ClubLetter.Days,System.DateOnly.MaxValue.DayNumber-meeting.Day.DayNumber)));
            var button=RoomLink(paper,BiographyText($"Send notes to {recipient} · 1 h · by {until}",
                $"Отправить записи · {recipient} · 1 ч · до {until}"),()=>RunCareerAction(()=>
                    LetterByline(_simulator.SendClubLetter(choice),false),"club-post-source"));
            button.Name="club-post-send";
            SetAvailability(button,_simulator.PersonalFreeHours(_world.CurrentDate)>=ClubLetter.Hours ? null :
                BiographyText("You need a free hour.","Нужен свободный час."));
        }
    }
}
