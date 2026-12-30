using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// Matchday: the plan of one day at the ground, stadium first. The left spread is a drawn ground with the group's end marked and
/// pressable, its state drawn as open, planned, actual, withdrawn or not arranged, and a PLANNED / ACTUAL strip under it; the
/// ticket on the right lists payments with their actual dates and the recorded outcome.
/// Options are not compared here: an open item links back to the Group Room. The older booking, partner and design controls
/// stay below this plan, unchanged, for cross-border, national and joint terms.
/// </summary>
public partial class MainScene
{
    private VBoxContainer _matchdayGround;
    private Control _legacyMatchday;
    private FixtureId? _planFixtureId;

    /// <summary>Forgets which fixture the player picked, so both screens return to the current agenda.</summary>
    private void ResetPlanSelection()
    {
        _reviewedStandFixture = null;
        _rentPriority = null;
        _planFixtureId = null;
        _roomFixtureId = null;
        _roomChoice = null;
        _roomJointOptions = false;
        ShowMatchdayError(string.Empty);
        ShowChoreographyError(string.Empty);
    }

    private void BuildMatchdayGround(VBoxContainer matchday)
    {
        _matchdayGround = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        matchday.AddChild(_matchdayGround);
        matchday.MoveChild(_matchdayGround, 0);
    }

    /// <summary>The fixture the plan shows: the player's pick, else a match played since the last advance, else the next one.</summary>
    private Fixture PlanFixture(Organization organization, IReadOnlyList<Fixture> fixtures)
    {
        if (_planFixtureId is { } chosen && fixtures.FirstOrDefault(item => item.Id == chosen) is { } picked) return picked;
        if (_lastAdvanceFrom is { } from && fixtures.Where(item => item.Result is not null && item.Date > from)
                .OrderByDescending(item => item.Date).FirstOrDefault() is { } played)
            return played;
        return _simulator.UpcomingMatchdays(organization.Id).FirstOrDefault() ?? fixtures.LastOrDefault();
    }

    private List<Fixture> MatchdayFixtures(Organization organization) => _world.Fixtures
        .Where(item => _world.SupporterVenueOf(organization, item) is not null)
        .OrderBy(item => item.Date).ThenBy(item => item.Id.Value).ToList();

    private string NationsName()=>BiographyText("Three Nations Cup","Кубок трёх сборных");

    private string NationsTable()
    {
        var table=_simulator.SeasonStatus(NationsCup.Edition).Standings;
        // An unopened table has no leader. Only show earned points and games.
        return string.Join("    /    ",table.Select(r=>ClubTableName(r.ClubId)+"  "+
            BiographyText($"{r.Points} pts in {r.Played}",$"очков {r.Points} · игр {r.Played}")));
    }

    private void ShowNationsMatch(Organization group,Fixture game)
    {
        if(_world.NorthernFile is {} office && game.AwayClubId==office.Team)
        {
            var date=game.Result==null ? _world.CurrentDate : game.Date;
            OverviewLabel(_matchdayGround,NorthernStatus(office,date),19,Ink).Name="nations-authority";
        }
        if (_world.Nations is {} cup && cup.Includes(game.Id))
        {
            var row=new HFlowContainer();
            row.AddThemeConstantOverride("h_separation",12);
            _matchdayGround.AddChild(row);
            var paper=RoomLink(row,NationsName(),()=>OpenArchiveRecord(cup.Record));
            paper.Name="nations-calendar";
            paper.SetMeta("source",cup.Record.Value.ToString("N"));
            var standings=OverviewLabel(row,NationsTable(),18,Ink);
            standings.Name="nations-table";
            standings.AutowrapMode=TextServer.AutowrapMode.Off;
            standings.SizeFlagsVertical=SizeFlags.ShrinkCenter;
            var season=_world.Seasons.Single(s=>s.Id==NationsCup.Edition);
            if(season.CompletionHistoryId is {} end)
            {
                var final=RoomLink(row,BiographyText("Final table","Итоги турнира"),()=>OpenArchiveRecord(end));
                final.Name="nations-result";
                final.SetMeta("source",end.Value.ToString("N"));
            }
            else
            {
                var other=_world.Fixtures.Where(f=>f.Id!=game.Id && f.Result==null && cup.Includes(f.Id) &&
                    _world.SupporterVenueOf(group,f)!=null).OrderBy(f=>f.Date).FirstOrDefault();
                if (other!=null)
                    RoomLink(row,MatchDate(other.Date)+"   ·   "+AtlasCityLabel(_world.VenueOf(other).City),
                        ()=>ChoosePlanFixture(other.Id)).Name="nations-next";
            }
        }
        else if(_simulator.NationsOfferFor(group.Id,game.Id) is {} quote)
        {
            var row=new HFlowContainer();
            row.AddThemeConstantOverride("h_separation",14);
            _matchdayGround.AddChild(row);
            var choices=RoomLink(row,NationsName()+"   /   "+BiographyText("Enter for ","Заявиться за ")+Money(NationsCup.Cost),
                ()=>RunCultureAction(()=>
                {
                    _simulator.OpenNationsCup(quote);
                    return BiographyText("Dates agreed. Travel is booked separately.","Даты согласованы. Выезд оформляется отдельно.");
                }));
            choices.Name="nations-enter";
            choices.Disabled=quote.Cash<NationsCup.Cost;
            var terms=OverviewLabel(row,"Northport  "+MatchDate(quote.Northport)+"   /   Breakwater  "+
                MatchDate(quote.Breakwater)+BiographyText("   ·   Travel extra","   ·   Проезд отдельно"),18,Ink);
            terms.Name="nations-dates";
            terms.SizeFlagsVertical=SizeFlags.ShrinkCenter;
            terms.AutowrapMode=TextServer.AutowrapMode.Off;
            choices.TooltipText=BiographyText(
                "Keep the opening game. Three teams play once against each other. Most points wins. Leave unsigned to play only the friendly.",
                "Сохраняем первый матч. Три команды сыграют между собой по разу. Победителя определит таблица. Без заявки останется товарищеская игра.");
        }
    }

    private string ShieldTitle()=>BiographyText("International Invitation Shield","Международный суперкубок");

    private void ShowInvitationShield(Organization group,Fixture game)
    {
        var order=_world.InternationalPrograms.Find(p=>p.FixtureId==game.Id)?.Shield;
        var offer=_simulator.ShieldFor(group.Id,game.Id);
        if (order==null && offer==null) return;
        var row=new HFlowContainer();
        row.AddThemeConstantOverride("h_separation",12);
        _matchdayGround.AddChild(row);
        var source=order?.Table ?? offer.Table;
        var year=_world.Seasons.First(s=>s.CompletionHistoryId==source).Name;
        var proof=RoomLink(row,BiographyText($"League winner · {year}",$"Чемпион лиги · {year}"),
            ()=>OpenArchiveRecord(source));
        proof.Name="shield-place";
        proof.SetMeta("source",source.Value.ToString("N"));
        if(order!=null)
        {
            var signed=RoomLink(row,ShieldTitle()+"   /   "+BiographyText("Entry","Заявка"),
                ()=>OpenArchiveRecord(order.Entry));
            signed.Name="shield-entry";
            signed.SetMeta("source",order.Entry.Value.ToString("N"));
            var season=_world.Seasons.Single(s=>s.Id==order.Edition);
            if(season.CompletionHistoryId is {} ruling)
            {
                var leaders=LeagueTable.Leaders(_simulator.SeasonStatus(season.Id).Standings);
                var result=RoomLink(row,leaders.Count>1 ? BiographyText("Shared shield","Общий титул")
                    : ClubTableName(leaders[0])+"   ·   "+BiographyText("Winner","Победитель"),
                    ()=>OpenArchiveRecord(ruling));
                result.Name="shield-winner";
                result.SetMeta("source",ruling.Value.ToString("N"));
            }
            return;
        }
        var cost=Money(InvitationShield.Cost);
        var last=MatchDate(offer.Deadline);
        var label=offer.Left<0 ? BiographyText($"Short by {Money(-offer.Left)}",$"Не хватает {Money(-offer.Left)}")
            : BiographyText($"Enter by {last} · {cost}   /   {Money(offer.Left)} left",
                $"Заявиться до {last} · {cost}   /   Останется {Money(offer.Left)}");
        var action=RoomLink(row,ShieldTitle()+"   ·   "+label,()=>RunCultureAction(()=>
        {
            _simulator.EnterShield(offer);
            return BiographyText("Entry paid. Match arrangements are unchanged.","Заявка оплачена. Подготовка к матчу без изменений.");
        }));
        action.Name="shield-enter";
        action.Disabled=offer.Left<0;
        action.TooltipText=BiographyText(
            "Play this exchange for the shield. One entry per league title. A draw shares it. Travel and attendance remain separate.",
            "Разыграть трофей в этом матче. Одна заявка за чемпионство. Вничью титул делится. Выезд и участие оплачиваются отдельно.");
    }

    private void ShowHarbourRound(Organization group,Fixture game)
    {
        if (_simulator.HarbourRound(group.Id,game.Id) is not {} cup) return;
        var row=new HFlowContainer();
        _matchdayGround.AddChild(row);
        var title=BiographyText("Harbour Cup","Кубок гавани")+"   /   ";
        if (game.Id==cup.First)
        {
            var next=_world.Fixtures.First(f=>f.Id==cup.Second);
            RoomLink(row,title+BiographyText("First leg   ·   Return on ","Первый матч   ·   Ответная игра ")+MatchDate(next.Date),
                ()=>ChoosePlanFixture(cup.Second)).Name="harbour-next";
            return;
        }
        if (cup.Difference is not {} margin || cup.Report is not {} report)
        {
            RoomLink(row,title+BiographyText("Awaiting the first leg","Первый матч ещё впереди"),
                ()=>ChoosePlanFixture(cup.First)).Name="harbour-pending";
            return;
        }
        var score=_world.Fixtures.First(f=>f.Id==cup.First).Result.Value;
        var link=RoomLink(row,title+BiographyText("First leg","Первый матч")+$"   {score.HomeGoals}–{score.AwayGoals}",
            ()=>OpenArchiveRecord(report));
        link.Name="harbour-first";
        link.SetMeta("source",report.Value.ToString("N"));
        if (cup.Decision is { } decision)
        {
            var final=RoomLink(row,cup.Shared ? BiographyText("Shared title","Кубок разделён")
                : cup.Winner==true ? BiographyText("Cup won","Кубок выигран") : BiographyText("Runners-up","Второе место"),
                ()=>OpenArchiveRecord(decision));
            final.Name="harbour-table";
            final.SetMeta("source",decision.Value.ToString("N"));
        }
        else
        {
            var target=margin switch
            {
                >0 => BiographyText($"A draw is enough   ·   Lose by {margin} to share",
                    $"Ничьей достаточно   ·   При −{margin} титул общий"),
                0 => BiographyText("Win outright or draw to share","Победа за кубок, ничья делит титул"),
                _ => BiographyText($"Win by {1-margin} or more for the cup   ·   By {-margin} to share",
                    $"Кубок при разнице от +{1-margin}   ·   При +{-margin} титул общий")
            };
            var note=OverviewLabel(row,target,17,Ink);
            note.Name="harbour-target";
            // A wrapped label in a flow container otherwise advertises just
            // one glyph as its minimum width and can displace the ground.
            note.AutowrapMode=TextServer.AutowrapMode.Off;
            note.SizeFlagsVertical=SizeFlags.ShrinkCenter;
            note.SetMeta("difference",margin);
        }
        if (_simulator.CupPrintOffer() is {} proof && proof.Return.Id==game.Id)
        {
            var order=RoomLink(row,BiographyText($"Print report · {proof.Copies} copies · {Money(proof.Cost)}",
                $"Отчёт · Печатать {proof.Copies} экз. · {Money(proof.Cost)}"),
                ()=>RunCultureAction(()=>_simulator.PrintCupReport(proof,_russian).Title));
            order.Name="harbour-print";
            order.TooltipText=proof.Copy(_russian)+"\n"+BiographyText(
                "The next issue can run in seven days. Only those on the train receive copies.",
                "Следующий выпуск через семь дней. Экземпляры получат только участники выезда.");
        }
        else if (_world.FanzineIssues.Find(i=>i.OrganizationId==group.Id && i.Handout==game.Id) is {} issue)
            RoomLink(row,BiographyText("Printed issue","Печатный выпуск"),()=>OpenPrintedFanzine(issue.Id)).Name="harbour-edition";
    }

