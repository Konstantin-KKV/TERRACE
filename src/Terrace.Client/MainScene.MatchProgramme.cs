using Godot;
using System;
using System.Linq;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _journeyPrint;
    private Button _journeySwitch;
    private PresentationAudio.Context? _journeySound;

    private void BindProgramme(Container header, Organization group, Fixture game, GroundReading reading)
    {
        var open = BiographyText("Match programme", "Программка");
        var back = BiographyText("← Stadium", "← Стадион");
        var tab = _journeySwitch = new Button { Name = "match-programme", Text = open, ToggleMode = true,
            TooltipText = BiographyText("Route, options and attendance", "Маршрут, варианты и посещаемость") };
        StyleIndexEntry(tab);
        header.AddChild(tab);
        var sheets = _matchdayGround.GetChildren().OfType<Control>().Skip(1).Where(n => n.Visible).ToArray();
        var page = _journeyPrint = ColumnBody(_matchdayGround);
        page.Name = "match-journey";
        page.Hide();
        _journeySound = null;
        var hadDetails = false;
        tab.Toggled += visible =>
        {
            if (visible) hadDetails = _legacyMatchday.Visible;
            _legacyMatchday.Visible = !visible && hadDetails;
            if (visible && page.GetChildCount() == 0) BuildProgramme(page, group, game, reading);
            foreach (var sheet in sheets) sheet.Visible = !visible;
            page.Visible = visible;
            tab.Text = visible ? back : open;
            if (visible) TurnSheet(page);
            tab.GrabFocus();
            _campaignScroll.ScrollVertical = 0;
        };
    }

    private void BuildProgramme(VBoxContainer page, Organization group, Fixture game, GroundReading reading)
    {
        var plan = _simulator.CancelledMatchdayPlanFor(group.Id, game.Id) ?? _simulator.MatchdayPlanFor(group.Id, game.Id);
        var show = _simulator.ChoreographyFor(group.Id, game.Id);
        var away = _simulator.MatchdayVenueFor(group.Id, game.Id) == MatchdayVenue.Away;
        var club = _world.Clubs[group.ClubId];
        var venue = _world.VenueOf(game);
        var home = AtlasCityLabel(club.City);
        var destination = AtlasCityLabel(venue.City);
        var played = game.Result != null;
        var passport = played ? _simulator.OrganizationPassport(group.Id) : null;
        var mark = passport?.Entries.FirstOrDefault(e => e.FixtureId == game.Id);
        var cover = JourneyProgramme.Cover(plan?.OptionId);
        _journeySound = JourneyProgramme.Sound(plan, played) switch
        {
            ProgrammeVehicle.Rail => PresentationAudio.Context.Travel,
            ProgrammeVehicle.Coach => PresentationAudio.Context.Road,
            _ => null
        };
        var shortPage = GetWindow().Size.Y < 650 * GetWindow().ContentScaleFactor;
        var issue = DocumentSurface(page, "fanzine", Sheet, 1, 21, shortPage ? 10 : 14);
        issue.Name = "programme-issue";
        issue.AddThemeConstantOverride("separation", shortPage ? 6 : 10);
        ProgrammeMasthead(issue, group, game, away, shortPage);
        var row = Columns(issue, 21);
        var photo = ColumnBody(row, .96f);
        var paper = ColumnBody(row, played ? 1.18f : 1.48f);
        paper.AddThemeConstantOverride("separation", 8);
        var right = ColumnBody(row, 1);
        right.CustomMinimumSize = new Vector2(360, 0);
        right.AddThemeConstantOverride("separation", 9);
        var journey = away && !played;
        // An open fare is not a reservation. The cover shows the ground until a route is filed.
        var vehicle = journey ? JourneyProgramme.Sound(plan, played) : ProgrammeVehicle.None;
        var view = StandSectionProof.ForFixture(mark?.GroundId?.Value ?? _world.GroundIdOf(game)?.Value);
        var subject = view != null ? PrintSubject.Ground : PrintSubject.Turnstiles;
        if (game.Result is { } final && mark != null && final.HomeGoals != final.AwayGoals)
        {
            var win = ClubMargin(game,club.Id) > 0;
            if (!away || !win) subject = win ? PrintSubject.Celebration : PrintSubject.AfterWhistle;
        }
        // A past shortage belongs to the paid, attended journey only.
        if (away && mark != null && plan is { Cancellation: null, Cost: > 0,
            Outcome: { Attendance: > 0, LeftBehind.Count: > 0 } outcome } && outcome.ResolvedOn == mark.Date)
            vehicle = cover;
        subject = vehicle switch
        {
            ProgrammeVehicle.Rail => PrintSubject.Platform,
            ProgrammeVehicle.Coach => PrintSubject.Coach,
            _ => subject
        };
        var key = PrintSource(subject, view);
        var print = ArchivePhotograph(new HistoricalPrint(subject, 0), view);
        string scene = vehicle switch
        {
            ProgrammeVehicle.Rail => BiographyText("Rail journey", "Поезд"),
            ProgrammeVehicle.Coach => BiographyText("Road journey", "Автобус"),
            _ when played => BiographyText("After the whistle", "После свистка"),
            _ => BiographyText("Match venue", "Место встречи")
        };
        var credit = (print == null ? BiographyText("Linocut", "Гравюра") : BiographyText("Illustration", "Иллюстрация"))
            + "   /   " + scene;
        ProgrammePhotograph(photo, print, subject == PrintSubject.Coach ? "coach" : key, credit, club, mark?.Party ?? 0);
        var photoCredit = BoldLabel(photo, credit, 17, MutedInk);
        photoCredit.Name = "programme-photo-credit";
        photoCredit.SetMeta("source_key", print == null ? "linocut" : key);
        photoCredit.SetMeta("subject", subject.ToString());
        photoCredit.TooltipText = print == null
            ? BiographyText("Printed in game. No original photograph.", "Игровая гравюра. Исходного снимка нет.")
            : PrintCredit(key);
        photoCredit.MouseFilter = MouseFilterEnum.Pass;
        photoCredit.SetMeta("transport", vehicle.ToString());
        photoCredit.SetMeta("fixture_id", game.Id.Value.ToString());
        var place = journey ? home + "  →  " + destination : GroundName(game);
        EditorialLabel(photo, place, 24, Ink).Name = "programme-gate";
        if (!journey) BoldLabel(photo, destination, 18, Burgundy);
        else BoldLabel(photo, GroundName(game), 18, Burgundy);
        var terms = !played && plan == null ? _simulator.PreviewMatchdayOptions(group.Id, game.Id).ToArray() : Array.Empty<MatchdayPlanPreview>();
        var localPrint=_world.Career?.OralHistory?.FirstOrDefault(p=>p.Derby==game.Id && p.Group==group.Id);
        if(localPrint is { Edition:OralEdition.BenchInvitation } invitation)
        {
            var meeting=invitation.BenchReport(_world);
            var heading=meeting switch
            {
                null=>BiographyText("Two scarves · meeting planned","Два шарфа · встреча назначена"),
                {Met:true}=>BiographyText("Two scarves · both arrived","Два шарфа · встретились"),
                _=>BiographyText("Two scarves · missed meeting","Два шарфа · встреча не состоялась")
            };
            BoldLabel(photo,heading,19,Burgundy).Name="programme-bench";
            OverviewLabel(photo,meeting switch
            {
                null=>BiographyText("Each party needs its own booking. The invitation grants no entry.",
                    "У каждой стороны своя бронь. Приглашение не даёт права на вход."),
                {Met:true}=>BiographyText("A shared bench before the derby, then back to opposite ends.",
                    "До дерби посидели вместе, потом разошлись по своим трибунам."),
                _=>BiographyText("Both guests needed to arrive with their groups. The invitation has expired.",
                    "Для встречи нужно было пройти со своими группами. Приглашение уже не действует.")
            },18,Ink).Name="programme-bench-note";
        }
        else if(localPrint is { Edition:OralEdition.DerbyCaptions } captions)
        {
            var report=captions.DerbyReport(_world);
            var heading=report==null ? BiographyText("Two captions · signatures at the ground","Две подписи · сбор на стадионе")
                : report.Signed.Count==0 ? BiographyText("No signatures · page left blank","Без подписей · полоса осталась пустой")
                : BiographyText("Signed at the derby","Подписано на дерби")+"   "+report.Signed.Count+" / 2";
            BoldLabel(photo,heading,19,Burgundy).Name="programme-signatures";
            if(report!=null)
                foreach(var who in report.Signed)
                    if(NeighbourhoodVoices.Public(_world,who) is {Memory:not null} witness)
                        EditorialLabel(photo,CharacterName(who)+"   /   "+
                            BiographyText("“"+witness.Memory+"”","«"+witness.MemoryRu+"»"),18,Ink).Name=
                            who==captions.Host ? "derby-first" : "derby-second";
        }
        if (played)
        {
            ProgrammeDispatch(photo, paper, group, game, plan, show, away, passport, mark);
            PrintFiledDesign(photo, show, "programme-design");
        }
        else if (plan == null)
        {
            ProgrammeOffers(paper, group, game, terms);
        }
        else
        {
            EditorialLabel(paper, plan.Cancellation != null ? BiographyText("Cancelled", "Отменено") :
                BiographyText("Confirmed", "Подтверждено"), 34, Ink);
            Rule(paper, Burgundy, 2);
            foreach (string line in new[] {reading.Planned, reading.Actual, reading.PeopleText}.Where(s => !string.IsNullOrWhiteSpace(s)))
                OverviewLabel(paper, line, 21, Ink);
            ProgrammePayment(paper, plan);
        }
        var flags = Terrace.Application.EndAtmosphere.ClothAt(_world.Banners,group.Id,game.Id,played);
        if (flags.Count > 0)
            OverviewLabel(right, (played ? BiographyText("Raised", "Подняли") : BiographyText("Booked banners", "Заявили баннеры")) +
                "  ·  " + string.Join("  /  ",flags.Select(b => b.Slogan)),19,Ink).Name = "programme-banners";
        if (mark != null)
            VisitStub(right, mark, () => OpenVisit(game.Id), "programme-visit", BiographyText("Open visit album", "Открыть альбом"));
        else
        {
            var slip = DocumentSurface(right, "document", Sheet);
            EditorialLabel(slip, played ? BiographyText("No group stamp", "Нет штампа группы") :
                BiographyText("Before the match", "До матча"), 25, Ink);
            if (played)
                OverviewLabel(slip, BiographyText("No visit stamp for this match.", "Посещения этого матча в альбоме нет."), 19, Ink);
            else
            {
                var writing = TicketWritingField(slip, "programme-preview");
                var ready = terms.Where(q => q.UnavailableReason == null).OrderBy(q => q.Option.Cost).FirstOrDefault();
                if (ready != null)
                {
                    var end = MatchDate(game.Date.AddDays(-ready.BookingDays));
                    BoldLabel(writing, BiographyText($"Book by {end}", $"Бронь по {end}"), 20, Burgundy);
                    if (terms.Length > 1)
                        OverviewLabel(writing, OptionLabel(ready.Option.Id), 19, Ink);
                }
                if (plan?.Cancellation is null)
                {
                    var names = away && plan == null && ready != null
                        ? _simulator.PreviewAwayParty(group.Id, game.Id, ready)
                        : _simulator.ProjectedMatchdayMembers(group.Id, game.Id);
                    if (names.Count > 0)
                    {
                        var line = Columns(writing, 6);
                        var seats = plan == null ? ready?.ProjectedAttendance ?? 0 : reading.People;
                        foreach (var id in names.Take(Math.Min(seats, 4))) AddHolderPrint(line, id);
                    }
                }
                OverviewLabel(writing, reading.PeopleCount, 19, Ink);
            }
            SeasonLink(slip, Ui("nav-world"), "programme-map", () =>
            {
                ShowWorkspace(Workspace.World);
                ChooseAtlasCity(venue.City, game.Id);
                OpenSeasonCities();
            });
        }
        if (played && plan != null) ProgrammePayment(right, plan);
        if (_world.Nations is {} series && series.Opening==game.Id && series.Organizer==group.Id)
            OrderReceipt(right,"programme-nations",NationsName(),series.Filed,NationsCup.Cost,series.Transfer,NationsName());
        if (_world.InternationalPrograms.Find(p=>p.FixtureId==game.Id && p.OrganizerId==group.Id)?.Shield is {} shield)
            OrderReceipt(right,"programme-shield",ShieldTitle(),shield.Filed,InvitationShield.Cost,shield.Payment,ShieldTitle());
        if (played && _simulator.ExchangeStatement(group.Id,game.Id) is { Result:{ } source } bill)
        {
            var meeting=_world.InternationalPrograms.Single(p=>p.FixtureId==game.Id).Festival!;
            var label=BoldLabel(right,FestivalTitle(meeting.Kind)+" · "+BiographyText(
                $"at match {bill.MatchAttendance}, at session {bill.FestivalAttendance}",
                $"на матче {bill.MatchAttendance}, на встрече {bill.FestivalAttendance}"),19,Ink);
            label.Name="programme-festival";
            label.SetMeta("session",bill.FestivalAttendance!.Value);
            label.SetMeta("match",bill.MatchAttendance!.Value);
            var total=OverviewLabel(right,BiographyText("Exchange · net cost ","Обмен · итоговый расход ")+Money(bill.Net),19,Burgundy);
            total.Name="programme-exchange-net";
            total.SetMeta("net",(double)bill.Net);
            if (bill.Room>0)
                OrderReceipt(right,"programme-room",BiographyText("Room hire","Аренда площадки"),meeting.Booked,
                    bill.Room,meeting.Debit,FestivalTitle(meeting.Kind));
            SeasonLink(right,BiographyText("Session report","Итоги встречи"),"programme-festival-source",
                ()=>OpenArchiveRecord(source)).SetMeta("source",source.Value.ToString());
        }
        if (_world.ChantPlans.FirstOrDefault(c => c.OrganizationId == group.Id && c.FixtureId == game.Id) is { } rehearsal)
            OrderReceipt(right, "programme-rehearsal", BiographyText("Rehearsal", "Репетиция"), rehearsal.ConfirmedOn,
                rehearsal.Cost, rehearsal.TransactionId, ChantName(rehearsal.MotifId, rehearsal.MotifName));
        if (show is not null)
        {
            var partner = show.OrganizationId == group.Id ? null : show.Partner;
            OrderReceipt(right, "programme-production", BiographyText("Display", "Показ"), show.ConfirmedOn,
                partner?.Cost ?? show.Cost, partner?.TransactionId ?? show.TransactionId, LayoutName(show.LayoutId, show.LayoutLabel));
            if (show.Edition is { } edition)
                OrderReceipt(right, "programme-edition", BiographyText("Stand programme", "Оформление"), edition.OrderedOn,
                    edition.Cost, edition.Payment, EditionName(edition.Programme) + "   /   " + ProgrammeStatus(show));
            var display = show.Cancellation is { } stopped ? DisplayCalledOff(stopped) : played ? BiographyText("See the display", "Посмотреть перформанс") :
                LayoutName(show.LayoutId, show.LayoutLabel) + "   /   " +
                    BiographyText($"Needed {show.MinimumParticipants}", $"Нужно {show.MinimumParticipants}");
            SeasonLink(right, display, "programme-display", () => _journeySwitch.ButtonPressed = false);
        }
        Rule(issue, Ink, 2);
        var foot = Columns(issue, 12);
        var caption = BoldLabel(foot, BiographyText("Next dates", "Дальше по календарю"), 18, Burgundy);
        caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        caption.VerticalAlignment = VerticalAlignment.Center;
        if (played)
        {
            var back = RoomLink(foot, Ui("nav-room"), () => ShowWorkspace(Workspace.Overview));
            back.Name = "programme-return";
            back.AutowrapMode = TextServer.AutowrapMode.Off;
        }
        var dates = MatchdayFixtures(group).Where(f => f.Date > game.Date).Take(3).ToArray();
        var next = Columns(issue, 6);
        foreach (var date in dates)
        {
            var city = _world.VenueOf(date).City;
            string line = OverviewDate(date.Date) + "   /   " + AtlasCityLabel(city);
            if (date.Result is { } resultOnDay) line += $"   {resultOnDay.HomeGoals}–{resultOnDay.AwayGoals}";
            var link = SeasonLink(next, line, "programme-next-" + date.Id.Value, () => OpenMatchday(date.Id));
            link.Text = line;
            link.TooltipText = FixtureLabel(date);
        }
        SeasonLink(next, BiographyText("Season book", "Книга сезонов"), "programme-season", () => OpenAccounts("comparison"));

    }

    private void ProgrammeMasthead(VBoxContainer issue, Organization group, Fixture game, bool away, bool shortPage)
    {
        var played = game.Result.HasValue;
        var mast = Columns(issue, 12);
        var title = played ? BiographyText("FROM THE STAND", "С ТРИБУНЫ") : BiographyText("MATCH PROGRAMME", "ПРОГРАММКА");
        var byline = BoldLabel(mast, title + "   /   " + OrganizationName(group.Id).ToUpper(UiCulture), 20, Burgundy);
        byline.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        byline.Name = "programme-origin";
        var venueType = LeagueCalendar.IsTurnaFinal(game) ? BiographyText("Neutral ground", "Нейтральное поле")
            : CareerUi(away ? "away" : "home");
        var date = BoldLabel(mast, venueType.ToUpper(UiCulture) + "   ·   " + MatchDate(game.Date), 19, Ink);
        date.Name = "programme-venue";
        date.AutowrapMode = TextServer.AutowrapMode.Off;
        date.AddThemeFontOverride("font", _figureFont);
        Rule(issue, Ink, 4);
        var head = Columns(issue, 18);
        void Team(FootballClub side, bool first)
        {
            if (!first) ClubPrint(head, side, 80);
            var team = EditorialLabel(head, ClubTableName(side.Id).ToUpper(UiCulture), played ? 50 : 41, Ink);
            team.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            team.VerticalAlignment = VerticalAlignment.Center;
            team.HorizontalAlignment = first ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            team.Draw += () =>
            {
                var size = team.GetThemeFontSize("font_size");
                var width = team.GetThemeFont("font").GetStringSize(team.Text, HorizontalAlignment.Left, -1, size).X;
                var free = team.Size.X - width - 34;
                if (free > 48)
                    DrawClubBinding(team, side, new Rect2(first ? 0 : team.Size.X - free, team.Size.Y / 2 - 7, free, 14));
            };
            team.Resized += team.QueueRedraw;
            if (first) ClubPrint(head, side, 80);
        }
        Team(_world.Clubs[game.HomeClubId], true);
        var score = game.Result is { } result ? $"{result.HomeGoals}–{result.AwayGoals}" : "×";
        var number = EditorialLabel(head, score, played ? (shortPage ? 77 : 96) : 60, Burgundy);
        number.Name = "programme-end";
        number.AutowrapMode = TextServer.AutowrapMode.Off;
        number.VerticalAlignment = VerticalAlignment.Center;
        number.HorizontalAlignment = HorizontalAlignment.Center;
        number.AccessibilityName = FixtureLabel(game) + " " + score;
        Team(_world.Clubs[game.AwayClubId], false);
        Rule(issue, Ink, 2);
    }

    private static void ProgrammePhotograph(Container parent, Texture2D texture, string key, string credit, FootballClub club, int attendance)
    {
        var photo = new Control { Name = "programme-photo", CustomMinimumSize = new Vector2(0, 204),
            SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore, ClipContents = true,
            AccessibilityName = credit };
        parent.AddChild(photo);
        photo.Draw += () =>
        {
            var area = photo.Size;
            if (area.X < 20 || area.Y < 20) return;
            photo.DrawRect(new Rect2(Vector2.Zero, area), new Color("f5eddb"));
            if (texture != null)
                DrawBleed(photo, texture, new Rect2(7, 7, area.X - 14, area.Y - 14), 1f);
            else
            {
                DrawWorldLinocut(photo, key);
                // In the portable edition print a row of the party under the floodlights.
                int count = Math.Min(attendance, 6);
                float pitch = Math.Min(area.X / (count + .25f), area.Y * .62f);
                var dusk = new Color("10181a");
                for (int i = 0; i < count; ++i)
                {
                    float x = area.X * .5f + pitch * (i - (count - 1) * .5f);
                    float y = area.Y * (.7f + .035f * (i % 3));
                    var head = new Vector2(x, y);
                    float r = pitch * .135f;
                    photo.DrawCircle(head, r, dusk);
                    photo.DrawColoredPolygon(new[] { head + new Vector2(-1.85f*r, 1.65f*r), head + new Vector2(-.65f*r, .72f*r),
                        head + new Vector2(.65f*r, .72f*r), head + new Vector2(1.85f*r, 1.65f*r),
                        new Vector2(x + 2.2f*r, area.Y), new Vector2(x - 2.2f*r, area.Y) }, dusk);
                    foreach (int side in new[] {-1, 1})
                        photo.DrawLine(head + new Vector2(side * 1.55f*r, 1.95f*r),
                            head + new Vector2(side * 2.6f*r, -1.65f*r), dusk, .68f*r);
                    DrawClubBinding(photo, club, new Rect2(x - 3.2f*r, y - 2.12f*r, 6.4f*r, .76f*r));
                }
            }
            photo.DrawRect(new Rect2(Vector2.Zero, area), RuleInk, false, 1);
            photo.DrawRect(new Rect2(0, area.Y - 3, area.X, 3), Burgundy);
        };
        photo.Resized += photo.QueueRedraw;
    }

    private string ProgrammeHeadline(Organization group, Fixture game, bool away)
    {
        if (game.Result is not { } result) return string.Empty;
        if (LeagueCalendar.IsTurnaFinal(game))
        {
            var winner = LeagueCalendar.Decider(_world.RandomSeed, game, null, out var penalties);
            var outcome = winner == group.ClubId ? BiographyText("Promoted", "Выходим в высший дивизион")
                : BiographyText("Lost the final", "Уступили в финале");
            return outcome + (penalties ? BiographyText(" on penalties", " по пенальти") : "");
        }
        if (result.HomeGoals == result.AwayGoals)
            return result.HomeGoals == 0 ? BiographyText("Neither end saw a goal", "Без голов") :
                BiographyText("Honours even", "Разошлись миром");
        if (group.ClubId != game.HomeClubId && group.ClubId != game.AwayClubId)
            return result.HomeGoals > result.AwayGoals ? BiographyText("Home win", "Победа хозяев") :
                BiographyText("Away win", "Победа гостей");
        var scored = group.ClubId == game.HomeClubId ? result.HomeGoals : result.AwayGoals;
        var conceded = result.HomeGoals + result.AwayGoals - scored;
        if (scored < conceded)
            return conceded - scored == 1 ? BiographyText("Beaten by one", "Уступили в один мяч") :
                away ? BiographyText("Defeat on the road", "Поражение на выезде") : BiographyText("Beaten at home", "Уступили дома");
        if (conceded == 0)
            return scored == 4 ? BiographyText("Four without reply", "Четыре без ответа") :
                scored == 3 ? BiographyText("Three without reply", "Три без ответа") :
                BiographyText("A win and a clean sheet", "Победа всухую");
        return away ? BiographyText("An away win", "Победа на выезде") : BiographyText("Home win", "Победа дома");
    }

    private void ProgrammeDispatch(VBoxContainer photo, VBoxContainer article, Organization group, Fixture game,
        MatchdayPlan plan, Choreography show, bool away, PassportView passport, PassportEntry mark)
    {
        EditorialLabel(article, ProgrammeHeadline(group, game, away).ToUpper(UiCulture), 43, Ink).Name = "programme-headline";
        void Copy(string text) => EditorialLabel(article, text, 22, Ink);
        void ReportNames(string prefix, string key, System.Collections.Generic.IEnumerable<CharacterId> people)
        {
            var names = people.Select(CharacterName).ToArray();
            if (names.Length <= 4)
            {
                Copy(prefix + string.Join(", ", names) + ".");
                return;
            }
            var preview = prefix + string.Join(", ", names.Take(3)) + BiographyText(
                $" and {names.Length - 3} others.", $" и ещё {names.Length - 3}.");
            var text = EditorialLabel(article, preview, 22, Ink);
            var more = RosterSwitch(article, key, BiographyText($"All names ({names.Length})", $"Все имена ({names.Length})"), true);
            more.Toggled += open => text.Text = open ? prefix + string.Join(", ", names) + "." : preview;
        }
        if (plan?.Outcome is { } party)
        {
            if (party.Attendance > 0)
            {
                var witnesses = Columns(photo, 5);
                foreach (var member in party.Attendees.Take(3)) AddHolderPrint(witnesses, member);
                var count = BoldLabel(witnesses, BiographyText($"On the day  {party.Attendance} / {party.EligibleRoster}",
                    $"На матче  {party.Attendance} из {party.EligibleRoster}"), 20, Ink);
                count.VerticalAlignment = VerticalAlignment.Center;
                count.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                var where = plan.OptionId switch
                {
                    MatchdayPlanCatalog.HomeBanner => BiographyText("The group banner went up. On the home terrace: ",
                        "Над сектором подняли наш баннер. На домашней трибуне — "),
                    MatchdayPlanCatalog.AwayRail or RailPair.Id or MatchdayPlanCatalog.InternationalRail =>
                        BiographyText("On the train to the away end: ", "В гостевом секторе — "),
                    LeagueCalendar.PlayoffSeat => BiographyText("Representing the group: ", "От группы приехал один человек — "),
                    LeagueCalendar.LocalBus => BiographyText("On the scheduled bus: ", "Рейсовым автобусом приехали — "),
                    CombinedTravel.Domestic or CombinedTravel.International =>
                        TravelContract(plan.OptionId, plan.Capacity) + "  ·  ",
                    MatchdayPlanCatalog.AwayCharter or MatchdayPlanCatalog.InternationalCoach or MatchdayPlanCatalog.AwayFleet or MatchdayPlanCatalog.InternationalFleet =>
                        BiographyText("On the coach to the away end: ", "На выезде — "),
                    _ => BiographyText("In the stand: ", "На трибуне — ")
                };
                if (away && party.LeftBehind.Count > 0)
                    Copy(BiographyText($"Only {party.Attendance} of {party.EligibleRoster} could travel.",
                        $"На выезд попали только {party.Attendance} из {party.EligibleRoster}."));
                ReportNames(where, "programme-roster", party.Attendees);
                if (away && mark is not null)
                {
                    // Reopening an old issue must not bring later visits into its dispatch.
                    var visits = passport.Entries.Count(entry => entry.Date <= mark.Date &&
                        entry.City == mark.City && entry.Ground == mark.Ground);
                    if (passport.FirstAwayMatch == mark.Date)
                        Copy(BiographyText("Our first away ticket went into the album.",
                            "В альбоме появился первый выездной билет."));
                    else if (visits == 1)
                        Copy(BiographyText("A new ground for the album. Our first ticket here earned a sticker.",
                            "Новый стадион в альбоме. За первый выезд сюда получили наклейку."));
                    else if (visits > 1)
                        Copy(BiographyText($"That makes {visits} visits to this ground.",
                            $"Билетов с этого стадиона в альбоме — {visits}."));
                    var cost = Money(decimal.Round(plan.Cost / party.Attendance, 2));
                    var transport = plan.OptionId is MatchdayPlanCatalog.AwayRail or RailPair.Id or MatchdayPlanCatalog.InternationalRail
                        ? BiographyText("Rail", "Поезд") : BiographyText("Coach", "Автобус");
                    var origin = AtlasCityLabel(_world.Clubs[group.ClubId].City);
                    var destination = AtlasCityLabel(mark.City);
                    Rule(article, Ink, 1);
                    var route = Columns(article, 8);
                    var from = BoldLabel(route, origin.ToUpper(UiCulture), 19, Ink);
                    var to = BoldLabel(route, destination.ToUpper(UiCulture), 19, Ink);
                    from.SizeFlagsHorizontal = to.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    to.HorizontalAlignment = HorizontalAlignment.Right;
                    var rail = new Control { CustomMinimumSize = new Vector2(0, 20), MouseFilter = MouseFilterEnum.Ignore };
                    article.AddChild(rail);
                    rail.Resized += rail.QueueRedraw;
                    rail.Draw += () =>
                    {
                        var a = new Vector2(10, 10);
                        var b = new Vector2(rail.Size.X - 10, 10);
                        rail.DrawDashedLine(a, b, Burgundy, 3, 10);
                        rail.DrawCircle(a, 8, Burgundy);
                        rail.DrawCircle(a, 4, Sheet);
                        rail.DrawCircle(b, 8, Burgundy);
                    };
                    var fare = BiographyText($"{transport} · Cost per traveller ≈ {cost}",
                        $"{transport} · Расход на человека ≈ {cost}");
                    if (_simulator.RegionalJourneyFor(group.Id, game.Id) is { } corridor)
                        fare += BiographyText($"   /   {corridor.Kilometres} km each way", $"   /   {corridor.Kilometres} км в одну сторону");
                    BoldLabel(article, fare, 19, Burgundy);
                }
            }
            else Copy(BiographyText("No one used the booking. The group still paid the full price.",
                "Бронью никто не воспользовался. Оплата осталась в силе."));
            if (party.LeftBehind.Count > 0)
                ReportNames(BiographyText("Stayed behind: ", "Пропустили матч — "), "programme-absent", party.LeftBehind);
        }
        else if (plan?.Cancellation is { } cancelled) Copy(CancelledTravelText(cancelled));
        else if (show?.Outcome == null && show?.Cancellation == null)
            Copy(BiographyText("The group made no booking for this fixture.", "На эту игру группа ничего не бронировала."));
        if (show?.Cancellation != null) Copy(DisplayCalledOff(show.Cancellation));
        if (show?.Outcome is { } actual)
        {
            var layout = LayoutName(show.LayoutId, show.LayoutLabel);
            Copy(BiographyText($"{layout} — {ResultLabel(actual.Result)}. {actual.Participants} took part, with {show.MinimumParticipants} needed.",
                $"«{layout}» — {ResultLabel(actual.Result)}. Участвовали {actual.Participants}, требовалось {show.MinimumParticipants}."));
        }
        var songs = _simulator.ChantsOf(group.Id);
        if (songs.FirstOrDefault(c => c.FixtureId == game.Id) is not { Outcome: { } song } chant) return;
        Rule(article, Burgundy, 2);
        var name = ChantName(chant.MotifId, chant.MotifName);
        var report = song.Performance switch
        {
            ChantPerformance.Coordinated => BiographyText($"The stand sang “{name}” in unison.", $"«{name}» подхватили в унисон."),
            ChantPerformance.Fragmented => BiographyText($"The voices fell out of step on “{name}”.", $"«{name}» пели вразнобой."),
            _ => BiographyText($"“{name}” went unsung.", $"«{name}» так и не прозвучал.")
        };
        BoldLabel(article, report, 21, Ink).Name = "programme-song";
        if (song.TraditionHistoryId is not null)
            Copy(BiographyText("The chant became a tradition. A returning singer can pass it on within two years.",
                "Заряд стал традицией. За два года его можно передать дальше с кем-то из этого состава."));
        else if (_world.History.Any(entry => entry.Type == "ChantTraditionRevived" && entry.RelatedEntityIds.Contains(chant.Id.Value)))
            Copy(BiographyText("The stand brought an old chant back to life.", "На трибуну вернулся старый заряд."));
        else if (!chant.EstablishedTradition && song.Performance == ChantPerformance.Coordinated)
        {
            var completed = songs.Count(c => c.MotifId == chant.MotifId &&
                c.Outcome is { Performance: ChantPerformance.Coordinated } prior && prior.PerformedOn <= song.PerformedOn);
            if (ChantCatalog.TraditionPerformances - completed == 1)
                Copy(BiographyText("One more performance in unison and it becomes a tradition.",
                    "Ещё раз споём вместе — и заряд станет традицией."));
        }
        var intensity = BiographyText($"Voices  {song.Voices.Count}     Intensity  {song.CrowdIntensity}/100",
            $"Голосов  {song.Voices.Count}     Сила звука  {song.CrowdIntensity}/100");
        OverviewLabel(article, intensity, 18, Burgundy);
        // The printed beat pattern is also the silent alternative.
        if (song.CrowdIntensity > 0 && ChantLibrary.Permits(chant.MotifId,"Replay"))
        {
            var recording = Columns(article, 12);
            var rhythm = new Control { Name = "programme-beats", CustomMinimumSize = new Vector2(102, 27),
                SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
            recording.AddChild(rhythm);
            var beats = ChantAccents(chant.MotifId == ChantCatalog.TwoEndsEcho);
            rhythm.Draw += () =>
            {
                var pitch = rhythm.Size.X / beats.Length;
                for (int i = 0; i < beats.Length; i++)
                {
                    float height = Math.Max(2, (float)beats[i] * rhythm.Size.Y);
                    rhythm.DrawRect(new Rect2(i * pitch, (rhythm.Size.Y-height)/2, pitch-3, height), Ink);
                }
            };
            var play = SeasonLink(recording, BiographyText("Play chant", "Слушать заряд"), "programme-listen", () => PlayChant(chant));
            SetProgrammeAudio(play);
            play.Alignment = HorizontalAlignment.Left;
        }
    }

    private void SetProgrammeAudio(Button play)
    {
        play.Disabled = ChantSoundMuted;
        play.Text = play.Disabled ? BiographyText("Sound off", "Звук выключен") : BiographyText("Play chant", "Слушать заряд");
        play.TooltipText = play.Disabled ? ChantUi("sound-muted") : "";
    }

    private void OrderReceipt(Container parent, string key, string kind, DateOnly on, decimal cost, Guid transaction, string title)
    {
        var description = $"{kind} · {MatchDate(on)}   /   −{Money(cost)}";
        var payment = SeasonLink(parent, description, key, () => { OpenAccounts("receipts"); FocusPayment(transaction); });
        payment.SetMeta("transaction", transaction.ToString("N"));
        payment.TooltipText = title;
        payment.Text = description;
        payment.AddThemeFontOverride("font", _figureFont);
        payment.AddThemeFontSizeOverride("font_size", 17);
    }

    private void ProgrammePayment(Container parent, MatchdayPlan plan)
    {
        OrderReceipt(parent, "programme-receipt", TravelOrStandName(plan.OptionId), plan.ConfirmedOn, plan.Cost,
            plan.TransactionId, TravelContract(plan.OptionId, plan.Capacity));
        if (plan.Cancellation is { } refund)
            OverviewLabel(parent, BiographyText($"Refund {Money(refund.Refund)} · Net {Money(plan.Cost - refund.Refund)}",
                $"Возврат {Money(refund.Refund)} · Расход {Money(plan.Cost - refund.Refund)}"), 19, Burgundy);
    }
}
