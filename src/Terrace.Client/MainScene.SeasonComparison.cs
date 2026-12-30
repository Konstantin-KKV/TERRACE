using Godot;
using System;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    private OrganizationId? _bookOwner;
    private SeasonId? _bookSeason;
    private DateOnly? _bookMonth;

    private void ComparisonBook(VBoxContainer page)
    {
        ClearChildren(page);
        var group = GetSelectedOrganization();
        if (_bookOwner != group.Id)
        {
            _bookOwner = group.Id;
            _bookSeason = null;
            _bookMonth = null;
        }
        var club = _world.Clubs[group.ClubId];
        var passport = _simulator.OrganizationPassport(group.Id);
        InnerMast(page, "comparison-heading", "world_ground_gate", OrganizationName(group.Id) + "    /    " + MatchDate(_world.CurrentDate),
            BiographyText("Season book", "Книга сезонов"), 106);
        var spread = Columns(page, 8);
        var sporting = DocumentSurface(spread, "document", Sheet, 1.24f);
        var financial = DocumentSurface(spread, "receipt", new Color("dfd0b6"), 1);
        var seasons = _world.Seasons.Where(s => s.Participants.Contains(club.Id)).Reverse().ToArray();
        var clubTitle = Columns(sporting);
        ClubPrint(clubTitle, club, 49);
        var name = EditorialLabel(clubTitle, ClubTableName(club.Id), 30, Ink);
        name.VerticalAlignment = VerticalAlignment.Center;
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        OverviewLabel(sporting, BiographyText("League points and group attendance by competition",
            "Очки клуба и посещения группы по турнирам"), 18, MutedInk);
        Rule(sporting, Ink, 2);
        var selector = NewList(162);
        selector.Name = "comparison-seasons";
        StyleRegisterIndex(selector);
        sporting.AddChild(selector);
        var detail = ColumnBody(sporting);
        var visits = passport.Entries.ToDictionary(mark => mark.FixtureId);
        var fixtures = _world.Fixtures.ToDictionary(item => item.Id);
        var results = seasons.Select(s =>
        {
            var standing = _simulator.SeasonStatus(s.Id).Standings.Single(row => row.ClubId == club.Id);
            var attended = s.FixtureIds.Where(visits.ContainsKey).Select(id => visits[id]).ToArray();
            return (Season: s, Rank: standing, Visited: attended);
        }).ToArray();
        foreach (var (season, rank, attended) in results)
        {
            string flag = season.IsComplete ? BiographyText("Final", "Итог") :
                rank.Played > 0 ? BiographyText("Open", "Идёт") : BiographyText("Scheduled", "В планах");
            string points = BiographyText($"{rank.Points} pts", $"{rank.Points} очк.");
            var label = $"{LeagueEdition(season)}   /   {flag}   /   {points}   /   {attended.Length} ";
            var row = selector.AddItem(label + BiographyText("visits", "посещ."));
            selector.SetItemMetadata(row, season.Id.Value.ToString());
            selector.SetItemTooltip(row, label + " · " + SeasonRankText(rank));
        }
        void ShowSeason(int index)
        {
            var (season, rank, attended) = results[index];
            _bookSeason = season.Id;
            ClearChildren(detail);
            var date = season.CompletedOn is { } end ? MatchDate(end) :
                rank.Played > 0 ? MatchDate(_world.CurrentDate) : MatchDate(season.FixtureIds.Min(id => fixtures[id].Date));
            EditorialLabel(detail, LeagueEdition(season) + "   /   " + date, 24, Burgundy).Name = "comparison-current";
            OverviewLabel(detail, SeasonRankText(rank), 19, Ink);
            var record = BiographyText($"W {rank.Won}   D {rank.Drawn}   L {rank.Lost}     Goals {rank.GoalsFor}–{rank.GoalsAgainst}",
                $"В {rank.Won}   Н {rank.Drawn}   П {rank.Lost}     Мячи {rank.GoalsFor}–{rank.GoalsAgainst}");
            BoldLabel(detail, record, 18, Ink).AddThemeFontOverride("font", _figureFont);
            int away = attended.Count(v => v.Venue == MatchdayVenue.Away);
            int people = attended.Sum(v => v.Party);
            OverviewLabel(detail, BiographyText($"Matches attended {attended.Length} of {rank.Played}   /   Away {away}   /   Individual visits {people}",
                $"Посещено {attended.Length} из {rank.Played}   /   Выезды {away}   /   Проходы участников {people}"), 18, Ink);
            var history = new HFlowContainer { Name = "season-form" };
            detail.AddChild(history);
            foreach (var game in season.FixtureIds.Select(id => fixtures[id])
                         .Where(g => g.HomeClubId == club.Id || g.AwayClubId == club.Id).OrderBy(g => g.Date))
            {
                bool wasThere = visits.ContainsKey(game.Id);
                string score = game.Result is { } outcome ? $"{outcome.HomeGoals}–{outcome.AwayGoals}" : "·";
                var day = game.Date.ToString("dd.MM", UiCulture);
                var post = RoomLink(history, $"{day}   {score}" + (wasThere ? "   ✓" : ""), () => OpenMatchday(game.Id), false);
                var opponent = game.HomeClubId == club.Id ? game.AwayClubId : game.HomeClubId;
                post.Icon = ClubBadge(opponent);
                post.AddThemeConstantOverride("icon_max_width", 26);
                post.AddThemeConstantOverride("h_separation", 9);
                post.Name = "comparison-match-" + game.Id.Value;
                post.TooltipText = post.AccessibilityName = FixtureLabel(game) + "   " + score + "   /   " + MatchDate(game.Date);
            }
            OverviewLabel(detail, BiographyText("Home score first. A tick marks a stamped visit.",
                "Хозяева указаны первыми. Галочка отмечает посещение со штампом."), 16, MutedInk);
        }
        int Period(LeagueSeason season) => LifeChapter.Season(
            season.FixtureIds.Select(id=>fixtures[id].Date).DefaultIfEmpty(_world.CurrentDate).Min());
        Action<int> followLeague=null;
        if (results.Length > 0)
        {
            int chosen = Math.Max(0, Array.FindIndex(seasons, item => item.Id == _bookSeason));
            selector.ItemSelected += row =>
            {
                ShowSeason((int)row);
                followLeague?.Invoke(Period(seasons[(int)row]));
            };
            selector.Select(chosen);
            selector.EnsureCurrentIsVisible();
            ShowSeason(chosen);
        }
        else
        {
            selector.Hide();
            OverviewLabel(detail, BiographyText("No league season for this club.", "У клуба пока нет сезона в лиге."), 19, Ink);
        }
        if (_world.Career?.IsPersonalMode!=true)
            RoomLink(financial,BiographyText("Review the group’s season","Сезон группы по записям"),()=>
            {
                var chosen=seasons.FirstOrDefault(s=>s.Id==_bookSeason);
                followLeague=ShowSeasonStatement(financial,page,chosen==null ? LifeChapter.Season(_world.CurrentDate) : Period(chosen),
                    yr=>
                    {
                        if(seasons.Any(s=>s.Id==_bookSeason && Period(s)==yr)) return;
                        var index=Array.FindIndex(seasons,s=>Period(s)==yr);
                        if(index<0)
                        {
                            _bookSeason=null;
                            selector.DeselectAll();
                            ClearChildren(detail);
                            OverviewLabel(detail,BiographyText("No league dates in this period.","В этом периоде нет матчей лиги."),18,Ink);
                            return;
                        }
                        selector.Select(index);
                        selector.EnsureCurrentIsVisible();
                        ShowSeason(index);
                    });
            }).Name="season-review-open";
        CashPeriods(financial);
    }

    private void CashPeriods(VBoxContainer sheet)
    {
        EditorialLabel(sheet, BiographyText("Cash by month", "Касса по месяцам"), 28, Ink);
        OverviewLabel(sheet, BiographyText("Spendable cash only. Select a month to inspect its entries.",
            "Только свободные средства. Выберите месяц, чтобы сверить проводки."), 18, MutedInk);
        Rule(sheet, Ink, 2);
        var moves = _ledgerEntries.Where(e => e.Date <= _world.CurrentDate && LedgerCashEffect(e) != 0m)
            .GroupBy(e => new DateOnly(e.Date.Year, e.Date.Month, 1)).OrderByDescending(set => set.Key).ToArray();
        if (moves.Length == 0)
        {
            OverviewLabel(sheet, BiographyText("No movement yet. Review the budget before the first payment.",
                "Движения пока нет. До первого платежа можно проверить бюджет."), 19, Ink);
            SeasonLink(sheet, Ui("budget"), "comparison-budget", () => OpenAccounts("audit"));
            return;
        }
        var index = NewList(162);
        index.Name = "cash-months";
        StyleRegisterIndex(index);
        index.AddThemeFontOverride("font", _figureFont);
        sheet.AddChild(index);
        var detail = ColumnBody(sheet);
        var months = moves.Select(period =>
        {
            var income = period.Sum(e => Math.Max(0m, LedgerCashEffect(e)));
            var costs = -period.Sum(e => Math.Min(0m, LedgerCashEffect(e)));
            var caption = period.Key.ToString("MM.yyyy", UiCulture);
            index.AddItem($"{caption}     {Signed(income)}     {Signed(-costs)}     =   {Signed(income-costs)}");
            return (period, income, costs, caption);
        }).ToArray();
        // The twelve calendar months ending in the selected month, including months with no entries.
        var net = months.ToDictionary(item => item.period.Key, item => item.income - item.costs);
        var series = new Control { Name = "cash-trend", CustomMinimumSize = new Vector2(0, 119),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = months.Length > 1 };
        sheet.AddChild(series);
        sheet.MoveChild(series, detail.GetIndex());
        var values = new decimal[12];
        var monthTicks = new string[12];
        decimal highest = 1;
        string periodTitle = "";
        series.Draw += () =>
        {
            float step = series.Size.X / values.Length;
            series.DrawString(_figureFont, new Vector2(0, 18), periodTitle, HorizontalAlignment.Left, series.Size.X, 16, Ink);
            series.DrawLine(new Vector2(0, 60), new Vector2(series.Size.X, 60), MutedInk, 1);
            for (int i = 0; i < values.Length; i++)
            {
                if (i % 3 == 0) series.DrawLine(new Vector2(step * i, 26), new Vector2(step * i, 94), RuleInk, 1);
                series.DrawString(_figureFont, new Vector2(i * step, 114), monthTicks[i] ?? "", HorizontalAlignment.Center, step, 15, Ink);
                float extent = (float)(values[i]/highest) * 34;
                float x = i * step + step * .14f;
                series.DrawRect(new Rect2(x, 60 - Math.Max(0,extent), step * .72f, Math.Max(1,Math.Abs(extent))),
                    extent > 0 ? new Color("265045") : extent < 0 ? Burgundy : MutedInk);
            }
        };
        series.Resized += series.QueueRedraw;
        void ShowMonth(int slot)
        {
            ClearChildren(detail);
            var (period, income, costs, caption) = months[slot];
            _bookMonth = period.Key;
            if (series.Visible)
            {
                DateOnly start = period.Key.AddMonths(-11);
                periodTitle = BiographyText("Monthly net", "Изменение за месяц") + "    " + start.ToString("MM.yyyy") + " — " + caption;
                string details = periodTitle;
                for (int i = 0; i < values.Length; i++)
                {
                    var date = start.AddMonths(i);
                    monthTicks[i] = date.ToString("MM", UiCulture);
                    values[i] = net.TryGetValue(date, out var change) ? change : 0;
                    details += "\n" + date.ToString("MM.yyyy") + "    " + Signed(values[i]);
                }
                highest = Math.Max(1, values.Max(value => Math.Abs(value)));
                series.TooltipText = series.AccessibilityName = details;
                series.QueueRedraw();
            }
            EditorialLabel(detail, caption + "   /   " + Signed(income-costs), 24, Burgundy).Name = "comparison-net";
            var scale = Math.Max(income, costs);
            foreach (var (type, value, dye) in new[] {
                (BiographyText("In", "Приход"), income, new Color("265045")),
                (BiographyText("Out", "Расход"), costs, Burgundy) })
            {
                var line = Columns(detail);
                var text = BoldLabel(line, type + "   " + Money(value), 18, Ink);
                text.CustomMinimumSize = new Vector2(158,0);
                var bar = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
                line.AddChild(bar);
                bar.Draw += () =>
                {
                    bar.DrawRect(new Rect2(0,7,bar.Size.X,9), RuleInk);
                    bar.DrawRect(new Rect2(0,7,bar.Size.X * (float)(value / scale),9), dye);
                };
                bar.Resized += bar.QueueRedraw;
            }
            foreach (var entry in period)
                SeasonLink(detail, OverviewDate(entry.Date) + "   " + LedgerCategoryText(entry.Category) + "   " + Signed(LedgerCashEffect(entry)),
                    "period-entry-" + entry.Id, () => { OpenAccounts("receipts"); FocusPayment(entry.Id); });
        }
        int chosen = Math.Max(0, Array.FindIndex(months, item => item.period.Key == _bookMonth));
        index.ItemSelected += row => ShowMonth((int)row);
        index.Select(chosen);
        index.EnsureCurrentIsVisible();
        ShowMonth(chosen);
    }
}