    private void RefreshMatchdayGround()
    {
        if (_matchdayGround is null) return;
        var timing = new RouteTiming("match");
        _journeyPrint = null;
        _journeySwitch = null;
        ClearChildren(_matchdayGround);
        var organization = GetSelectedOrganization();
        var fixtures = MatchdayFixtures(organization);
        var fixture = PlanFixture(organization, fixtures);
        SelectMatchdayAmbience(fixture);
        if (fixture is null)
        {
            OverviewLabel(_matchdayGround, Ui("matchday-no-calendar"), 22, MutedInk);
            return;
        }

        var rail = new PanelContainer { Name = "fixture-binding" };
        TerracePresentation.UseStyle(rail, "panel", (StyleBox)TerraceKitArt.Skin("panel_dark", 9) ?? PaperStyle(TerracePlanView.Spread, TerracePlanView.Spread, 18, 8));
        _matchdayGround.AddChild(rail);
        var header = Columns(rail, 10);
        var fixtureStrip = ColumnBody(header);
        BuildFixtureRail(fixtureStrip, organization, fixture.Id, ChoosePlanFixture, fixtures);
        var dates = RoomLink(header, Ui("calendar"), () =>
        {
            ShowWorkspace(Workspace.World);
            _calendarList.GrabFocus();
        });
        dates.Name = "matchday-calendar";
        dates.ThemeTypeVariation = TerraceDesign.DeskLink;
        dates.AddThemeFontSizeOverride("font_size", 17);

        timing.Mark("rail");
        ShowHarbourRound(organization,fixture);
        if(fixture.Kind==FootballFixtureKind.NationalFriendly) ShowNationsMatch(organization,fixture);
        if(fixture.Kind==FootballFixtureKind.InternationalClubFriendly) ShowInvitationShield(organization,fixture);
        var outlook = _simulator.OutlookFor(organization.Id,fixture.Id);
        if (outlook?.Division is { } wave)
        {
            var line=Columns(_matchdayGround,16);
            var heading=wave.Promoted ? BiographyText("After promotion","После повышения")
                : BiographyText("After relegation","После вылета");
            var change=wave.Support.ToString("+0;-0;0",System.Globalization.CultureInfo.InvariantCulture);
            var source=RoomLink(line,heading+"   ·   "+BiographyText(
                $"Game {wave.Game} of 3   ·   Support {change}",
                $"Игра {wave.Game} из 3   ·   Поддержка {change}"),()=>OpenArchiveRecord(wave.Decision));
            source.Name="matchday-division";
            source.SetMeta("source",wave.Decision.Value.ToString("N"));
            source.SetMeta("support",wave.Support);
            source.SetMeta("fixture",fixture.Id.Value.ToString("N"));
            if(wave.Project is { } report)
            {
                var job=RoomLink(line,wave.Promoted ? BiographyText("Includes +1 from the photo edition","В том числе +1 за фотовыпуск")
                    : BiographyText("Includes +2 from the food drive","В том числе +2 за сбор продуктов"),()=>OpenArchiveRecord(report));
                job.Name="matchday-division-work";
                job.SetMeta("source",report.Value.ToString("N"));
            }
        }
        var filedDisplay = _simulator.ChoreographyFor(organization.Id, fixture.Id);
        var reading = ReadGround(organization, fixture, out var offers);
        timing.Mark("outlook");
        var forecast = offers.Length > 0 ? new AwayForecast() : null;
        var ground = forecast != null
            ? BuildTravelFares(_matchdayGround, organization, fixture, reading, offers, forecast)
            : BuildMatchdaySpread(organization, fixture, reading, outlook);
        timing.Mark("spread");
        if (fixture.Kind != FootballFixtureKind.NationalFriendly)
        {
            // Previous meetings only. A scheduled match cannot contribute to this strip.
            var meetings = _world.Fixtures.Where(f => f.Date < fixture.Date && f.Result != null
                && f.Kind != FootballFixtureKind.NationalFriendly &&
                ((f.HomeClubId == fixture.HomeClubId && f.AwayClubId == fixture.AwayClubId)
                    || (f.HomeClubId == fixture.AwayClubId && f.AwayClubId == fixture.HomeClubId)))
                .OrderByDescending(f => f.Date).Take(4).ToArray();
            if (meetings.Length > 0)
            {
                var links = ground.GetNodeOrNull<HFlowContainer>("travel-file-links");
                Container history = links != null ? new HBoxContainer() : new HFlowContainer();
                history.Name = "fixture-meeting-line";
                if (links != null) links.AddChild(history);
                else ground.AddChild(history);
                var legend = BoldLabel(history, BiographyText("Previous meetings", "Прошлые встречи"), 17, TerraceDesign.Muted);
                // A wrapping Label has a one-letter minimum. A flow row then grows as tall as
                // the entire phrase and stretches the score buttons over its letters.
                legend.AutowrapMode = TextServer.AutowrapMode.Off;
                legend.VerticalAlignment = VerticalAlignment.Center;
                foreach (var last in meetings)
                {
                    if (last.Result is not { } score) continue;
                    var item = AddButton(history, $"{OverviewDate(last.Date)}    {score.HomeGoals}–{score.AwayGoals}", () => OpenMatchday(last.Id));
                    item.TooltipText = FixtureLabel(last);
                    item.AddThemeFontOverride("font", _figureFont);
                    item.AddThemeFontSizeOverride("font_size", 16);
                }
            }
        }
        BuildGroundSurvey(_matchdayGround, organization, fixture, reading, forecast);
        if (filedDisplay?.Design is { } design && filedDisplay.Outcome is { } result)
            BuildPlayedDisplay(_matchdayGround, organization.Id, fixture, filedDisplay, design, result);
        timing.Mark("survey");
        BindProgramme(header, organization, fixture, reading);
        timing.Mark("programme");
    }

