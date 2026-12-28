using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private readonly VBoxContainer _eventCrew=new(){Name="event-crew"};

    private (string Text,EventId Source)? MemberShift(OrganizationId owner,CharacterId member)
    {
        if(_world.Career?.IsPersonalMode==true || owner!=_world.SelectedOrganizationId ||
            EventTeam.Credits(_world,owner,_world.CurrentDate).Where(s=>s.Job.Worker==member)
                .MaxBy(s=>s.Day) is not {} last) return null;
        var line=MatchDate(last.Day)+"   /   "+CrewTitle(last.Job.Task)+"   /   "+
            ShiftOutput(last.Meeting.Kind,last.Job.Output());
        var pressure=_simulator.VolunteerPressure(owner,member,_world.CurrentDate);
        if(pressure!=0) line+="\n"+(pressure>0
            ? BiographyText("Three solo shifts in 90 days. Further missed away trips could prompt a departure.",
                "Три смены в одиночку за 90 дней. Если снова не хватит мест на выезд, выше риск ухода.")
            : BiographyText("A regular shift partner helps keep this member involved when away seats run short.",
                "Постоянный напарник помогает остаться в группе, даже когда на выезды не хватает мест."));
        return (line,last.Report);
    }

    private string CrewTitle(CrewTask task)=>task switch
    {
        CrewTask.Artwork=>BiographyText("Artwork","Оформление"),
        CrewTask.Camera=>BiographyText("Photography","Фотосъёмка"),
        CrewTask.Dispatch=>BiographyText("Deliveries","Доставка"),
        CrewTask.Table=>BiographyText("Packing","Сбор наборов"),
        CrewTask.Host=>BiographyText("Coordination","Координация"),
        _=>BiographyText("Accounts","Учёт расходов")
    };

    private string ShiftOutput(CommunityEventKind kind,int amount)=>kind switch
    {
        CommunityEventKind.Culture=>BiographyText("Stories +","Истории +")+amount,
        CommunityEventKind.Charity=>BiographyText("Parcels +","Наборы +")+amount,
        _=>BiographyText("Team performance +","Результат команды +")+amount
    };

    private string CrewLine(CommunityEvent meeting,CrewJob job,bool closed)
    {
        var terms=CrewJob.Terms(job.Task);
        var status=closed && meeting.Outcome is {} result ?
            job.Status(result.Participants,result.Result==CommunityEventResult.Completed) switch
            {
                TaskResult.Delivered=>ShiftOutput(meeting.Kind,job.Output()),
                TaskResult.Absent=>BiographyText("Absent","Пропуск смены"),
                _=>BiographyText("Too few participants","Не хватило людей")
            } : BiographyText("Confirmed","Смена принята");
        return $"{CrewTitle(job.Task)} · {CharacterName(job.Worker)}   /   {terms.Hours}"+
            BiographyText(" h"," ч")+$" · −{Money(job.Cost())}   /   {status}"+
            (job.Appeal is {} request ? " · "+DivisionCallName(request) : "");
    }

    private string DivisionCallName(DivisionAppeal request)=>request.Promoted
        ? BiographyText("Promotion photo prints","Фотопечать к повышению")
        : BiographyText("Relegation food appeal","Сбор помощи после вылета");

    private string CrewRecord(VisibleHistoryEntry entry)
    {
        if(_world.History.Find(h=>h.Id==entry.Id) is not {} paper) return null;
        var meeting=_world.CommunityEvents.Find(m=>m.Id.Value==paper.RelatedEntityIds.ElementAt(1));
        var job=meeting?.Team?.Jobs.FirstOrDefault(j=>j.Materials==paper.RelatedEntityIds.ElementAt(5));
        return job==null ? null : MatchDate(meeting!.EventDate)+"   /   "+CrewLine(meeting,job,paper.Type==CrewJob.Closed);
    }

    private void DrawEventCrew(CommunityEventId? selected)
    {
        ClearChildren(_eventCrew);
        _eventCrew.Visible=false;
        if(selected is not {} id || _world.CommunityEvents.Find(e=>e.Id==id &&
            e.OrganizationId==GetSelectedOrganization().Id) is not {} meeting) return;
        var offers=_simulator.CrewOffers(id);
        if(offers.Length==0 && meeting.Team==null) return;
        _eventCrew.Visible=true;
        string T(string en,string ru)=>BiographyText(en,ru);
        var lead=meeting.Team?.Lead ?? offers[0].Lead;
        var heading=CultureLabel(_eventCrew);
        heading.Text=T("Volunteer shifts","Волонтёры")+"   /   "+MatchDate(meeting.EventDate)+
            T("   ·   Organiser ","   ·   Организатор ")+CharacterName(lead)+
            (offers.Length==0 ? "" : T("   /   Supplies paid on assignment","   /   Материалы оплачиваются сразу"));
        heading.AddThemeColorOverride("font_color",TerraceDesign.Text);
        foreach(var job in meeting.Team?.Jobs ?? [])
        {
            if(job.Appeal is {} request)
            {
                var links=Columns(_eventCrew);
                RoomLink(links,T("Division ruling","Смена дивизиона"),()=>OpenArchiveRecord(request.Decision)).Name="appeal-ruling";
                RoomLink(links,T("Earlier shift","Прошлая смена"),()=>OpenArchiveRecord(request.PriorShift)).Name="appeal-previous";
            }
            var closed=meeting.Outcome!=null;
            var line=Columns(_eventCrew);
            var note=CultureLabel(line);
            note.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            note.Text=CrewLine(meeting,job,closed);
            note.AddThemeColorOverride("font_color",TerraceDesign.Text);
            note.Name="crew-result-"+job.Task;
            RoomLink(line,T("Record","Запись"),()=>OpenArchiveRecord(job.Paper(meeting,lead,closed).Id))
                .Name="crew-paper-"+job.Task;
        }
        if(offers.Length==0) return;
        var row=Columns(_eventCrew);
        var roles=offers.Select(o=>o.Job.Task).Distinct().ToArray();
        var people=offers.Select(o=>o.Job.Worker).Distinct().ToArray();
        var role=StudyOptions(row,"crew-role",T("Work","Задача"),roles.Select(CrewTitle).ToArray());
        var person=StudyOptions(row,"crew-worker",T("Member","Участник"),people.Select(p=>CharacterName(p)).ToArray());
        var detail=CultureLabel(_eventCrew);
        detail.Name="crew-details";
        detail.AddThemeColorOverride("font_color",TerraceDesign.Text);
        CrewOffer Offer()=>offers.Single(o=>o.Job.Worker==people[person.Selected] && o.Job.Task==roles[role.Selected]);
        var take=RoomLink(row,"",()=>
        {
            var offered=Offer();
            RunCultureAction(()=>
            {
                var job=_simulator.AssignCrew(offered);
                return CrewLine(meeting,job,false);
            });
        });
        take.Name="crew-book";
        void Refresh()
        {
            var option=Offer();
            var job=option.Job;
            var terms=CrewJob.Terms(job.Task);
            var why=option.Block switch
            {
                CrewBlock.Player=>T("Personal time stays with the player","Своим временем распоряжается игрок"),
                CrewBlock.AvailableElsewhere=>T("Unavailable this day","В этот день занят"),
                CrewBlock.AlreadyWorking=>T("Already on duty","Уже есть смена"),
                CrewBlock.FullWeek=>T("Weekly limit exceeded","Смена превысит недельный лимит"),
                CrewBlock.Rest=>T("Taking a break","Отдыхает от дежурств"),
                CrewBlock.Declined=>T("Declined this task","Отказ от задания"),
                CrewBlock.Cost=>T("Insufficient funds","В кассе не хватает денег"),
                _=>T("If delivered · ","При выполнении · ")+ShiftOutput(meeting.Kind,job.Output())
            };
            var skill=job.Skilled ? LocalizedSkill(terms.Skill) : T("Practice","Практика");
            detail.Text=T($"Booked {option.Assigned}/{CrewJob.Limit} h in 7 days · shift {terms.Hours} h",
                $"Занято {option.Assigned}/{CrewJob.Limit} ч за 7 дней · смена {terms.Hours} ч")+
                $"   /   {skill} · "+T($"{job.Experience} in role · {job.Missed} missed",
                    $"по задаче {job.Experience} · пропусков {job.Missed}")+"   /   "+why;
            take.Text=T("Assign −","Поручить −")+Money(terms.Materials);
            take.TooltipText=T("Assign this shift and pay now. Supplies are spent even if the event falls through.",
                "Поручить смену и оплатить сейчас. Если встреча сорвётся, затраты на материалы не вернутся.");
            take.Disabled=option.Block!=null;
        }
        void PickWorker()
        {
            var next=offers.FirstOrDefault(o=>o.Job.Task==roles[role.Selected] && o.Block==null);
            person.Select(next==null ? 0 : Array.IndexOf(people,next.Job.Worker));
            Refresh();
        }
        role.ItemSelected+=_=>PickWorker();
        person.ItemSelected+=_=>Refresh();
        role.Select(Array.IndexOf(roles,(offers.FirstOrDefault(o=>o.Block==null) ?? offers[0]).Job.Task));
        PickWorker();
    }
}
