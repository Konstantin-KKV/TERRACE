using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private bool _trustGuarantee;

    private string TrustTitle(bool refund) => refund
        ? BiographyText("Club preservation · refund","Фонд клуба · возврат взноса")
        : BiographyText("Club preservation · private contribution","Фонд клуба · личный взнос");

    private string TrustOutcome(TrustDecision decision) => decision switch
    {
        TrustDecision.Seated => BiographyText("Licence restored. One community seat in the cooperative.",
            "Лицензия восстановлена. У объединения одно место в кооперативе."),
        TrustDecision.Shortfall => BiographyText("Funding fell short. The group deposit was returned.",
            "Сбор не закрыт. Взнос группы вернулся в кассу."),
        TrustDecision.NoDelegation => BiographyText("The delegation was incomplete at the match. All contributions returned.",
            "На матче не было полной делегации. Все взносы возвращены."),
        _ => BiographyText("The founding group disbanded. All contributions returned.",
            "Группа распалась. Все взносы возвращены.")
    };

    private string TrustVote(SupporterTrust t) => BiographyText(
        $"For · {t.Support()} / {t.Threshold} needed. Group pledge · {t.Pledge()}.",
        $"За · {t.Support()} при пороге {t.Threshold}. Взнос группы · {t.Pledge()}.");

    private void BuildTrust(VBoxContainer parent, Organization group)
    {
        var filed = _world.ClubTrust;
        var t = filed ?? _simulator.ConsultTrust(group.Id,_trustGuarantee);
        if (t == null || t.Founder != group.Id) return;
        bool available = _world.NorthRoom != null || _simulator.RoomProject(group.Id) != null;
        if (_readingRoomOpen && available)
        {
            BuildReadingRoom(parent,group,t);
            return;
        }
        var row = Columns(parent,9);
        var roll = DocumentSurface(row,"ticket",Sheet,.94f,16,12);
        var terms = DocumentSurface(row,"receipt",Newsprint,1.14f,16,12);
        MemberPrint(roll,"trust-board",TerraceKitArt.Photo("hq_native"),_world.Clubs[group.ClubId].Name,
            BiographyText("Members' trust","Объединение болельщиков"),82,23);
        PrintLine(roll,BiographyText("Delegate","Делегат"),CharacterName(t.Delegate));
        PrintLine(roll,BiographyText("Home match","Домашний матч"),LongDate(t.Match));
        PrintLine(roll,BiographyText("Hearing","Решение комиссии"),LongDate(t.Hearing()));
        var links = Columns(roll);
        RoomLink(links,BiographyText("Matchday","К матчу"),() => OpenMatchday(t.Fixture)).Name = "trust-match";
        if (filed != null)
            RoomLink(links,BiographyText("Minutes","Протокол"),() => OpenArchiveRecord(t.Minutes)).Name = "trust-minutes";
        else
            OverviewLabel(roll,BiographyText("The usual licence review costs 35 and takes two days. It gives no seat.",
                "Обычная проверка лицензии стоит 35 и длится два дня. Места в кооперативе она не даёт."),17,Ink);

        if (t.Ruling is { } decision)
        {
            BoldLabel(terms,TrustOutcome(decision.Decision),20,Burgundy).Name = "trust-result";
            PrintLine(terms,BiographyText("Collected / balance","Собрано / остаток"),$"{t.Collected()} / {t.Balance()}");
            if (decision.Decision == TrustDecision.Seated)
                PrintLine(terms,BiographyText("Licence / share","Лицензия / пай"),"35 / 15");
            else
                PrintLine(terms,BiographyText("Refunded / group","Возвращено в кассу"),Money(t.Pledge()));
            RoomLink(terms,BiographyText("Read the ruling","Решение комиссии"),() => OpenArchiveRecord(decision.Record))
                .Name = "trust-paper";
            if (available)
                RoomLink(terms,BiographyText("North Bank · reading room","North Bank · читальный зал"),
                    () => ShowReadingRoom(true)).Name = "room-open";
            return;
        }

        if (filed != null && !t.Approved())
        {
            BoldLabel(terms,BiographyText("No mandate. No money taken.","Группа против. Деньги остались в кассе."),21,Burgundy)
                .Name = "trust-rejected";
            OverviewLabel(terms,TrustVote(t),18,Ink);
            OverviewLabel(terms,BiographyText("You can still apply for the usual licence review below.",
                "Ниже можно подать обычную заявку в федерацию."),17,Ink);
            return;
        }
        EditorialLabel(terms,BiographyText("Community share","Пай болельщиков"),23,Burgundy).Name = "trust-desk";
        OverviewLabel(terms,BiographyText("35 for club licensing and 15 for a cooperative seat. The delegate and one other founder must attend together. A refusal returns every contribution.",
            "35 за лицензию клуба и 15 за место в кооперативе. На матче нужны делегат и ещё один учредитель. При отказе каждый получит свой взнос обратно."),17,Ink);
        if (filed == null)
        {
            var options = new VBoxContainer();
            terms.AddChild(options);
            var choice = Columns(options);
            foreach (var full in new[]{false,true})
            {
                var toggle = RoomLink(choice,full ? BiographyText("Group · 50","Касса · 50") :
                    BiographyText("Group 35 + supporter 15","Касса 35 + личные 15"),() =>
                {
                    _trustGuarantee = full;
                    RefreshInstitutions();
                    FocusIntakeTarget(_institutions.FindChild(full ? "trust-full" : "trust-split",true,false) as Control);
                },arrow:false);
                toggle.Name = full ? "trust-full" : "trust-split";
                if (full == t.Guarantee) PrimaryStyle(toggle);
            }
            OverviewLabel(options,TrustVote(t),17,Ink);
            var review = new VBoxContainer();
            terms.AddChild(review);
            review.Hide();
            var ask = RoomLink(options,BiographyText("Review the ballot","Обсудить предложение"),() =>
            {
                options.Hide();
                review.Show();
                FocusIntakeTarget(review.FindChild("trust-cancel",true,false) as Control);
            });
            ask.Name = "trust-review";
            var actions = Columns(review);
            RoomLink(actions,BiographyText("Cancel","Отмена"),() =>
            {
                review.Hide();
                options.Show();
                ask.GrabFocus();
            },arrow:false).Name = "trust-cancel";
            RoomLink(actions,t.Approved() ? BiographyText("Vote and reserve ","Голосовать и внести ") + Money(t.Pledge())
                : BiographyText("Record rejection","Записать отказ"),() => RunCultureAction(() =>
            {
                var mandate = _simulator.SubmitTrust(t);
                return TrustVote(mandate);
            }),arrow:false).Name = "trust-submit";
            OverviewLabel(review,TrustVote(t) + BiographyText(" One vote per offer. Direct licensing waits for the ruling.",
                " Голосование однократное. При одобрении обычная заявка ждёт решения комиссии."),17,Ink);
            foreach (var v in t.Roll)
            {
                var view = v.Position switch
                {
                    TrustPosition.MutualAid => BiographyText("Back either bid","За оба варианта"),
                    TrustPosition.KeepReserve => BiographyText("Share the cost","Разделить расходы"),
                    TrustPosition.SoleBacker => BiographyText("Group funds only","Только из кассы"),
                    _ => BiographyText("Neither bid","Не поддерживает оба варианта")
                };
                PrintLine(review,CharacterName(v.Voter),view + $"  ×{v.Weight}");
            }
            return;
        }

        PrintLine(terms,BiographyText("Reserved / needed","Собрано / цель"),$"{t.Balance()} / {SupporterTrust.Required}");
        if (t.Collected() == SupporterTrust.Required)
        {
            BoldLabel(terms,BiographyText("Funded. Check entry and book the group visit.",
                "Сбор закрыт. Проверьте допуск и оформите поход группы."),18,Burgundy).Name = "trust-funded";
            return;
        }
        OverviewLabel(terms,BiographyText("A supporter may contribute 15 in personal career mode before the hearing.",
            "До решения комиссии болельщик может внести 15 в режиме личной карьеры."),17,Ink).Name = "trust-awaiting";
    }

    private void BuildPersonalShare(VBoxContainer parent, PersonalCareer career)
    {
        if (_world.ClubTrust is not { Deposit: not null, Guarantee: false } t ||
            _world.Characters[career.CharacterId].ClubAffinity != t.Club ||
            t.Ruling != null && (t.Subscription == null || _world.CurrentDate.DayNumber - t.Hearing().DayNumber > 6)) return;
        var slip = DocumentSurface(parent,"ticket",Sheet,1,16,10);
        BoldLabel(slip,_world.Clubs[t.Club].Name + "   /   " + BiographyText("Supporters’ trust","Фонд болельщиков"),
            18,Burgundy).Name = "trust-personal";
        if (t.Ruling is { } result)
        {
            OverviewLabel(slip,TrustOutcome(result.Decision),17,Ink);
            BoldLabel(slip,result.PrivateReturn == null ? BiographyText("Share funded · 15","Пай оплачен · 15") :
                BiographyText("Refunded to you · 15","Вам возвращено · 15"),18,Ink).Name = "trust-personal-result";
            RoomLink(slip,BiographyText("Find my receipt","К моему чеку"),() =>
                OpenLifeSource(result.PrivateReturn ?? t.Subscription.Receipt)).Name = "trust-my-receipt";
            return;
        }
        if (t.Subscription != null)
        {
            OverviewLabel(slip,BiographyText("Your 15 is reserved. A refusal returns it to this account.",
                "Ваши 15 отложены. При отказе деньги вернутся на этот счёт."),17,Ink);
            BoldLabel(slip,BiographyText("Hearing · ","Решение комиссии · ")+LongDate(t.Hearing()),18,Burgundy)
                .Name = "trust-my-pledge";
            RoomLink(slip,BiographyText("Find my receipt","К моему чеку"),() =>
                OpenLifeSource(t.Subscription.Receipt)).Name = "trust-my-receipt";
            return;
        }
        OverviewLabel(slip,BiographyText("The group put up 35. Give 15 towards its seat by ",
            "Группа внесла 35. Можно добавить 15 на её пай до ") + LongDate(t.Match) +
            BiographyText(". Refusal means a full refund. You receive no personal share.",
            ". При отказе взнос вернут. Личной доли в клубе вы не получаете."),17,Ink);
        PrintLine(slip,BiographyText("Personal funds","Личные средства"),Money(_world.PersonalBalance(career.CharacterId)));
        var pay = RoomLink(slip,BiographyText("Contribute · 15 and 1 h","Внести · 15 и 1 ч"),() =>
            RunCareerAction(() =>
            {
                _simulator.SubscribeTrust(t.Minutes);
                return TrustTitle(false);
            },"trust-my-pledge"));
        pay.Name = "trust-give";
        pay.Disabled = !_simulator.CanSubscribeTrust();
        if (pay.Disabled) OverviewLabel(slip,BiographyText("Requires an active career with 15 and one free hour.",
            "Нужны действующая карьера, 15 личных средств и свободный час."),17,Burgundy);
    }
}
