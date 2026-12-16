using Godot;
using System;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    private void ArchiveRequestLink(Container links)
    {
        if (_simulator.PendingArchiveReturn() is not { } letter) return;
        RoomLink(links,BiographyText("Joint record · 1h","Запись вдвоём · 1 ч"),() =>
        {
            if (_careerGroup != letter.Group)
            {
                _careerGroup = letter.Group;
                RefreshPersonalCareer();
            }
            ReadPaper(_journalDesk,"membership");
        }).Name = "jump-archive-return";
    }

    private string ReturnCredit(HistoricalEvent receipt)
    {
        var ids = receipt.RelatedEntityIds.ToArray();
        var story = _world.History.First(e => e.Id.Value == ids[3]);
        var old = _world.PassportStamps.First(p => p.HistoryId.Value == story.RelatedEntityIds.ElementAt(5));
        var first = _world.PassportStamps.First(p => p.HistoryId.Value == ids[5]);
        var last = _world.PassportStamps.First(p => p.HistoryId.Value == ids[6]);
        var name = CharacterName(new(ids[0]));
        var pupil = CharacterName(new(ids[1]));
        return BiographyText($"{name} and {pupil} signed the account of {old.Ground}. First visit in the lesson {old.Date:dd.MM.yyyy}. Together on {first.Date:dd.MM.yyyy} and {last.Date:dd.MM.yyyy}.",
            $"{name} и {pupil} подписали рассказ о трибуне {old.Ground}. В основе рассказа матч {old.Date:dd.MM.yyyy}. Вместе вернулись туда {first.Date:dd.MM.yyyy} и {last.Date:dd.MM.yyyy}.");
    }

    private void BuildArchiveReturn(VBoxContainer desk,PersonalCareer career,Organization group)
    {
        if (_simulator.PendingArchiveReturn() is not { } request || request.Group != group.Id)
        {
            var recent = _world.History.FindLast(h => h.Type == ArchiveReturn.Signed &&
                h.RestrictedTo?.Contains(group.Id) == true && h.RelatedEntityIds.First() == career.CharacterId.Value);
            if (recent != null)
            {
                OverviewLabel(desk,ReturnCredit(recent),18,Ink).Name = "archive-return-receipt";
                Rule(desk,RuleInk,1);
            }
            return;
        }
        var ground = request.Original.Ground;
        var shared = $"{request.First.Date:dd.MM.yyyy} · {request.Second.Date:dd.MM.yyyy}";
        var member = _world.Characters[request.Pupil];
        var row = Columns(desk,14);
        row.Name = "archive-return-desk";
        var photo = request.Second.Venue == MatchdayVenue.Away
            ? TerraceKitArt.Photo("world_station_platform") : PhaseSixArt.Environment("gallery");
        MemberPrint(row,"archive-return-ground",photo,ground,shared,176,28,.8f);
        var sheet = ColumnBody(row,1.9f);
        var title = Columns(sheet,12);
        AddCareerPortrait(title,member,78);
        var heading = ColumnBody(title);
        BoldLabel(heading,member.Name + BiographyText("   /   Reply by ","   /   Ответ до ") + MatchDate(request.Until),20,Burgundy).Name = "archive-return-sender";
        OverviewLabel(heading,BiographyText(
            $"You taught me about {ground} from the match on {request.Original.Date:dd.MM.yyyy}. Since taking office I’ve stood there with you twice. Shall we sign that account together?",
            $"Вы рассказывали мне о матче {request.Original.Date:dd.MM.yyyy} на {ground}. С тех пор как я руковожу группой, мы дважды бывали там вместе. Подпишем эту историю вдвоём?"),18,Ink);
        OverviewLabel(sheet,BiographyText("The group gets both names and the three dates. This passport note stays private.",
            "В архив группы попадут оба имени и три даты. Заметка в паспорте останется личной."),17,MutedInk);
        var note = new LineEdit { Name = "archive-return-note",Text = $"{ground} · {shared}",
            MaxLength = PassportKeepsake.MaximumCaptionLength, AccessibilityName = BiographyText("Private note","Личная заметка") };
        sheet.AddChild(note);
        var actions = new HFlowContainer();
        sheet.AddChild(actions);
        void Answer(bool sign) => RunCareerAction(() =>
        {
            _simulator.AnswerArchiveReturn(request,sign,note.Text);
            return sign ? BiographyText("Signed. Your note is in the passport.","Подписано. Заметка сохранена в паспорте.")
                : BiographyText("Declined privately.","Ответ остался личным.");
        },"read-membership");
        var sign = AddButton(actions,BiographyText("Co-sign · 1h","Подписать · 1 ч"),() => Answer(true));
        sign.Name = "archive-return-sign";
        var busy = _simulator.PersonalFreeHours(_world.CurrentDate) < 1;
        if (busy) OverviewLabel(sheet,BiographyText("You need a free hour.","Нужен свободный час."),17,Burgundy);
        string Reason() => busy ? BiographyText("You need a free hour.","Нужен свободный час.")
            : string.IsNullOrWhiteSpace(note.Text) || note.Text.Any(char.IsControl)
                ? BiographyText("Write a private note.","Добавьте личную заметку.") : null;
        note.TextChanged += _ => SetAvailability(sign,Reason());
        SetAvailability(sign,Reason());
        SeasonLink(actions,BiographyText("Decline","Отказаться"),"archive-return-pass",() => Answer(false));
        Rule(desk,RuleInk,1);
    }
}
