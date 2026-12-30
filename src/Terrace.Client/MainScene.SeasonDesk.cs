using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void ShowDivisionChallenge(FootballClub side, DivisionChallenge bracket)
    {
        if (_world.CurrentDate.DayNumber-bracket.Decision.DayNumber>65) return;
        var headline=bracket.Complete
            ? BiographyText("Upper division next season","В высшем дивизионе на следующий сезон")
            : bracket.Seeded ? BiographyText("Two legs · if level, higher B finish wins","Два матча · при равенстве решает место в B")
            : LeagueCalendar.IsZellijGame(bracket.Third.Return)
                ? BiographyText("Two legs · aggregate, away goals, then penalties","Два матча · сумма, голы в гостях, затем пенальти")
            : BiographyText("Two legs · level on aggregate goes to penalties","Два матча · при равенстве по сумме решат пенальти");
        BoldLabel(_seasonDesk,headline,19,Burgundy).Name="challenge-status";
        int n=0;
        foreach(var tie in bracket.Ties)
        {
            string rank=bracket.Seeded ? (tie==bracket.Fourth ? "4 / 5" : "3 / 6")
                : tie==bracket.Fourth ? "13 / 4" : "14 / 3";
            var title=rank+"   "+_world.Clubs[tie.Incumbent].Name+"  —  "+_world.Clubs[tie.Challenger].Name;
            if(tie.Winner is { } winner && tie.Aggregate is { } score)
            {
                title=rank+"   "+_world.Clubs[winner].Name+"   "+score.Scored+"–"+score.Against+
                    BiographyText(" on aggregate"," по сумме")+(tie.OnKicks ? BiographyText(" (pens.)"," (пен.)") : "");
                if(tie.AwayGoalsDecided)
                    title+=BiographyText(" · away goals"," · голы в гостях");
                if(bracket.Seeded && score.Scored==score.Against)
                    title+=BiographyText(" · by rank"," · по месту в B");
                title+=bracket.Seeded || tie.Changed ? BiographyText(" · up"," · повышение") : BiographyText(" · stay up"," · остаётся");
            }
            OverviewLabel(_seasonDesk,title,17,Ink).Name="challenge-pair-"+(n/2+1);
            foreach(var game in new[]{tie.First,tie.Return})
            {
                ++n;
                var text=MatchDate(game.Date)+" · "+FixtureLabel(game);
                if(game.Result is { } result) text+=$"   {result.HomeGoals}–{result.AwayGoals}";
                if(game.HomeClubId==side.Id || game.AwayClubId==side.Id)
                    SeasonLink(_seasonDesk,text,"challenge-game-"+n,()=>OpenMatchday(game.Id));
                else OverviewLabel(_seasonDesk,text,17,Ink).Name="challenge-game-"+n;
            }
        }
    }

    private void ShowFiligranaDraw(FootballClub side,FiligranaBracket bracket)
    {
        string Team(ClubId id)=>ClubTableName(id);
        var line=bracket.Direct ? BiographyText("Third goes up directly · ","Третья прямая путёвка · ")+Team(bracket.LeagueOrder[2])
            : bracket.Winner is { } up ? BiographyText("Promoted after the final · ","Через финал выходит · ")+Team(up)
            : BiographyText("Playoffs · places 3–8","Стыки · места 3–8");
        BoldLabel(_seasonDesk,line,19,Burgundy).Name="filigrana-status";
        OverviewLabel(_seasonDesk,BiographyText("Top two · ","Первые два места · ")+
            Team(bracket.LeagueOrder[0])+" / "+Team(bracket.LeagueOrder[1])+
            BiographyText($"   ·   Gap to fourth {bracket.Gap} pts",$"   ·   Отрыв от 4-го места {bracket.Gap} очк."),17,Ink);
        int n=0;
        foreach(var round in bracket.Rounds)
        {
            foreach(var game in round.Games)
            {
                ++n;
                var stage=n switch
                {
                    <=2=>BiographyText("Playoff","Стыки"),
                    <=4=>BiographyText("Semi · 1","Полуфинал · 1"),
                    <=6=>BiographyText("Semi · 2","Полуфинал · 2"),
                    7=>BiographyText("Final · 1","Финал · 1"),
                    _=>BiographyText("Final · 2","Финал · 2")
                };
                var text=stage+" · "+MatchDate(game.Date)+" · "+FixtureLabel(game);
                if(game.Result is { } score)
                {
                    text+=$"  {score.HomeGoals}–{score.AwayGoals}";
                    if(bracket.Decisions.TryGetValue(game.Id,out var decision))
                    {
                        if(n>2 && round.Games[n==6 ? 1 : 0].Result is { } first)
                            text+=$"  ({score.HomeGoals+first.AwayGoals}–{score.AwayGoals+first.HomeGoals})";
                        if(decision==TieBreak.Standings)
                            text+=BiographyText(" · by rank "," · по месту в лиге ")+Team(game.HomeClubId);
                        else if(decision==TieBreak.Kicks && bracket.Winner is { } winner)
                            text+=BiographyText(" · pens. "," · пен. ")+Team(winner);
                    }
                }
                if(game.HomeClubId==side.Id || game.AwayClubId==side.Id)
                    SeasonLink(_seasonDesk,text,"filigrana-game-"+n,()=>OpenMatchday(game.Id));
                else OverviewLabel(_seasonDesk,text,17,Ink).Name="filigrana-game-"+n;
            }
        }
    }

    private void ShowPromotionDraw(FootballClub side,TurnaBracket bracket,LeagueSeason feeder)
    {
        if(feeder.CompletedOn is not { } last || _world.CurrentDate.DayNumber-last.DayNumber>65) return;
        string Team(ClubId id)=>ClubTableName(id);
        var line=bracket.Winner is { } up
            ? BiographyText("Promoted after the final · ","Через финал выходит · ")+Team(up)
            : BiographyText("Waiting in the final · ","В финале ждёт · ")+Team(bracket.LeagueOrder[2]);
        BoldLabel(_seasonDesk,line,19,Burgundy).Name="promotion-status";
        OverviewLabel(_seasonDesk,BiographyText("Automatic promotion · ","Выходят напрямую · ")+
            Team(bracket.LeagueOrder[0])+" / "+Team(bracket.LeagueOrder[1]),17,Ink);
        int n=0;
        foreach(var round in bracket.Rounds)
            foreach(var game in round.Games)
            {
                ++n;
                var result=game.Result is { } score ? $"  {score.HomeGoals}–{score.AwayGoals}" : "";
                var stage=n switch
                {
                    5=>BiographyText("Neutral final","Нейтральное поле")+" · "+AtlasCityLabel(_world.VenueOf(game).City),
                    4=>BiographyText("Return","Ответный матч"),
                    3=>BiographyText("First leg","Первый матч"),
                    _=>BiographyText("Playoff","Стыки")
                };
                if(bracket.Shootouts.Contains(game.Id))
                {
                    var first=n==4 ? round.Games[0] : null;
                    result+=BiographyText(" · pens. "," · пен. ")+Team(LeagueCalendar.Decider(_world.RandomSeed,game,first,out _));
                }
                var text=stage+" · "+MatchDate(game.Date)+" · "+FixtureLabel(game)+result;
                if(game.HomeClubId==side.Id || game.AwayClubId==side.Id)
                    SeasonLink(_seasonDesk,text,"promotion-game-"+n,()=>OpenMatchday(game.Id));
                else OverviewLabel(_seasonDesk,text,17,Ink).Name="promotion-game-"+n;
            }
    }

    private VBoxContainer _seasonDesk;
    private Button _seasonDeskLead;

    private void BuildSeasonDesk()
    {
        _seasonDesk = new VBoxContainer { Name = "season-desk", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _seasonDesk.AddThemeConstantOverride("separation", 6);
        _atlasSide.AddChild(_seasonDesk);
        _atlasSide.MoveChild(_seasonDesk, 0);
    }

    // A regional map and its ticket form one column. Keep the link attached
    // to the selected club when only the inspected city changes.
    private void DockAwayTicket()
    {
        if(!IsInstanceValid(_awayTicketDock) || !IsInstanceValid(_fixturePrintDock)) return;
        bool mapped=_atlasLeagueColumn.Visible && IsInstanceValid(_routePlot) &&
            _routePlot.GetParent()==_atlasLeagueSheet;
        var target=mapped ? _atlasLeagueColumn : _fixturePrintDock;
        if(_awayTicketDock.GetParent()!=target) _awayTicketDock.Reparent(target,false);
    }

    private void RefreshSeasonDesk()
    {
        if (_seasonDesk is null) return;
        if(IsInstanceValid(_awayTicketDock) && _awayTicketDock.GetParent()==_atlasLeagueColumn)
        {
            _atlasLeagueColumn.RemoveChild(_awayTicketDock);
            _awayTicketDock.QueueFree();
        }
        ClearChildren(_seasonDesk);
        _seasonDeskLead = null;
        var group = GetSelectedOrganization();
        var club = _world.Clubs[group.ClubId];
        var dates = _simulator.UpcomingMatchdays(group.Id)
            .Where(item => item.HomeClubId == club.Id || item.AwayClubId == club.Id).OrderBy(item => item.Date).ToList();
        var next = dates.FirstOrDefault();
        var away = dates.FirstOrDefault(item => _world.SupporterVenueOf(club.Id,item)==MatchdayVenue.Away);
        var spread = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 8);
        _seasonDesk.AddChild(spread);

        var sheet = PhotographicSpread(spread, "ref13", new Rect2(484, 200, 866, 332),
            "season-fixture-print", 1f, 214);
        var week = _world.CurrentDate;
        // Long, locally entered club names can extend into the flag on the right of the print.
        // Keep a bright photographic edge while keeping legible stock behind the full measure of type.
        var mount = (PanelContainer)sheet.GetParent().GetParent();
        var veil = new TextureRect
        {
            Name = "season-type-scrim", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore,
            Texture = new GradientTexture2D { Gradient = new Gradient
            {
                Offsets = new[] { 0f, .52f, .82f, 1f },
                Colors = new[] { new Color(.035f, .03f, .025f, .3f), new Color(.035f, .03f, .025f, .72f),
                    new Color(.035f, .03f, .025f, .65f), new Color(.035f, .03f, .025f, .17f) }
            }, Width = 256, Height = 4, FillTo = Vector2.Right }
        };
        mount.AddChild(veil);
        mount.MoveChild(veil, sheet.GetParent().GetIndex());
        sheet.AddThemeConstantOverride("separation", 3);
        if (next is not null)
        {
            var venue = _world.VenueOf(next);
            var round = _simulator.SeasonRoundOf(next.Id);
            var side = LeagueCalendar.IsTurnaFinal(next) ? FanzineCopy("Neutral ground", "Нейтральное поле") : next.HomeClubId == club.Id ? FanzineCopy("Home", "Дома") : FanzineCopy("Away", "В гостях");
            var date = BoldLabel(sheet, MatchDate(next.Date) + "   ·   " + side, 26, new Color("eabf8e"));
            date.Name = "season-next-date";
            var pairing = FixtureLabel(next);
            var title = EditorialLabel(sheet, pairing, pairing.Length > 42 ? 22 : 31, TerracePlanView.Stock);
            title.MaxLinesVisible = 3;
            title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            title.TooltipText = pairing;
            title.MouseFilter = MouseFilterEnum.Pass;
            title.Name = "season-next-clubs";
            title.AddThemeColorOverride("font_shadow_color", new Color("171715"));
            title.AddThemeConstantOverride("shadow_offset_x", 1);
            title.AddThemeConstantOverride("shadow_offset_y", 2);
            title.AddThemeConstantOverride("shadow_outline_size", 2);
            var venueLabel = OverviewLabel(sheet, GroundName(next) + "  ·  " + AtlasCityLabel(venue.City), 20, TerracePlanView.Stock);
            venueLabel.Name = "season-next-ground";
            if (round is { } match)
                OverviewLabel(sheet, LeagueEdition(match.Season) + "   ·   " + FanzineCopy($"Round {match.Round}", $"Тур {match.Round}"), 17, TerracePlanView.Stock);
            _seasonDeskLead = SeasonLink(sheet, FanzineCopy("Open matchday", "Открыть день матча"), "season-open-next", () => OpenMatchday(next.Id));
            _seasonDeskLead.SetMeta("fixture_id", next.Id.Value.ToString());
        }
        else EditorialLabel(sheet, FanzineCopy("No club fixture scheduled", "Матчи клуба пока не назначены"), 27, TerracePlanView.Stock);

        _fixturePrintDock=spread;
        _awayTicketDock=new VBoxContainer { Name="season-trip-ticket",SizeFlagsHorizontal=SizeFlags.ExpandFill };
        spread.AddChild(_awayTicketDock);
        DockAwayTicket();
        var stub = DocumentSurface(_awayTicketDock, "ticket", Sheet, 1f, 14, 8);
        stub.AddThemeConstantOverride("separation", 3);
        if (away is null)
            OverviewLabel(stub, FanzineCopy("No away date in the club calendar.", "В календаре клуба нет назначенного выезда."), 19, Ink);
        else BuildSeasonAway(stub, group, away);

        if (dates.Skip(1).FirstOrDefault() is { } following)
            OverviewLabel(_seasonDesk, FanzineCopy("Then", "Далее") + "   " + OverviewDate(following.Date) + "   ·   " + FixtureLabel(following),
                18, Ink).Name = "season-following-fixture";
        var binding = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        binding.AddThemeConstantOverride("h_separation", 12);
        _seasonDesk.AddChild(binding);
        SeasonLink(binding, FanzineCopy("Seven-day book", "Недельник") + "  ·  " + OverviewDate(week), "season-seven-days", OpenWeekBook);
        var lastSeason = _world.Seasons.Where(s => s.CompletedOn.HasValue && s.Participants.Contains(club.Id))
            .OrderByDescending(s => s.CompletedOn).FirstOrDefault();
        if (lastSeason is not null)
            SeasonLink(binding, FanzineCopy($"Final table · {lastSeason.Name}", $"Итоговая таблица · {lastSeason.Name}"),
                "season-open-archive", () => OpenArchivedClubSeason(club, lastSeason));
        SeasonLink(binding, BiographyText("Season book", "Книга сезонов"), "season-compare", () => OpenAccounts("comparison"));
        SeasonLink(binding, FanzineCopy("Match cities", "Города матчей"), "season-open-atlas", OpenSeasonCities);
        if(_world.RegisterFor(club.Id)?.Schedule is {ItalianPlayoff:true} italy &&
            _world.Seasons.LastOrDefault(s=>s.CompetitionId==italy.Second && s.IsComplete) is { } series &&
            _world.CurrentDate.DayNumber-series.CompletedOn!.Value.DayNumber<=65 &&
            italy.ItalianDraw(_world,series) is { } bracket)
            ShowFiligranaDraw(club,bracket);
        if(_world.RegisterFor(club.Id)?.Schedule is {TurnaPlayoff:true} cup &&
            _world.Seasons.LastOrDefault(s=>s.CompetitionId==cup.Second && s.CompletedOn!=null) is { } feeder &&
            cup.Playoff(_world,feeder) is { } draw)
            ShowPromotionDraw(club,draw,feeder);
        if(_world.RegisterFor(club.Id)?.Schedule is {VarzeaPlayoff:true} brazil &&
            _world.Seasons.LastOrDefault(s=>s.CompetitionId==brazil.Second && s.IsComplete) is { } finished &&
            _world.CurrentDate.DayNumber-finished.CompletedOn!.Value.DayNumber<=79 &&
            brazil.VarzeaDraw(_world,finished) is { } ties)
            ShowDivisionChallenge(club,ties);
        if(_world.RegisterFor(club.Id)?.Schedule is {CrossDivision:true} ladder &&
            _world.Seasons.LastOrDefault(s=>s.CompetitionId==ladder.Upper && s.IsComplete) is { } upper &&
            _world.Seasons.LastOrDefault(s=>s.CompetitionId==ladder.Second && s.IsComplete) is { } lower &&
            _world.CurrentDate.DayNumber-lower.CompletedOn!.Value.DayNumber<=65+LeagueCalendar.ReturnOffset &&
            ladder.Challenge(_world,upper,lower) is { } challenge)
            ShowDivisionChallenge(club,challenge);
        var current = _world.Seasons.LastOrDefault(s => s.Participants.Contains(club.Id) && !s.IsComplete);
        if (current is not null)
        {
            if (_world.RegisterFor(club.Id)?.Schedule is { } rules
                && rules.Includes(current.CompetitionId))
            {
                string text;
                if(rules.FeederPools(current))
                {
                    var first=LeagueCalendar.TitlePool(current,_world.Fixtures);
                    text=first==null ? BiographyText("After 30 rounds, two groups of eight play seven more games. The top two in the first group go up.",
                        "После 30 туров две восьмёрки играют ещё по семь матчей. Выйдут две лучшие команды первой группы.")
                        : first.Contains(club.Id) ? BiographyText("Promotion group · two places. All points count.",
                            "Первая восьмёрка · две путёвки. Все очки сохранены.")
                        : BiographyText("Lower group · places 9–16. All points count.","Вторая восьмёрка · места 9–16. Все очки сохранены.");
                }
                else if (rules.VarzeaPlayoff)
                {
                    text=current.FixtureIds.Count==190 ? BiographyText("2026 · 19 rounds from zero. ","2026 · 19 туров с нуля. ")
                        : BiographyText("38 rounds. ","38 туров. ");
                    text+=BiographyText("Wins break points ties. ","При равенстве очков важны победы. ");
                    text+=current.CompetitionId==rules.Second
                        ? BiographyText("Top two go up. 3 v 6 and 4 v 5 play twice.","Первые две команды выходят напрямую. Стыки в два матча, 3–6 и 4–5.")
                        : BiographyText("The last four go down.","Последние четыре вылетают.");
                }
                else if (rules.UseAwayGoals)
                    text = current.CompetitionId == rules.Second
                        ? BiographyText("Two direct places. Third hosts 14th and fourth hosts 13th first. Ties go to away goals, then penalties.",
                            "Две прямые путёвки. 3-я принимает 14-ю, 4-я принимает 13-ю. При равной сумме решат голы в гостях, затем пенальти.")
                        : BiographyText("Last two go down. 13th and 14th host the return legs. Away goals before penalties.",
                            "Последние две вылетают. 13-я и 14-я принимают ответные стыки. При равной сумме важны голы в гостях.");
                else if (rules.CrossDivision)
                    text = current.CompetitionId == rules.Second
                        ? BiographyText("Top two go up. Third plays 14th and fourth plays 13th, home and away.",
                            "Две прямые путёвки. 3-е место играет с 14-м, 4-е с 13-м. Дома и в гостях.")
                        : BiographyText("Bottom two go down. 13th and 14th face fourth and third from below over two legs.",
                            "Последние две команды вылетают. У 13-й и 14-й по два стыковых матча с 4-й и 3-й командами лиги B.");
                else if (current.CompetitionId == rules.Second)
                    text = rules.ItalianPlayoff
                        ? BiographyText("Top two go up. Third needs a 15-point lead over fourth to avoid playoffs between places 3–8.",
                            "Две прямые путёвки. Если третья команда опережает четвёртую на 15 очков или больше, она тоже выходит напрямую. Иначе стыки между местами 3–8.")
                        : rules.TurnaPlayoff
                        ? BiographyText("First two go up. Third waits in the final for the winner from places 4–7.",
                            "Первые две команды выходят напрямую. Третья ждёт в финале победителя стыков между командами с 4-го по 7-е место.")
                        : BiographyText($"Top {rules.Up} go up", $"Первые {rules.Up} выходят в высший дивизион");
                else if (rules.UsesPools(current))
                {
                    var pool = LeagueCalendar.TitlePool(current,_world.Fixtures);
                    if(rules.DualPools)
                        text=pool==null ? BiographyText("After round 26 the top six play ten more, the other eight play seven. Two go down.",
                            "После 26 туров шестёрка играет ещё десять матчей, остальные восемь — семь. Вылетают два клуба.")
                            : pool.Contains(club.Id) ? BiographyText("Title pool · ten more games. All points count.",
                                "За титул · ещё десять матчей. Все очки сохранены.")
                            : BiographyText("Lower group · seven more games. Two go down.",
                                "За выживание · ещё семь матчей. Вылетают два клуба.");
                    else if(rules.IslandPools)
                        text=pool==null ? BiographyText("Round 26 · top six play ten more, bottom eight play seven. All points count. Three go down.",
                            "После 26 туров шестёрка играет ещё десять матчей, восьмёрка — семь. Все очки сохраняются. Вылетают три клуба.")
                            : pool.Contains(club.Id) ? BiographyText("Title pool · ten more matches, all points count.",
                                "За титул · ещё десять матчей, все очки сохраняются.")
                            : BiographyText("Survival pool · seven more matches, bottom three go down.",
                                "За выживание · ещё семь матчей, три последних клуба вылетают.");
                    else if(rules.HalfCarry)
                        text=(pool==null ? BiographyText("Round 27 · top six play ten more, bottom four play nine.",
                            "После 27 туров шестёрка сыграет ещё десять матчей, четвёрка — девять.")
                            : pool.Contains(club.Id) ? BiographyText("Title pool · ten more games.","За титул · ещё десять матчей.")
                            : BiographyText("Survival pool · nine more games. Last goes down.","За выживание · ещё девять матчей. Последнее место вылетает."))
                            +BiographyText(" Half the regular points carry over, rounded up."," Переносится половина очков первого этапа с округлением вверх.");
                    else text = pool == null
                        ? rules.Split==rules.TopCount/2
                            ? BiographyText("After round 33 · two groups of six play five more games. Points carry over. Last place goes down.",
                                "После 33 туров две шестёрки сыграют ещё по пять матчей. Очки сохраняются. Последнее место вылетает.")
                            : BiographyText("After round 26 · top six for the title, bottom eight for survival. All points carry over.",
                            "После 26 туров шестёрка играет за титул, восьмёрка за выживание. Все очки сохраняются.")
                        : pool.Contains(club.Id) ? BiographyText("Title pool · five extra games","За титул · пять дополнительных матчей")
                        : rules.Down==1 ? BiographyText("Survival pool · last place goes down","За выживание · последнее место вылетает")
                        : BiographyText("Survival pool · bottom four go down","За выживание · последние четыре вылетают");
                }
                else text = BiographyText($"Bottom {rules.Up} go down", $"Последние {rules.Up} вылетают");
                OverviewLabel(_seasonDesk, text, 17, Burgundy).Name = "season-movement-rule";
                if (next!=null && _simulator.TopSixRace(group.Id,next.Id) is { } race)
                {
                    var gap=race.Gap==0?BiographyText("Level on points","Поровну очков"):
                        race.Gap>0 ? BiographyText($"{race.Gap} pts ahead of seventh",$"Отрыв от 7-го места · {race.Gap} очк."):
                        BiographyText($"{-race.Gap} pts behind sixth",$"До 6-го места · {-race.Gap} очк.");
                    OverviewLabel(_seasonDesk,BiographyText($"Top six · {race.Rounds} to play",$"За шестёрку · туров до разделения {race.Rounds}")+
                        "   /   "+gap,18,Ink).Name="season-top-six";
                }
            }
            var standing = _simulator.SeasonStatus(current.Id).Standings.FirstOrDefault(row => row.ClubId == club.Id);
            if (standing is not null)
                OverviewLabel(_seasonDesk, ClubTableName(club.Id) + "   ·   " + LeagueEdition(current) + "   ·   " + SeasonRankText(standing), 18, Ink)
                    .Name = "season-desk-club-position";
        }
    }

    private void BuildSeasonAway(Container paper, Organization group, Fixture fixture, string prefix = "season-away")
    {
        var venue = _world.VenueOf(fixture);
        var destination = prefix == "season-away" ? FanzineCopy("Away  /  ", "Выезд  /  ") : "";
        EditorialLabel(paper, destination + AtlasCityLabel(venue.City), 28, Ink).Name = prefix + "-city";
        OverviewLabel(paper, MatchDate(fixture.Date) + "   ·   " + ClubTableName(fixture.HomeClubId), 19, Ink);
        Rule(paper, Burgundy, 1);
        var payment = _simulator.MatchdayPlanFor(group.Id, fixture.Id);
        var withdrawn = _simulator.CancelledMatchdayPlanFor(group.Id, fixture.Id)?.Cancellation;
        var options = _simulator.PreviewMatchdayOptions(group.Id, fixture.Id).ToList();
        var available = options.Where(option => option.UnavailableReason is null).ToList();
        var booking = available.FirstOrDefault(p => p.Option.Id is MatchdayPlanCatalog.AwayRail or RailPair.Id or MatchdayPlanCatalog.InternationalRail)
            ?? available.FirstOrDefault() ?? options.FirstOrDefault();
        var open = withdrawn is null && payment is null && available.Count > 0;
        string status;
        if (withdrawn is not null)
            status = FanzineCopy("Withdrawn", "Бронь снята") + "   ·   " + MatchDate(withdrawn.CancelledOn) + "   ·   " + Money(withdrawn.Refund);
        else if (payment is not null)
            status = OptionLabel(payment.OptionId) + "   ·   " + FanzineCopy("Paid", "Оплачено") + " " + Money(payment.Cost);
        else if (booking?.UnavailableReason == StandCompact.Blocked)
            status = MatchdayBookingReason(booking.UnavailableReason, fixture, booking);
        else if (booking is not null)
        {
            var deadline = fixture.Date.AddDays(-booking.BookingDays);
            var when = deadline < _world.CurrentDate ? FanzineCopy("Closed", "Бронь закрыта") : FanzineCopy("Book by", "Бронь по");
            status = OptionLabel(booking.Option.Id) + "   ·   " + Money(booking.Option.Cost) + "\n" + when + " " + MatchDate(deadline);
            if (!open && deadline >= _world.CurrentDate) status += "   ·   " + FanzineCopy("Unavailable", "Недоступно");
        }
        else status = FanzineCopy("No travel option for this fixture.", "Для этого матча нет вариантов выезда.");
        var writing = TicketWritingField(paper, prefix + "-writing");
        OverviewLabel(writing, status, 19, Ink).Name = prefix + "-status";
        var action = SeasonLink(paper, open ? FanzineCopy("Compare travel and reserve", "Сравнить и заказать выезд")
            : FanzineCopy("Open travel record", "Открыть ведомость выезда"), prefix + "-action",
            () => { if (open) OpenRoomFor(fixture.Id); else OpenMatchday(fixture.Id); });
        if (prefix == "season-away") paper.MoveChild(action, 1);
        action.SetMeta("fixture_id", fixture.Id.Value.ToString());
        action.SetMeta("booking_open", open);
    }

    private Button SeasonLink(Container parent, string text, string name, Action action)
    {
        var link = RoomLink(parent, text, action);
        link.Name = name;
        if (parent is not HFlowContainer)
        {
            link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        return link;
    }

    private string SeasonRankText(LeagueStandingRow row)
    {
        if (row.Played == 0) return FanzineCopy("No league games played this season", "В этом сезоне сыграно 0 матчей");
        var rank = row.SharedPosition ? FanzineCopy($"Joint place {row.Position}", $"Делит {row.Position}-е место")
            : FanzineCopy($"Place {row.Position}", $"Место {row.Position}");
        return rank + "   ·   " + FanzineCopy($"{row.Points} points in {row.Played} games", $"Очки: {row.Points}, игры: {row.Played}");
    }

    private void OpenSeasonCities()
    {
        _campaignScroll.ScrollVertical += (int)Math.Ceiling(_atlasRoot.GlobalPosition.Y - _campaignScroll.GlobalPosition.Y);
        var key = _atlasDirectory.Visible ? "world-atlas-city-directory" : "world-atlas-layer";
        FocusAtlas(key);
    }

    private void OpenArchivedClubSeason(FootballClub club, LeagueSeason season)
    {
        if (season.CompetitionId == SerrandiaPyramid.Upper || season.CompetitionId == SerrandiaPyramid.Lower)
        {
            ChooseAtlasCity(club.City);
            _serrandiaReviewYear = season.Name;
            if (_world.Cities.Values.FirstOrDefault(city => city.Name == club.City && _atlasDirectoryCities.Any(mapped => mapped.Ids.Contains(city.Id))) is { } city)
                ShowSerrandiaYear(city.CountryId, "serrandia-season-year");
            return;
        }

        OpenFiledTable(season);
    }

    private VBoxContainer _divisionLinks;

    private void PrintDivisionFiling(LeagueSeason season, ClubId club)
    {
        if (DivisionFiling.After(_world,season.Id) is not {} filing) return;
        var outgoing = filing.Leaving.Select(ClubTableName).ToArray();
        var incoming = filing.Joining.Select(ClubTableName).ToArray();
        _seasonStatus.Text += "\n" + BiographyText("Filed ","Решение от ") + MatchDate(filing.Filed) + "   /   " +
            (outgoing.Length+incoming.Length == 0 ? Ui("table-no-exchange") :
                Ui("table-exchange",string.Join(", ",outgoing),string.Join(", ",incoming)));
        _divisionLinks.Visible = true;
        var destination = season.Participants.Contains(club) ? filing.Destination(club) : null;
        var next = destination ?? filing.Next;
        var link = SeasonLink(_divisionLinks, (destination==null ? "" : ClubTableName(club)+"   /   ")+next.DisplayName,
            "division-destination",()=>OpenFiledTable(next));
        link.SetMeta("decision",filing.Decision.Value.ToString());
        link.SetMeta("season",next.Id.Value.ToString());
        if (destination!=null && filing.Opener(_world,club) is { Result:null } opening && opening.Date>_world.CurrentDate)
        {
            var match = SeasonLink(_divisionLinks, BiographyText("First match","Первый матч")+"   /   "+
                MatchDate(opening.Date)+"   ·   "+FixtureLabel(opening),
                "division-opening",()=>OpenMatchday(opening.Id));
            match.SetMeta("fixture",opening.Id.Value.ToString());
        }
    }

    private void OpenFiledTable(LeagueSeason season)
    {
        var table = (Container)_seasonPanel;
        if (table.GetNodeOrNull<Button>("season-generic-return-week") is null)
        {
            var back = SeasonLink(table, FanzineCopy("Back to the current week", "К текущей неделе"),
                "season-generic-return-week", OpenCurrentSeasonDesk);
            table.MoveChild(back, 0);
        }
        _tableCompetition = season.CompetitionId;
        _tableSeason = season.Id;
        RefreshSeason();
        OpenWorldPage(0);
        if (_seasonPicker.Visible) _seasonPicker.GrabFocus();
    }

    private async void OpenCurrentSeasonDesk()
    {
        _pinnedWeek = null;
        var wasReviewing = _serrandiaReviewYear is not null;
        _serrandiaReviewYear = null;
        ShowWorkspace(Workspace.World);
        if (wasReviewing) RefreshWorldAtlas();
        _weekBook.Folded = false;
        RefreshDatedCalendar();
        ShowSeasonColumn();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInsideTree() || !_seasonDesk.IsVisibleInTree()) return;
        _seasonDeskLead?.GrabFocus();
        _campaignScroll.ScrollVertical = 0;
    }
}
