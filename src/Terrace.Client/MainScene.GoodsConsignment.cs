using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string StallHeading(bool closed) => closed
        ? BiographyText("Shop statement","Отчёт лавки")
        : BiographyText("Shop agreement","Договор с лавкой");

    private string StallWording(GoodsRun job,bool closed)
    {
        var c=job.Stall;
        var listing=c.Listing is {} promotion
            ? BiographyText(" Exchange listing · "," Афиша обмена · ")+MatchDate(promotion.Match) : string.Empty;
        if (!closed)
            return BiographyText($"Turnstile · {c.Quantity} × {Money(c.Price)} · shelf {Money(c.Fee)} through {MatchDate(c.Due)}. Artwork · {CharacterName(c.Artist)} (10%). Shop 15%, group 75%.",
                $"«У турникета» · {c.Quantity} × {Money(c.Price)} · место {Money(c.Fee)} по {MatchDate(c.Due)}. Рисунок · {CharacterName(c.Artist)} (10%). Лавка 15%, группа 75%.")+listing;
        var end=job.Returned;
        if (end.Withdrawn) return BiographyText($"Withdrawn · {c.Quantity} returned. Shelf fee {Money(c.Fee)} retained.",
            $"Отозвано · вернулось {c.Quantity} шт. Удержано за место {Money(c.Fee)}.");
        if(c.Listing!=null)
        {
            var ordinary=(c with {Listing=null}).Settle(_world,job,end.On);
            listing=BiographyText($" · Listing +{end.Sold-ordinary.Sold}",$" · Афиша +{end.Sold-ordinary.Sold}");
        }
        return BiographyText($"Sold {end.Sold}/{c.Quantity} · takings {Money(end.Gross)}\nGroup {Money(end.Net)} · artist {Money(end.Royalty)} · shop {Money(end.Commission)}",
            $"Продано {end.Sold} из {c.Quantity} · выручка {Money(end.Gross)}\nГруппе {Money(end.Net)} · автору {Money(end.Royalty)} · лавке {Money(end.Commission)}")+listing;
    }

    private string CutText(ShopMarkdown notice) =>
        BiographyText($"Reduced {MatchDate(notice.On)} · {Money(notice.Price)} each",
            $"Уценка {MatchDate(notice.On)} · {Money(notice.Price)} за штуку");

    private void FillStall(VBoxContainer card,GoodsRun job,Action changed,Action back,Action<EventId> open)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var title=BoldLabel(card,T("TURNSTILE   /   LOCAL SHOP","У ТУРНИКЕТА   /   ЛАВКА"),26,Burgundy);
        title.AddThemeFontOverride("font",_displayFont);
        Rule(card,RuleInk,1);
        var stock=OverviewLabel(card,GoodsLabel(job),19,Ink);
        stock.Name="goods-stall-source";
        Button ButtonFor(string key,string text,Action call)
        {
            var button=AddButton(card,text,call);
            button.Name="goods-stall-"+key;
            button.CustomMinimumSize=new Vector2(0,43);
            button.AddThemeFontSizeOverride("font_size",19);
            return button;
        }
        if (job.Stall is { } signed)
        {
            OverviewLabel(card,StallWording(job,false),18,Ink);
            if (signed.Listing is {} listed)
                RoomLink(card,T("Exchange terms at signing","Правила обмена на дату заказа"),
                    ()=>open(listed.Terms)).Name="goods-stall-agreement";
            if (job.Markdown is { } notice)
                RoomLink(card,CutText(notice)+" →",()=>open(notice.Record)).Name="goods-stall-notice";
            if (job.Returned is { } returned)
            {
                var statement=BoldLabel(card,StallWording(job,true),19,Burgundy);
                statement.Name="goods-stall-paid";
                statement.SetMeta("sold",returned.Sold);
                var result=returned.Net-signed.Fee-job.NetCost+(job.Sale?.Price??0);
                var left=signed.Quantity-returned.Sold;
                OverviewLabel(card,T($"Returned {left} · group stock {job.Stock}\nRun cash result incl. production and rent · {Money(result)}",
                    $"Вернулось {left} шт. · у группы {job.Stock}\nИтог тиража с учётом изготовления и аренды · {Money(result)}"),18,Ink);
                if (returned.Match is { } match)
                    OverviewLabel(card,T("Home date · ","Домашний матч · ")+FixtureLabel(_world.Fixtures.First(f=>f.Id==match)),17,Ink);
                ButtonFor("statement",StallHeading(true)+" →",()=>open(signed.Receipt));
            }
            else
            {
                OverviewLabel(card,T($"On the shelf · {signed.Quantity}. Unsold copies return on {MatchDate(signed.Due)}. An early recall cancels all sales. The shelf fee is final.",
                    $"На полке {signed.Quantity} шт. Остаток вернётся {MatchDate(signed.Due)}. При отзыве продаж не будет, плата за место останется у лавки."),18,Ink);
                if (_simulator.QuoteShopCut(job.Id) is { } lower)
                {
                    var current=signed.Displayed(lower);
                    OverviewLabel(card,T($"One price cut for the remaining dates. Potential sales {current.Low}–{current.High} of {signed.Quantity}.",
                        $"Одно снижение цены до конца недели. Прогноз {current.Low}–{current.High} из {signed.Quantity}."),17,Ink);
                    ButtonFor("cut",T($"Reduce to {Money(lower.Price)} each",
                        $"Снизить до {Money(lower.Price)} за штуку"),()=>
                    {
                        _simulator.LowerShopPrice(lower);
                        changed();
                    });
                }
                ButtonFor("recall",T("Recall copies · forfeit rent","Вернуть тираж без возврата аренды"),()=>
                {
                    _simulator.RecallGoods(signed);
                    changed();
                });
            }
            ButtonFor("licence",StallHeading(false)+" →",()=>open(signed.Approval));
            ButtonFor("back",T("Back to stock","К тиражу"),back).GrabFocus();
            return;
        }
        var choices=Enumerable.Range(1,job.Received-1).ToArray();
        var quantity=StudyOptions(card,"goods-stall-count",T("Copies","Количество"),
            choices.Select(i=>T($"Display {i} of {job.Received}",$"На полку {i} из {job.Received}")).ToArray());
        quantity.Select(choices.Length-1);
        var prices=StudyOptions(card,"goods-stall-price",T("Price","Цена"),
            [T("Local price","Для своих"),T("Regular price","Обычная цена"),T("Premium price","Высокая цена")]);
        prices.Select(1);
        Button promote=null;
        if(ExchangeListing.Offer(_world,job.Owner,_world.CurrentDate) is {} exchange)
        {
            var fee=Money(ExchangeListing.Cost);
            var day=MatchDate(exchange.Match);
            var off=T($"List at exchange · {day} · +{fee}",$"Включить в афишу обмена · {day} · +{fee}");
            var on=T($"Included in listing · {day} · +{fee}",$"В афише обмена · {day} · +{fee}");
            promote=new Button{Text=off,MouseDefaultCursorShape=CursorShape.PointingHand};
            promote.Toggled+=enabled=>promote.Text=enabled ? on : off;
            card.AddChild(promote);
            promote.Name="goods-stall-listing";
            promote.ToggleMode=true;
        }
        var text=OverviewLabel(card,"",18,Ink);
        text.Name="goods-stall-terms";
        var forecast=BoldLabel(card,"",19,Burgundy);
        forecast.Name="goods-stall-forecast";
        GoodsConsignment quote=null;
        var sign=ButtonFor("sign","",()=>
        {
            if (quote==null) return;
            try { _simulator.ConsignGoods(quote); }
            catch (InvalidOperationException) { back(); return; }
            changed();
        });
        ButtonFor("back",T("Back to stock","К тиражу"),back);
        void Draw()
        {
            quote=_simulator.QuoteStall(job.Id,(StallPrice)prices.Selected,choices[quantity.Selected],promote?.ButtonPressed==true);
            sign.Disabled=quote==null || quote.Fee>_world.Organizations[job.Owner].Cash;
            if (quote==null)
            {
                sign.Hide();
                text.Text=T("One shelf per group. Try a day after the previous run closes.",
                    "У группы одна полка. Новый договор доступен на следующий день после закрытия предыдущего.");
                forecast.Text="";
                return;
            }
            sign.Show();
            text.Text=T($"Each {Money(quote.Price)} · 7 days, until {MatchDate(quote.Due)}\nGroup 75% · shop 15% · {CharacterName(quote.Artist)} 10%\nCopy one stays with the members. No rights transfer.",
                $"За штуку {Money(quote.Price)} · 7 дней, по {MatchDate(quote.Due)}\nГруппе 75% · лавке 15% · {CharacterName(quote.Artist)} 10%\nПервый экземпляр участникам. Права остаются у автора.");
            if(quote.Listing!=null)
                text.Text+=T("\nUp to 2 more sales with hosts present and terms still open. Listing fee retained.",
                    "\nДо 2 доп. продаж при явке хозяев и открытом обмене. Сбор за афишу без возврата.");
            var rent=Money(quote.Fee);
            var home=_world.Fixtures.Where(f=>f.HomeClubId==_world.Organizations[job.Owner].ClubId &&
                f.Date>quote.Signed && f.Date<=quote.Due && f.Kind!=FootballFixtureKind.NationalFriendly)
                .OrderBy(f=>f.Date).FirstOrDefault();
            var low=Math.Clamp(quote.Audience+(home==null?-1:1),0,quote.Quantity);
            var high=Math.Clamp(quote.Audience+(home==null?1:4)+(quote.Listing==null?0:ExchangeListing.Limit),0,quote.Quantity);
            var season=home==null ? T("No home match","Нет матча дома") :
                T("Home · ","Дома · ")+MatchDate(home.Date);
            forecast.Text=T($"{season} · expected {low}–{high} sold · last 28 days {quote.Recent}\nRun result after costs · {Money(quote.Margin(job,low))} to {Money(quote.Margin(job,high))}\nRent {rent} even with no sales.",
                $"{season} · прогноз {low}–{high} · за 28 дней продано {quote.Recent}\nИтог тиража с затратами от {Money(quote.Margin(job,low))} до {Money(quote.Margin(job,high))}\nАренда {rent} даже без продаж.");
            forecast.SetMeta("supply",quote.Quantity);
            forecast.SetMeta("listing",quote.Listing!=null);
            forecast.SetMeta("rent",(double)quote.Fee);
            sign.Text=sign.Disabled ? T("Not enough in the till","Не хватает в кассе")
                : T($"Sign and pay {rent}",$"Подписать и заплатить {rent}");
        }
        if(promote!=null) promote.Toggled+=_=>Draw();
        prices.ItemSelected+=_=>Draw();
        quantity.ItemSelected+=_=>Draw();
        Draw();
        quantity.GrabFocus();
    }
}
