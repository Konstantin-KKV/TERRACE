using Godot;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    private string PriceEvidenceText(PricePartnership proof)
    {
        string Date(EventId record) => MatchDate(_world.CommunityEvents.First(e => e.Outcome?.HistoryId==record).EventDate);
        var title=BiographyText("Food drives · ","Раздачи продуктов · ")+CharacterName(proof.Witness);
        var dates=Date(proof.FirstDrive)+" / "+Date(proof.Renewal);
        return title+" · "+dates+(proof.Transfer==null ? "" :
            BiographyText(" · renewed under the new owner"," · подтверждено при новом владельце"));
    }

    private string HomePriceText(HomeAppeal p,Fixture f,bool reply)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var rate=_world.EconomyAt(f.HomeClubId,p.Filed);
        string reduced=Money(rate.Quote(HomeBook.Single-p.Reduction,false));
        string original=Money(rate.Quote(HomeBook.Single,false));
        string tally=T($"For {p.Yes} · needed {p.Required}",$"За {p.Yes} · нужно {p.Required}");
        string request=original+" → "+reduced;
        if(!p.Mandate) return request+" · "+tally+T(" · vote lost"," · предложение отклонено");
        if(!reply || p.Reply==null)
            return request+" · "+tally+T(" · club reply "," · ответ клуба ")+OverviewDate(p.Due);
        return p.Reply switch
        {
            PricingAnswer.Granted=>T("Club agreed · ","Клуб согласился · ")+request+T(" from "," с ")+OverviewDate(p.Due),
            PricingAnswer.PrintDeadline when p.Reduction==6=>T("Club declined · the deadline for the larger cut has passed.",
                "Клуб отказал · срок подачи на большую скидку истёк."),
            PricingAnswer.PrintDeadline=>T("Club declined · sales prices already printed.","Клуб отказал · тираж с ценами уже напечатан."),
            _=>T("Club declined · no recent home display with three supporters.","Клуб отказал · нет недавнего показа хотя бы с тремя участниками.")
        };
    }

    private string CounterPrice(TicketMeeting meeting,Fixture match)
    {
        bool card=meeting.Ask==CounterRequest.Card;
        var rate=_world.EconomyAt(match.HomeClubId,meeting.Effective());
        decimal price=card ? HomeBook.MemberPrice : HomeBook.Single;
        return (card ? BiographyText("Club card","По карте") : BiographyText("All buyers","Для всех"))+
            " · "+Money(rate.Quote(price,false))+" → "+Money(rate.Quote(price-meeting.Cut(),false));
    }

    private string MeetingText(TicketMeeting meeting,Fixture match,bool minutes)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var title=minutes ? T("Delegate · ","Делегат · ")+CharacterName(meeting.Delegate)+" · "+MatchDate(meeting.On)+"\n" : "";
        if(minutes && meeting.Drive is {} proof && _world.CommunityEvents.Find(e=>e.Outcome?.HistoryId==proof) is {} e)
            title+=T("Food drive · ","Раздача продуктов · ")+MatchDate(e.EventDate)+"\n";
        return title+CounterPrice(meeting,match)+"\n"+(meeting.Result switch
        {
            CounterReply.PrintClosed=>T("Refused · prices have gone to print.","Отказ · цены уже ушли в печать."),
            CounterReply.NoWitness=>T("Refused · no delegate attended a recent food drive.",
                "Отказ · никто из делегатов не участвовал в недавней раздаче."),
            _=>T("Agreed for new sales from ","Согласовано для новых продаж с ")+MatchDate(meeting.Effective())
        });
    }

    private void CounterDesk(VBoxContainer ticket,Organization org,Fixture match,MatchdayPlan plan,HomeAppeal appeal)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if(appeal.Meeting is {} visit)
        {
            var links=new HFlowContainer();
            OverviewLabel(ticket,MeetingText(visit,match,true),18,TerraceDesign.Text).Name="counter-ruling";
            ticket.AddChild(links);
            AddButton(links,T("Meeting notes","Запись о встрече"),()=>OpenArchiveRecord(visit.Evidence(plan,match).Id))
                .Name="counter-minutes";
            if(visit.Drive is {} proof)
                AddButton(links,T("Food drive record","Отчёт о раздаче"),()=>OpenArchiveRecord(proof)).Name="counter-proof";
            return;
        }
        if(_simulator.TicketCounter(org.Id,match.Id,CounterRequest.Community) is not {} general ||
           _simulator.TicketCounter(org.Id,match.Id,CounterRequest.Card) is not {} members) return;
        string witness=general.Result==CounterReply.PrintClosed ?
            T("Prices are in print. The club can only record the request.","Цены уже напечатаны. Клуб только зафиксирует просьбу.") :
            general.Drive!=null ? T("Food drive confirmed.","Есть отчёт о раздаче.") :
            T("For a general cut the delegate needs a food drive in the last 90 days.",
              "Для общей скидки нужен участник раздачи продуктов за последние 90 дней.");
        OverviewLabel(ticket,T("One request · price deadline ","Одна просьба в кассе · срок изменения цен ")+
            OverviewDate(match.Date.AddDays(-4))+". "+witness,17,TerraceDesign.Text).Name="counter-terms";
        var options=new HFlowContainer();
        ticket.AddChild(options);
        void Ask(TicketMeeting offer,string key)
        {
            var button=AddButton(options,CharacterName(offer.Delegate)+" · "+CounterPrice(offer,match),
                ()=>RunCultureAction(()=>MeetingText(_simulator.MeetTicketOffice(org.Id,match.Id,offer),match,false)));
            button.Name=key;
        }
        Ask(general,"counter-all");
        Ask(members,"counter-card");
    }

    private void HomePriceDesk(VBoxContainer ticket,Organization org,Fixture f)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if(_world.PriceOrder(f.Id) is {AdmissionVote:{ } p} paid)
        {
            if(paid.OrganizationId!=org.Id) return;
            Rule(ticket,RuleInk,1);
            var result=OverviewLabel(ticket,HomePriceText(p,f,true),18,TerraceDesign.Focus);
            result.Name="home-price-response";
            if(p.Partnership is {} renewal)
                OverviewLabel(ticket,PriceEvidenceText(renewal),17,TerraceDesign.Text).Name="price-proof";
            var review=p.Evidence(paid,f,p.Reply!=null);
            AddButton(ticket,T("Original price decision","Первоначальное решение о цене"),()=>OpenArchiveRecord(review.Id)).Name="home-price-minutes";
            CounterDesk(ticket,org,f,paid,p);
            return;
        }
        if(_simulator.HomePriceBallot(org.Id,f.Id,2) is not { } low ||
           _simulator.HomePriceBallot(org.Id,f.Id,6) is not { } high) return;
        Rule(ticket,RuleInk,1);
        var terms=T("Home price · one vote. The club answers tomorrow. Only new sales change.",
            "Домашний билет · одно голосование. Клуб ответит завтра. Цена изменится для новых покупок.");
        terms+=high.Partnership!=null ?
            T(" The larger cut uses this season’s food drive once, even if the vote fails.",
                " При голосовании за большую скидку раздачу зачтут один раз, даже при отказе.") :
            high.Reference!=null ?
            T(" A previous display qualifies for the larger cut."," Есть прошлый показ для большой скидки.") :
            T(" The larger cut needs a display with three attendees in the previous 90 days.",
                " Для большой скидки нужен показ с тремя участниками за последние 90 дней.");
        OverviewLabel(ticket,terms,17,TerraceDesign.Text).Name="home-price-terms";
        if(high.Partnership is {} link)
            OverviewLabel(ticket,PriceEvidenceText(link),17,TerraceDesign.Text).Name="price-proof";
        else if(high.Reference==null && _world.MatchdayPlans.Any(p => p.OrganizationId==org.Id &&
                p.AdmissionVote is { Mandate:true } && p.Outcome is {Attendance:>0}))
        {
            OverviewLabel(ticket,T("Another route · a supporter who backed last season’s vote and went to the game must attend both food drives. Hold the second after the season and any takeover, at least 28 days later and within 90 days of filing.",
                "Другой путь · сторонник прошлой заявки должен побывать на матче и обеих раздачах. Вторую проведите после сезона и смены владельца, с интервалом от 28 дней, за 1–90 дней до заявки."),17,TerraceDesign.Text).Name="price-renewal-hint";
            AddButton(ticket,T("Plan a food drive","Запланировать раздачу"),() =>
            {
                ShowWorkspace(Workspace.Culture);
                ReadPaper(_workshopBook,"programme");
                SetDraftField(_communityKind,CommunityEventKind.Charity.ToString());
                ShowCommunityPreview();
                FocusIntakeTarget(_scheduleCommunity);
            }).Name="price-drive-draft";
        }
        var row=new HFlowContainer();
        ticket.AddChild(row);
        void Vote(Terrace.Simulation.HomePriceMotion motion,int days)
        {
            var date=OverviewDate(f.Date.AddDays(-days-1));
            string label=T("Vote · ","Голосовать · ")+Money(motion.Standard)+" → "+Money(motion.Proposed)+
                T(" · file by "," · подать до ")+date;
            if(motion.InstructedSupport is { } yes)
                label+=yes ? T(" · your vote for"," · ваш голос за") : T(" · without your vote"," · без вашего голоса");
            if(motion.On>f.Date.AddDays(-days-1)) label+=T(" · late"," · срок истёк");
            var button=AddButton(row,label,()=>RunCultureAction(()=>HomePriceText(_simulator.SubmitHomePrice(motion),f,false)));
            button.Name="home-price-"+motion.Reduction;
        }
        Vote(low,3);
        Vote(high,7);
    }

    private string GuestVoteLine(GuestPetition motion)
    {
        var votes=BiographyText($"Support {motion.Support} · required {motion.Required}",$"За {motion.Support} · нужно {motion.Required}");
        if(!motion.Mandate) return votes+BiographyText(" · motion defeated, no fee"," · отклонено, без расходов");
        return votes+BiographyText($" · requested {motion.Requested} · answer {OverviewDate(motion.Due)}",
            $" · запросили {motion.Requested} · ответ {OverviewDate(motion.Due)}");
    }

    private string GuestLetter(GuestAnswer answer) => answer.Reason switch
    {
        GuestRuling.ExtraPlaces=>BiographyText($"Host released {answer.Added} to the paid queue. Check the passenger list.",
            answer.Added==1 ? "Клуб выделил ещё одно место. Первым идёт тот, кто раньше оплатил поездку." :
                "Клуб выделил ещё два места. Первыми идут те, кто раньше оплатил поездку."),
        GuestRuling.Withdrawn=>BiographyText("Application closed after the booking was cancelled.",
            "Бронь отменена. Клуб снял заявку с рассмотрения."),
        GuestRuling.QueueCleared=>BiographyText("Fewer people now need places than requested. The host closed the file.",
            "К утру мест требовалось меньше, чем запрашивали. Клуб закрыл заявку."),
        GuestRuling.TooLate=>BiographyText("The host needs two days after review to move seats. The original queue stands.",
            "Клубу нужно два дня после рассмотрения. Прежняя очередь сохраняется."),
        _=>BiographyText("The host cannot release the whole request. Your place in the queue is unchanged.",
            "У хозяев нет резерва на всю заявку. Очередь сохраняется.")
    };

    private string NameChangeLine(GuestReissue change) =>
        MatchDate(change.Filed)+"   /   "+_world.Characters[change.Previous()].Name+" → "+
        _world.Characters[change.Recipient].Name;

    private void GuestManifest(VBoxContainer sheet,Organization group,Fixture fixture,GuestSector pool)
    {
        if(pool.Orders.Find(o=>o.Group==group.Id) is not { } order) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        if(order.Change is { } change)
        {
            var visit=_simulator.MatchdayPlanFor(group.Id,fixture.Id)?.Outcome;
            var status=order.ReturnedOn!=null ? T("Booking cancelled","Бронь отменена") :
                visit==null ? T("Final eligibility at entry","Допуск проверят при входе") :
                visit.Attendees.Contains(change.Recipient)
                    ? visit.Attendees.Contains(change.Previous()) ? T("Both entered","Прошли оба")
                        : T("Replacement entered","Проход по замене подтверждён")
                    : T("Replacement did not enter","Замена не прошла");
            var mark=OverviewLabel(sheet,NameChangeLine(change)+"   ·   "+status,18,TerraceDesign.Focus);
            mark.Name="guest-change-record";
            mark.SetMeta("entered",visit?.Attendees.Contains(change.Recipient)==true);
            SeasonLink(sheet,T("Open the dated manifest","Открыть ведомость замены"),"guest-change-note",
                ()=>OpenArchiveRecord(change.Evidence(pool,order).Id));
            return;
        }
        var changes=_simulator.GuestChanges(group.Id,fixture.Id);
        if(changes.Count==0) return;
        var giver=_world.Characters[changes[0].Previous].Name;
        var terms=OverviewLabel(sheet,T($"Last group place · {giver}. One free name change through {OverviewDate(fixture.Date.AddDays(-2))}. Both can enter if the allocation grows.",
            $"Последнее место группы · {giver}. Одна бесплатная замена до {OverviewDate(fixture.Date.AddDays(-2))} включительно. Если квота вырастет, смогут пройти оба."),17,TerraceDesign.Text);
        terms.Name="guest-change-terms";
        var row=new HFlowContainer();
        sheet.AddChild(row);
        foreach(var option in changes)
        {
            var name=_world.Characters[option.Recipient].Name;
            var button=SeasonLink(row,T($"Give to {name}",$"Передать · {name}"),"guest-change-"+option.Position,
                ()=>RunCultureAction(()=>NameChangeLine(_simulator.ChangeGuestName(option))));
            button.SetMeta("recipient",option.Recipient.Value.ToString());
            button.TooltipText=T("This changes the group ticket only. The charter remains paid. Entry requirements still apply.",
                "Меняется только имя в групповой заявке. Автобус уже оплачен. Требования на входе сохраняются.");
        }
    }

    private void GuestRepresentation(VBoxContainer sheet,Organization group,Fixture fixture)
    {
        if(!_world.GuestSectors.TryGetValue(fixture.Id,out var pool)) return;
        GuestManifest(sheet,group,fixture,pool);
        if(pool.Petition is { } motion)
        {
            if(motion.Owner!=group.Id) return;
            var text=motion.Answer is { } letter ? GuestLetter(letter) : GuestVoteLine(motion);
            OverviewLabel(sheet,text,18,TerraceDesign.Focus).Name="guest-review-result";
            return;
        }
        if(_simulator.PreviewGuestMotion(group.Id,fixture.Id,1) is not { } ask) return;
        var pair=_simulator.PreviewGuestMotion(group.Id,fixture.Id,2);
        var notice=fixture.Date.DayNumber-ask.Day.DayNumber;
        var terms=BiographyText("One vote. Only a passed motion costs money. Tomorrow the host grants the whole request or declines. The fee stays paid.",
            "Голосуем один раз. Сбор спишут только при одобрении. Завтра хозяева примут заявку целиком или откажут. Сбор не вернут.");
        if(notice<3) terms+=BiographyText(" The host’s two-day deadline will have passed.",
            " На момент ответа до матча останется меньше двух дней. Клуб уже не успеет.");
        else if(pair!=null && pool.Capacity==6) terms+=BiographyText(" A pair needs two paid groups and four days left at review. One seat needs two days.",
            " Для пары нужны брони двух групп и четыре дня до игры на момент ответа. Для одного места хватит двух дней.");
        else if(pool.Capacity==4) terms+=BiographyText(" This ground can spare one place with four days left at review.",
            " Здесь возможен один дополнительный билет, если на момент ответа до игры есть четыре дня.");
        if(pool.Availability(ask.Day).Protected>0)
            terms+=" "+GuestReleaseLine(pool,group.Id);
        OverviewLabel(sheet,terms,17,TerraceDesign.Text).Name="guest-review-terms";
        var row=Columns(sheet,8);
        void Offer(Terrace.Simulation.GuestMotion offer)
        {
            var name=offer.Requested==1 ? BiographyText("Vote for one place","Голосовать за место") :
                BiographyText("Vote for a pair","Голосовать за пару");
            var button=SeasonLink(row,name+" · −"+Money(offer.Fee),"guest-review-"+offer.Requested,()=>
                RunCultureAction(()=>GuestVoteLine(_simulator.PutGuestMotion(offer))));
            button.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            if(!offer.Affordable) SetAvailability(button,BiographyText("Insufficient group cash.","Недостаточно денег в кассе."));
        }
        Offer(ask);
        if(pair!=null) Offer(pair);
    }

    private string HomeEndName(HomeSection section)=>section switch
    {
        HomeSection.Public=>BiographyText("Public stand","Зрительская трибуна"),
        HomeSection.Gallery=>BiographyText("Photo gallery","Фотогалерея"),
        _=>BiographyText("Step-free","Без ступеней")
    };

    private void HomeExchangeDesk(VBoxContainer sheet,Fixture match,OrganizationId? owner=null)
    {
        if(_simulator.HomePlaces(match.Id,owner) is not { } pool) return;
        bool group=owner.HasValue;
        string T(string en,string ru)=>BiographyText(en,ru);
        var prefix=group ? "end-group-" : "end-mine-";
        var settled=match.Result!=null;
        if(!group && !pool.CanApply && pool.Own==null) return;
        var count=pool.Inventory;
        var tint=group ? TerraceDesign.Text : Ink;
        string Quantity(Terrace.Simulation.HomeStock row)=>HomeEndName(row.Section)+"  "+(row.Places==0
            ? T("unavailable","нет") : settled ? $"{row.Scanned}/{row.Issued}/{row.Places}" :
            $"{row.Places-row.Issued}/{row.Places}");
        var info=settled ? T("Home exchanges · in / issued / limit","Домашний обмен · прошли / выдано / квота") :
            T("Home exchanges · free / quota","Обмен на домашний матч · свободно / квота");
        if(group || pool.Own==null)
        {
            var chart=OverviewLabel(sheet,(group ? info : T("Open / quota","Свободно / квота"))+
                "   ·   "+string.Join("    ",count.Select(Quantity)),17,tint);
            chart.Name=prefix+"seats";
            chart.SetMeta("entered",count.Sum(r=>r.Scanned));
            chart.SetMeta("issued",count.Sum(r=>r.Issued));
            chart.SetMeta("level",count.Single(r=>r.Section==HomeSection.Level).Issued);
        }
        if(pool.Own is { } ours)
        {
            var name=HomeEndName(ours.Section)+"   /   "+ours.Number;
            var state=!pool.Active ? T("released","место освобождено") :
                pool.Used==true ? T("entered","проход подтверждён") :
                pool.Used==false ? T("unused","не использовано") :
                group ? T("for the first person in your group to enter","для первого вошедшего из группы") :
                T("separate from the group","отдельно от группы");
            OverviewLabel(sheet,name+"   ·   "+state,18,group ? TerraceDesign.Focus : Burgundy).Name=prefix+"stub";
        }
        if(settled) return;
        if(!group && pool.CanApply && count.Single(r=>r.Section==HomeSection.Gallery).Places>0)
            OverviewLabel(sheet,T("Free move out of the group for this game. Gallery film kept one extra day.",
                "Бесплатно, отдельно от группы. В фотогалерее плёнку хранят на день дольше."),17,Ink);
        else if(!group && pool.CanApply)
            OverviewLabel(sheet,T("Free exchange. You leave the group for this game.","Обмен бесплатный. На этом матче вы будете отдельно от группы."),17,Ink);
        if(!group && pool.Active && pool.Own?.Section==HomeSection.Gallery)
        {
            var until=OverviewDate(match.Date.AddDays(2));
            OverviewLabel(sheet,T($"If you attend and a display goes up, develop it in the press room by {until}.",
                $"Если попадёте на матч и увидите перформанс, проявите плёнку в редакции до {until} включительно."),17,Ink);
        }
        if(!group && _world.Career.Trips.Find(t=>t.FixtureId==match.Id) is {} mine)
        {
            if(mine.StepFree is {} wait && mine.Place==null)
                OverviewLabel(sheet,T("Waiting for step-free access until ","Ждём место без ступеней до ")+OverviewDate(wait.Deadline)+
                    T(". Choosing another place ends the request.",". Обмен на другое место отменит заявку."),17,Burgundy).Name="wharf-waiting";
            else if(_simulator.WaitForLevel(match.Id) is {} offer)
            {
                var until=OverviewDate(offer.Request.Deadline);
                RoomLink(sheet,T($"Wait for step-free access until {until}",$"Ждать место без ступеней до {until}"),
                    ()=>RunCareerAction(()=>
                    {
                        _simulator.JoinStepFreeList(match.Id,offer);
                        return T("Your season ticket stays valid.","Абонемент остаётся в силе.");
                    },"wharf-waiting")).Name="wharf-join-list";
                OverviewLabel(sheet,T("If released, the place is yours automatically. You will enter separately.",
                    "Если место освободится, обмен пройдёт автоматически. Вход отдельно от группы."),17,Ink);
            }
        }
        if(!count.Any(s=>s.Option!=null)) return;
        var controls=new HFlowContainer();
        sheet.AddChild(controls);
        foreach(var row in count)
        {
            if(row.Option is not { } ask) continue;
            var action=ask.Return ? T("Return to original place · final","Вернуться на своё место · без повторного обмена") :
                group ? T("Reserve one step-free place in our end · free","Одно место без ступеней в нашем секторе · бесплатно") :
                HomeEndName(row.Section);
            string Confirm()
            {
                _simulator.ExchangeHome(ask);
                return ask.Return ? T("Your original ticket is still valid.","Исходный билет в силе.") :
                    HomeEndName(row.Section)+"   ·   "+T("Confirmed","Подтверждено");
            }
            var key=prefix+(ask.Return ? "release" : row.Section.ToString().ToLowerInvariant());
            var button=SeasonLink(controls,action,key,()=>
            {
                if(group) RunCultureAction(Confirm);
                else RunCareerAction(Confirm,"post-"+match.Id.Value);
            });
            button.TooltipText=T("One free exchange per booking up to the eve of the match. Entry rules still apply. Returning to the original place is final.",
                "Один обмен до дня матча. Условия допуска сохраняются. После возврата на прежнее место повторного обмена нет.");
        }
    }

    private void GuestAllocationChart(VBoxContainer sheet,OrganizationId group,Fixture match)
    {
        if(_simulator.GuestTickets(match.Id,group) is not { } pool ||
           _simulator.GuestPlatform(match.Id,group) is not { } rail) return;
        var entries=match.Result==null ? -1 : _world.PassportStamps.Count(s=>
            s.FixtureId==match.Id && s.Venue==MatchdayVenue.Away);
        string T(string en,string ru)=>BiographyText(en,ru);
        var text=T($"Guest allocation   {pool.Claimed} / {pool.Capacity} issued",
            $"Гостевая квота   выдано {pool.Claimed} из {pool.Capacity}");
        if(entries>=0) text+=T($"   ·   admitted {entries}",$"   ·   прошли {entries}");
        else if(pool.TotalWaiting>0) text+=T($"   ·   waiting {pool.TotalWaiting}",$"   ·   ждут {pool.TotalWaiting}");
        if(pool.Protected>0) text+=T("   ·   1 held for personal sale","   ·   одно для личной покупки");
        text+=T($"   ·   step-free {rail.Held} / {rail.Capacity} reserved",
            $"   ·   без ступеней занято {rail.Held} из {rail.Capacity}");
        var row=Columns(sheet,12);
        var tally=new HBoxContainer { MouseFilter=MouseFilterEnum.Ignore,SizeFlagsVertical=SizeFlags.ShrinkCenter };
        row.AddChild(tally);
        tally.AddThemeConstantOverride("separation",3);
        // Aggregate marks only, never seat numbers or a named passenger list.
        for(int i=0;i<pool.Capacity;i++)
            tally.AddChild(new ColorRect { CustomMinimumSize=new Vector2(10,18),MouseFilter=MouseFilterEnum.Ignore,
                Color=i<entries ? TerraceDesign.Text : i<pool.Claimed ? TerraceDesign.Focus : TerraceDesign.Rule });
        var caption=OverviewLabel(row,text,17,TerraceDesign.Text);
        caption.Name="guest-allocation-chart";
        caption.SetMeta("entered",entries);
        caption.SetMeta("issued",pool.Claimed);
        caption.SetMeta("step_free",rail.Held);
        caption.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        caption.TooltipText=T("Light marks show entries, gold shows other issued tickets, grey shows the rest of the block. The step-free places are included.",
            "Светлые деления — проходы, золотые — остальные выданные билеты, серые — остаток квоты. Места без ступеней входят в общее число.");
    }

    private void GuestPlatformLine(VBoxContainer paper,Fixture fixture,OrganizationId? group)
    {
        if(_simulator.GuestPlatform(fixture.Id,group) is not { } status) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var place=status.Place;
        var terms=place is { } held ? T($"Step-free · {held.Number} · ",$"Без ступеней · {held.Number} · ")+
            (status.Returned ? T("ticket returned","билет сдан") :
             held.Released!=null ? T("regular place kept","осталось обычное место") :
             status.Entered==true ? T("used","проход подтверждён") :
             status.Entered==false ? T("unused","не использовано") :
             group.HasValue ? T("for the first traveller through the gate","для первого вошедшего из группы") :
                 T("your place","ваше место")) :
            T($"Step-free · {status.Capacity-status.Held} of {status.Capacity} open in this allocation",
              $"Без ступеней · свободно {status.Capacity-status.Held} из {status.Capacity} в этой квоте");
        if(place==null && (fixture.Result!=null || status.Returned)) return;
        var line=OverviewLabel(paper,terms,17,Ink);
        line.Name="guest-platform";
        line.SetMeta("available",status.Capacity-status.Held);
        line.SetMeta("number",place?.Number ?? 0);
        if(status.Offer is not { } offer) return;
        var action=offer.Release ? T("Move back to a regular place · final","Вернуть обычное место · окончательно") :
            T("Exchange one for step-free access · free","Обменять одно место на доступное · бесплатно");
        string File()
        {
            _simulator.ExchangeGuestPlace(offer);
            return offer.Release ? T("Your regular ticket is still valid.","Обычный билет остаётся в силе.") :
                T($"Step-free place {offer.Number} confirmed.",$"Подтверждено место без ступеней · {offer.Number}.");
        }
        var button=SeasonLink(paper,action,offer.Release ? "guest-platform-release" : "guest-platform-exchange",()=>
        {
            if(group.HasValue) RunCultureAction(File);
            else RunCareerAction(File,"guest-platform");
        });
        button.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        button.TooltipText=T("One exchange per order through the eve of the match. Returning to a regular place is final. No change in price or queue.",
            "Один обмен на заказ до дня матча. Вернуться на обычное место можно один раз. Цена и очередь сохраняются.");
    }

    private string GuestReleaseLine(GuestSector sector, OrganizationId owner)
    {
        var current = sector.Availability(_world.CurrentDate, owner);
        var next = sector.Availability(sector.Release, owner);
        var day = OverviewDate(sector.Release);
        return next.Allocated > current.Allocated
            ? BiographyText($"If the private ticket stays unsold, your group gets one more place on {day}.",
                $"Если личный билет не купят, {day} группа получит ещё одно место.")
            : BiographyText($"Another group is ahead of you for any unsold ticket on {day}.",
                $"Если личный билет не купят, {day} его предложат другой группе раньше вашей.");
    }

    private void GuestPlaces(VBoxContainer paper, Fixture fixture, OrganizationId? group = null)
    {
        if (_simulator.GuestTickets(fixture.Id, group) is not { } pool) return;
        var line = BiographyText($"Guest allocation · {pool.Remaining} of {pool.Capacity} open",
            $"Гостевая квота · свободно {pool.Remaining} из {pool.Capacity}");
        if (fixture.Result != null)
            line = BiographyText($"Guest allocation · {pool.Claimed} of {pool.Capacity} issued",
                $"Гостевая квота · выдано {pool.Claimed} из {pool.Capacity}");
        if (!group.HasValue && pool.Personal)
            line += BiographyText(" · your ticket issued", " · ваш билет оформлен");
        else if (pool.Returned > 0) line += BiographyText(" · group places returned", " · места группы возвращены");
        else if (pool.Allocated > 0)
        {
            line += BiographyText($" · group holds {pool.Allocated}", $" · у группы {pool.Allocated}");
            if (pool.Waiting > 0) line += fixture.Result == null
                ? BiographyText($" · waiting {pool.Waiting}", $" · в очереди {pool.Waiting}")
                : BiographyText($" · unfilled {pool.Waiting}", $" · не получили {pool.Waiting}");
        }
        else if (pool.Protected > 0)
            line += BiographyText($" · 1 for individuals until {OverviewDate(pool.Release)}",
                $" · одно место для личной покупки до {OverviewDate(pool.Release)}");
        else if (group.HasValue && pool.Remaining > 0)
            line += BiographyText(" · entry included", " · вход включён");
        OverviewLabel(paper, line, 17, pool.OpenTo(group) == 0 && pool.Allocated == 0 && !pool.Personal ? Burgundy : Ink)
            .Name = group.HasValue ? "guest-group-places" : "guest-individual-places";
        if (group is { } owner && pool.Waiting > 0 && pool.Protected > 0 && fixture.Result == null &&
            _world.GuestSectors.TryGetValue(fixture.Id, out var sector) &&
            _simulator.PreviewGuestMotion(owner,fixture.Id,1)==null)
            OverviewLabel(paper,GuestReleaseLine(sector,owner),17,Ink).Name="guest-release-forecast";
        GuestPlatformLine(paper,fixture,group);
    }
}