    private VBoxContainer BuildMatchdaySpread(Organization organization, Fixture fixture, GroundReading reading, SportingOutlook outlook)
    {
        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 10);
        _matchdayGround.AddChild(spread);
        // Place the terrace alongside the dated ticket. The survey beneath them
        // gets a separate, full-width row for comparison and sector selection.
        var ground = Panel(spread, TerraceDesign.FlatStyle(TerraceDesign.Base, TerraceDesign.Rule, 6, 4), _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Away ? 1.75f : 2.85f);
        // Keep the photo backed by the same graphite even for a tall ticket.
        ground.GetParent<Control>().SizeFlagsVertical = SizeFlags.Fill;
        var ticket = Panel(spread, PaperStyle(new Color("e9d4a9"), RuleInk, 20, 13), 1f);
        var stub = ticket.GetParent<PanelContainer>();
        stub.Name = "matchday-ticket-paper";
        stub.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        var paper = TerraceKitArt.Photo("material_paper");
        stub.Resized += stub.QueueRedraw;
        stub.Draw += () =>
        {
            var size = stub.Size;
            if (paper != null) stub.DrawTextureRect(paper, new Rect2(Vector2.Zero, size), true, new Color(1,1,1,.43f));
            for (float y = 12; y < size.Y; y += 24)
                stub.DrawCircle(new Vector2(0, y), 5, TerraceDesign.Base);
            stub.DrawDashedLine(new Vector2(11, 2), new Vector2(11, size.Y), new Color("765733"), 1, 6);
        };
        ground.AddThemeConstantOverride("separation", 6);
        BuildGroundLocator(ground, organization, fixture, reading, outlook);
        BuildTicket(ticket, organization, fixture);
        if (_world.StadiumIdentificationOn(fixture)?.Credentials.Find(c =>
                c.TrialMatch==fixture.Id && c.SponsorId==organization.Id) is {} visit)
        {
            var who=CharacterName(visit.CharacterId);
            var cost=Money(ClubTransition.CredentialPrice);
            OverviewLabel(ground,BiographyText(
                $"After the public price cut · {who} took the group’s Fan ID place. Registration {cost}.",
                $"После общей скидки · группа оплатила Fan ID для {who}. Регистрация {cost}."),
                17,TerraceDesign.Text).Name="trial-delegate";
            if(_world.History.Find(h=>h.Id==visit.RecordId)?.RelatedEntityIds.LastOrDefault() is {} bill)
                AddButton(ground,BiographyText("Registration receipt","Квитанция за Fan ID"),()=>{ OpenAccounts("receipts"); FocusPayment(bill); }).Name="trial-receipt";
        }
        if(_simulator.ChoreographyFor(organization.Id,fixture.Id) is { } print)
            FollowUpTicket(ground,organization,print);
        if(fixture.Kind==FootballFixtureKind.Club && fixture.HomeClubId==organization.ClubId &&
           _simulator.MatchdayPlanFor(organization.Id,fixture.Id)?.OptionId==MatchdayPlanCatalog.HomeBanner)
            HomePriceDesk(ground,organization,fixture);
        return ground;
    }


    /// <summary>
    /// What the campaign holds about the group's day, read once for the stadium, the plan/actual strip and the sketch.
    /// <c>People</c> and <c>Expected</c> count people (projected, expected, present), never seats.
    /// </summary>
    private sealed record GroundReading(
        GroundLocator.Phase Phase,
        int People,
        int Expected,
        string PeopleCount,
        string Planned,
        string Actual,
        string PeopleText,
        TerracePlanView.Sketch Sketch,
        string CommittedSector);

    private GroundReading ReadGround(Organization organization, Fixture fixture, out MatchdayPlanPreview[] offers)
    {
        offers = Array.Empty<MatchdayPlanPreview>();
        var played = fixture.Result is not null;
        var venue = _simulator.MatchdayVenueFor(organization.Id, fixture.Id);
        var displayFixture = venue == MatchdayVenue.Home && fixture.Kind != FootballFixtureKind.NationalFriendly;
        var pending = BiographyText($"Recorded after the match on {MatchDate(fixture.Date)}.",
            $"Будет записано после матча {MatchDate(fixture.Date)}.");

        if (displayFixture && _simulator.ChoreographyFor(organization.Id, fixture.Id) is { } display)
        {
            var layout = LayoutName(display.LayoutId, display.LayoutLabel);
            var needed = display.MinimumParticipants;
            var sector = display.Design?.SectorId;
            if (display.Cancellation is { } stopped)
            {
                var visit = _simulator.MatchdayPlanFor(organization.Id, fixture.Id)?.Outcome;
                return new GroundReading(GroundLocator.Phase.Withdrawn, visit?.Attendance ?? 0, 0,
                    visit is null ? DisplayCalledOff(stopped) :
                        BiographyText($"Display cancelled · {visit.Attendance} attended", $"Показ отменён · пришли {visit.Attendance}"),
                    BiographyText($"{layout} · paid {MatchDate(display.ConfirmedOn)}",
                        $"{layout} · оплата {MatchDate(display.ConfirmedOn)}"),
                    DisplayCalledOff(stopped), string.Empty, null, null);
            }
            if (display.Outcome is { } outcome)
                return new GroundReading(GroundLocator.Phase.Actual, outcome.Participants, needed,
                    BiographyText($"{outcome.Participants} of {needed} held it", $"Держали {outcome.Participants} из {needed}"),
                    BiographyText($"{layout}: Required holders: {needed}. Paid {MatchDate(display.ConfirmedOn)}.",
                        $"{layout}: нужно участников — {needed}. Оплачено {MatchDate(display.ConfirmedOn)}."),
                    Ui("matchday-participated", outcome.Participants, needed) + $" · {ResultLabel(outcome.Result)}",
                    ParticipantLine(display, outcome) + (outcome.Result == ChoreographyResult.Complete ? string.Empty : Ui("matchday-outline")),
                    new TerracePlanView.Sketch(display.Pattern, needed, outcome.Participants, TerracePlanView.Mark.Actual,
                        outcome.Result == ChoreographyResult.Complete),
                    sector);
            var projected = ProjectedHolders(organization, fixture, display);
            return new GroundReading(GroundLocator.Phase.Planned, projected ?? 0, needed,
                projected is { } expected
                    ? BiographyText($"{expected} of {needed} expected", $"Ожидаются {expected} из {needed}")
                    : BiographyText($"{needed} needed", $"Нужно {needed}"),
                Ui("matchday-display-paid", layout, needed),
                pending,
                projected is { } holders ? Ui("matchday-holders", holders, needed) : Ui("matchday-holders-unknown"),
                new TerracePlanView.Sketch(display.Pattern, needed, projected ?? 0, TerracePlanView.Mark.Committed, projected >= needed),
                sector);
        }

        if (_simulator.CancelledMatchdayPlanFor(organization.Id, fixture.Id)?.Cancellation is { } withdrawal)
            return new GroundReading(GroundLocator.Phase.Withdrawn, 0, 0,
                BiographyText("Travel withdrawn", "Выезд отменён"),
                CancelledTravelText(withdrawal),
                Ui(played ? "matchday-withdrawal-played" : "matchday-withdrawal-upcoming"),
                string.Empty, null, null);

        if (_simulator.MatchdayPlanFor(organization.Id, fixture.Id) is { } booking)
        {
            var option = OptionLabel(booking.OptionId);
            if (booking.Outcome is { } went)
                return new GroundReading(GroundLocator.Phase.Actual, went.Attendance, went.EligibleRoster,
                    went.EligibleRoster == 0 ? BiographyText("No eligible members", "Некому было участвовать")
                        : BiographyText($"{went.Attendance} of {went.EligibleRoster} went", $"Были {went.Attendance} из {went.EligibleRoster}"),
                    BiographyText($"{option}, paid {MatchDate(booking.ConfirmedOn)}.", $"{option}, оплачено {MatchDate(booking.ConfirmedOn)}."),
                    Ui(venue == MatchdayVenue.Home ? "matchday-booking-actual" : "matchday-went", option, went.Attendance, went.EligibleRoster),
                    (venue == MatchdayVenue.Home ? BiographyText("On the stand · ", "На трибуне · ") + Names(went.Attendees)
                        : Ui("matchday-names-went", Names(went.Attendees)))
                        + (went.LeftBehind.Count > 0 ? Ui("matchday-left", Names(went.LeftBehind)) : string.Empty),
                    // Places drawn are the members who could go, not the option's seats.
                    new TerracePlanView.Sketch(Array.Empty<string>(), went.EligibleRoster, went.Attendance, TerracePlanView.Mark.Actual, true),
                    null);
            var preview = _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id).FirstOrDefault(item => item.Option.Id == booking.OptionId);
            return new GroundReading(GroundLocator.Phase.Planned, preview?.ProjectedAttendance ?? 0, preview?.EligibleRoster ?? 0,
                preview is null ? BiographyText("Paid", "Оплачено")
                    : preview.EligibleRoster==0 ? BiographyText("Nobody eligible today", "Сейчас некому участвовать")
                    : BiographyText($"{preview.ProjectedAttendance} of {preview.EligibleRoster} expected",
                        $"Ожидаются {preview.ProjectedAttendance} из {preview.EligibleRoster}"),
                displayFixture ? BiographyText($"{option}, paid {MatchDate(booking.ConfirmedOn)}.", $"{option}, оплачено {MatchDate(booking.ConfirmedOn)}.")
                    : Ui("matchday-travel-paid", option, booking.Capacity is { } capacity ? Ui("matchday-seats", capacity) : Ui("matchday-no-limit")),
                pending,
                preview is null ? Ui(venue == MatchdayVenue.Home ? "matchday-holders-unknown" : "matchday-travel-unknown") :
                    preview.EligibleRoster==0 ? BiographyText("Nobody is eligible today. Attendance is recorded on matchday.",
                        "Сейчас участвовать некому. Явку отметят в день матча.") :
                    Ui(venue == MatchdayVenue.Home ? "matchday-home-projected" : "matchday-travel-projected",
                        preview.ProjectedAttendance, preview.EligibleRoster),
                new TerracePlanView.Sketch(Array.Empty<string>(), preview?.EligibleRoster ?? 0, preview?.ProjectedAttendance ?? 0,
                    TerracePlanView.Mark.Committed, true),
                null);
        }

        if (played)
            return new GroundReading(GroundLocator.Phase.Unarranged, 0, 0,
                BiographyText("No attendance recorded", "Явка не учитывалась"),
                displayFixture ? Ui("matchday-no-display") : Ui("matchday-no-booking"),
                Ui("matchday-no-attendance"),
                string.Empty, null, null);

        // The comparison sheet and the stand use the same projection, before any commitment.
        if (venue == MatchdayVenue.Away)
            offers = _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id).ToArray();
        var available = displayFixture
            ? _simulator.PreviewChoreographyOptions(organization.Id, fixture.Id).FirstOrDefault(item => item.PartnerId is null)?.OrganizerParticipants
            : venue == MatchdayVenue.Away ? offers.FirstOrDefault()?.EligibleRoster
            : _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id).FirstOrDefault()?.EligibleRoster;
        return new GroundReading(GroundLocator.Phase.Open, available ?? 0, 0,
            available is { } count
                ? BiographyText(count == 1 ? "1 member available today" : $"{count} members available today",
                    $"Сегодня свободны: {count}")
                : BiographyText("No projection yet", "Прогноза пока нет"),
            Ui(displayFixture ? "matchday-display-open" : "matchday-travel-open", OverviewDate(fixture.Date)),
            pending,
            available is { } many ? Ui(many == 1 ? "matchday-projected-one" : "matchday-projected-many", many) : string.Empty,
            new TerracePlanView.Sketch(Array.Empty<string>(), 0, available ?? 0, TerracePlanView.Mark.Projected, true),
            null);
    }

    private string PhaseStamp(GroundLocator.Phase phase) => phase switch
    {
        GroundLocator.Phase.Planned => BiographyText("PLANNED", "ПЛАН"),
        GroundLocator.Phase.Actual => BiographyText("ACTUAL", "ФАКТ"),
        GroundLocator.Phase.Withdrawn => BiographyText("WITHDRAWN", "ОТМЕНЕНО"),
        GroundLocator.Phase.Unarranged => BiographyText("NOT ARRANGED", "НЕ ГОТОВИЛИ"),
        _ => BiographyText("OPEN", "НЕ РЕШЕНО")
    };

    /// <summary>
    /// The venue plan at the head of the stadium panel. The drawing is a fictional plan used only as a locator: it marks which
    /// end is the group's (home or visiting allocation) and draws the day's state there. No block, row, seat or capacity of the
    /// ground is known, and the caption says so. Which of the two plan shapes a ground gets is fixed by its name.
    /// </summary>
    private void BuildGroundLocator(VBoxContainer ground, Organization organization, Fixture fixture, GroundReading reading, SportingOutlook outlook)
    {
        var city = _world.VenueOf(fixture).City;
        var groundName = GroundName(fixture);
        var away = _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Away;

        var poster = new PanelContainer { Name = "fixture-poster" };
        if(!away && fixture.Kind==FootballFixtureKind.Club &&
           _simulator.MatchdayPlanFor(organization.Id,fixture.Id)?.OptionId==MatchdayPlanCatalog.HomeBanner)
            poster.SizeFlagsVertical=SizeFlags.ExpandFill;
        ground.AddChild(poster);
        TerracePresentation.UseStyle(poster, "panel", PaperStyle(new Color("17181b"), Ink, 19, 16));
        var art = away ? TerraceKitArt.Photo("world_station_platform")
            : TerraceKitArt.Crop("ref02", new Rect2(574, 7, 670, 731));
        PrintPhoto(poster, art ?? GD.Load<Texture2D>("res://art/supporter-register.jpg"), .31f, away ? .48f : .27f);
        var masthead = new HBoxContainer();
        masthead.AddThemeConstantOverride("separation", 17);
        var stack = new VBoxContainer();
        poster.AddChild(stack);
        var dateline = new HBoxContainer();
        stack.AddChild(dateline);
        stack.AddChild(masthead);
        if (fixture.Kind != FootballFixtureKind.NationalFriendly && _world.Clubs.TryGetValue(fixture.HomeClubId, out var homeTeam)
            && _world.Clubs.TryGetValue(fixture.AwayClubId, out var awayTeam))
        {
            var pair = new HBoxContainer { Name = "fixture-club-prints" };
            pair.AddThemeConstantOverride("separation", -5);
            masthead.AddChild(pair);
            ClubPrint(pair, homeTeam, 78);
            ClubPrint(pair, awayTeam, 78);
            var border = new Control { Name = "fixture-colours", CustomMinimumSize = new Vector2(0, 10),
                MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
            ground.AddChild(border);
            border.Resized += border.QueueRedraw;
            border.Draw += () =>
            {
                var half = new Vector2(border.Size.X * .5f - 2, border.Size.Y);
                DrawClubBinding(border, homeTeam, new Rect2(Vector2.Zero, half));
                DrawClubBinding(border, awayTeam, new Rect2(new Vector2(half.X + 4,0), half));
            };
        }
        var place = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        place.AddThemeConstantOverride("separation", 0);
        masthead.AddChild(place);
        var venueLine = OverviewLabel(dateline, groundName.ToUpperInvariant() + "   ·   " +
            AtlasCityLabel(city).ToUpperInvariant(), 18, new Color("f6ce8e"));
        venueLine.AddThemeFontOverride("font", _figureFont);
        venueLine.Name = "matchday-ground-name";
        venueLine.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        venueLine.VerticalAlignment = VerticalAlignment.Center;
        place.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var occasion = fixture.Kind switch
        {
            FootballFixtureKind.NationalFriendly => BiographyText("National friendly", "Товарищеский матч сборных"),
            FootballFixtureKind.InternationalClubFriendly => BiographyText("International friendly", "Международный товарищеский матч"),
            _ when _world.Clubs.TryGetValue(fixture.HomeClubId, out var host)
                && _world.Clubs.TryGetValue(fixture.AwayClubId, out var guest)
                && !string.IsNullOrWhiteSpace(host.City) && host.City == guest.City
                => BiographyText("City derby", "Городское дерби"),
            _ => ""
        };
        if (_simulator.SeasonRoundOf(fixture.Id) is { } placement)
        {
            if (placement.Season.CompetitionId==InvitationShield.Competition || placement.Season.CompetitionId==NationsCup.Competition) occasion="";
            var label=placement.Season.CompetitionId==InvitationShield.Competition ? ShieldTitle()
                : placement.Season.CompetitionId==NationsCup.Competition ? NationsName()+"   ·   "+placement.Round+"/3"
                : placement.Season.CompetitionId==InterruptedSeason.Cup
                ? BiographyText("Harbour Cup","Кубок гавани")+"   ·   "+(placement.Round==1
                    ? BiographyText("First leg","Первый матч") : BiographyText("Return leg","Ответный матч"))
                : placement.Season.CompetitionName+"   ·   "+BiographyText($"Round {placement.Round}", $"Тур {placement.Round}");
            occasion = (occasion.Length == 0 ? "" : occasion + "   /   ") + label;
        }
        if (occasion.Length > 0) venueLine.Text += "  /  " + occasion.ToUpper(UiCulture);
        var title = FixtureLabel(fixture);
        var tie = EditorialLabel(place, title, title.Length > 31 ? 34 : 40, TerraceDesign.Text);
        tie.Uppercase = true;
        tie.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        tie.AddThemeColorOverride("font_shadow_color", Colors.Black);
        tie.AddThemeConstantOverride("shadow_offset_y", 2);
        tie.Name = "matchday-ticket-title";
        if (outlook is { } prior)
        {
            var form = prior.RecentMatches == 0 ? BiographyText("Season opener","Начало сезона")
                : BiographyText($"Last {prior.RecentMatches} · {prior.RecentPoints} pts / expected {prior.ExpectedPoints}",
                    $"Игр {prior.RecentMatches} · очков {prior.RecentPoints} / прогноз {prior.ExpectedPoints}");
            var context = prior.Meetings == 0 ? "" : prior.HasDerbyHistory
                ? BiographyText($"Local derby · {prior.Meetings} prior meetings", $"Дерби · встреч до игры {prior.Meetings}")
                : BiographyText($"Prior meetings {prior.Meetings}", $"Встреч до игры {prior.Meetings}");
            if (prior.SharedBenches>0)
                context+=BiographyText($" · Shared bench ×{prior.SharedBenches}",$" · Встречи у трибун ×{prior.SharedBenches}");
            if (context.Length > 0) context += "   ·   ";
            var interest = prior.ExpectedInterest switch
            {
                >= 3 => BiographyText("Interest rising","Интерес растёт"),
                <= -3 => BiographyText("Interest cooling","Интерес падает"),
                _ => BiographyText("Steady interest","Ровный интерес")
            };
            if (prior.Identification) interest+=" · Fan ID";
            if (prior.CardOnly) interest+=BiographyText(" · Card discount only"," · Скидка только по карте");
            if (prior.PublicCut>0) interest+=BiographyText(" · Lower public price"," · Снижена цена для всех");
            var timing = fixture.Result == null ? "" : BiographyText("Pre-match   /   ","До матча   /   ");
            var note = OverviewLabel(place,$"{timing}{form}   ·   {context}{interest}",17,TerraceDesign.Text);
            note.Name = "matchday-form";
            note.SetMeta("public_cut",prior.PublicCut);
            note.SetMeta("interest",prior.ExpectedInterest);
            note.AutowrapMode=TextServer.AutowrapMode.WordSmart;
            note.MouseFilter = MouseFilterEnum.Stop;
            note.TooltipText = BiographyText(
                $"Before kick-off. Close games in the last five meetings: {prior.TightMeetings}. Shared displays: {prior.JointDisplays}. Form is measured against up to ten earlier games. The crowd is an estimate.",
                $"До начала матча. Близкий счёт в пяти последних встречах: {prior.TightMeetings}. Совместных показов: {prior.JointDisplays}. Сравнение с предыдущими играми, до десяти. Явка зрителей оценочная.");
        }
        if (fixture.Result is { } finalScore)
        {
            var score = OverviewLabel(masthead, $"{finalScore.HomeGoals} : {finalScore.AwayGoals}", 42, TerraceDesign.Text);
            score.Name = "matchday-scoreboard";
            score.AddThemeFontOverride("font", _figureFont);
            score.AutowrapMode = TextServer.AutowrapMode.Off;
            score.VerticalAlignment = VerticalAlignment.Center;
        }

        var end = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin };
        using (var outline = new StyleBoxFlat { DrawCenter = false, BorderColor = away ? TerracePlanView.Pencil : TerracePlanView.Stock })
        {
            outline.SetBorderWidthAll(2);
            outline.ContentMarginLeft = outline.ContentMarginRight = 10;
            outline.ContentMarginTop = outline.ContentMarginBottom = 4;
            end.AddThemeStyleboxOverride("panel", outline);
        }
        dateline.AddChild(end);
        var ticketEnd = BiographyText(away ? "VISITING END" : "HOME END", away ? "ГОСТЕВАЯ СТОРОНА" : "ДОМАШНЯЯ СТОРОНА");
        var allocation = SpreadLabel(end, ticketEnd + "\n" + PhaseStamp(reading.Phase),
            18, away ? TerracePlanView.Pencil : TerracePlanView.Stock, bold: true);
        allocation.HorizontalAlignment = HorizontalAlignment.Center;
        allocation.Name = "matchday-ground-allocation";
        allocation.AutowrapMode = TextServer.AutowrapMode.Off;

        if (away)
        {
            BuildAwayDepartureBoard(ground, organization, fixture, reading);
            if (fixture.Result == null || reading.Phase != GroundLocator.Phase.Actual || reading.People == 0) return;
            // The archive ticket and costs finish together. Open the stand on its
            // own dark strip so there is no empty settlement column beside it.
            var inspector = Panel(_matchdayGround,TerraceDesign.FlatStyle(TerraceDesign.Base,TerraceDesign.Rule,9,5),1);
            var inspect = RosterSwitch(inspector, "travel-open-end",
                BiographyText("Inside the visiting end", "Гостевой сектор"), false);
            var view = new VBoxContainer { Visible = false, Name = "travel-end-record" };
            inspector.AddChild(view);
            inspect.Toggled += opened =>
            {
                if (opened && view.GetChildCount() == 0) BuildEndStage(view,organization,fixture,reading,true);
                view.Visible = opened;
                if (opened) Callable.From(() =>
                {
                    if (IsInstanceValid(view) && view.IsVisibleInTree())
                        _campaignScroll.EnsureControlVisible(view);
                }).CallDeferred();
            };
        }
        else BuildEndStage(ground,organization,fixture,reading,false);
    }

    private void ShowRecordedPattern(StandSectionProof stage,Choreography filed)
    {
        if (filed.Design is { } terms)
        {
            if (StandDesignCatalog.FindSector(terms.SectorId) is { } installed)
                stage.EndName = SectorShortName(installed).ToUpper(UiCulture);
            var revision = _simulator.GetStandDesign(terms.DesignId).Revisions.Single(r => r.Number == terms.Revision);
            var cells = StandDesignGeometry.Compose(revision.Rows, revision.Columns, revision.Layers);
            stage.ShowPattern(filed.Pattern, (r, c) => cells[r,c] < 0 ? null
                : StandLetter.At(revision.Layers[cells[r,c]], r, c),
                (r, c) => cells[r,c] < 0 ? null : revision.Layers[cells[r,c]].Material,
                (r, c) => cells[r,c] < 0 ? null : revision.Layers[cells[r,c]].Kind);
        }
        else if (filed.LayoutId == ChoreographyCatalog.CoordinatedFlags)
            stage.ShowPattern(filed.Pattern, material: (_,_) => DesignMaterial.Cloth, element: (_,_) => DesignElementKind.Flags);
        else if (filed.LayoutId == ChoreographyCatalog.CardStripes)
            stage.ShowPattern(filed.Pattern, material: (_,_) => DesignMaterial.Card, element: (_,_) => DesignElementKind.Cards);
        else stage.ShowPattern(filed.Pattern);
    }

    private void BuildEndStage(VBoxContainer ground, Organization organization, Fixture fixture, GroundReading reading,
        bool away, StandVisit personal = null, Button sourceButton = null)
    {
        var stage = new StandSectionProof
        {
            Name = "matchday-stand-stage", Palette = CultureCellColour, PrintFont = _displayFont,
            ClubInk = TerraceDesign.ResolveClubTheme(_world.Clubs[organization.ClubId]).Palette.Accent, MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(0, away ? 600 : 494), SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AccessibilityName = reading.PeopleCount
        };
        // Godot clips descendants, not custom drawing by the clipping Control itself.
        var aperture = new MarginContainer { Name = "end-aperture", ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        ground.AddChild(aperture);
        aperture.AddChild(stage);
        var supporters = _world.Clubs[organization.ClubId];
        var clubTheme = TerraceDesign.ResolveClubTheme(supporters);
        stage.ClubMark = ClubBadge(organization.ClubId);
        stage.ClubTrim = clubTheme.TextOnAccent;
        stage.EndName = away ? BiographyText("VISITING END", "ГОСТЕВОЙ СЕКТОР") : BiographyText("HOME END", "ДОМАШНИЙ СЕКТОР");
        var venue = _world.GroundIdOf(fixture)?.Value;
        var profile = stage.PreviewGround(venue,_world.VenueOf(fixture).Ground);
        bool illustrated = profile!=null;
        stage.SetMeta("illustrative", !illustrated);
        var sequence = personal?.Sequence ?? _simulator.StandSequence(organization.Id, fixture.Id);
        HBoxContainer broadcast = null;
        OptionButton lighting = null;
        if (personal == null)
        {
            var viewStamp = stage.Diagram ? BiographyText("Stand diagram","Схема сектора")
                : illustrated ? GroundName(fixture)
                : BiographyText("Illustrative view", "Условный вид");
            var phase = reading.Phase == GroundLocator.Phase.Withdrawn ? BiographyText("WITHDRAWN", "ПОКАЗ ОТМЕНЁН")
                : fixture.Result is not null ? BiographyText("MATCH RECORD", "ИТОГ МАТЧА")
                : reading.Phase == GroundLocator.Phase.Planned ? BiographyText("PAID PLAN", "ОПЛАЧЕННЫЙ ПЛАН")
                : BiographyText("FORECAST", "ПРОГНОЗ");
            // Keep the lens, light and review actions together. If they would
            // squeeze the caption into broken words, move them to the next line.
            var bar = new HFlowContainer { Name = "stand-camera-bar", Theme = _campaignFrame };
            ground.AddChild(bar);
            ground.MoveChild(bar, aperture.GetIndex());
            var title = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            bar.AddChild(title);
            PressBand(title, BiographyText("STAND", "ТРИБУНА"), true);
            var view = BoldLabel(title, phase + "   /   " + viewStamp, 18, TerraceDesign.Text);
            view.CustomMinimumSize = new Vector2(260, 44);
            view.AccessibilityName = view.Text;
            if (illustrated && !stage.Diagram)
            {
                view.TooltipText = BiographyText("Illustration reference · " + profile.English,
                    "Образец для иллюстрации · " + profile.Russian);
                view.MouseFilter = MouseFilterEnum.Pass;
            }
            broadcast = new HBoxContainer { Name = "stand-camera-actions", SizeFlagsVertical = SizeFlags.ShrinkCenter };
            bar.AddChild(broadcast);
            view.Name = "stand-view-phase";
            view.VerticalAlignment = VerticalAlignment.Center;
            view.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            lighting = StandLighting(broadcast, "matchday-light", sequence.Conditions);
            lighting.ItemSelected += i => stage.ApplyLight((int)i, sequence.Conditions, StandMoment.Display);
            AddStandCamera(broadcast, stage);
        }
        int people = reading.People;
        float coverage = 0;
        if (!away && fixture.Kind != FootballFixtureKind.NationalFriendly &&
            _simulator.ChoreographyFor(organization.Id, fixture.Id) is { } filed)
        {
            var attendees = _world.MatchdayPlans
                .Where(plan => plan.FixtureId == fixture.Id && plan.Venue == MatchdayVenue.Home &&
                               (plan.OrganizationId == filed.OrganizationId || plan.OrganizationId == filed.Partner?.OrganizationId) &&
                               plan.Cancellation is null && plan.Outcome is not null)
                .SelectMany(plan => plan.Outcome!.Attendees);
            var projection = Terrace.Application.StandProjection.FromDisplay(filed, reading.People, attendees,
                _simulator.PlannedSecondSectorCopies(filed));
            coverage = projection.Extent;
            people = projection.People;
            stage.SetMeta("display_withdrawn", filed.Cancellation != null);
            if (filed.Cancellation != null) stage.AccessibilityDescription = DisplayCalledOff(filed.Cancellation);
            else ShowRecordedPattern(stage,filed);
        }
        // The number of holders is only evidence about the display, never the gate count.
        var dayOrder = _simulator.MatchdayPlanFor(organization.Id, fixture.Id);
        var turnout = dayOrder?.Outcome;
        stage.GroupBanner = dayOrder?.OptionId == MatchdayPlanCatalog.HomeBanner &&
            (fixture.Result is null ? people > 0 : turnout?.Attendance > 0);
        stage.SetMeta("banner_order", stage.GroupBanner);
        stage.GroupLetters = string.Concat(organization.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(4).Select(word => word[0])).ToUpper(UiCulture);
        var railWorks = Terrace.Application.EndAtmosphere.ClothAt(_world.Banners, organization.Id, fixture.Id, fixture.Result != null);
        // Keep the reservation on the page even if the group cannot lift it.
        // Completed records come only from the actual appearance list.
        var lifts=fixture.Result==null && railWorks.Count>0
            ? _simulator.BannerAssignments(fixture.Id).Where(q=>q.Cloth.OwnerId==organization.Id).ToArray()
            : Array.Empty<BannerLift>();
        if (lifts.Length>0) railWorks=lifts.Select(q=>q.Cloth).ToArray();
        var shortCloths=lifts.Where(q=>!q.Raised).ToArray();
        if (shortCloths.Length>0 && shortCloths.Length==railWorks.Count) stage.GroupBanner=false;
        if (fixture.Result!=null && railWorks.Count>1)
        {
            // The new resolver writes the receipts in reservation order.
            var entries=railWorks.ToDictionary(b=>b.Appearances.First(a=>a.FixtureId==fixture.Id).HistoryId);
            railWorks=_world.History.Where(h=>entries.ContainsKey(h.Id)).Select(h=>entries[h.Id]).ToArray();
        }
        var raisedCloths=fixture.Result!=null ? railWorks : lifts.Where(q=>q.Raised).Select(q=>q.Cloth).ToArray();
        bool Handheld(BannerArtifact cloth) => fixture.Result == null
            ? cloth.Bookings.Any(b => b.FixtureId == fixture.Id && b.HandFlag)
            : cloth.Appearances.Any(a => a.FixtureId == fixture.Id && a.HandFlag);
        var ordered = _simulator.ChoreographyFor(organization.Id, fixture.Id);
        CharacterId[] bearers = [];
        if (raisedCloths.Count>0 && people>0)
        {
            var flags=raisedCloths.Where(Handheld).ToArray();
            var rails=raisedCloths.Where(b=>!Handheld(b)).ToArray();
            if (flags.Length>0)
            {
                bearers = flags.Select(flag => fixture.Result == null
                    ? lifts.Single(l=>l.Cloth.Id==flag.Id).Assigned.Single()
                    : flag.Appearances.Single(a=>a.FixtureId==fixture.Id).Assigned.Single()).ToArray();
                var rotation = new Terrace.Application.FlagRotation(ordered,people,bearers);
                stage.WaveFlags(flags,b=>CultureCellColour(StandDesignGeometry.Code(b)),rotation);
            }
            if (rails.Length>0)
            {
                stage.GroupBanner=true;
                stage.HangBanners(rails,b=>CultureCellColour(StandDesignGeometry.Code(b)));
            }
        }
        stage.MatchEnvironment(Terrace.Application.EndAtmosphere.ForFixture(fixture.Id, turnout,
            ordered?.Outcome, ordered?.Partner?.OrganizationId == organization.Id), sequence.Conditions.WardrobeMonth,
            BiographyText("Illustrative crowd", "Зрители показаны условно"), away);
        var caption = reading.PeopleCount;
        if (fixture.Result is not null && _simulator.ChoreographyFor(organization.Id, fixture.Id)?.Outcome is not null)
            caption += "   /   " + (turnout is null
                ? BiographyText("Group attendance unknown", "Явка группы неизвестна")
                : BiographyText($"Group attendance {turnout.Attendance}", $"Пришли из группы: {turnout.Attendance}"));
        stage.IsResult = fixture.Result is not null;
        var clubScore = ClubMargin(fixture, organization.ClubId);
        if (clubScore is { } margin)
            stage.RecordResult(margin);
        stage.PrintCaption = MatchDate(fixture.Date) + "   /   " + GroundName(fixture);
        if (stage.IsResult && coverage > 0)
        {
            string extent = Math.Round(coverage * 100).ToString(UiCulture) + " %";
            stage.PrintCaption += "   ·   " + BiographyText("Deployed ", "Раскрыто ") + extent;
        }
        stage.AccessibilityName = caption + " · " + stage.PrintCaption;
        stage.Stage(people, coverage, holders: ordered?.Cancellation == null ? reading.People : 0);
        var chant = fixture.Result == null ? null : _simulator.ChantsOf(organization.Id).FirstOrDefault(c =>
            c.FixtureId == fixture.Id && c.Outcome is { CrowdIntensity: > 0, Voices.Count: > 0 });
        if (chant != null)
        {
            var line = new Terrace.Application.StandChorus(ordered,bearers,chant);
            var rhythm = ChantName(chant.MotifId,chant.MotifName);
            var voices = line.Together ? BiographyText("Together","Слаженно") : BiographyText("In fragments","Вразнобой");
            stage.RecordChant(ChantAccents(line.Echo),line,
                rhythm + "   /   " + voices + BiographyText($"   ·   Voices {line.Count}",$"   ·   Голосов {line.Count}"));
        }
        if (personal != null)
        {
            // The journal borrows the same recorded stage, without creating any organization controls.
            stage.UseAttendance(sequence);
            OpenStandReview(aperture,stage,fixture,sequence,ordered,people,sourceButton,
                StandSectionProof.FixtureLight,ground.QueueFree,personal);
            return;
        }
        var report = new HBoxContainer();
        ground.AddChild(report);
        var headcount = BoldLabel(report, caption, 20, TerraceDesign.Text);
        if (railWorks.Count > 0)
            OverviewLabel(ground, BiographyText(stage.IsResult ? "Raised · " : "Booked · ",
                stage.IsResult ? "Подняли · " : "Заявлены · ") + string.Join("  /  ", railWorks.Select(item=>item.Name + (Handheld(item) ? BiographyText(" (flag)", " (флаг)") : ""))),18,TerraceDesign.Text)
                .Name = "stand-personal-banners";
        if (stage.SharedPoles > 0)
            OverviewLabel(ground,BiographyText(
                $"Flags before and after the display · bearers on display duty {stage.SharedPoles}",
                $"Флаги до и после показа · в постановке занято {stage.SharedPoles} чел."),
                17,TerraceDesign.Muted).Name="stand-flag-rotation";
        foreach(var held in shortCloths)
        {
            var shortCloth=held.Cloth;
            var needed=held.Needed;
            int crew=held.Free;
            OverviewLabel(ground,held.TooWorn ? BiographyText($"Kept rolled · {shortCloth.Name} needs repair",
                $"Останется свёрнутым · нужен ремонт «{shortCloth.Name}»") : BiographyText(
                $"Kept rolled · {shortCloth.Name} · {crew} of {needed} carriers expected",
                $"Останется свёрнутым · {shortCloth.Name} · ожидается {crew} из {needed}"),18,TerraceDesign.Text)
                .Name="stand-crew-short-"+shortCloth.Id.Value.ToString("N");
        }
        if (chant?.Outcome is { } song)
        {
            OverviewLabel(ground, MatchChant(chant, song), 18, TerraceDesign.Text).Name = "stand-recorded-chant";
        }
        if (fixture.Result is not null && people > 0 && (coverage > 0 || chant != null || clubScore.HasValue))
        {
            var replay = AddButton(report, chant == null && coverage > 0 ? BiographyText("Replay display", "Повтор показа")
                : BiographyText("Replay stand", "Повтор трибуны"), () =>
            {
                stage.ReplayDeployment();
                if (chant != null) PlayChant(chant);
            });
            replay.Name = "matchday-replay";
            SetReplayAccess(replay);
        }
        if (sequence.ResultRecord is { } source && fixture.Result is { } final)
        {
            var link = SeasonLink(report, BiographyText("Result", "Протокол") + $"  {final.HomeGoals}–{final.AwayGoals}",
                "stand-score-source", () => OpenArchiveRecord(source));
            link.AutowrapMode = TextServer.AutowrapMode.Off;
            link.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            link.SetMeta("source", source.Value.ToString("N"));
        }
        BindStandProgramme(ground, broadcast, aperture, stage, organization, fixture, ordered, people, lighting, sequence);
        headcount.Name = "matchday-stand-count";
        headcount.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headcount.VerticalAlignment = VerticalAlignment.Center;
        if (ordered?.Cancellation is { } stopped)
        {
            var reason=WithdrawalReason(stopped);
            var wording=OverviewLabel(ground,reason,19,TerraceDesign.Text);
            wording.Name="stand-withdrawal";
            wording.AutowrapMode=TextServer.AutowrapMode.WordSmart;
            stage.AccessibilityDescription=DisplayCalledOff(stopped)+" · "+reason;
            SeasonLink(ground,BiographyText("Open withdrawal record","Запись об отмене"),"stand-withdrawal-source",
                ()=>OpenArchiveRecord(stopped.HistoryId));
        }
        else if (ordered is { } order)
        {
            var timeline = new HBoxContainer { Name = "stand-timeline" };
            timeline.AddThemeConstantOverride("separation", 18);
            ground.AddChild(timeline);
            var held = order.Outcome;
            if (order.Design is { } paidArt)
            {
                var revision = OverviewLabel(report, BiographyText($"PAID ART   /   r{paidArt.Revision}",
                    $"ОПЛАЧЕН ЭСКИЗ   /   r{paidArt.Revision}"), 17, TerraceDesign.Focus);
                revision.AddThemeFontOverride("font", _figureFont);
                revision.AutowrapMode = TextServer.AutowrapMode.Off;
            }
            var steps = new[]
            {
                (BiographyText("PAYMENT", "ОПЛАТА"), OverviewDate(order.ConfirmedOn)),
                (BiographyText("MATCH", "МАТЧ"), OverviewDate(fixture.Date)),
                (BiographyText("HOLDERS", "ДЕРЖАТЕЛИ"), held is null
                    ? BiographyText($"Need {order.MinimumParticipants}", $"Нужно {order.MinimumParticipants}")
                    : $"{held.Participants} / {order.MinimumParticipants}"),
                (BiographyText("DISPLAY", "ПОКАЗ"), held is not null ? ResultLabel(AllSectors(order))
                    : BiographyText("Awaiting the match", "Ждём матча"))
            };
            for (int i = 0; i < steps.Length; ++i)
            {
                bool current = i == (held is not null ? 3 : fixture.Result is null ? 1 : 2);
                var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                timeline.AddChild(column);
                Rule(column, current ? TerraceDesign.Focus : TerraceDesign.Rule, current ? 4 : 2);
                var line = OverviewLabel(column, $"0{i+1}   /   " + steps[i].Item1, 16, TerraceDesign.Muted);
                line.AddThemeFontOverride("font", _figureFont);
                BoldLabel(column, steps[i].Item2, 20, current ? TerraceDesign.Focus : TerraceDesign.Text);
            }
        }
    }

    // The survey spans the whole desk below the stub. A short ticket must not
    // reserve a blank column beside the plan, and a long one must keep its text.
    private string MatchChant(ChantPlan chant, ChantOutcome result) =>
        ChantName(chant.MotifId, chant.MotifName) + "   /   " + ChantUi($"performance-{result.Performance}")
        + BiographyText($"   ·   Voices {result.Voices.Count}   ·   Intensity {result.CrowdIntensity}/100",
            $"   ·   Голосов {result.Voices.Count}   ·   Интенсивность {result.CrowdIntensity}/100");

    private void PrintStadiumPlan(VBoxContainer ground, Fixture fixture, StadiumPlan form, OrganizationId group, bool away)
    {
        if (form == null) return;
        string T(string en, string ru) => BiographyText(en, ru);
        var row = Columns(ground, 10);
        var label = BoldLabel(row, T($"Capacity  {form.Capacity.ToString("N0", UiCulture)}", $"Вместимость  {form.Capacity.ToString("N0", UiCulture)}"), 18, TerracePlanView.Stock);
        label.Name = "ground-capacity";
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.SetMeta("capacity", form.Capacity);
        label.SetMeta("plate", form.Plate);
        label.SetMeta("ground", _world.GroundIdOf(fixture).Value.Value.ToString());
        var sheet = new VBoxContainer { Name = "ground-seating-list", Visible = false };
        var show = RosterSwitch(row, "ground-seating", T("By stand", "По секторам"), false);
        ground.AddChild(sheet);
        show.Toggled += visible => sheet.Visible = visible;
        void Line(string name, string text)
        {
            var note = OverviewLabel(sheet, text, 17, TerracePlanView.Stock);
            note.Name = name;
            note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        string Block(SeatingBlock block) => $"{block.Rows} × {block.Columns} = {block.Seats.ToString("N0", UiCulture)}";
        Line("ground-home-seats", T("Home · lower ", "Дома · низ ") + Block(form.Lower)
            + T("    /    centre ", "    /    центр ") + Block(form.Centre));
        Line("ground-away-seats", T("Visiting end ", "Гости ") + Block(form.Visiting)
            + T("    /    each side ", "    /    каждая боковая ") + Block(form.Side));
        if (away && _simulator.GuestTickets(fixture.Id, group) is { } pool)
        {
            var quota = fixture.Result != null
                ? T($"Visiting allocation at kickoff {pool.Capacity}", $"Гостевая квота к началу матча {pool.Capacity}")
                : T($"Visiting allocation {pool.Capacity} · open to groups {pool.ForGroups}",
                    $"Гостевая квота {pool.Capacity} · доступно группам {pool.ForGroups}");
            Line("ground-allocation", quota);
            label.SetMeta("quota", pool.Capacity);
        }
        else if (!away && _simulator.HomePlaces(fixture.Id, group) is { } exchange)
        {
            int total = exchange.Inventory.Sum(s => s.Places);
            int taken = exchange.Inventory.Sum(s => s.Issued);
            Line("ground-allocation", T($"Ticket exchange · {taken} of {total} issued", $"Обмен билетов · выдано {taken} из {total}"));
            label.SetMeta("quota", total);
        }
    }

    private void BuildGroundSurvey(VBoxContainer parent, Organization organization, Fixture fixture, GroundReading reading, AwayForecast forecast)
    {
        var groundName = GroundName(fixture);
        var away = _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Away;
        var ground = DocumentSurface(parent, "panel_dark", TerraceDesign.Base, 1, 15, 11);
        ground.Name = "matchday-ground-survey";
        var mast = Columns(ground);
        PressBand(mast, BiographyText("GROUND PLAN", "СХЕМА СТАДИОНА"), true);
        var stadium = BoldLabel(mast, groundName, 22, TerracePlanView.Stock);
        stadium.VerticalAlignment = VerticalAlignment.Center;
        stadium.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var caption = BoldLabel(mast, MatchDate(fixture.Date), 18, TerracePlanView.Pencil);
        caption.AddThemeFontOverride("font", _figureFont);
        caption.AutowrapMode = TextServer.AutowrapMode.Off;
        caption.VerticalAlignment = VerticalAlignment.Center;
        Rule(ground, TerraceDesign.Rule, 1);
        var plan = StadiumPlan.At(_world, _world.GroundIdOf(fixture));
        PrintStadiumPlan(ground, fixture, plan, organization.Id, away);
        var locator = new GroundLocator
        {
            Name = "matchday-ground-locator",
            Away = away,
            Oval = plan?.Bowl ?? OvalGroundPlan(groundName),
            Layout = plan,
            State = reading.Phase,
            People = reading.People,
            Expected = reading.Expected,
            CommittedRegion = reading.CommittedSector,
            HomeText = BiographyText("HOME END", "ДОМАШНЯЯ СТОРОНА"),
            AwayText = BiographyText("VISITING END", "ГОСТЕВАЯ СТОРОНА"),
            GroupText = BiographyText("our group", "наша группа"),
            StampText = away && reading.Phase == GroundLocator.Phase.Open
                ? BiographyText("NOT BOOKED", "БЕЗ БРОНИ") : PhaseStamp(reading.Phase),
            PeopleText = reading.PeopleCount,
            TooltipText = BiographyText(
                away ? "Fictional plan: the group stands at the visiting end." : "Fictional plan: the group stands at the home end.",
                away ? "Вымышленная схема: группа стоит на гостевой стороне." : "Вымышленная схема: группа стоит на домашней стороне.")
        };
        locator.SetMeta("phase", reading.Phase.ToString());
        locator.SetMeta("layout_plate", plan?.Plate ?? "");
        locator.SetMeta("layout_tiers", plan?.Decks ?? 0);
        var lowerSpread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        lowerSpread.AddThemeConstantOverride("separation", 13);
        ground.AddChild(lowerSpread);
        locator.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        locator.SizeFlagsStretchRatio = 1.64f;
        lowerSpread.AddChild(locator);
        var settlement = DocumentSurface(lowerSpread, "panel_inset", TerraceDesign.Base, 1, 13, 12);
        BuildPlannedAndActual(settlement, reading, fixture.Result is not null);
        _groundLocator = locator;
        bool editableEnd = !away && fixture.Kind != FootballFixtureKind.NationalFriendly;
        // The travelling party already has its own manifest. Keep the wide pitch alongside
        // the booking record instead of rendering a second, tiny list of anonymous places.
        if (forecast != null)
        {
            Rule(settlement, TerracePlanView.Dim, 1);
            BindGuestEnd(settlement, locator, forecast, organization, fixture);
        }
        else if (away && reading.PeopleText.Length > 0)
        {
            Rule(settlement, TerracePlanView.Dim, 1);
            SpreadLabel(settlement, reading.PeopleText, 19, TerracePlanView.Stock).Name = "matchday-ground-people";
        }
        else if (!away && (editableEnd || reading.Sketch != null || reading.PeopleText.Length > 0))
        {
            var proof = ColumnBody(lowerSpread, 1.36f);
            if (editableEnd) BuildMatchdaySectors(proof, organization, fixture);
            if (reading.CommittedSector is not null)
                SpreadLabel(proof, reading.Phase == GroundLocator.Phase.Actual
                    ? BiographyText("Stand return", "Отчёт сектора") : BiographyText("Confirmed stand design", "Утверждённый эскиз"),
                    21, TerracePlanView.Stock, bold: true).Name = "matchday-committed-design-head";
            // Today's availability can be named only before a commitment. Attendance and
            // confirmed plans still use their own record, never the current roster.
            var available = editableEnd && reading.Phase == GroundLocator.Phase.Open && reading.People > 0
                ? _simulator.ProjectedMatchdayMembers(organization.Id, fixture.Id) : null;
            BuildGroundPlan(proof, reading, available);
        }

        // Outside a home display the group's end itself is the pressable part: it leads to the travel or allocation comparison
        // while the choice is open, otherwise to the booking details below. Home displays get their design sectors instead.
        if (!editableEnd)
        {
            var open = reading.Phase == GroundLocator.Phase.Open && fixture.Result is null;
            var label = away ? BiographyText("Visiting end", "Гостевая сторона") : BiographyText("Home end", "Домашняя сторона");
            var tip = open
                ? BiographyText("Compare travel and allocation terms in the Group Room.", "Сравнить условия выезда и мест в Штабе.")
                : BiographyText("Open the booking details for this fixture.", "Открыть подробности брони этого матча.");
            locator.SetRegions(new[] { new GroundLocator.Region(GroundLocator.GroupEnd, "matchday-ground-end", label, tip) }, null, _ =>
            {
                if (open) OpenRoomFor(fixture.Id);
                else FocusLegacyMatchday();
            });
        }

        if(away) GuestAllocationChart(ground,organization.Id,fixture);
        else HomeExchangeDesk(ground,fixture,organization.Id);
        var note = SpreadLabel(ground, plan == null ? BiographyText(
            "Illustrative plan. Dots show people. Seat numbers and ground capacity are unknown.",
            "Условная схема. Точками показаны люди. Номера мест и вместимость стадиона неизвестны.") : BiographyText(
            "Dots represent supporters. The ticket allocation is part of the simulated ground capacity.",
            "Точки обозначают болельщиков. Билетная квота входит в общую вместимость стадиона в игре."),
            17, TerracePlanView.Pencil);
        note.Name = "matchday-ground-note";
    }

    private GroundLocator _groundLocator;

    /// <summary>Plan and outcome next to the schematic, with separate headings. The current column is named for QA.</summary>
    private void BuildPlannedAndActual(VBoxContainer ground, GroundReading reading, bool played)
    {
        var strip = new VBoxContainer { Name = "matchday-ground-states", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        strip.AddThemeConstantOverride("separation", 18);
        ground.AddChild(strip);
        var actualNow = reading.Phase is GroundLocator.Phase.Actual or GroundLocator.Phase.Unarranged or GroundLocator.Phase.Withdrawn || played;
        void Column(string name, string heading, string body, bool current, Color accent)
        {
            var column = new VBoxContainer { Name = name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            column.AddThemeConstantOverride("separation", 2);
            strip.AddChild(column);
            var head = SpreadLabel(column, heading, 24, current ? accent : TerracePlanView.Pencil, bold: true);
            head.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
            head.AutowrapMode = TextServer.AutowrapMode.Off;
            Rule(column, current ? accent : TerracePlanView.Dim, current ? 3 : 1);
            var text = SpreadLabel(column, body, current ? 22 : 19, current ? TerracePlanView.Stock : TerracePlanView.Pencil, serif: current);
            if (current) text.Name = "matchday-ground-status";
        }
        var gold = new Color("dfbd79");
        Column("matchday-ground-planned", reading.Phase == GroundLocator.Phase.Withdrawn ?
            BiographyText("ORIGINAL ORDER", "ИСХОДНЫЙ ЗАКАЗ") : BiographyText("PLANNED", "ПЛАН"), reading.Planned, !actualNow,
            reading.Phase == GroundLocator.Phase.Withdrawn ? new Color("d0675a") : reading.Phase == GroundLocator.Phase.Open ? TerracePlanView.Pencil : gold);
        Column("matchday-ground-actual", BiographyText("ACTUAL", "ФАКТ"), reading.Actual, actualNow,
            reading.Phase == GroundLocator.Phase.Withdrawn ? new Color("d0675a") : gold);
    }

    /// <summary>One of two fictional plan shapes, chosen from the ground's name alone so that it never changes between visits.</summary>
    private static bool OvalGroundPlan(string groundName)
    {
        var sum = 0;
        foreach (var letter in groundName ?? string.Empty) sum += letter;
        return (sum & 1) == 1;
    }

    private void ChoosePlanFixture(FixtureId id)
    {
        if (_reviewedStandFixture != id) _reviewedStandFixture = null;
        _planFixtureId = id;
        ShowMatchdayError(string.Empty);
        ShowChoreographyError(string.Empty);
        RefreshMatchdays();
        RefreshMatchdayGround();
        if (!_legacyMatchday.Visible) FocusPressedIn(_matchdayGround);
    }

    /// <summary>
    /// The group's own line below the stadium: the display pattern (planned in ink, actual as recorded) and the people counted
    /// for it, with their names once the day is recorded. Places are numbered in order, never as seats.
    /// </summary>
    private void BuildGroundPlan(VBoxContainer ground, GroundReading reading, IReadOnlyList<CharacterId> available)
    {
        if (reading.Sketch is null && reading.PeopleText.Length == 0) return;
        Rule(ground, TerracePlanView.Dim, 1);
        if (available is { Count: > 0 } && available.Count == reading.People)
        {
            var strip = new HFlowContainer { Name = "matchday-ground-sketch", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            ground.AddChild(strip);
            foreach (var member in available.Take(5)) AddHolderPrint(strip, member);
            var legend = string.Join(", ", available.Take(3).Select(id => CharacterName(id)));
            if (available.Count > 3) legend += $" (+{available.Count - 3})";
            SpreadLabel(ground, legend, 19, TerracePlanView.Stock, bold: true);
            return;
        }
        else if (reading.Sketch is { } sketch)
        {
            var plan = new TerracePlanView
            {
                Name = "matchday-ground-sketch", UnfilledLabel = Ui("ground-empty"),
                CustomMinimumSize = new Vector2(0, sketch.Pattern.Count > 0 ? 176 : 96), CompactPattern = sketch.Pattern.Count == 0
            };
            ground.AddChild(plan);
            plan.Show(sketch);
        }
        if (reading.PeopleText.Length > 0)
            SpreadLabel(ground, reading.PeopleText, 19, TerracePlanView.Stock).Name = "matchday-ground-people";
    }

    private void AddHolderPrint(Container parent, CharacterId id)
    {
        var name = CharacterName(id);
        var face = new TextureRect { CustomMinimumSize = new Vector2(48, 56),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            Texture = SupporterMark(id), TooltipText = name, AccessibilityName = name,
            MouseFilter = MouseFilterEnum.Pass };
        face.SetMeta("member", id.Value.ToString());
        parent.AddChild(face);
    }

    private string CancelledTravelText(MatchdayPlanCancellation cancellation) =>
        BiographyText($"Away travel cancelled on {MatchDate(cancellation.CancelledOn)}. Refund {Money(cancellation.Refund)}.",
            $"Выезд отменён {MatchDate(cancellation.CancelledOn)}. Возврат {Money(cancellation.Refund)}.");

    private string AwayTravelCancellationReason(AwayTravelCancellationPreview preview) => preview.Block switch
    {
        AwayTravelCancellationBlock.RehearsalBooked => BiographyText(preview.UnavailableReason,
            "К этому матчу уже оплачена репетиция заряда."),
        AwayTravelCancellationBlock.FixtureStarted => BiographyText(preview.UnavailableReason, "Отмена возможна до дня матча."),
        _ => preview.UnavailableReason
    };

    private const string DefaultWithdrawal="Organizer withdrew the display before matchday.";

    private string WithdrawalReason(ChoreographyCancellation stopped)=>stopped.Reason==DefaultWithdrawal
        ? BiographyText("The organizer withdrew the display before matchday.", "Организатор снял показ до матча.")
        : BiographyText("Organizer’s note · ","Запись организатора · ")+stopped.Reason;

    private string DisplayCalledOff(ChoreographyCancellation stopped) =>
        BiographyText($"Display withdrawn on {MatchDate(stopped.CancelledOn)}",
            $"Показ отменён {MatchDate(stopped.CancelledOn)}");

    private void ConfirmDisplayWithdrawal(Organization group, Fixture fixture, Choreography order)
    {
        if (HasNode("display-withdraw-confirm") ||
            _simulator.ChoreographyCancellationUnavailableReason(group.Id,fixture.Id) != null) return;
        var title = LayoutName(order.LayoutId,order.LayoutLabel);
        var dialog = new ConfirmationDialog
        {
            Name = "display-withdraw-confirm",
            Title = BiographyText("Withdraw the stand display?", "Отменить показ на трибуне?"),
            DialogText = title + "\n" + BiographyText(
                $"The {Money(FullDisplayCost(order))} already paid stays on the books. No refund.\nA replacement display cannot be booked for this match.\nAttendance and other orders stay in place.",
                $"Расход {Money(FullDisplayCost(order))} сохранится в кассе. Возврата нет.\nПовторный заказ на этот матч невозможен.\nУчастие в матче и остальные заказы сохранятся."),
            OkButtonText = BiographyText("Withdraw display", "Отменить показ"),
            CancelButtonText = BiographyText("Keep display", "Оставить показ")
        };
        var reason=new LineEdit
        {
            Name="withdrawal-reason",MaxLength=ChoreographyCancellation.MaximumReasonLength,
            PlaceholderText=BiographyText("Optional reason","Причина отмены по желанию"),
            CustomMinimumSize=new Vector2(0,40),SizeFlagsHorizontal=SizeFlags.ExpandFill
        };
        bool Valid(string text)=>string.IsNullOrWhiteSpace(text) || ChoreographyCancellation.IsValidReason(text.Trim());
        reason.TextChanged+=text=>dialog.GetOkButton().Disabled=!Valid(text);
        dialog.Confirmed += () => RunCultureAction(() =>
        {
            var note=reason.Text.Trim();
            var record = _simulator.CancelChoreography(group.Id,fixture.Id,note.Length==0 ? DefaultWithdrawal : note);
            return DisplayCalledOff(record.Cancellation);
        });
        dialog.VisibilityChanged += () => { if (!dialog.Visible) dialog.QueueFree(); };
        AddChild(dialog);
        DecisionPaper(dialog, FixtureLabel(fixture));
        // Keep DialogText for accessibility and the original confirmation contract.
        // AcceptDialog arranges one custom content control above its buttons.
        var text=dialog.GetLabel();
        text.Visible=false;
        var body=new VBoxContainer { CustomMinimumSize=new Vector2(536,0) };
        dialog.AddChild(body);
        body.AddThemeConstantOverride("separation",10);
        var terms=OverviewLabel(body,dialog.DialogText,20,Sheet);
        terms.AddThemeFontOverride("font",_editorialFont);
        OverviewLabel(body,BiographyText("Your note goes into the public match record.",
            "Причина попадёт в общую историю матча."),17,TerraceDesign.Focus);
        body.AddChild(reason);
        dialog.MinSize=new Vector2I(602,370);
        dialog.GetOkButton().Name = "confirm-withdraw-display";
        dialog.PopupCentered(dialog.MinSize);
        // AcceptDialog's first measurement wraps every character on its own
        // line until the content has been assigned its real column width.
        Callable.From(() =>
        {
            if (!IsInstanceValid(dialog) || !dialog.Visible) return;
            dialog.Size=dialog.MinSize;
            dialog.MoveToCenter();
        }).CallDeferred();
        dialog.GetCancelButton().GrabFocus();
    }

    private void ConfirmAwayTravelCancellation(OrganizationId organization, FixtureId fixture)
    {
        var preview = _simulator.PreviewAwayTravelCancellation(organization, fixture);
        if (!preview.CanCancel || HasNode("cancel-away-travel-dialog")) return;
        var dialog = new ConfirmationDialog
        {
            Name = "cancel-away-travel-dialog",
            Title = BiographyText("Cancel away travel", "Отменить выезд"),
            DialogText = BiographyText(
                $"Refund {Money(preview.Refund)}. The group will have {Money(preview.BalanceAfter)} in its cash box. An exchange arrangement, if paid, stays paid.",
                $"Возврат {Money(preview.Refund)}. В кассе группы будет {Money(preview.BalanceAfter)}. Оплата организации обмена сохраняется."),
            OkButtonText = BiographyText("Cancel booking", "Отменить бронь"),
            CancelButtonText = BiographyText("Keep booking", "Сохранить бронь")
        };
        dialog.Confirmed += () => RunCultureAction(() =>
        {
            var booking = _simulator.CancelAwayTravel(organization, fixture);
            return CancelledTravelText(booking.Cancellation!);
        });
        dialog.VisibilityChanged += () => { if (!dialog.Visible) dialog.QueueFree(); };
        AddChild(dialog);
        DecisionPaper(dialog, FixtureLabel(_world.Fixtures.First(item => item.Id == fixture)));
        dialog.PopupCentered();
        dialog.GetCancelButton().GrabFocus();
    }

    private void BuildTicket(VBoxContainer ticket, Organization organization, Fixture fixture)
    {
        var venue = _simulator.MatchdayVenueFor(organization.Id, fixture.Id);
        var played = fixture.Result is not null;
        var displayFixture = venue == MatchdayVenue.Home && fixture.Kind != FootballFixtureKind.NationalFriendly;
        var city = _world.VenueOf(fixture).City;
        var groundName = GroundName(fixture);

        var club = _world.Clubs[organization.ClubId];
        var livery = TerraceDesign.ResolveClubTheme(club);
        var heading = Panel(ticket, PaperStyle(livery.Palette.Deep, livery.Palette.Deep, 10, 4), 1f);
        var pair = new HBoxContainer();
        pair.AddThemeConstantOverride("separation", 10);
        heading.AddChild(pair);
        ClubPrint(pair, club, 42);
        var section = EditorialLabel(pair, venue == MatchdayVenue.Home
            ? BiographyText("HOME SECTION", "ДОМАШНИЙ СЕКТОР")
            : BiographyText("AWAY JOURNEY", "ВЫЕЗД"), 29, livery.TextOnDeep);
        section.VerticalAlignment = VerticalAlignment.Center;
        section.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var stubDate = OverviewLabel(pair, fixture.Date.ToString("dd.MM"), 24, livery.TextOnDeep);
        stubDate.AddThemeFontOverride("font", _figureFont);
        stubDate.VerticalAlignment = VerticalAlignment.Center;
        stubDate.AutowrapMode = TextServer.AutowrapMode.Off;
        var binding = new Control { Name = "ticket-woven-binding", CustomMinimumSize = new Vector2(0, 8),
            MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        heading.AddChild(binding);
        binding.Resized += binding.QueueRedraw;
        binding.Draw += () => DrawClubBinding(binding, club, new Rect2(Vector2.Zero, binding.Size));
        var date = new HBoxContainer();
        date.AddThemeConstantOverride("separation", 14);
        ticket.AddChild(date);
        var day = EditorialLabel(date, OverviewDate(fixture.Date), 39, TerracePlanView.Stock);
        day.Name = "matchday-fixture-date";
        day.SetMeta("fixture_date", fixture.Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        day.AutowrapMode = TextServer.AutowrapMode.Off;
        var where = OverviewLabel(date, Ui("matchday-ground", fixture.Date.Year, venue == MatchdayVenue.Home ? Ui("home") : Ui("away"), groundName, AtlasCityLabel(city)), 19, TerracePlanView.Stock);
        where.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        where.SizeFlagsVertical = SizeFlags.ShrinkCenter;

        // The state of the day at a glance; filled in below, once the display and the booking have been read.
        var statusBand = new HFlowContainer { Name = "matchday-ticket-status" };
        statusBand.AddThemeConstantOverride("h_separation", 8);
        statusBand.AddThemeConstantOverride("v_separation", 6);
        ticket.AddChild(statusBand);
        Rule(ticket, TerracePlanView.Dim, 2);

        var display = displayFixture ? _simulator.ChoreographyFor(organization.Id, fixture.Id) : null;
        var withdrawn = _simulator.CancelledMatchdayPlanFor(organization.Id, fixture.Id);
        var booking = withdrawn ?? _simulator.MatchdayPlanFor(organization.Id, fixture.Id);
        // Keep the historical ticket independent of the current membership and ID register.
        if (played)
        {
            var present = booking?.Outcome?.Attendees.ToList() ?? _world.PassportStamps
                .Where(s => s.OrganizationId == organization.Id && s.FixtureId == fixture.Id)
                .Select(s => s.CharacterId).Distinct().ToList();
            if (present.Count > 0) TicketRoster(ticket, BiographyText("On the stand", "На трибуне"), present);
        }
        else
        {
            var members = organization.Members.Where(entry => WorldState.IsCurrentMember(entry.Value)).Select(entry => entry.Key)
                .OrderBy(CharacterName, StringComparer.Ordinal).ToList();
            TicketRoster(ticket, Ui("matchday-members"), members);
            if (_world.StadiumIdentificationOn(fixture) is not null)
            {
                var without = members.Where(id => _world.RequiresIdentification(fixture, id)).ToList();
                MatchRecordField(ticket, Ui("matchday-access"), Ui("matchday-fan-id")
                    + (without.Count == 0 ? Ui("matchday-id-held") : BiographyText($"Without one: {Names(without)}.", $"Без Fan ID: {Names(without)}.")));
            }
        }
        Rule(ticket, TerracePlanView.Dim, 1);

        // Money: what was paid for this day, each payment stamped with the date it was actually made.
        var exchange = _simulator.InternationalProgramsOf(organization.Id).FirstOrDefault(item => item.FixtureId == fixture.Id);
        var payments = new List<(string Label, decimal Cost, DateOnly On)>();
        if (exchange?.OrganizerId == organization.Id && _simulator.ExchangeStatement(organization.Id,fixture.Id) is { } bill)
        {
            payments.Add((Ui("matchday-exchange-arrangement"), bill.Agreement, exchange.AgreedOn));
            if(exchange.Shield is {} title)
                payments.Add((ShieldTitle(),bill.Entry,title.Filed));
            if(_world.Nations is {} series && series.Opening==fixture.Id)
                payments.Add((NationsName(),bill.Entry,series.Filed));
            if (exchange.Festival is { } festival)
                payments.Add((FestivalTitle(festival.Kind)+BiographyText(" · room hire"," · аренда"),bill.Room,festival.Booked));
        }
        if (display is not null)
            payments.Add((LayoutName(display.LayoutId, display.LayoutLabel), display.OrganizationId == organization.Id ? display.Cost : display.Partner!.Cost, display.ConfirmedOn));
        if (display?.SecondSector is { } side && display.OrganizationId == organization.Id)
            payments.Add((BiographyText("Second sector", "Второй сектор") + " · " + SectorPrintLabel(side), side.Cost, side.OrderedOn));
        if (display?.Edition is { } purchase && display.OrganizationId == organization.Id)
            payments.Add((EditionName(purchase.Programme), purchase.Cost, purchase.OrderedOn));
        var chant = _simulator.ChantsOf(organization.Id).FirstOrDefault(item => item.FixtureId == fixture.Id);
        if (chant != null)
            payments.Add((BiographyText("Chant rehearsal", "Репетиция заряда"), chant.Cost, chant.ConfirmedOn));
        if (booking is not null)
            payments.Add((TravelContract(booking.OptionId, booking.Capacity), booking.Cost, booking.ConfirmedOn));
        if (display?.Outcome is { } execution)
        {
            var resultHeading = BoldLabel(ticket, BiographyText("DISPLAY CREW", "УЧАСТНИКИ ПОКАЗА"), 22, TerraceDesign.Text);
            resultHeading.AddThemeFontOverride("font", _displayFont);
            var holders = new ProgressBar { Name = "matchday-holders-bar", ShowPercentage = false,
                MaxValue = Math.Max(1, display.MinimumParticipants), Value = execution.Participants,
                CustomMinimumSize = new Vector2(0, 11), MouseFilter = MouseFilterEnum.Ignore };
            ticket.AddChild(holders);
            var colour = execution.Participants < display.MinimumParticipants ? TerraceDesign.Focus : TerraceDesign.Success;
            holders.AddThemeStyleboxOverride("background", TerraceDesign.FlatStyle(TerraceDesign.Base, TerraceDesign.Rule, 0, 0));
            holders.AddThemeStyleboxOverride("fill", TerraceDesign.FlatStyle(colour, colour, 0, 0, 0));
            var opening = Terrace.Application.StandProjection.FromRecord(execution, display.MinimumParticipants, 0,
                Array.Empty<CharacterId>(), withdrawn: false, cancelled: display.Cancellation != null);
            var extent = (int)Math.Round(100 * opening.Extent, MidpointRounding.AwayFromZero);
            OverviewLabel(ticket, BiographyText("Holders", "Держатели") + $"   {execution.Participants} / {display.MinimumParticipants}" +
                BiographyText($"   ·   Opened {extent}%", $"   ·   Раскрыто {extent}%"), 18, TerraceDesign.Text);
            if (execution.Quality is { } q && display.Design is { } paidDesign)
            {
                var grade = OverviewLabel(ticket, DisplayGrade(paidDesign.EstimatedQuality, execution.Participants,
                    display.MinimumParticipants, q, true), 19, TerraceDesign.Text);
                grade.Name = "matchday-display-grade";
                grade.TooltipText = GradeExplanation();
            }
        }
        var paymentStub = new PanelContainer { Name = "matchday-payment-stub" };
        var stock = (StyleBox)TerraceKitArt.Skin("ticket", 20) ?? PaperStyle(new Color("dbccb0"), RuleInk, 20, 14);
        TerracePresentation.UseStyle(paymentStub, "panel", stock);
        ticket.AddChild(paymentStub);
        var money = new HBoxContainer();
        money.AddThemeConstantOverride("separation", 14);
        var voucher = TicketWritingField(paymentStub, "matchday-payment-writing");
        voucher.AddChild(money);
        var paidText = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        money.AddChild(paidText);
        var refund = withdrawn?.Cancellation;
        OverviewLabel(paidText, refund is { Refund: > 0 } ? Ui("matchday-net-paid")
            : payments.Count == 0 ? Ui("matchday-unpaid") : Ui("matchday-paid"), 19, Ink);
        OverviewLabel(paidText, Ui("matchday-bal", Money(organization.Cash)), 19, MutedInk);
        var netPaid = payments.Sum(item => item.Cost) - (refund?.Refund ?? 0m);
        var total = EditorialLabel(money, Money(netPaid), Money(netPaid).Length > 9 ? 32 : 40, payments.Count == 0 ? MutedInk : Ink);
        total.Name = "matchday-net-paid";
        total.CustomMinimumSize = new Vector2(84, 0);
        total.HorizontalAlignment = HorizontalAlignment.Center;
        total.AutowrapMode = TextServer.AutowrapMode.Off;
        foreach (var (label, cost, on) in payments)
        {
            var line = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            line.AddThemeConstantOverride("separation", 4);
            voucher.AddChild(line);
            Rule(line, RuleInk, 1);
            OverviewLabel(line, label, 19, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            AddStamp(line, Ui("matchday-stamp", Money(cost), MatchDate(on)));
        }
        // The booking is the last payment listed, so its filed record is offered directly beneath its own line.
        BuildTicketArchiveLink(voucher, organization, fixture, booking);
        if (!played && fixture.Date > _world.CurrentDate && booking is { Cancellation: null } && chant == null &&
            _simulator.PreviewChant(organization.Id, fixture.Id, ChantCatalog.NorthBankPulse).UnavailableReason == null)
        {
            var rehearsal = RoomLink(ticket, BiographyText("Plan a chant", "Выбрать заряд") + " · " + OverviewDate(fixture.Date),
                () => OpenFixtureRehearsal(fixture.Id));
            rehearsal.Name = "matchday-open-rehearsal";
        }
        if (refund is not null)
            MatchRecordField(ticket, BiographyText("Travel refund", "Возврат за выезд"), $"{Money(refund.Refund)} · {MatchDate(refund.CancelledOn)}");
        Rule(ticket, TerracePlanView.Dim, 1);

        // Commitments of the day, numbered as on a ticket.
        if (displayFixture)
        {
            (string, Action) displayAction = default;
            if (!played && display is null) displayAction = (Ui("matchday-compare"), () => OpenRoomFor(fixture.Id));
            TicketItem(ticket, Ui("matchday-display"), DisplayStatus(organization, fixture, display), displayAction);
            if (display?.Design != null && _simulator.PrintMaterialsFor(organization.Id, fixture.Id) is { } lot)
            {
                var state = lot.Custody switch
                {
                    PrintCustody.Reserved => BiographyText("Reserved", "В резерве"),
                    PrintCustody.Retained => BiographyText("Retained", "На хранении"),
                    _ => BiographyText("Used", "Израсходовано")
                };
                if (!lot.Ready)
                {
                    var due = MatchDate(lot.ReadyOn);
                    state = lot.Custody == PrintCustody.Retained
                        ? BiographyText($"Printing · Retained from {due}", $"Печать · На хранении с {due}")
                        : BiographyText($"Reserved · printing until {due}", $"В резерве · печать до {due}");
                }
                var lotLabel = OverviewLabel(ticket, BiographyText(
                    $"{state} · {lot.Total} cells   /   r{lot.Revision}",
                    $"{state} · {lot.Total} яч.   /   версия {lot.Revision}"), 18, Ink);
                lotLabel.Name = "order-material-lot";
                lotLabel.SetMeta("material_cells", lot.Total);
                lotLabel.SetMeta("ready", lot.Ready);
                var cut = string.Join("  ·  ",lot.Cells.OrderBy(m => m.Key)
                    .Select(m => $"{WorkshopDesignMaterial(m.Key)} × {m.Value}"));
                if (cut.Length > 0) OverviewLabel(ticket, BiographyText("Paid cut list · ", "Оплаченный раскрой · ") +
                    cut, 18, Ink).Name = "matchday-paid-materials";
                if (!played) ReservedStudy(ticket,organization,fixture,lot);
                SectorTicket(ticket, display);
            }
            if (!played && display is { Partner: null, Cancellation: null } &&
                _simulator.ChoreographyCancellationUnavailableReason(organization.Id, fixture.Id) == null)
            {
                var stop = RoomLink(ticket, BiographyText("Withdraw display…", "Отменить показ…"),
                    () => ConfirmDisplayWithdrawal(organization, fixture, display));
                stop.Name = "matchday-cancel-display";
                stop.TooltipText = BiographyText("No refund. Attendance is independent.",
                    "Возврата нет. Участие в матче сохранится.");
            }
            if (!played && display is null)
                RoomLink(ticket, Ui("matchday-open-stand-workshop"), () => OpenStandWorkshopForFixture(fixture.Id))
                    .Name = "matchday-open-stand-workshop";
        }
        var bookingLabel = venue == MatchdayVenue.Home ? fixture.Kind == FootballFixtureKind.NationalFriendly ? Ui("matchday-allocation") : Ui("matchday-home-banner") : Ui("matchday-travel");
        var quote = booking is null && !played ? _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id) : Array.Empty<MatchdayPlanPreview>();
        var closedAway = venue == MatchdayVenue.Away && quote.Count > 0
            && fixture.Date.AddDays(-quote.Min(item => item.BookingDays)) < _world.CurrentDate;
        string bookingStatus;
        if (withdrawn?.Cancellation is { } cancellation)
            bookingStatus = CancelledTravelText(cancellation);
        else if (booking?.Outcome is { } went)
            bookingStatus = Ui("matchday-booking-actual", OptionLabel(booking.OptionId), went.Attendance, went.EligibleRoster);
        else if (booking is not null)
            bookingStatus = Ui("matchday-booking-confirmed", OptionLabel(booking.OptionId), MatchDate(booking.ConfirmedOn));
        else if (played)
            bookingStatus = Ui("matchday-not-booked");
        else if (closedAway)
            bookingStatus = Ui("matchday-travel-closed", MatchDate(fixture.Date.AddDays(-quote.Min(item => item.BookingDays))));
        else
            bookingStatus = quote.Count == 1 && venue == MatchdayVenue.Home && quote[0].UnavailableReason is null
                ? Ui("matchday-booking-inline-terms", MatchDate(fixture.Date.AddDays(-quote[0].BookingDays)), Money(quote[0].BalanceAfter))
                : quote.Count == 0 ? Ui("matchday-not-served")
                : Ui("matchday-quote", string.Join(", ", quote.Select(item => $"{OptionLabel(item.Option.Id)} {Money(item.Option.Cost)}")));
        (string, Action) bookingAction = quote.Count > 0 && venue == MatchdayVenue.Away && !closedAway
            ? (Ui("matchday-compare"), () => OpenRoomFor(fixture.Id)) : default;
        TicketItem(ticket, bookingLabel, bookingStatus, bookingAction);
        if (!played && booking!=null && _world.Opening is {Kind:OpeningKind.Pause} start &&
            _world.SitsOut(organization.Id,fixture,start.Recorder) && _world.PauseCase() is {} file)
            RoomLink(ticket,CharacterName(start.Recorder)+BiographyText(" · Sitting out this trip"," · Пауза на этот выезд"),()=>
            {
                OpenRelationshipsFor(file.Other);
                ReadPaper(_relationshipDesk,"dossier");
            }).Name="ticket-pause";
        if (!played && booking!=null) ShowCarrierShortage(ticket,organization,fixture);
        if (_simulator.RegionalJourneyFor(organization.Id, fixture.Id) is { } journey)
        {
            var route = JourneyLegend(journey);
            if (!played && booking == null && withdrawn == null && !closedAway && quote.Any(q => q.UnavailableReason == null))
            {
                var deadline = MatchDate(fixture.Date.AddDays(-journey.BookingDays));
                route += BiographyText($" · book by {deadline}", $" · последний день брони — {deadline}");
            }
            OverviewLabel(ticket, route, 18, TerracePlanView.Pencil).Name = "serrandia-journey";
        }

        // Status chips repeat, in two or three words each, what the numbered items below state in full.
        var daysLeft = fixture.Date.DayNumber - _world.CurrentDate.DayNumber;
        if (played)
            TicketChip(statusBand, BiographyText("Played", "Сыгран"), TicketTone.Quiet);
        else if (daysLeft <= 0)
            TicketChip(statusBand, BiographyText("Today", "Сегодня"), TicketTone.Committed);
        else
            TicketChip(statusBand, BiographyText(daysLeft == 1 ? "Tomorrow" : $"In {daysLeft} days",
                daysLeft == 1 ? "Завтра" : $"Через {daysLeft} дн."), TicketTone.Open);
        if (displayFixture)
        {
            if (display?.Cancellation != null)
                TicketChip(statusBand, BiographyText("Display cancelled", "Показ отменён"), TicketTone.Alert);
            else if (display?.Outcome != null)
            {
                var combinedResult = AllSectors(display);
                TicketChip(statusBand, ResultLabel(combinedResult),
                    combinedResult == ChoreographyResult.Complete ? TicketTone.Committed : TicketTone.Alert);
            }
            else if (display is not null)
                TicketChip(statusBand, BiographyText("Choreography paid", "Хореография оплачена"), TicketTone.Committed);
            else if (!played && booking is null)
                TicketChip(statusBand, BiographyText("Choose a display", "Выбор хореографии"), TicketTone.Open);
            if (booking?.OptionId == MatchdayPlanCatalog.HomeBanner)
            {
                var banner = booking.Outcome is { } result
                    ? result.Attendance > 0 ? BiographyText("Banner raised", "Баннер на трибуне")
                        : BiographyText("Banner unused", "Баннер не подняли")
                    : BiographyText("Banner paid", "Баннер оплачен");
                TicketChip(statusBand, banner, booking.Outcome?.Attendance == 0 ? TicketTone.Quiet : TicketTone.Committed);
            }
        }
        var travel = venue == MatchdayVenue.Away;
        if (withdrawn?.Cancellation is not null)
            TicketChip(statusBand, BiographyText("Travel cancelled", "Выезд отменён"), TicketTone.Alert);
        else if (booking?.Outcome is { } attended)
            TicketChip(statusBand, attended.EligibleRoster == 0
                ? BiographyText("No eligible members", "Некому было участвовать")
                : BiographyText($"Attended {attended.Attendance} of {attended.EligibleRoster}",
                    $"Были {attended.Attendance} из {attended.EligibleRoster}"),
                attended.Attendance == 0 ? TicketTone.Quiet : TicketTone.Committed);
        else if (booking is not null)
            TicketChip(statusBand, travel ? BiographyText("Travel paid", "Выезд оплачен") : BiographyText("Booking paid", "Бронь оплачена"),
                TicketTone.Committed);
        else if (played && display is null)
            TicketChip(statusBand, BiographyText("Not booked", "Без брони"), TicketTone.Quiet);
        else if (closedAway)
            TicketChip(statusBand, BiographyText("Booking closed", "Бронь закрыта"), TicketTone.Alert);
        else if (quote.Count > 0 && display is null)
            TicketChip(statusBand, travel ? BiographyText("Travel open", "Выезд не оплачен") : BiographyText("Booking open", "Бронь не оплачена"),
                TicketTone.Open);
        if (booking is { Venue: MatchdayVenue.Away, Cancellation: null } && !played)
        {
            var cancellationQuote = _simulator.PreviewAwayTravelCancellation(organization.Id, fixture.Id);
            if (cancellationQuote.CanCancel)
            {
                ShowTravelTerms(ticket,organization,fixture,booking,cancellationQuote);
            }
            var cancel = RoomLink(ticket, BiographyText("Cancel away travel", "Отменить выезд"),
                () => ConfirmAwayTravelCancellation(organization.Id, fixture.Id));
            cancel.Name = "matchday-cancel-travel";
            SetAvailability(cancel, AwayTravelCancellationReason(cancellationQuote));
            if (!cancellationQuote.CanCancel)
                OverviewLabel(ticket, AwayTravelCancellationReason(cancellationQuote), 18, TerraceDesign.Focus);
        }
        if (withdrawn?.Cancellation is { } receipt)
            RoomLink(ticket, BiographyText("Open cancellation record", "Открыть запись об отмене"),
                () => OpenArchiveRecord(receipt.HistoryId)).Name = "matchday-cancellation-record";
        if (venue == MatchdayVenue.Home && quote.Count > 0)
        {
            var actions = new HFlowContainer();
            ticket.AddChild(actions);
            foreach (var preview in quote)
                AddMatchdayBookingButton(actions, fixture, preview, "matchday-book-on-ticket");
            foreach (var preview in quote.Where(item => item.UnavailableReason is not null))
                OverviewLabel(ticket, MatchdayBookingReason(preview.UnavailableReason, fixture, preview), 19, Burgundy);
        }
        if (!played && displayFixture && _world.MembershipCandidacies.Any(b => b.IsOpen &&
            b.OrganizationId == organization.Id && (b.Article?.Rule == PolicyPosition.For ||
                b.Article == null && PilotPyramid.IsEnrolled(_world))))
            OverviewLabel(ticket, Ui("matchday-trial-spot"), 19, TerracePlanView.Pencil);

        if (chant?.Outcome is { } performance)
            MatchRecordField(ticket, ChantUi("heading"), MatchChant(chant, performance));

        if (display?.Outcome?.RelationshipHistoryId is { } relation)
            OverviewLabel(ticket, HistoryText(relation), 21, TerracePlanView.Stock);

        var partner = exchange is not null ? ExchangeCounterpart(organization.Id, exchange)
            : display?.Partner is { } joint ? display.OrganizationId == organization.Id ? joint.OrganizationId : display.OrganizationId : null;
        if (partner is { } counterpart)
            RoomLink(ticket, Ui("matchday-partner-link", OrganizationName(counterpart)), () => OpenRelationshipsFor(counterpart))
                .Name = "matchday-open-partner";

        var legacy = RoomLink(ticket, Ui("matchday-bookings-link"), FocusLegacyMatchday);
        legacy.TooltipText = Ui("matchday-bookings-tip");
        SetTicketInk(ticket);
    }

    private string DisplayStatus(Organization organization, Fixture fixture, Choreography display)
    {
        if (display is null)
            return fixture.Result is not null ? Ui("matchday-no-preparation") : Ui("matchday-pending");
        if (display.Cancellation is { } stopped)
            return DisplayCalledOff(stopped) + BiographyText(". No refund.", ". Без возврата.");
        var joint = string.Empty;
        if (display.Partner is { } partner)
        {
            var name = OrganizationName(display.OrganizationId == organization.Id ? partner.OrganizationId : display.OrganizationId);
            joint = BiographyText($" Jointly with {name}.", $" Совместно с {name}.");
        }
        if (display.Outcome is { } outcome)
            return Ui("matchday-display-status", LayoutName(display.LayoutId, display.LayoutLabel), ResultLabel(outcome.Result), outcome.Participants, display.MinimumParticipants)
                + (outcome.Quality is { } quality ? Ui("matchday-display-result-quality", quality) : string.Empty) + joint;
        return Ui("matchday-display-on", LayoutName(display.LayoutId, display.LayoutLabel), MatchDate(display.ConfirmedOn), display.MinimumParticipants, joint);
    }

    /// <summary>Ink: paid or done. Outline: still open. Burgundy: cancelled, closed or fallen short. Quiet: nothing was arranged.</summary>
    private enum TicketTone { Committed, Open, Alert, Quiet }

    // Only the writing on the stock changes ink. Nested receipts and stamps keep their own contrast.
    private static void SetTicketInk(Container paper)
    {
        foreach (var child in paper.GetChildren())
        {
            if (child is PanelContainer or BaseButton) continue;
            if (child is Label label)
                label.AddThemeColorOverride("font_color", label.GetThemeColor("font_color") == TerraceDesign.Focus ? Burgundy : Ink);
            else if (child is ColorRect line) line.Color = new Color("85704f");
            else if (child is BoxContainer box) SetTicketInk(box);
        }
    }

    private void TicketChip(Container band, string text, TicketTone tone)
    {
        var edge = tone switch { TicketTone.Alert => Burgundy, TicketTone.Quiet => RuleInk, _ => Ink };
        var chip = new PanelContainer();
        using (var style = PaperStyle(tone == TicketTone.Committed ? Ink : Sheet, edge, 10, 3))
        {
            style.SetBorderWidthAll(2);
            chip.AddThemeStyleboxOverride("panel", style);
        }
        band.AddChild(chip);
        var ink = tone switch { TicketTone.Committed => Sheet, TicketTone.Alert => Burgundy, TicketTone.Quiet => MutedInk, _ => Ink };
        var label = BoldLabel(chip, text.ToUpper(UiCulture), 18, ink);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
    }

    private Button RosterSwitch(Container parent, string name, string title, bool paper)
    {
        var more = new Button { Name = name, Text = title, ToggleMode = true,
            SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseDefaultCursorShape = CursorShape.PointingHand,
            ThemeTypeVariation = paper ? TerraceDesign.PaperLink : TerraceDesign.DeskLink };
        parent.AddChild(more);
        more.Toggled += opened => more.Text = opened ? BiographyText("Show fewer", "Свернуть") : title;
        return more;
    }

    private void TicketRoster(VBoxContainer ticket, string title, List<CharacterId> people)
    {
        if (people.Count <= 4)
        {
            MatchRecordField(ticket, title, people.Count == 0 ? Ui("matchday-no-members") : Names(people));
            return;
        }
        var toggle = RosterSwitch(ticket, "ticket-roster", $"{title} ({people.Count})", true);
        var list = OverviewLabel(ticket, Names(people), 19, TerracePlanView.Stock);
        list.Visible = false;
        toggle.Toggled += open => list.Visible = open;
    }

    private static void MatchRecordField(VBoxContainer ticket, string field, string value)
    {
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 12);
        ticket.AddChild(line);
        var name = OverviewLabel(line, field, 17, TerracePlanView.Pencil);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var detail = OverviewLabel(line, value, 19, TerracePlanView.Stock);
        detail.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        detail.SizeFlagsStretchRatio = 2.4f;
    }

    private void TicketItem(VBoxContainer ticket, string title, string status, (string Text, Action Go) action)
    {
        EditorialLabel(ticket, title.ToUpper(UiCulture), 27, Ink);
        OverviewLabel(ticket, status, 20, Ink);
        if (action.Text is not null)
        {
            var compare = AddButton(ticket, action.Text + "  →", action.Go);
            compare.Name = "ticket-compare";
            compare.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            compare.AddThemeFontOverride("font", _displayFont);
            compare.AddThemeFontSizeOverride("font_size", 23);
            compare.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        Rule(ticket, TerracePlanView.Dim, 1);
    }

    private string ParticipantLine(Choreography display, ChoreographyOutcome outcome)
    {
        if (outcome.Participants == 0) return Ui("matchday-no-participants");
        var line = outcome.OrganizerParticipants.Count > 0 ? Ui("matchday-participants", Names(outcome.OrganizerParticipants)) : string.Empty;
        if (outcome.PartnerParticipants.Count > 0 && display.Partner is { } partner)
            line += BiographyText($" From {OrganizationName(partner.OrganizationId)}: {Names(outcome.PartnerParticipants)}.",
                $" От {OrganizationName(partner.OrganizationId)} — {Names(outcome.PartnerParticipants)}.");
        var empty = display.MinimumParticipants - outcome.Participants;
        if (empty > 0) line += BiographyText($" Short by {empty} {(empty==1 ? "holder" : "holders")}.",
            $" Для полного рисунка не хватило {empty} чел.");
        return line.Trim();
    }

    private string Names(IEnumerable<CharacterId> ids)
    {
        var names = ids.Select(CharacterName).ToList();
        return names.Count == 0 ? Ui("matchday-nobody") : string.Join(", ", names);
    }

    // The kit ticket has a printed tear line. Keep it around the writing area, clear of the actual cash figures.
    private static VBoxContainer TicketWritingField(Container parent, string name)
    {
        var paper = new PanelContainer { Name = name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var stock = new StyleBoxFlat { BgColor = new Color("dfd2b9"),
            ContentMarginLeft = 5, ContentMarginRight = 5, ContentMarginTop = 3, ContentMarginBottom = 3 };
        TerracePresentation.UseStyle(paper, "panel", stock);
        parent.AddChild(paper);
        var writing = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        paper.AddChild(writing);
        return writing;
    }

    /// <summary>Opens the Matchday plan on a fixture; with <paramref name="legacy"/> it moves on to the booking controls below.</summary>
    private void ShowTravelTerms(VBoxContainer ticket, Organization group, Fixture game, MatchdayPlan paid,
        AwayTravelCancellationPreview quote)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var refund=Money(quote.Refund);
        var empty=_simulator.ProjectedMatchdayMembers(group.Id,game.Id).Count==0;
        var date=quote.HalfRefundUntil is { } end ? MatchDate(end) : "";
        var text=T($"Half refund through {date} · Refund today {refund}",
            $"Половина суммы до {date} включительно · Возврат сегодня {refund}");
        if (empty)
        {
            var cost=Money(paid.Cost);
            text=T($"No travellers forecast. Paid {cost}. ",$"По прогнозу никто не едет. Оплачено {cost}. ")+
                (quote.Refund==0 ? T("No refund left.","Срок возврата истёк.") :
                    T($"Cancel by {date} for {refund}. After that, no refund.",
                      $"При отмене по {date} включительно вернётся {refund}. Позже возврата нет."))+
                T(" No rebooking."," Повторной брони нет.");
        }
        var terms=OverviewLabel(ticket,text,18,empty ? Burgundy : TerraceDesign.Text);
        terms.Name="matchday-refund-today";
        if (!empty) return;
        terms.FocusMode=Control.FocusModeEnum.All;
        if (_simulator.PaidAccessChanges(group.Id).Any(c=>c.Match.Id==game.Id && c.Missing>0))
        {
            var label=T("Review Fan ID rules","Условия допуска по Fan ID");
            if (_simulator.RequestCredentialsUnavailableReason(group.Id)==null)
            {
                var total=Money(_simulator.PendingCredentials(group.Id).Count*ClubTransition.CredentialPrice);
                label+=T($" · registration {total}",$" · оформление {total}");
            }
            var rules=RoomLink(ticket,label,()=>
            {
                ShowWorkspace(Workspace.World);
                OpenWorldPage(2);
            });
            rules.Name="matchday-review-access";
            rules.AutowrapMode=TextServer.AutowrapMode.WordSmart;
            rules.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        }
    }

    private async void FocusTravelTerms(FixtureId game)
    {
        // Wait for the match sheet's opening focus and the wrapped ticket layout.
        for(int i=0;i<3;i++)
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(this) || !IsInsideTree() || _planFixtureId!=game) return;
        }
        if (_matchdayGround.FindChild("matchday-refund-today",true,false) is Control line &&
            line.IsVisibleInTree() && line.FocusMode==Control.FocusModeEnum.All)
        {
            line.GrabFocus();
            // Two successive EnsureControlVisible calls can enqueue two scrolls
            // against the same old offset. Move once for the whole decision.
            var bounds=_campaignScroll.GetGlobalRect();
            var block=line.GetGlobalRect();
            if (_matchdayGround.FindChild("matchday-cancel-travel",true,false) is Control last && last.IsVisibleInTree())
                block=block.Merge(last.GetGlobalRect());
            var inset=Math.Min(bounds.Size.Y*0.52f,Math.Max(0,bounds.Size.Y-block.Size.Y-16f));
            _campaignScroll.ScrollVertical+=(int)Math.Floor(block.Position.Y-bounds.Position.Y-inset);
        }
    }

    private void OpenMatchday(FixtureId? fixtureId, bool legacy = false)
    {
        _planFixtureId = fixtureId;
        ShowMatchdayError(string.Empty);
        ShowChoreographyError(string.Empty);
        RefreshMatchdays();
        RefreshMatchdayGround();
        ShowWorkspace(Workspace.Matchday);
        if (legacy) FocusLegacyMatchday();
        else LeaveLegacyMatchday();
    }

    private string SetbackLine(DisplayShortfall issue)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        int shortBy=issue.Required-issue.Present;
        return issue.Reason switch
        {
            DisplaySetback.Cancelled=>T("A change of date requires a separate order.",
                "На другую дату нужен отдельный заказ."),
            DisplaySetback.NoHolders=>T($"No holders at deployment. Needed {issue.Required}.",
                $"Никто не вышел с материалами. Требовалось {issue.Required} чел."),
            DisplaySetback.SecondEnd=>T($"Second sector · {issue.Present}/{issue.Required} holders. Only fully staffed copies went up.",
                $"Второй сектор · держателей {issue.Present}/{issue.Required}. Подняли только укомплектованные копии."),
            DisplaySetback.Programme=>T("Permission for the programme was withdrawn. The basic display went ahead.",
                "Разрешение на программу отозвали. Основной рисунок показали."),
            _=>T($"Short by {shortBy} {(shortBy==1 ? "holder" : "holders")}. The unstaffed part stayed down.",
                $"Не хватило {shortBy} чел. Часть рисунка осталась внизу.")
        };
    }

    private string RevisionLine(Choreography next)
    {
        var old=_world.Choreographies.Single(c=>c.Id==next.FollowUp.Original);
        var from=OverviewDate(_world.Fixtures.Single(f=>f.Id==old.FixtureId).Date);
        var to=OverviewDate(_world.Fixtures.Single(f=>f.Id==next.FixtureId).Date);
        return $"{from} → {to}   ·   "+LayoutName(next.LayoutId,next.LayoutLabel)+"   ·   "+
            BiographyText($"paid {Money(next.Cost)} · expected {next.FollowUp.Forecast}, needed {next.MinimumParticipants}",
                $"оплачено {Money(next.Cost)} · ждали {next.FollowUp.Forecast} чел., нужно {next.MinimumParticipants}")+
            (next.Cancellation!=null ? " · "+DisplayCalledOff(next.Cancellation) : next.Outcome is { } result ?
                " · "+ResultLabel(result.Result) : "");
    }

    private void FollowUpTicket(VBoxContainer ticket,Organization group,Choreography order)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if(order.FollowUp!=null && order.OrganizationId==group.Id)
            SeasonLink(ticket,T("Earlier show","Предыдущий показ"),"stand-previous",()=>
                OpenMatchday(_world.Choreographies.Single(c=>c.Id==order.FollowUp.Original).FixtureId));
        if(_simulator.RevisitDisplay(group.Id,order.FixtureId) is not { } review) return;
        var message=SetbackLine(review.Problem);
        var game=_world.Fixtures.Single(f=>f.Id==order.FixtureId);
        if(order.Edition is {Result:EditionResult.PermissionWithdrawn} suspended)
        {
            var reason=_world.ProgrammePolicy(group,game,suspended.Programme) switch
            {
                StandPermission.Boycott=>T("The group voted to stay away.","Группа поддержала бойкот."),
                StandPermission.Venue=>T("The ground barred this programme.","На стадионе запретили эту программу."),
                StandPermission.Competition=>T("Competition rules barred the programme.","Программа запрещена правилами турнира."),
                StandPermission.Club when _world.StadiumIdentificationOn(game)!=null=>
                    T("The club suspended the panorama under Fan ID rules.","После введения Fan ID клуб снял панораму."),
                _=>T("The club withdrew its permission.","Клуб отозвал разрешение.")
            };
            message=review.Problem.Reason==DisplaySetback.Programme ?
                reason+T(" The base display went ahead."," Основной рисунок показали.") : message+" "+reason;
        }
        else if(review.Problem.Reason==DisplaySetback.NoHolders && _world.StadiumIdentificationOn(game)!=null)
            message+=T(" A Fan ID was required on matchday."," В день матча требовался Fan ID.");
        var line=OverviewLabel(ticket,message,18,TerraceDesign.Focus);
        line.Name="stand-shortfall";
        line.SetMeta("issue",review.Problem.Reason.ToString());
        line.SetMeta("required",review.Problem.Required);
        line.SetMeta("present",review.Problem.Present);
        if(review.Paid is { } paid)
        {
            OverviewLabel(ticket,RevisionLine(paid),18,TerraceDesign.Text).Name="stand-next-receipt";
            SeasonLink(ticket,T("Open new match","К следующему показу"),"stand-next-match",()=>OpenMatchday(paid.FixtureId));
            SeasonLink(ticket,T("Open order in archive","Заказ в архиве"),"stand-next-note",
                ()=>OpenArchiveRecord(paid.FollowUp.Evidence(paid).Id));
        }
        else if(review.Proposal is { } quote)
        {
            var when=OverviewDate(quote.Day);
            var what=LayoutName(quote.Layout,quote.Label);
            var price=Money(quote.Price);
            var proposal=OverviewLabel(ticket,$"{when}   ·   {what}   /   "+
                T($"Available {quote.Hands} · need {quote.Need} · cost {price}. Base display only.",
                    $"Доступны {quote.Hands} чел. · нужно {quote.Need} · цена {price}. Без доп. программы."),18,TerraceDesign.Text);
            proposal.Name="stand-next-quote";
            proposal.SetMeta("fixture_id",quote.Match.Value.ToString("N"));
            proposal.SetMeta("layout",quote.Layout);
            SeasonLink(ticket,T("Review at HQ","Сравнить в штабе"),"stand-next-offer",()=>OpenRoomFor(quote.Match,quote));
        }
        else
        {
            var reason=review.Block switch
            {
                DisplayObstacle.NoDate=>T("No later home date open. Check the next fixture list.","Нет свободной домашней даты. Дождитесь расписания."),
                DisplayObstacle.NoCrew=>T("Too few holders. Check the roster and admission rules.","Мало держателей. Проверьте состав и допуск."),
                DisplayObstacle.Funds=>T("No affordable option. Review the budget.","Касса не покрывает новый заказ."),
                _=>T("Check deadlines and approval for the next order.","Проверьте сроки и допуск нового заказа.")
            };
            OverviewLabel(ticket,reason,18,TerraceDesign.Text).Name="stand-next-block";
            if(review.ReviewAt is { } date)
                SeasonLink(ticket,T("Check next home match","К домашнему матчу"),"stand-next-check",()=>OpenMatchday(date));
        }
    }

    private StandAlternative _fromShow;
    private void OpenRoomFor(FixtureId fixtureId,StandAlternative fromShow=null)
    {
        _rentPriority = null;
        _roomFixtureId = fixtureId;
        _fromShow = fromShow;
        _roomChoice = fromShow?.Layout;
        BuildGroupRoom();
        ShowWorkspace(Workspace.Overview);
        if (_roomFocusRoot == null) FocusFirstIn(_overview);
        else
        {
            var journal = _roomFocusRoot;
            Callable.From(() =>
            {
                if (!IsInstanceValid(journal) || !journal.IsVisibleInTree()) return;
                FocusRoomAgenda();
                AlignJournal(journal);
            }).CallDeferred();
        }
    }

    private void FocusLegacyMatchday() => FocusBookingTerms(null);

    private async void FocusBookingTerms(string optionId)
    {
        var fixture = _planFixtureId;
        if (optionId != null)
        {
            _reviewedStandFixture = null;
            SetRevisionReview(false);
        }
        _legacyMatchday.Visible = true;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInsideTree() || !_legacyMatchday.IsVisibleInTree()) return;
        _campaignScroll.ScrollVertical += (int)Math.Ceiling(_legacyMatchday.GlobalPosition.Y - _campaignScroll.GlobalPosition.Y);
        if (optionId != null && fixture == _planFixtureId &&
            _matchdayButtons.FindChild("matchday-book-in-details-" + optionId, false, false) is Button { Disabled: false } fare &&
            fare.IsVisibleInTree())
        {
            fare.GrabFocus();
            _campaignScroll.EnsureControlVisible(fare);
        }
        else if (_reviewedStandFixture.HasValue && _reviewedStandFixture == _planFixtureId && _choreoCommit.IsVisibleInTree())
        {
            var review = _choreoCommit.Disabled ? (Control)_choreoLayoutSelector : _choreoCommit;
            review.GrabFocus();
            _campaignScroll.EnsureControlVisible(review);
        }
        else if (_matchdayPicker.Visible) _matchdayPicker.GrabFocus();
    }

    private void LeaveLegacyMatchday()
    {
        _reviewedStandFixture = null;
        SetRevisionReview(false);
        _legacyMatchday.Visible = false;
        _campaignScroll.ScrollVertical = 0;
        Callable.From(() =>
        {
            if (!_matchdayGround.IsVisibleInTree() || _legacyMatchday.Visible) return;
            _campaignScroll.ScrollVertical = 0;
            if (FirstPressed(_matchdayGround) is { } target) target.GrabFocus();
        }).CallDeferred();
    }

    private static void FocusPressedIn(Control root) => Callable.From(() =>
    {
        if (IsInstanceValid(root) && root.IsVisibleInTree() && FirstPressed(root) is { } target && target.IsVisibleInTree())
            target.GrabFocus();
    }).CallDeferred();

    private static Control FirstPressed(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is BaseButton { ToggleMode: true, ButtonPressed: true } button) return button;
            if (FirstPressed(child) is { } found) return found;
        }
        return null;
    }


    private static StyleBoxFlat TicketStyle()
    {
        var style = PaperStyle(Sheet, Ink, 30, 24);
        style.SetBorderWidthAll(1);
        style.BorderWidthLeft = 4;
        return style;
    }
}
