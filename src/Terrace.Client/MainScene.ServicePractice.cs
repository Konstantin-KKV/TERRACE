using Godot;
using System;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    private void MemberServiceTrail(Container page,OrganizationId group,CharacterId person,DateOnly through)
    {
        if (_world.Career?.IsPersonalMode == true || group != GetSelectedOrganization().Id) return;
        BookingHistory(page,group,person,through,null,"member-service");
        var tracks = ServiceRecord.ForTeam(_world,group,through).Where(r => r.Member == person).ToList();
        if (tracks.Count == 0) return;
        var receipts = tracks.SelectMany(r => r.Days).OrderByDescending(d => d.Day).ThenBy(d => d.Source.Value).ToList();
        var summary = string.Join("   /   ",tracks.Select(t => LocalizedSkill(t.Skill) + " · " +
            BiographyText($"{t.Days.Count} days",$"дней участия {t.Days.Count}")));
        CareerKicker(page,BiographyText("THROUGH THE YEARS","ВКЛАД ЗА НЕСКОЛЬКО ЛЕТ"),Burgundy);
        OverviewLabel(page,CharacterName(person) + "   /   " + summary,18,Ink).Name = "service-profile";
        var line = Columns(page,10);
        var dates = new OptionButton { Name = "service-timeline" };
        foreach (var day in receipts) dates.AddItem(MatchDate(day.Day) + " · " + (day.Role is {} task ? CrewTitle(task) : LocalizedSkill(day.Skill)));
        line.AddChild(dates);
        var open = SeasonLink(line,BiographyText("Read project","Читать о проекте"),"service-open",
            () => OpenArchiveRecord(receipts[dates.Selected].Report ?? receipts[dates.Selected].Source));
        open.SetMeta("source",(receipts[0].Report ?? receipts[0].Source).Value.ToString());
        dates.ItemSelected += i => open.SetMeta("source",(receipts[(int)i].Report ?? receipts[(int)i].Source).Value.ToString());
    }

    private string PracticeEntry(CareerCommitment item,CharacterId owner)
    {
        if (item.Kind != CareerCommitmentKind.MeetSupporter || item.Subject != null
            || _world.Career?.CharacterId != owner || item.Counterpart is not { } teacher
            || item.OrganizationId is not { } group) return null;
        var lesson = _world.History.FindLast(h => h.Type == ServiceRecord.Lesson && h.RestrictedTo is { Count: 0 }
            && h.RelatedEntityIds.ElementAt(3) == item.RecordId.Value);
        if (lesson == null) return null;
        var record = ServiceRecord.ForTeam(_world,group,item.On.AddDays(-1))
            .First(r => r.Member == teacher && r.Days[^1].Source.Value == lesson.RelatedEntityIds.Last());
        var name = CharacterName(teacher);
        var skill = LocalizedSkill(record.Skill);
        if(record.SharedTask(owner) is {} task) skill+=" · "+CrewTitle(task);
        return BiographyText($"Learned from {name} · {skill} · 2 h",$"Занятие с {name} · новый навык «{skill}» · 2 ч");
    }

    private void AnnualPractice(Container stage,int year)
    {
        var career = _world.Career;
        var receipt = _world.History.FindLast(h => h.Type == ServiceRecord.Lesson && h.Date.Year == year
            && h.RestrictedTo is { Count: 0 } && h.RelatedEntityIds.First() == career.CharacterId.Value);
        if (receipt != null)
        {
            var meeting = career.Commitments.Single(c => c.RecordId.Value == receipt.RelatedEntityIds.ElementAt(3));
            OverviewLabel(stage,MatchDate(receipt.Date) + " · " + PracticeEntry(meeting,career.CharacterId),18,Ink)
                .Name = "practice-completed";
        }
        if (year != _world.CurrentDate.Year) return;
        var offers = _simulator.ServicePractices();
        if (offers.Count == 0) return;
        var column = ColumnBody(stage);
        var text = OverviewLabel(column,"",18,Ink);
        var current = offers[0];
        var accept = SeasonLink(column,"","practice-accept",() =>
        {
            var chosen = current;
            RunCareerAction(() =>
            {
                _simulator.AttendServicePractice(chosen);
                return BiographyText("Practice recorded.","Занятие записано в дневник.");
            });
        });
        void Select(int position)
        {
            current = offers[position];
            var dates = $"{current.First.Year}–{current.Latest.Year}";
            var teacher = CharacterName(current.Teacher);
            var team = _world.Organizations[current.Group].Name;
            text.Text = BiographyText($"{teacher} · {team} · {current.Days} project days in {dates}. You worked together.",
                $"{teacher} · {team} · дней участия за {dates} гг. — {current.Days}. Вы работали вместе.");
            accept.Text = BiographyText($"Learn from {teacher} · {LocalizedSkill(current.Skill)} · 2 h",
                $"Занятие с {teacher} · {LocalizedSkill(current.Skill)} · 2 ч");
            if (current.Task is {} task)
                text.Text+=" "+BiographyText("Shared work · ","Общая работа · ")+CrewTitle(task);
            text.Name="practice-source";
            if (!current.HasTime) accept.Text += BiographyText(" · No free time"," · Не хватает времени");
            accept.Disabled = !current.HasTime;
            accept.SetMeta("teacher",current.Teacher.Value.ToString());
        }
        if (offers.Count > 1)
        {
            var pick = new OptionButton { Name = "practice-teacher" };
            foreach (var o in offers) pick.AddItem($"{CharacterName(o.Teacher)} · {LocalizedSkill(o.Skill)}");
            column.AddChild(pick);
            column.MoveChild(pick,0);
            pick.ItemSelected += i => Select((int)i);
        }
        Select(0);
    }
}
