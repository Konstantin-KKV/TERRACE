using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // One navigation request only. Going back to the passport never changes custody.
    private Guid? _programmeJump;
    private void OpenProgrammeFair(Guid serial=default)
    {
        _programmeJump=serial;
        ReadPaper(_journalDesk,"travel-book");
        _programmeJump=null;
    }

    private string ProgrammeHeading(ProgrammeMove move)
    {
        var title=move.Action switch
        {
            ProgrammeAction.Purchase=>BiographyText("Programme bought","Покупка программки"),
            ProgrammeAction.Exchange=>BiographyText("Programme exchange","Обмен программок"),
            ProgrammeAction.Gift=>BiographyText("Gift to ","Подарок · ")+CharacterName(move.Recipient!.Value),
            _=>BiographyText("Family bequest","Программка по наследству")
        };
        return title+"   /   "+MatchDate(move.Item.Printed);
    }

    private void ProgrammeDesk(VBoxContainer page,PersonalCareer career,Guid requested)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var market=_simulator.ProgrammeMarket();
        var history=career.Programmes ?? [];
        var catalogue=market.Listings.Concat(market.Legacy is { } family ? new[]{family.Copy} : [])
            .Concat(history.AsEnumerable().Reverse().Select(m=>m.Item)).DistinctBy(c=>c.Serial).ToArray();
        var selected=Array.FindIndex(catalogue,c=>c.Serial==requested);
        if (selected<0) selected=0;
        var top=Columns(page,10);
        RoomLink(top,T("Back to passport","К паспорту"),()=>ReadPaper(_journalDesk,"travel-book"))
            .Name="programme-back";
        var title=BoldLabel(top,T("The Spare Copy","Второй экземпляр")+"   /   "+AtlasCityLabel(market.City),21,Ink);
        title.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        var balance=BoldLabel(top,LongDate(market.On)+"   ·   "+T("Savings ","Мои средства ")+Money(market.Cash)+"   /   "+market.Hours+T(" h"," ч"),19,Ink);
        balance.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        balance.HorizontalAlignment=HorizontalAlignment.Right;
        balance.Name="programme-balance";
        var row=Columns(page,10);
        var cover=DocumentSurface(row,"ticket",Sheet,1.12f,16,12);
        var desk=DocumentSurface(row,"receipt",Newsprint,1,16,12);
        var daysToFair=((int)DayOfWeek.Saturday-(int)market.On.DayOfWeek+7)%7;
        var next=market.On.AddDays(Math.Min(daysToFair,DateOnly.MaxValue.DayNumber-market.On.DayNumber));
        CareerKicker(cover,T("MATCH PROGRAMMES","МАТЧЕВЫЕ ПРОГРАММКИ"),Burgundy);
        var hint=T("The stall opens on Saturdays. Copies stay on sale for eight weeks.",
            "Ярмарка по субботам. Выпуски в продаже восемь недель.");
        string Prefix(MatchProgramme p)
        {
            if (market.Listings.Contains(p)) return T("On sale","На столе");
            if (market.Legacy?.Copy==p) return T("Bequest","Наследство");
            return market.Owned.Any(m=>m.Item==p) ? T("Mine","У меня") : T("Released","Передано");
        }
        string Number(MatchProgramme p)=>"№ "+p.Serial.ToString("N")[..10].ToUpperInvariant();
        string Short(MatchProgramme p)=>MatchDate(p.Printed)+"   /   "+Number(p);
        if (catalogue.Length==0)
        {
            EditorialLabel(cover,T("Waiting for the next issue","Ждём следующий выпуск"),26,Ink);
            OverviewLabel(cover,T("A programme reaches the stall the day after a match involving your club.",
                "Программка поступит на стол на следующий день после матча вашего клуба."),18,Ink);
        }
        else
        {
            var picker=new OptionButton {Name="programme-pick",FitToLongestItem=false,ClipText=true};
            foreach (var copy in catalogue) picker.AddItem(Prefix(copy)+"   /   "+Short(copy));
            cover.AddChild(picker);
            picker.Select(selected);
            picker.ItemSelected+=index=>OpenProgrammeFair(catalogue[(int)index].Serial);
            var item=catalogue[selected];
            var game=_world.Fixtures.Single(f=>f.Id==item.Fixture);
            var (ground,city)=_world.VenueOf(game);
            var score=game.Result!.Value;
            var matchStrip=Columns(cover,10);
            ClubPrint(matchStrip,_world.Clubs[game.HomeClubId],52);
            var mast=EditorialLabel(matchStrip,FixtureLabel(game),29,Ink);
            if (_displayFont!=null) mast.AddThemeFontOverride("font",TerraceDesign.BoldCondensed(_displayFont));
            mast.HorizontalAlignment=HorizontalAlignment.Center;
            mast.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            ClubPrint(matchStrip,_world.Clubs[game.AwayClubId],52);
            MemberPrint(cover,"programme-ground",StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(game)?.Value)),
                LongDate(item.Printed)+"   /   "+AtlasCityLabel(city),ground,216,29);
            var evidence=Columns(cover,10);
            var stamp=_world.PassportStamps.Any(s=>s.CharacterId==career.CharacterId && s.FixtureId==game.Id);
            if (stamp)
                RoomLink(evidence,T("My stamp","Мой штамп"),()=>
                {
                    ReadPaper(_journalDesk,"travel-book");
                    _showStoryStamp?.Invoke(game.Id);
                }).Name="programme-stamp";
            var result=CareerKicker(evidence,T("FINAL SCORE","ИТОГ МАТЧА"),Ink);
            result.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            result.HorizontalAlignment=HorizontalAlignment.Right;
            PaperStamp(evidence,$"{score.HomeGoals}–{score.AwayGoals}");
            PrintLine(cover,Number(item),T("Paper ","Сохранность ")+item.Condition(market.On)+"/100",Burgundy);
            cover.Name="programme-cover";
            cover.SetMeta("serial",item.Serial.ToString("D"));
            cover.SetMeta("fixture",item.Fixture.Value.ToString("D"));
            Rule(cover,Burgundy,2);
            OverviewLabel(cover,item.Source==ProgrammeSource.Estate ?
                T("Family copy. The fold in the spine is still visible. The first home stamp identifies the match.",
                  "Семейный экземпляр со сгибом на корешке. Матч установлен по первому домашнему штампу.") :
                T("Stall copy. The match is documented. There is no record of the first reader.",
                  "Экземпляр с ярмарки. Матч известен, имя первого читателя не сохранилось."),17,Ink);
            foreach (var past in history.Where(m=>m.Item.Serial==item.Serial || m.Outgoing==item.Serial))
            {
                var heading=past.Outgoing==item.Serial && past.Action==ProgrammeAction.Exchange
                    ? T("Left in the fair archive","Передано в архив ярмарки") : ProgrammeHeading(past);
                var source=RoomLink(cover,MatchDate(past.On)+"   /   "+heading,()=>OpenLifeSource(past.Record));
                source.Name="programme-source-"+past.Record.Value.ToString("N");
            }

            EditorialLabel(desk,Prefix(item),27,Ink);
            var actions=new VBoxContainer();
            desk.AddChild(actions);
            var review=new VBoxContainer {Visible=false};
            desk.AddChild(review);
            string Reason(ProgrammeBlock reason)=>reason switch
            {
                ProgrammeBlock.Closed=>T("Next fair · ","Следующая ярмарка · ")+LongDate(next),
                ProgrammeBlock.AlreadyVisited=>T("One transfer per day. Come back tomorrow.","Сегодня вы уже передали или получили экземпляр."),
                ProgrammeBlock.Elsewhere=>T("Visit the home city · ","Нужно быть в городе клуба · ")+AtlasCityLabel(market.City),
                ProgrammeBlock.Away=>T("You are away with the club. Come back after the trip.","Сегодня вы на выезде. Загляните после возвращения."),
                ProgrammeBlock.NoHour=>T("You need one free hour.","Нужен один свободный час."),
                ProgrammeBlock.UnderAge=>T("Only adult supporters can transfer copies.","Передавать экземпляры можно с 18 лет."),
                _=>T("Not enough personal savings.","Не хватает личных средств.")
            };
            void Review(ProgrammeAction action,ProgrammeMove sent=null,Character reader=null)
            {
                var quote=_simulator.ReviewProgramme(action,item.Serial,sent?.Item.Serial,reader?.Id);
                if (quote.Block is { } blocked)
                {
                    OverviewLabel(actions,Reason(blocked),18,Burgundy);
                    return;
                }
                actions.Hide();
                ClearChildren(review);
                review.Show();
                CareerKicker(review,T("CHECK THE TRANSFER","ПРОВЕРЬТЕ ПЕРЕДАЧУ"),Burgundy);
                OverviewLabel(review,ProgrammeHeading(quote.Move)+"   /   "+Number(item),19,Ink);
                if (sent!=null)
                    OverviewLabel(review,T("Leaves your collection forever · ","Навсегда уйдёт в архив ярмарки · ")+Short(sent.Item),18,Burgundy);
                if (reader!=null)
                    OverviewLabel(review,T("The recipient keeps the original.","У получателя останется оригинал."),18,Burgundy);
                PrintLine(review,T("Savings after","Останется"),Money(quote.Cash-quote.Move.Paid));
                PrintLine(review,T("Hours left","Останется часов"),(quote.Hours-1).ToString());
                var buttons=Columns(review,8);
                var cancel=RoomLink(buttons,T("Cancel","Отмена"),()=>OpenProgrammeFair(item.Serial));
                cancel.Name="programme-cancel";
                var confirm=RoomLink(buttons,T("Confirm","Подтвердить"),()=>RunCareerAction(()=>
                {
                    var posted=_simulator.ConfirmProgramme(quote);
                    _programmeJump=posted.Item.Serial;
                    return ProgrammeHeading(posted);
                },"programme-pick"));
                confirm.Name="programme-confirm";
                PrimaryStyle(confirm);
                cancel.GrabFocus();
            }
            if (market.Listings.Contains(item))
            {
                var cost=item.Ask(market.On);
                PrintLine(actions,T("Price","Цена"),Money(cost),Burgundy);
                var until=item.Printed.AddDays(Math.Min(MatchProgramme.DaysListed,DateOnly.MaxValue.DayNumber-item.Printed.DayNumber));
                PrintLine(actions,T("Listed until","В продаже до"),LongDate(until));
                if (until<next)
                    OverviewLabel(actions,T("The listing expires before the next fair.","До следующей ярмарки выпуск снимут с продажи."),19,Burgundy);
                else if (market.Access(ProgrammeAction.Purchase) is { } block)
                    OverviewLabel(actions,Reason(block),19,Burgundy);
                else
                {
                    if (market.Cash>=cost)
                        RoomLink(actions,T("Buy for ","Купить за ")+Money(cost),()=>Review(ProgrammeAction.Purchase)).Name="programme-buy";
                    else OverviewLabel(actions,Reason(ProgrammeBlock.Short),18,Burgundy);
                    var offers=market.Owned.Where(m=>MatchProgramme.CanSwap(m,item,market.On)).ToArray();
                    if (offers.Length>0)
                    {
                        var exchange=new OptionButton{Name="programme-trade-choice",FitToLongestItem=false,ClipText=true};
                        foreach (var offer in offers) exchange.AddItem(Short(offer.Item));
                        actions.AddChild(exchange);
                        exchange.Select(0);
                        RoomLink(actions,T("Swap without payment","Обменять без доплаты"),
                            ()=>Review(ProgrammeAction.Exchange,offers[exchange.Selected])).Name="programme-swap";
                    }
                    OverviewLabel(actions,T("Swap an earlier acquisition from a different match. Paper condition must be at least 50.",
                        "Для обмена подойдёт программка другого матча, полученная до сегодняшнего дня. Сохранность от 50."),17,Ink);
                }
            }
            else if (market.Legacy?.Copy==item)
            {
                OverviewLabel(actions,T("The family archive left you this copy. Claiming it costs one hour and no money.",
                    "Семья оставила вам этот экземпляр по наследству. Получение займёт час, платить не нужно."),19,Ink);
                if (market.Access(ProgrammeAction.Inherit) is { } block) OverviewLabel(actions,Reason(block),18,Burgundy);
                else RoomLink(actions,T("Accept bequest","Принять наследство"),()=>Review(ProgrammeAction.Inherit)).Name="programme-inherit";
            }
            else if (market.Owned.Any(m=>m.Item==item))
            {
                if (market.Access(ProgrammeAction.Gift) is { } block) OverviewLabel(actions,Reason(block),19,Burgundy);
                else if (market.Readers.Count==0)
                    OverviewLabel(actions,T("No local recipient is available.","Сейчас в городе некому передать программку."),18,Ink);
                else
                {
                    var names=new OptionButton{Name="programme-reader",FitToLongestItem=false,ClipText=true};
                    foreach (var reader in market.Readers) names.AddItem(CharacterName(reader.Id));
                    actions.AddChild(names);
                    names.Select(0);
                    RoomLink(actions,T("Give the original","Подарить оригинал"),
                        ()=>Review(ProgrammeAction.Gift,null,market.Readers[names.Selected])).Name="programme-gift";
                }
            }
            else OverviewLabel(actions,T("Only the history remains in your file.","У вас осталась только история передач."),19,Ink);
        }
        Rule(desk,Burgundy,2);
        PrintLine(desk,T("On sale / in my collection","На столе / у меня"),market.Listings.Count+" / "+market.Owned.Count);
        OverviewLabel(desk,hint,17,Ink);
        var others=market.Listings.Where(p=>p.Serial!=catalogue[selected].Serial).ToArray();
        if (others.Length>0)
        {
            CareerKicker(desk,T("ALSO ON THE TABLE","ЕЩЁ НА СТОЛЕ"),Burgundy);
            foreach (var other in others.Take(3))
            {
                var game=_world.Fixtures.Single(f=>f.Id==other.Fixture);
                var otherClub=game.HomeClubId==other.Club ? game.AwayClubId : game.HomeClubId;
                RoomLink(desk,MatchDate(other.Printed)+"   /   "+ClubTableName(otherClub)+"   /   "+
                    Money(other.Ask(market.On)),()=>OpenProgrammeFair(other.Serial)).Name="programme-offer-"+other.Serial.ToString("N");
            }
        }
        if (career.Origin is {Reason:ClubReason.Family} story && market.Legacy==null &&
            !history.Any(m=>m.Action==ProgrammeAction.Inherit))
            OverviewLabel(desk,T("Ask your family about the bequest on a family visit from ",
                "Спросите родных о наследстве на семейной встрече начиная с ")+LongDate(story.On.AddDays(28)),17,Burgundy);
    }
}
