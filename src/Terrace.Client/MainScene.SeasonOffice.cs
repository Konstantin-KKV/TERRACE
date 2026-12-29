using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string OfficeKind(string key) => key switch
    {
        SeasonOffice.Appointed => BiographyText("Away list delegated", "Передача списка на выезд"),
        SeasonOffice.Withdrawn => BiographyText("List returned to council", "Список вернули совету"),
        SeasonOffice.Delivered => BiographyText("Passenger list confirmed", "Список поездки подтверждён"),
        SeasonOffice.Short => BiographyText("Unconfirmed places", "Неподтверждённые места"),
        SeasonOffice.FollowUp => BiographyText("Previous trip follow-up", "После прошлого выезда"),
        SeasonOffice.OnShift => BiographyText("Other duties this week", "Занят на этой неделе"),
        SeasonOffice.Delayed => BiographyText("Missed deadline", "Пропущен срок"),
        SeasonOffice.Refused => BiographyText("Delegate withdrew", "Отказ координатора"),
        SeasonOffice.Failed => BiographyText("Vacant duty", "Выезд без ответственного"),
        SeasonOffice.Veteran => BiographyText("Home mentor", "Наставник на трибуне"),
        SeasonOffice.Retired => BiographyText("Retired from duties", "Завершение дежурств"),
        SeasonOffice.Joined => BiographyText("Section volunteer", "Помощник сектора"),
        SeasonOffice.Leave => BiographyText("Season away", "Перерыв в участии"),
        SeasonOffice.Returned => BiographyText("Returned to the group", "Возвращение в группу"),
        SeasonOffice.Resigned => BiographyText("Voluntary departure", "Выход из группы"),
        SeasonOffice.Dispute => BiographyText("Request for a place", "Обращение о месте в поездке"),
        SeasonOffice.Repaired => BiographyText("Back on the road", "Снова на выезде"),
        _ => key
    };

    private string OfficeText(HistoricalEvent h)
    {
        if (!_russian) return h.Description;
        if (h.Type == SeasonOffice.Short)
            return $"Не удалось подтвердить мест по оплаченному заказу — {h.RelatedEntityIds.Count - 2}. Не хватило помощников на выезд.";
        var why = h.Type switch
        {
            SeasonOffice.Appointed => "Список поездки поручен координатору. Расходы по-прежнему утверждает совет.",
            SeasonOffice.Withdrawn => "Список поездки снова ведёт совет.",
            SeasonOffice.Delivered => "Координатор подтвердил список поездки.",
            SeasonOffice.Failed => "Нужна замена. Нет руководителя или координатор не едет.",
            SeasonOffice.OnShift => "На этой неделе координатор уже занят другими поручениями. Выездной список взял совет.",
            SeasonOffice.FollowUp => "Связывается с теми, кому не подтвердили оплаченные места. Новый список взял совет.",
            SeasonOffice.Delayed => "Позднее назначение или другое поручение в день выезда. Список остался у совета.",
            SeasonOffice.Refused => "После разногласий с руководством координатор отказывается от поручения.",
            SeasonOffice.Veteran => "Теперь помогает дома и передаёт опыт. Выезды доверили смене.",
            SeasonOffice.Retired => "Последний домашний сезон. Имя останется в книге состава.",
            SeasonOffice.Joined => "После участия дома и на выездах берёт на себя часть работы сектора.",
            SeasonOffice.Dispute => "Просит помочь с поездками после срыва оплаченных мест.",
            SeasonOffice.Leave => "С местами на выездах второй сезон подряд возникли проблемы. Берёт перерыв.",
            SeasonOffice.Resigned => "После двух сезонов без поддержки покидает группу.",
            SeasonOffice.Returned => "Группа снова собирается и может помочь с возвращением.",
            SeasonOffice.Repaired => "После обращения группа обеспечила места на выездах.",
            _ => h.Description
        };
        return $"{CharacterName(new CharacterId(h.RelatedEntityIds.ElementAt(1)))} · {why}";
    }

    private void OfficeRegister(VBoxContainer paper, Organization group)
    {
        if (!_simulator.IsPlayerControlled(group.Id) || _world.Career != null || group.Members.Count < 4) return;
        var count = group.Members.Values;
        int dues = count.Count(WorldState.OwesDues);
        int helpers = count.Count(s => s is MembershipStatus.ActiveMember or MembershipStatus.Organizer);
        int retired = count.Count(s => s == MembershipStatus.Veteran);
        int away = count.Count(s => s == MembershipStatus.InactiveMember);
        var delegateId = _simulator.TravelDelegate(group.Id);
        var available = _simulator.AvailableDelegates(group.Id);
        OverviewLabel(paper,BiographyText($"Dues payers {dues}   /   Active & organizers {helpers}   /   Veterans {retired}   /   Inactive {away}",
            $"Платят взносы {dues}   /   Актив и организаторы {helpers}   /   Ветераны {retired}   /   Не участвуют {away}"),18,Ink)
            .Name = "office-composition";
        if(_world.Compact(group.Id) is { } minute && !minute.Permits())
        {
            var note=TerracePresentation.StandTitle(minute.Result,_russian);
            var row=new HBoxContainer { SizeFlagsHorizontal=SizeFlags.ExpandFill };
            paper.AddChild(row);
            var statement=BoldLabel(row,note+"   /   "+BiographyText("No group away list","Общего списка на выезд нет"),20,Burgundy);
            statement.Name="office-mandate";
            statement.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            statement.SizeFlagsVertical=SizeFlags.ShrinkCenter;
            statement.CustomMinimumSize=new Vector2(220,0);
            RoomLink(row,BiographyText("Council minutes","Протокол совета"),OpenStandMinutes).Name="office-read-compact";
            return;
        }
        var line = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin };
        line.AddThemeConstantOverride("separation", 10);
        paper.AddChild(line);
        void Change(CharacterId? next) => RunCultureAction(() =>
        {
            _simulator.SetTravelDelegate(group.Id,next);
            return OfficeKind(next.HasValue ? SeasonOffice.Appointed : SeasonOffice.Withdrawn);
        });
        if (delegateId is { } officer) AddCareerPortrait(line, _world.Characters[officer], 58);
        var person = delegateId is { } current ? CharacterName(current) : BiographyText("Council","Совет");
        var heading = BoldLabel(line, BiographyText("Away list · ", "Список выезда · ") + person, 20, Burgundy);
        heading.Name = "office-contact";
        heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        heading.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        heading.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        heading.CustomMinimumSize = new Vector2(160,0);
        var nextAway = _simulator.UpcomingMatchdays(group.Id).FirstOrDefault(f => f.AwayClubId == group.ClubId);
        var calls = nextAway == null ? null : SeasonOffice.PendingContacts(_world.History, group.Id, nextAway.Date);
        int Pending(CharacterId id) => calls?.GetValueOrDefault(id.Value) ?? 0;
        int Hours(CharacterId id) => nextAway == null ? 0 : SeasonOffice.OtherWork(_world,id,nextAway.Date);
        int Extra(CharacterId id) => SeasonOffice.ExtraContacts(_world.Characters[id],Hours(id));
        var candidates = available.Where(id => id != delegateId).OrderBy(id => Pending(id) >= Extra(id)).ThenBy(Pending).ToArray();
        if (candidates.Length > 0)
        {
            var choice = new OptionButton { Name = "office-candidates", CustomMinimumSize = new Vector2(280, 38) };
            line.AddChild(choice);
            foreach (var id in candidates)
            {
                var trained = _world.Characters[id].Skills.Contains(CharacterSkill.Logistics);
                var pending = Pending(id);
                var role = pending >= SeasonOffice.ContactLimit(_world.Characters[id])
                    ? BiographyText("On calls · ", "На связи · ") : BiographyText("Candidate · ", "Кандидат · ");
                var detail = pending > 0 ? BiographyText($" · {pending} calls", $" · звонки {pending}")
                    : trained ? BiographyText(" · Logistics", " · Логистика") : "";
                if (Hours(id) > 0) detail += BiographyText($" · {Hours(id)} h booked", $" · занято {Hours(id)} ч");
                choice.AddItem(role + CharacterName(id) + detail);
                choice.SetItemMetadata(choice.ItemCount-1,id.Value.ToString("N"));
            }
            choice.Select(0);
            AddButton(line, BiographyText("Assign list", "Поручить список"),
                () => Change(candidates[choice.Selected])).Name = "office-appoint";
        }
        if (delegateId.HasValue)
            AddButton(line,BiographyText("Return to council", "Вернуть совету"),() => Change(null)).Name = "office-recall";
        var missing = delegateId is { } lead && !available.Contains(lead);
        var prompt = missing ? BiographyText("Review the coordinator's availability and standing with the chair.",
            "Проверьте доступность координатора и доверие руководства.")
            : available.Count == 0 ? BiographyText("An active helper with a paid visit and the chair's trust can take the list.",
                "Список можно передать участнику актива с опытом поездки и доверием руководства.")
            : BiographyText("Council covers eight names, each helper two more. After the crew, priority goes to whoever has waited longest.",
                "Совет берёт 8 мест, каждый помощник ещё 2. После дежурных первыми едут те, кто дольше ждёт.");
        if (nextAway != null)
        {
            var eligible = _simulator.ProjectedMatchdayMembers(group.Id, nextAway.Id).Count;
            var work = _simulator.TravelWorkload(group.Id, nextAway.Id);
            var staffed = work.Capacity;
            var paid = _simulator.MatchdayPlanFor(group.Id, nextAway.Id);
            var seats = Math.Min(paid?.Capacity ?? eligible, staffed);
            var headingText = BiographyText($"Can confirm {seats} of {eligible}",
                $"Можно подтвердить {seats} из {eligible}");
            var byline = BiographyText($"Away list  /  {nextAway.Date:dd.MM.yyyy}", $"Выезд  /  {nextAway.Date:dd.MM.yyyy}");
            var receipt = "";
            if (paid is { Outcome:null, Cancellation:null, Capacity: { } limit })
            {
                var shortfall = Math.Max(0, Math.Min(limit,eligible) - seats);
                var cost = Money(paid.Cost);
                receipt = BiographyText($"Paid {cost}  /  Seats {limit}  /  Unconfirmed {shortfall}",
                    $"Оплачено {cost}  /  Мест {limit}  /  Без подтверждения {shortfall}");
            }
            var (_,city) = _world.VenueOf(nextAway);
            var label = AtlasCityLabel(city);
            var proof = MemberPrint(paper, "office-trip", TerraceKitArt.Photo("world_station_platform"),
                byline + "   /   " + label, headingText, 152, 32);
            var forecast = (Label)proof.GetChild(proof.GetChildCount() - 1);
            forecast.Name = "office-forecast";
            forecast.SetMeta("confirmed", seats);
            forecast.SetMeta("eligible", eligible);
            forecast.SetMeta("council", work.Council);
            if (receipt.Length != 0) BoldLabel(proof, receipt, 19, Sheet).Name = "office-receipt";
            if (work.Result == SeasonOffice.Delivered)
            {
                var paired = 2 * work.Sections;
                var detail = BiographyText($"Council & helpers {work.Council}   /   Coordinator +{work.LeadExtra}   /   Joint work +{paired}",
                    $"Совет с помощниками {work.Council}   /   Координатор +{work.LeadExtra}   /   Совместный опыт +{paired}");
                OverviewLabel(paper, detail, 18, Ink).Name = "office-work";
                prompt = BiographyText("Each free helper who travelled with the coordinator in the past year can cover two extra names. One such pair, up to three with logistics training. Remaining places rotate.",
                    "Свободный помощник, ездивший с координатором за последний год, берёт ещё пару мест. Лимит — одна пара, у логиста до трёх. Остальные места по очереди.");
            }
            else if (work.Result != "") prompt = OfficeKind(work.Result) + " · " + prompt;
            if (delegateId is {} coordinator && Hours(coordinator) is > 0 and var occupied)
            {
                var names = Math.Max(0, Extra(coordinator) - Pending(coordinator));
                var text = BiographyText(
                    $"{CharacterName(coordinator)} · {occupied} of {CrewJob.Limit} h already booked this week. Extra contacts available after calls · {names}.",
                    $"{CharacterName(coordinator)} · на неделе выезда занято {occupied} из {CrewJob.Limit} ч. Дополнительных мест после повторных звонков · {names}.");
                if (work.Result == SeasonOffice.OnShift)
                    text += BiographyText(" The council has the list. Reassign before departure to cover more names.",
                        " Список у совета. До выезда можно передать его свободному участнику.");
                var duty = OverviewLabel(paper,text,18,Burgundy);
                duty.Name = "office-workweek";
                duty.SetMeta("committed",occupied);
                duty.SetMeta("contacts",names);
                duty.SetMeta("worker",coordinator.Value.ToString("N"));
            }
            if (work.Result is (SeasonOffice.Delivered or SeasonOffice.FollowUp or SeasonOffice.OnShift)
                && delegateId is { } leadId && Pending(leadId) is > 0 and var waiting)
            {
                var allowance = SeasonOffice.ContactLimit(_world.Characters[leadId]);
                var busy = Math.Min(waiting, allowance);
                var summary = BiographyText(
                    $"Awaiting follow-up · {waiting}   /   Coordinator workload · {busy} of {allowance}",
                    $"Ожидают звонка · {waiting}   /   Нагрузка координатора · {busy} из {allowance}");
                var detail = OverviewLabel(paper, summary, 18, Burgundy);
                detail.Name = "office-callbacks";
                detail.SetMeta("waiting", waiting);
                detail.SetMeta("reserved", busy);
                prompt = BiographyText(
                    $"For {SeasonOffice.ReviewDays} days each missed paid place takes one contact. Choose a free officer or leave the list to council.",
                    $"В течение {SeasonOffice.ReviewDays} дней нужно позвонить каждому, кому не подтвердили оплаченное место. Назначьте свободного координатора или оставьте список совету.");
            }
        }
        OverviewLabel(paper, prompt, 17, Ink);
    }
}
