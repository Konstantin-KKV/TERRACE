using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    private string PracticeAnswer(string reply,IReadOnlyCollection<Guid> links)
    {
        var pupil=CharacterName(new(links.ElementAt(1)));
        var mentor=CharacterName(new(links.ElementAt(2)));
        var first=_world.MatchdayPlans.First(p=>p.Id.Value==links.ElementAt(5));
        var place=_world.VenueOf(_world.Fixtures.First(f=>f.Id==first.FixtureId)).Ground;
        string heading=MatchDate(first.Outcome!.ResolvedOn)+" · "+place+"\n";
        var amount=Money(first.Cost);
        int people=first.Outcome.Attendance;
        var point=first.Venue==MatchdayVenue.Away
            ? BiographyText($"Trip cost {amount} for {people}. Check who is travelling before choosing a fare.",
                $"Выезд обошёлся в {amount} на {people} чел. До выбора тарифа стоит уточнить состав.")
            : BiographyText($"Materials cost {amount}. Plan the work for the {people} who turned up.",
                $"На материалы ушло {amount}. Работу стоит распределять по числу пришедших — {people}.");
        return heading + (reply switch {
            nameof(PracticeReply.Compare) => BiographyText(
                $"{pupil} and {mentor} compared their accounts of the same shift. The pupil took the advice.",
                $"{pupil} и {mentor} сверили записи. Доверие к советам наставника выросло."),
            nameof(PracticeReply.LearnerLeads) => BiographyText(
                $"{pupil} led the review. {mentor} listened and now trusts the pupil with more responsibility.",
                $"Разбор ведёт {pupil}. После разговора {mentor} охотнее доверяет самостоятельную работу."),
            _ => BiographyText(
                $"{pupil} chose an independent account. {mentor} was not there to compare notes.",
                $"{pupil} выбирает самостоятельный разбор. На этой смене наставника не было.")
        }) + (reply==nameof(PracticeReply.Independent) ? "" : "\n"+point);
    }

    private void AddPracticeConversation(Container parent,IndependentRole role)
    {
        if (PracticeConversation.Filed(_world,role) is { } entry)
        {
            var line=OverviewLabel(parent,PracticeAnswer(entry.Description,entry.RelatedEntityIds),19,Ink);
            line.Name="practice-advice-answer";
            line.SetMeta("reply",entry.Description);
            RoomLink(parent,BiographyText("Review in the archive","Разбор в архиве"),
                ()=>OpenArchiveRecord(entry.Id)).Name="practice-advice-source";
            return;
        }
        if (_simulator.PracticeAdvice(role.Group,role.Learner) is not { } choice) return;
        var mentor=CharacterName(role.Mentor);
        var field=LocalizedSkill(role.Interest);
        var note=OverviewLabel(parent,BiographyText(
            $"{mentor} · "+(choice.Both ? "Both were there." : "The mentor missed this shift.")+
            $" The apprentice chose {field}. The second shift is still required.",
            $"{mentor} · "+(choice.Both ? "Есть общая смена." : "Наставника на смене не было.")+
            $" Личный выбор — {field}. Вторая смена всё равно нужна."),18,Ink);
        note.Name="practice-advice-offer";
        note.SetMeta("both",choice.Both);
        void Ask(bool floor)
        {
            try
            {
                var response=_simulator.DiscussPractice(choice,floor);
                RefreshAll();
                _statusLabel.Text=PracticeAnswer(response.Description,response.RelatedEntityIds).Split('\n')[1];
            }
            catch (InvalidOperationException)
            {
                RefreshAll();
                _statusLabel.Text=BiographyText("The opportunity has passed.","Время для разбора прошло.");
            }
        }
        RoomLink(parent,BiographyText("Invite both to compare notes","Предложить сверить записи"),()=>Ask(false))
            .Name="practice-advice-compare";
        RoomLink(parent,BiographyText("Let the apprentice lead","Предложить вести разбор"),()=>Ask(true))
            .Name="practice-advice-lead";
    }
}
