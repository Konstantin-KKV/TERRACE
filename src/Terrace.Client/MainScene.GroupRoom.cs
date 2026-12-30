using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// The Group Room (Overview workspace): the minutes of the group beside the place the agenda item is about. The open item's
/// options are compared in aligned rows and committed here with an ordinary confirm button that names the quoted price. Every
/// number comes from the campaign or from <see cref="CampaignSimulator"/> previews; nothing is stored in the scene.
/// </summary>
public partial class MainScene
{
    private static readonly Color StampViolet = new("5a3f99");

    /// <summary>One row of the comparison. <see cref="Reason"/> is the simulation's own reason when it cannot be confirmed now.</summary>
    private sealed record RoomOption(
        string Key, string Label, string Need, decimal Price, decimal After, string FollowUp, bool AtRisk, string Reason,
        TerracePlanView.Sketch Sketch, DateOnly Cutoff, string ConfirmText, Action Confirm);

    private readonly List<(RoomOption Option, Button Choice, PanelContainer Row)> _roomRows = new();
    private string _roomChoice;
    private bool _roomJointOptions;
    private FixtureId? _roomFixtureId;
    private DateOnly? _lastAdvanceFrom;
    private TerracePlanView _roomPlan;
    private Label _roomPlanCaption;
    private VBoxContainer _roomDecision;
    private int _roomTitleSize = 38;
    private Font _boldFont;

    private Font BoldFont => _boldFont ??= new FontVariation
    {
        BaseFont = GD.Load<Font>("res://fonts/IBMPlexSans.ttf"),
        VariationEmbolden = 0.75f
    };

    private void BuildGroupRoom()
    {
        ClearChildren(_overview);
        _roomRows.Clear();
        _roomPlan = null;
        _roomPlanCaption = null;
        _roomDecision = null;
        _roomFocusRoot = null;
        _roomTitleSize = 38;
        var organization = GetSelectedOrganization();
        if (_world.Opening?.Group == organization.Id && _world.Career?.IsPersonalMode != true &&
            _simulator.StoryProject() is {} arc)
            SeasonDesk(Panel(RoomBand(),PaperStyle(TerraceDesign.Panel,TerraceDesign.Rule,10,6),1f),arc);
        var upcoming = _simulator.UpcomingMatchdays(organization.Id);
        var item = OpenAgendaItem(organization, upcoming);
        if (item is null) _roomFixtureId = null;

        var options = item is { } open ? RoomOptions(organization, open.Fixture, open.Display, upcoming) : new List<RoomOption>();
        if (options.All(option => option.Key != _roomChoice)) _roomChoice = null;
        if (_fromShow is { } previous && (_roomChoice!=previous.Layout || item?.Fixture.Id!=previous.Match ||
            organization.Id!=previous.Owner || _simulator.RevisitDisplay(organization.Id,previous.Source)?.Proposal!=previous))
        {
            _fromShow=null;
            _roomChoice=null;
        }

        // Same save, same previews, same commands: the launch argument only chooses the composition.
        var rented = HasRentedRoom(organization);
        switch (RoomComposition)
        {
            case HqComposition.People:
                BuildPeopleRoom(organization, item, options, upcoming, rented);
                break;
            case HqComposition.Space:
                BuildSpatialRoom(organization, item, options, upcoming, rented);
                break;
            case HqComposition.Editorial:
                BuildEditorialRoom(organization, item, options, upcoming, rented);
                break;
            default:
                BuildEnvironmentRoom(organization, item, options, upcoming, rented);
                break;
        }
        UpdateRoomSelection();
    }

    /// <summary>
    /// The earliest fixture with an open fixture decision: a home display not yet confirmed, or away travel not yet booked. The
    /// player can bring a later fixture forward from the Matchday screen.
    /// </summary>
    private (Fixture Fixture, bool Display)? OpenAgendaItem(Organization organization, IReadOnlyList<Fixture> upcoming)
    {
        var ordered = _roomFixtureId is { } wanted
            ? upcoming.Where(fixture => fixture.Id == wanted).Concat(upcoming.Where(fixture => fixture.Id != wanted))
            : upcoming;
        foreach (var fixture in ordered)
        {
            if (IsOpenDisplay(organization, fixture)) return (fixture, true);
            if (IsOpenTravel(organization, fixture)) return (fixture, false);
        }
        return null;
    }

    private bool IsOpenDisplay(Organization organization, Fixture fixture) =>
        fixture.Kind != FootballFixtureKind.NationalFriendly
        && _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Home
        && _simulator.ChoreographyFor(organization.Id, fixture.Id) is null
        && _simulator.PreviewChoreographyOptions(organization.Id, fixture.Id).Any(preview => preview.PartnerId is null);

    private bool IsOpenTravel(Organization organization, Fixture fixture) =>
        _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Away
        && _simulator.MatchdayPlanFor(organization.Id, fixture.Id) is null
        && _simulator.CancelledMatchdayPlanFor(organization.Id, fixture.Id) is null
        && _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id)
            .Any(option => fixture.Date.DayNumber - _world.CurrentDate.DayNumber >= option.BookingDays);

    private List<RoomOption> RoomOptions(Organization organization, Fixture fixture, bool display, IReadOnlyList<Fixture> upcoming)
    {
        var rows = new List<RoomOption>();
        if (display)
        {
            var nextAway = upcoming.FirstOrDefault(item => item.Date > fixture.Date
                && _simulator.MatchdayVenueFor(organization.Id, item.Id) == MatchdayVenue.Away);
            var displays = _simulator.PreviewChoreographyOptions(organization.Id, fixture.Id)
                .Where(preview => preview.PartnerId is null || _roomJointOptions)
                .OrderBy(preview => preview.PartnerId is not null).ToList();
            for (var index = 0; index < displays.Count; index++)
            {
                var preview = displays[index];
                var layout = preview.Layout;
                var outcome = RoomText(preview.ProjectedResult == ChoreographyResult.Complete ? "outcome.complete"
                    : preview.ProjectedResult == ChoreographyResult.Partial ? "outcome.partial" : "outcome.none");
                var displayName = LayoutName(layout.Id, layout.Label);
                var partnerName = preview.PartnerId is { } partner ? OrganizationName(partner) : null;
                var label = partnerName is null ? displayName : RoomText("option.with_partner", displayName, partnerName);
                var need = RoomText("option.need_display", layout.MinimumParticipants, preview.ProjectedParticipants, outcome)
                    + (partnerName is null ? string.Empty
                        : RoomText("option.need_partner", preview.OrganizerParticipants, preview.PartnerParticipants, Money(preview.PartnerCost)))
                    + (preview.ProjectedQuality is { } quality ? RoomText("option.quality", quality) : string.Empty);
                var (followUp, atRisk) = TravelConsequence(organization, nextAway, preview.BalanceAfter);
                var layoutId = layout.Id;
                var fixtureId = fixture.Id;
                var key = preview.PartnerId is { } partnerId ? $"{layoutId}/{partnerId.Value}" : layoutId;
                var confirm = partnerName is null ? RoomText("confirm.display", Money(preview.OrganizerCost), displayName)
                    : RoomText("confirm.propose", displayName, partnerName);
                Action choose = preview.PartnerId is { } target
                    ? () => ProposeRoomDisplay(fixtureId, layoutId, target)
                    : () => ConfirmRoomDisplay(fixtureId, layoutId, displayName);
                rows.Add(new RoomOption(key, label, need, preview.OrganizerCost, preview.BalanceAfter, followUp, atRisk,
                    MatchdayBookingReason(preview.UnavailableReason), new TerracePlanView.Sketch(layout.Pattern, layout.MinimumParticipants, preview.ProjectedParticipants,
                        TerracePlanView.Mark.Projected, preview.ProjectedResult == ChoreographyResult.Complete), fixture.Date.AddDays(-Math.Max(1, layout.Design?.PreparationDays ?? 1)), confirm, choose));
            }
            return rows;
        }

        var previews = _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id);
        for (var index = 0; index < previews.Count; index++)
        {
            var preview = previews[index];
            var option = preview.Option;
            var seats = option.Capacity is { } capacity ? RoomText("seats.count", capacity) : RoomText("seats.unlimited");
            var need = RoomText("option.need_travel", seats, preview.ProjectedAttendance, preview.EligibleRoster);
            if (IsCrossBorder(option.Id)) need += $" {ExchangeUi("ticket-deadline", MatchDate(fixture.Date.AddDays(-preview.BookingDays)))}";
            var optionId = option.Id;
            var travelName = OptionLabel(option.Id);
            var fixtureId = fixture.Id;
            rows.Add(new RoomOption(optionId, travelName, need, option.Cost, preview.BalanceAfter, string.Empty, false,
                preview.UnavailableReason is {} reason && !IsShortfallOnly(reason,option.Cost,organization.Cash)
                    ? MatchdayBookingReason(reason,fixture,preview) : preview.UnavailableReason,
                new TerracePlanView.Sketch(Array.Empty<string>(), option.Capacity ?? preview.EligibleRoster, preview.ProjectedAttendance,
                    TerracePlanView.Mark.Projected, true), fixture.Date.AddDays(-Math.Max(1, preview.BookingDays)),
                RoomText("confirm.travel", Money(option.Cost), travelName),
                () => ConfirmRoomTravel(fixtureId, optionId, travelName)));
        }
        return rows;
    }

    /// <summary>What a display price leaves for the next away trip, from today's quote for the rail booking of that fixture.</summary>
    private (string Text, bool AtRisk) TravelConsequence(Organization organization, Fixture nextAway, decimal after)
    {
        if (nextAway is null) return (string.Empty, false);
        var date = OverviewDate(nextAway.Date);
        if (_simulator.MatchdayPlanFor(organization.Id, nextAway.Id) is { } booked)
            return (RoomText("followup.paid", date, Money(booked.Cost)), false);
        if (_simulator.CancelledMatchdayPlanFor(organization.Id, nextAway.Id)?.Cancellation is { } cancellation)
            return (CancelledTravelText(cancellation), false);
        var travel = _simulator.PreviewMatchdayOptions(organization.Id, nextAway.Id);
        var usable = travel.Where(item => item.UnavailableReason is null || IsShortfallOnly(item.UnavailableReason, item.Option.Cost, organization.Cash)).ToList();
        var rail = usable.FirstOrDefault(item => item.Option.Id is MatchdayPlanCatalog.AwayRail or RailPair.Id or MatchdayPlanCatalog.InternationalRail)
            ?? usable.OrderBy(item => item.Option.Cost).FirstOrDefault();
        if (rail is null) return (string.Empty, false);
        var fare = rail.Option.Cost;
        var balance = after - fare;
        return balance >= 0
            ? (RoomText("followup.left", OptionLabel(rail.Option.Id), date, Money(balance)), false)
            : (RoomText("followup.short", OptionLabel(rail.Option.Id), date, Money(-balance)), true);
    }

    /// <summary>When more than one fixture decision is open, the rail picks which one the room is about.</summary>
    private void BuildRoomRail(VBoxContainer place, Organization organization, (Fixture Fixture, bool Display)? item, IReadOnlyList<Fixture> upcoming)
    {
        var open = upcoming.Where(fixture => IsOpenDisplay(organization, fixture) || IsOpenTravel(organization, fixture)).ToList();
        if (open.Count <= 1) return;
        BuildFixtureRail(place, organization, item?.Fixture.Id, fixture =>
        {
            _rentPriority = null;
            _roomFixtureId = fixture;
            _roomChoice = null;
            BuildGroupRoom();
            FocusPressedIn(_overview);
        }, open, compact: true);
    }

    private void BuildRoomPlace(VBoxContainer place, Organization organization, (Fixture Fixture, bool Display)? item,
        IReadOnlyList<RoomOption> options, IReadOnlyList<Fixture> upcoming, bool withRail = true)
    {
        if (withRail) BuildRoomRail(place, organization, item, upcoming);

        if (item is { Display: false } travel)
        {
            var fixture = travel.Fixture;
            MemberPrint(place, "hq-journey-stub", TerraceKitArt.Photo("world_station_platform"),
                MatchDate(fixture.Date), RoomText("place.away_title", ClubTableName(fixture.HomeClubId)), 148);
            SpreadLabel(place, RoomText("place.away_cash", OverviewDate(fixture.Date), Money(organization.Cash)), 21, TerracePlanView.Pencil);
            foreach (var option in options)
            {
                SpreadLabel(place, RoomText("place.option_price", option.Label, Money(option.Price)), 22, TerracePlanView.Stock, bold: true);
                var line = new FareLineView();
                line.Show(organization.Cash, option.Price);
                place.AddChild(line);
                // The shortfall itself is stated once, in the option row of the minutes.
                if (option.After >= 0) SpreadLabel(place, RoomText("place.covered", Money(option.After)), 19, TerracePlanView.Stock);
            }
            return;
        }

        var ground = item is { } shown ? GroundName(shown.Fixture) : upcoming.Select(GroundName).FirstOrDefault();
        var venue = item is { } pending ? _world.GroundIdOf(pending.Fixture) : _world.Clubs[organization.ClubId].HomeVenueId;
        var print = StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(venue?.Value));
        MemberPrint(place, "hq-stand-proof", print ?? TerraceKitArt.Photo("world_ground_gate"),
            ClubTableName(organization.ClubId), ground ?? RoomText("place.home_ground"), 154);
        _roomPlanCaption = SpreadLabel(place, string.Empty, 22, TerracePlanView.Stock, bold: true);
        _roomPlan = new TerracePlanView { CompactPattern = true, UnfilledLabel = Ui("ground-missing"), CustomMinimumSize = new Vector2(0, 193) };
        place.AddChild(_roomPlan);
        if (item is { Display: true } display)
        {
            var people = _simulator.ProjectedMatchdayMembers(organization.Id, display.Fixture.Id);
            if (people.Count != 0)
                SpreadLabel(place, RoomText("place.group_today", Names(people.Take(5)))
                    + (people.Count > 5 ? RoomText("place.more_people", people.Count - 5) : string.Empty), 21, TerracePlanView.Stock);
        }

        if (item is null)
        {
            // No open fixture decision: show what is already committed for the next home display, if anything.
            var next = upcoming.FirstOrDefault(fixture => _simulator.ChoreographyFor(organization.Id, fixture.Id) is { Cancellation: null });
            if (next is not null && _simulator.ChoreographyFor(organization.Id, next.Id) is { } committed)
            {
                var projected = ProjectedHolders(organization, next, committed);
                _roomPlan.Show(new TerracePlanView.Sketch(committed.Pattern, committed.MinimumParticipants, projected ?? 0,
                    TerracePlanView.Mark.Committed, projected >= committed.MinimumParticipants));
                _roomPlanCaption.Text = RoomText("place.committed", LayoutName(committed.LayoutId, committed.LayoutLabel), OverviewDate(next.Date));
            }
            else
            {
                _roomPlan.Visible = false;
                _roomPlanCaption.Text = RoomText("place.nothing_planned");
            }
        }
    }

    private string MeetingPlaceText(string seat)
    {
        if (seat == ReadingRoom.Site) return BiographyText(ReadingRoom.Site,"North Bank · читальный зал");
        const string informal = "an informal meeting place in ";
        const string rented = "a rented supporters' room in ";
        if (!_russian || string.IsNullOrEmpty(seat)) return seat;
        if (seat.StartsWith(informal, StringComparison.OrdinalIgnoreCase))
            return $"Место встреч · {AtlasCityLabel(seat[informal.Length..])}";
        if (seat.StartsWith(rented, StringComparison.OrdinalIgnoreCase))
            return $"Арендованная комната · {AtlasCityLabel(seat[rented.Length..])}";
        return seat switch
        {
            Terrace.Core.CivicPlace.Tap => "Норт-Бэнк · Паб «Турникет»",
            Terrace.Core.CivicPlace.Shop => "Red Stars · Клубный магазин",
            Terrace.Core.CivicPlace.Successor => "Red Stars · Прилавок Standbridge",
            Terrace.Core.CivicPlace.Plaza => "Норт-Бэнк · Привокзальная площадь",
            Terrace.Simulation.CommunityEventCatalog.SchoolCourt => "Школьное поле для мини-футбола",
            "the supporters' room under the north stand" => "Комната болельщиков под северной трибуной",
            "a back room of the station cafe" => "Подсобка привокзального кафе",
            _ => Terrace.Application.RegionalPrinciples.MeetingPlace(seat,true)
        };
    }

    private void BuildHeadquartersDesk(VBoxContainer place, Organization organization, bool leadingRule = true)
    {
        if (leadingRule) Rule(place, TerracePresentation.Rule, 1);
        var seat = MeetingPlaceText(organization.Seat);
        if (_russian && _world.HeadquartersTenancyOn(organization.Id, _world.CurrentDate) is not null)
            seat = $"Комната болельщиков · {AtlasCityLabel(_world.Clubs[organization.ClubId].City)}";
        if (!string.IsNullOrWhiteSpace(seat))
            SpreadLabel(place, seat, 19, TerracePresentation.QuietText);

        var actions = new HFlowContainer { Theme = _campaignFrame };
        actions.AddThemeConstantOverride("h_separation", 8);
        actions.AddThemeConstantOverride("v_separation", 6);
        place.AddChild(actions);

        if (_simulator.IsPlayerControlled(organization.Id) && _world.FoodCalls.FindLast(c=>c.Owner==organization.Id) is {} drive &&
            _world.CurrentDate.DayNumber-drive.Drive.DayNumber<=7)
            AddButton(actions,BiographyText("Food drive · ","Сбор продуктов · ")+MatchDate(drive.Drive),() =>
            {
                ShowWorkspace(Workspace.Culture);
                ReadPaper(_workshopBook,"programme");
                _driveRecord=drive.Record;
                SetDraftField(_communityKind,CommunityEventKind.Charity.ToString());
                ShowCommunityPreview();
                if (_foodCallDesk.FindChild("drive-report",true,false) is Button report) FocusIntakeTarget(report);
            }).Name="hq-food-call";
        if (organization.LeaderId is { } leader && organization.Members.ContainsKey(leader))
        {
            var steward = AddButton(actions, RoomText("desk.steward", CharacterName(leader)), () => OpenStewardProfile(leader));
            steward.Name = "hq-open-steward";
            steward.Icon = SupporterMark(leader);
            steward.AddThemeConstantOverride("icon_max_width", 35);
        }

        var pending = _simulator.PendingPlayerEvents();
        if (pending.Count > 0)
        {
            var next = pending[0];
            SpreadLabel(place, pending.Count == 1 ? EventTitle(next)
                : RoomText("later.events_more", EventTitle(next), pending.Count - 1), 21, TerracePresentation.Text);
            AddButton(actions, RoomText("later.open_group"), () =>
            {
                _selectedPendingEventId = next.Id;
                RefreshPendingEvents();
                ShowWorkspace(Workspace.Group);
                OpenAssemblyAdministration();
                _pendingEventList.GrabFocus();
            }).Name = "hq-open-council";
        }
        else if (_simulator.OpenDispute(organization.Id) is { } dispute)
        {
            SpreadLabel(place, PolicyTitle(dispute.PolicyId, dispute.Title), 21, TerracePresentation.Text);
            AddButton(actions, RoomText("later.open_group"), () => ShowWorkspace(Workspace.Group)).Name = "hq-open-council";
        }
    }

    private void OpenStewardProfile(CharacterId leader) => OpenMemberProfile(leader);

    /// <summary>Opens the Assembly roster on one member's profile, with keyboard focus on the roster.</summary>
    private void OpenMemberProfile(CharacterId member)
    {
        ShowWorkspace(Workspace.Group);
        OpenAssemblyAdministration();
        ResetMemberFilters();
        RefreshMembers();
        for (var index = 0; index < _memberList.ItemCount; index++)
        {
            if (_memberList.GetItemMetadata(index).AsString() != member.Value.ToString()) continue;
            _memberList.Select(index);
            OnMemberSelected(index);
            _memberList.GrabFocus();
            break;
        }
    }

    /// <summary>Head: the group and the money it holds as the largest figure, kept to one band so the question sits high.</summary>
    private void BuildMinutesHead(VBoxContainer minutes, Organization organization)
    {
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 16);
        minutes.AddChild(head);
        var title = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        title.AddThemeConstantOverride("separation", 0);
        head.AddChild(title);
        EditorialLabel(title, OrganizationName(organization.Id), 30, Ink);
        OverviewLabel(title, RoomText("minutes.supporters", ClubTableName(organization.ClubId)), 18, MutedInk);
        var money = new VBoxContainer();
        money.AddThemeConstantOverride("separation", 0);
        head.AddChild(money);
        var cash = EditorialLabel(money, Money(organization.Cash), 42, Ink);
        cash.AutowrapMode = TextServer.AutowrapMode.Off;
        cash.HorizontalAlignment = HorizontalAlignment.Right;
        var unit = OverviewLabel(money, RoomText("minutes.cash_unit"), 17, MutedInk);
        unit.AutowrapMode = TextServer.AutowrapMode.Off;
        unit.HorizontalAlignment = HorizontalAlignment.Right;
        Rule(minutes, Ink, 2);
    }

    /// <summary>The open item and its options, or the statement that nothing is open.</summary>
    private string UnionReport(AssociationUnion entry)
    {
        var t=entry.Terms;
        string T(string en,string ru)=>BiographyText(en,ru);
        var roll=OrganizationName(t.From)+" → "+OrganizationName(t.Host)+"\n"+
            T("Chair · ","Ведёт собрание · ")+CharacterName(t.Chair)+" · "+
            T($"For {t.Support()} · needed {t.Required}",$"За {t.Support()} · нужно {t.Required}");
        if(!t.Accepted()) return roll+"\n"+T("Declined. The original assembly can still reconvene.",
            "Отказ. Можно заново созвать свою группу.");
        return roll+"\n"+string.Join(", ",t.Volunteers.Select(CharacterName))+"\n"+
            T($"Transferred {Money(t.Treasury)} · copies in the old archive {t.Copies}",
              $"Переведено {Money(t.Treasury)} · осталось в архиве {t.Copies} шт.");
    }

    private void UnionDesk(VBoxContainer minutes,Organization group)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var earlier=_world.Unions.FindLast(u=>u.Terms.From==group.Id &&
            (u.Terms.Accepted() || u.Terms.Closure==_world.LatestLifecycleRecord(group.Id)?.Id));
        if(earlier!=null)
        {
            OverviewLabel(minutes,UnionReport(earlier),18,Ink).Name="union-report";
            RoomLink(minutes,T("Joint minutes","Общий протокол"),()=>OpenArchiveRecord(earlier.Paper().Id))
                .Name="union-minutes";
            if(earlier.Terms.Accepted())
                RoomLink(minutes,T("Go to ","Перейти в ")+OrganizationName(earlier.Terms.Host),()=>
                {
                    for(int i=0;i<_organizationSelector.ItemCount;i++)
                        if(Guid.TryParse(_organizationSelector.GetItemMetadata(i).AsString(),out var key) &&
                            key==earlier.Terms.Host.Value)
                        {
                            _organizationSelector.Select(i);
                            OnOrganizationSelected(i);
                            break;
                        }
                }).Name="union-host";
            return;
        }
        int number=0;
        foreach(var offer in _simulator.UnionOffers(group.Id))
        {
            var id=number++;
            var panel=ColumnBody(minutes);
            VBoxContainer terms=null;
            var review=RoomLink(panel,T("Discuss a union · ","Обсудить объединение · ")+OrganizationName(offer.Host),
                ()=>terms.Visible=!terms.Visible);
            review.Name="union-open-"+id;
            terms=ColumnBody(panel);
            terms.Visible=false;
            OverviewLabel(terms,string.Join(", ",offer.Volunteers.Select(CharacterName))+"\n"+
                T($"One vote. If accepted, these three join with {Money(offer.Treasury)}. The old register closes permanently. Its goods and archive stay here.",
                  $"Одно голосование. При согласии эти трое перейдут в группу вместе с суммой {Money(offer.Treasury)}. Прежний состав закроется навсегда. Тиражи и архив останутся здесь."),
                18,Ink).Name="union-terms-"+id;
            OverviewLabel(terms,T("The host votes under its own rules. A small host or an empty treasury needs trusted sponsors.",
                "Принимающая сторона голосует по своему уставу. Если её состав меньше трёх или ваша касса пуста, нужны поручители."),17,MutedInk);
            RoomLink(terms,T("Submit to the host vote","Передать на голосование"),()=>RunCultureAction(()=>
                _simulator.SubmitUnion(offer).Terms.Accepted() ? T("Union agreed.","Группы объединились.") :
                    T("Union declined.","Предложение отклонено."))).Name="union-vote-"+id;
        }
    }

    private void ClosingInventory(VBoxContainer minutes,Organization group,bool closed)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var orders=_world.GoodsRuns.Where(r=>r.Owner==group.Id).ToArray();
        var pending=_simulator.PendingHandover(group.Id).OrderBy(p=>p.Due).ToArray();
        if(orders.Length==0 && pending.Length==0) return;
        var physical=orders.Sum(o=>o.Stock);
        var shop=orders.Where(o=>o.Stall!=null && o.Returned==null).Sum(o=>o.Stall.Quantity);
        var summary=T($"Treasury {Money(group.Cash)} · in storage {physical-shop} · at the shop {shop}",
            $"Касса {Money(group.Cash)} · на складе {physical-shop} · в лавке {shop}");
        OverviewLabel(minutes,summary,18,Ink).Name="assembly-stock";
        if(pending.Length==0) return;
        OverviewLabel(minutes,closed ? T("Earlier commitments","Ранее принятые обязательства") :
            T("Closure waits for settlement. The assembly checks again on the first of the month.",
                "Роспуск отложен до расчёта. Повторная проверка — первого числа месяца."),17,Burgundy).Name="assembly-hold";
        int number=0;
        foreach(var item in pending)
        {
            var title=item.Account switch
            {
                Terrace.Simulation.ClosingAccount.Deposit=>T("Printer balance due","Доплата типографии"),
                Terrace.Simulation.ClosingAccount.Production=>T("Final delivery","Последняя поставка"),
                Terrace.Simulation.ClosingAccount.Consignment=>T("Shop statement","Отчёт лавки"),
                Terrace.Simulation.ClosingAccount.Section=>T("Hall display","Показ в зале"),
                _=>T("Food drive pledges","Сверка взносов")
            };
            RoomLink(minutes,title+" · "+MatchDate(item.Due),()=>OpenArchiveRecord(item.Document)).Name="assembly-order-"+number++;
        }
    }

    private void BuildMinutesBody(VBoxContainer minutes, Organization organization, (Fixture Fixture, bool Display)? item,
        IReadOnlyList<RoomOption> options, IReadOnlyList<Fixture> upcoming)
    {
        if (_world.History.FindLast(h => SeasonOffice.IsOutcome(h.Type) && h.RelatedEntityIds.First() == organization.Id.Value)
            is { } rota && rota.Date >= _world.CurrentDate.AddDays(-SeasonOffice.ReviewDays) && rota.Type != SeasonOffice.Delivered)
            OverviewLabel(minutes, OfficeText(rota) + BiographyText(" Council → Membership.", " Совет → Состав."), 17, Burgundy);
        if (_simulator.LatestRoomReview(organization.Id) is { Type: AssociationMinute.RoomWarning or AssociationMinute.RoomWalkout } loss)
        {
            var next = BiographyText("Meet, print an issue or attend a match before another eviction.",
                "Проведите встречу, выпустите фанзин или сходите на матч до следующего выселения.");
            var who = loss.Type == AssociationMinute.RoomWalkout
                ? CharacterName(new CharacterId(loss.RelatedEntityIds.ElementAt(3))) + BiographyText(" left the group.", " покидает группу.")
                : BiographyText("The room is gone and the group has fallen quiet.", "Группа потеряла помещение и перестала собираться.");
            OverviewLabel(minutes, $"{MatchDate(loss.Date)} · {who} {next}", 19, Ink);
        }
        if (_world.LatestLifecycleRecord(organization.Id) is { } stage)
        {
            var closed = _world.IsDissolved(organization.Id);
            var label = stage.Type switch
            {
                AssociationUnion.Accepted => _russian ? "Группа объединилась" : "Association merged",
                OrganizationLifecycle.DissolvedHistoryType => _russian ? "Группа распущена" : "Association dissolved",
                OrganizationLifecycle.RevivedHistoryType => _russian ? "Группа возобновила работу" : "Association reconvened",
                OrganizationLifecycle.DeclineRecordedHistoryType => _russian ? "Созыв без действующих членов" : "No active members at assembly",
                _ => _russian ? "Собрания возобновились" : "Meetings resumed"
            };
            OverviewLabel(minutes, $"{MatchDate(stage.Date)} · {label}", 20, Ink);
            if(closed || stage.Type is OrganizationLifecycle.DeclineRecordedHistoryType or OrganizationLifecycle.RevivedHistoryType)
                ClosingInventory(minutes,organization,closed);
            if(stage.Type is OrganizationLifecycle.DissolvedHistoryType or OrganizationLifecycle.RevivedHistoryType)
                RoomLink(minutes,BiographyText("Assembly minutes","Протокол собрания"),()=>OpenArchiveRecord(stage.Id)).Name="assembly-record";
            if (closed)
            {
                if(stage.Type==AssociationUnion.Accepted)
                {
                    UnionDesk(minutes,organization);
                    return;
                }
                OverviewLabel(minutes, _russian ? "Счёт и архив группы сохранены. Для нового созыва нужны трое сторонников, доверяющих друг другу, и новый местный набор."
                    : "The treasury and archive are held here. Reconvening takes three willing supporters with recorded ties and a new local intake.", 18, MutedInk);
                if (_simulator.CanReviveSelectedOrganization(organization.Id))
                    RoomLink(minutes, _russian ? "Созвать группу" : "Reconvene the association", () => RunCultureAction(() =>
                    {
                        _simulator.ReviveSelectedOrganization(organization.Id);
                        return _russian ? "Собрание состоялось." : "The association reconvened.";
                    }));
                UnionDesk(minutes,organization);
                return;
            }
        }
        if(_world.Unions.FindLast(u=>u.Terms.Host==organization.Id && u.Terms.Accepted()) is {} received)
            RoomLink(minutes,BiographyText("Joined us · ","Вошли в состав · ")+OrganizationName(received.Terms.From),
                ()=>OpenArchiveRecord(received.Paper().Id)).Name="union-received";
        if (_simulator.IsPlayerControlled(organization.Id) &&
            _world.GoodsRuns.LastOrDefault(r=>r.Owner==organization.Id) is { Awaiting:true } printHold)
        {
            var due=MatchDate(printHold.Deposit.Due);
            var amount=Money(printHold.Outstanding);
            Button reminder=null;
            reminder=RoomLink(minutes,BiographyText($"Print balance {amount} · due {due}",
                $"Доплата за тираж {amount} · по {due}"),()=>OpenGoods(reminder,false,printHold.Id));
            reminder.Name="hq-goods-balance";
            reminder.TooltipText=GoodsTerms(printHold);
            reminder.AutowrapMode=TextServer.AutowrapMode.WordSmart;
            reminder.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        }
        BuildPriorityStrip(minutes, organization, item, upcoming);
        if (_rentPriority == organization.Id)
            BuildRentPriority(minutes, organization);
        else if (item is { } open)
            BuildRoomItem(minutes, organization, open.Fixture, open.Display, options);
        else
        {
            EditorialLabel(minutes, RoomText("minutes.none_open"), 30, Ink);
            OverviewLabel(minutes, upcoming.Count == 0
                ? RoomText("minutes.no_fixtures")
                : RoomText("minutes.review_fixtures"), 20, MutedInk);
            var review = RoomLink(minutes, RoomText("minutes.open_plan"),() => OpenMatchday(upcoming.FirstOrDefault()?.Id));
            review.Disabled = upcoming.Count == 0;
        }
    }

    /// <summary>Second layer: what happened last, the paid commitments on record, and the further items by date.</summary>
    private void BuildMinutesTrail(VBoxContainer minutes, Organization organization, (Fixture Fixture, bool Display)? item, IReadOnlyList<Fixture> upcoming)
    {
        BuildPriorityReceipt(minutes, organization);
        var records = CommittedRecords(organization, upcoming, item?.Fixture).ToList();
        if (_roomOptionShape == RoomOptionShape.Entry && records.Count > 0)
            BoldLabel(minutes, HqUi("ledger.on_record").ToUpper(UiCulture), 16, MutedInk);
        if (LatestPlayedRecord(organization) is { } since) FieldLine(minutes, RoomText("minutes.last_match"), since);
        foreach (var record in records)
            AddStampedRecord(minutes, record.Text, record.Stamp, record.Fixture);
        BuildRoomLater(minutes, organization, item?.Fixture, upcoming);
    }

    private void BuildRoomItem(VBoxContainer minutes, Organization organization, Fixture fixture, bool display, IReadOnlyList<RoomOption> options)
    {
        var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titles.AddThemeConstantOverride("separation", 4);
        minutes.AddChild(titles);
        var opponent = ClubTableName(fixture.HomeClubId == organization.ClubId ? fixture.AwayClubId : fixture.HomeClubId);
        EditorialLabel(titles, display ? RoomText("item.display_title") : RoomText("item.travel_title", opponent), _roomTitleSize, Ink);
        // Displays and domestic bookings close the day before the match. Cross-border trips need more notice, stated per option.
        var deadline = options.Any(option => IsCrossBorder(option.Key))
            ? RoomText("item.deadline_cross", MatchDate(fixture.Date), opponent)
            : RoomText("item.deadline", OverviewDate(fixture.Date), opponent, OverviewDate(fixture.Date.AddDays(-1)));
        BoldLabel(titles, deadline, 20, Ink);

        using var group = new ButtonGroup();
        var list = RoomOptionList(minutes, options.Count);
        foreach (var option in options)
            AddRoomOptionRow(list, option, group);

        if (display) AddJointTerms(minutes, organization, fixture);

        _roomDecision = new VBoxContainer();
        _roomDecision.AddThemeConstantOverride("separation", 8);
        minutes.AddChild(_roomDecision);

        var fixtureLinks = new HFlowContainer();
        minutes.AddChild(fixtureLinks);
        RoomLink(fixtureLinks, Ui("matchday-plan-link"), () => OpenMatchday(fixture.Id)).Name = "room-open-fixture-plan";
        var exchange = _simulator.InternationalProgramsOf(organization.Id).FirstOrDefault(item => item.FixtureId == fixture.Id);
        if (exchange is not null && ExchangeCounterpart(organization.Id, exchange) is { } counterpart)
            RoomLink(fixtureLinks, Ui("matchday-partner-link", OrganizationName(counterpart)), () => OpenRelationshipsFor(counterpart))
                .Name = "room-open-partner";
    }

    private void AddRoomOptionRow(Container list, RoomOption option, ButtonGroup group)
    {
        var shape = _roomOptionShape;
        var row = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddChild(row);
        // Row: name and terms beside the price. Card: name, price, terms stacked. Entry: amount and balance above the terms.
        BoxContainer line = shape == RoomOptionShape.Card ? new VBoxContainer() : new HBoxContainer();
        line.AddThemeConstantOverride("separation", shape == RoomOptionShape.Card ? 6 : 16);
        VBoxContainer ledgerEntry = null;
        if (shape == RoomOptionShape.Entry)
        {
            ledgerEntry = new VBoxContainer();
            row.AddChild(ledgerEntry);
            ledgerEntry.AddChild(line);
        }
        else row.AddChild(line);

        var letter = new Button
        {
            Name = "hq-choice-" + option.Key.Replace("/", "-").Replace("@", "-"),
            Text = option.Label,
            ToggleMode = true,
            ButtonGroup = group,
            Alignment = HorizontalAlignment.Left,
            CustomMinimumSize = new Vector2(0, 44),
            SizeFlagsHorizontal = shape == RoomOptionShape.Card ? SizeFlags.Fill : SizeFlags.ShrinkBegin,
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
            AutowrapMode = shape == RoomOptionShape.Entry ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
            Disabled = option.Reason is not null,
            TooltipText = option.Reason ?? $"{Money(GetSelectedOrganization().Cash)} − {Money(option.Price)} = {Money(option.After)}"
        };
        letter.AddThemeFontOverride("font", BoldFont);
        letter.AddThemeFontSizeOverride("font_size", shape == RoomOptionShape.Entry ? 21 : 23);
        TerracePresentation.UseStyle(letter, "normal", PaperStyle(Sheet, Ink, 14, 6));
        TerracePresentation.UseStyle(letter, "hover", PaperStyle(new Color("e2d7c6"), Ink, 14, 6));
        TerracePresentation.UseStyle(letter, "pressed", PaperStyle(Ink, Ink, 14, 6));
        TerracePresentation.UseStyle(letter, "hover_pressed", PaperStyle(Ink, Ink, 14, 6));
        var unavailable = PaperStyle(Sheet, RuleInk, 14, 6);
        letter.AddThemeStyleboxOverride("disabled", unavailable);
        letter.AddThemeColorOverride("font_pressed_color", Sheet);
        letter.AddThemeColorOverride("font_hover_pressed_color", Sheet);
        letter.AddThemeColorOverride("font_disabled_color", MutedInk);
        letter.Toggled += pressed =>
        {
            if (!pressed) return;
            _roomChoice = option.Key;
            UpdateRoomSelection();
        };

        var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        text.AddThemeConstantOverride("separation", 2);
        var priceInk = option.Reason is null ? Ink : MutedInk;
        switch (shape)
        {
            case RoomOptionShape.Card:
                line.AddChild(letter);
                var figure = EditorialLabel(line, Money(option.Price), 40, priceInk);
                figure.AutowrapMode = TextServer.AutowrapMode.Off;
                line.AddChild(text);
                break;
            case RoomOptionShape.Entry:
                letter.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                line.AddChild(letter);
                ledgerEntry.AddChild(text);
                break;
            default:
                line.AddChild(text);
                text.AddChild(letter);
                break;
        }

        OverviewLabel(text, option.Need, 19, Ink);
        var cash = GetSelectedOrganization().Cash;
        if (option.Reason is { } reason && IsShortfallOnly(reason, option.Price, cash))
            // One statement for money: the fare line on the left draws it, this says it.
            BoldLabel(text, RoomText("row.short", Money(option.Price - cash), Money(option.Price)), 20, Ink);
        else
        {
            if (option.FollowUp.Length != 0)
                BoldLabel(text, option.FollowUp, 21, option.AtRisk ? Burgundy : Ink);
            else if (shape != RoomOptionShape.Entry && option.Reason is null) OverviewLabel(text, RoomText("row.left_after", Money(option.After)), 19, MutedInk);
            if (option.Reason is { } other) BoldLabel(text, other, 19, Burgundy);
        }

        if (shape != RoomOptionShape.Card)
        {
            var price = EditorialLabel(line, Money(option.Price), shape == RoomOptionShape.Entry ? 30 : 36, priceInk);
            price.AutowrapMode = TextServer.AutowrapMode.Off;
            price.HorizontalAlignment = HorizontalAlignment.Right;
            price.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            price.CustomMinimumSize = new Vector2(96, 0);
        }
        if (shape == RoomOptionShape.Entry)
        {
            // The balance column: what the cash box would hold after this entry alone.
            var after = EditorialLabel(line, Money(option.After), 30, option.After < 0 ? Burgundy : priceInk);
            after.AutowrapMode = TextServer.AutowrapMode.Off;
            after.HorizontalAlignment = HorizontalAlignment.Right;
            after.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            after.CustomMinimumSize = new Vector2(96, 0);
        }

        if (_roomFocusRoot?.Name == "hq-journal")
        {
            StyleJournal(row);
            letter.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            letter.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            TerraceDesign.ApplyNavButtonStyles(letter, TerraceDesign.ResolveClubTheme(_world.Clubs[GetSelectedOrganization().ClubId]));
            letter.AddThemeColorOverride("font_color", TerraceDesign.Text);
            letter.AddThemeColorOverride("font_disabled_color", TerraceDesign.Muted);
        }

        // The whole row picks the option, as the letter does.
        row.GuiInput += input =>
        {
            if (letter.Disabled || input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            letter.ButtonPressed = true;
            letter.GrabFocus();
        };
        if (option.Key == _roomChoice) letter.SetPressedNoSignal(true);
        _roomRows.Add((option, letter, row));
    }

    /// <summary>Repaints the selected row, the plan, and the decision line without rebuilding the rows, so focus stays put.</summary>
    private void UpdateRoomSelection()
    {
        if(_fromShow!=null && _fromShow.Layout!=_roomChoice) _fromShow=null;
        var selected = _roomRows.FirstOrDefault(entry => entry.Option.Key == _roomChoice);
        foreach (var (option, _, row) in _roomRows)
            TerracePresentation.UseStyle(row, "panel", _roomFocusRoot?.Name == "hq-journal"
                ? PaperStyle(option.Key == _roomChoice ? TerraceDesign.PanelPressed : TerraceDesign.Panel, TerraceDesign.Rule, 6, 6)
                : OptionStyle(_roomOptionShape, option.Key == _roomChoice));

        if (_roomPlan is not null && _roomRows.Count > 0 && _roomRows[0].Option.Sketch.Pattern.Count > 0)
        {
            if (selected.Option is { } chosen)
            {
                _roomPlan.Show(chosen.Sketch);
                _roomPlanCaption.Text = RoomText("plan.selected", chosen.Label, chosen.Sketch.Filled, chosen.Sketch.Places);
            }
            else
            {
                var example = _roomRows.Select(entry => entry.Option)
                    .OrderByDescending(option => option.Sketch.Places - option.Sketch.Filled).First();
                _roomPlan.Show(example.Sketch);
                _roomPlanCaption.Text = RoomText("plan.example", example.Label, example.Sketch.Places, example.Sketch.Filled);
            }
        }

        if (_roomDecision is null) return;
        ClearChildren(_roomDecision);
        Rule(_roomDecision, Ink, 1);
        if (selected.Option is not { } pick)
        {
            // The decision line is always on the first screen; before a choice it says what will appear.
            if (_roomRows.Count > 0) OverviewLabel(_roomDecision, HqUi("decision.choose"), 19, MutedInk);
            if (_roomFocusRoot?.Name == "hq-journal") StyleJournal(_roomDecision);
            return;
        }

        var terms = pick.Key.Contains("/", StringComparison.Ordinal)
            ? RoomText("terms.joint", Money(pick.Price), Money(pick.After))
            : RoomText("terms.binding", Money(pick.Price), Money(pick.After));
        BoldLabel(_roomDecision, pick.Label, 23, Ink);
        OverviewLabel(_roomDecision, terms, 21, Ink);
        OverviewLabel(_roomDecision, BiographyText("Last booking day", "Последний день оформления") + " · " + MatchDate(pick.Cutoff), 18, Ink).Name = "hq-choice-cutoff";
        if (pick.Key.Contains("/", StringComparison.Ordinal) && _roomQuotedFixture is { } offered)
            OverviewLabel(_roomDecision, BiographyText("Partner notice by", "Срок уведомления партнёра") + " · "
                + MatchDate(offered.Date.AddDays(-ChoreographyCatalog.PartnerNoticeDays)), 18, MutedInk);
        if(_fromShow is { } follow)
        {
            var first=OverviewDate(_world.Fixtures.Single(f=>f.Id==follow.Source).Date);
            OverviewLabel(_roomDecision,first+" · "+SetbackLine(follow.Problem),17,MutedInk).Name="hq-previous-show";
        }
        ShowPriorityBalance(_roomDecision, pick.After, _roomPriorityIsHome ? "home" : "travel");
        var confirm = AddButton(_roomDecision, pick.ConfirmText, pick.Confirm);
        confirm.Name = "hq-confirm-choice";
        if (_roomFocusRoot?.Name == "hq-journal") StyleJournal(_roomDecision);
        confirm.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        PrimaryStyle(confirm);
    }

    private void AddJointTerms(VBoxContainer minutes, Organization organization, Fixture fixture)
    {
        var joint = _simulator.PreviewChoreographyOptions(organization.Id, fixture.Id).Where(preview => preview.PartnerId is not null).ToList();
        if (joint.Count == 0) return;
        RoomLink(minutes, RoomText(_roomJointOptions ? "joint.hide" : "joint.compare"), () =>
        {
            _roomJointOptions = !_roomJointOptions;
            _roomChoice = null;
            BuildGroupRoom();
            FocusRoomStart();
        });
    }

    /// <summary>Further items, by date: other decisions waiting, the separate banner commitment, and the following fixture.</summary>
    private void BuildRoomLater(VBoxContainer minutes, Organization organization, Fixture itemFixture, IReadOnlyList<Fixture> upcoming)
    {
        var lines = new List<(string Date, string Text, string Action, Action Go)>();
        var homeBanner = upcoming.FirstOrDefault(fixture => fixture.Kind != FootballFixtureKind.NationalFriendly
            && _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Home
            && _simulator.MatchdayPlanFor(organization.Id, fixture.Id) is null);
        if (homeBanner is not null && _simulator.PreviewMatchdayOptions(organization.Id, homeBanner.Id).FirstOrDefault() is { } banner)
            lines.Add((OverviewDate(homeBanner.Date), RoomText("later.banner", OptionLabel(banner.Option.Id), Money(banner.Option.Cost)),
                RoomText("later.matchday"), () => OpenMatchday(homeBanner.Id, legacy: true)));

        var following = upcoming.FirstOrDefault(fixture => itemFixture is null || fixture.Date > itemFixture.Date);
        if (following is not null)
            lines.Add((OverviewDate(following.Date),
                RoomText(_simulator.MatchdayVenueFor(organization.Id, following.Id) == MatchdayVenue.Home ? "later.following_home" : "later.following_away",
                    FixtureLabel(following)),
                RoomText("later.plan"), () => OpenMatchday(following.Id)));
        if (lines.Count == 0) return;

        Rule(minutes, Ink, 1);
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 6);
        minutes.AddChild(grid);
        foreach (var (date, text, action, go) in lines)
        {
            var when = BoldLabel(grid, date, 19, Ink);
            when.AutowrapMode = TextServer.AutowrapMode.Off;
            when.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            OverviewLabel(grid, text, 19, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var link = RoomLink(grid, action, go);
            link.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }
    }

    /// <summary>Payments and missed deadlines leading up to the open fixture decision.</summary>
    private IEnumerable<(string Text, string Stamp, Fixture Fixture)> CommittedRecords(Organization organization, IReadOnlyList<Fixture> upcoming, Fixture until)
    {
        foreach (var fixture in upcoming.Where(fixture => until is null || fixture.Date <= until.Date).Take(3))
        {
            if (_simulator.ChoreographyFor(organization.Id, fixture.Id) is { } display)
            {
                var paid = display.OrganizationId == organization.Id ? display.Cost : display.Partner!.Cost;
                if (display.Cancellation is { } stopped)
                {
                    yield return (FixtureLabel(fixture) + " · " + DisplayCalledOff(stopped),
                        RoomText("record.stamp", Money(paid), OverviewDate(display.ConfirmedOn)), fixture);
                    continue;
                }
                var projected = ProjectedHolders(organization, fixture, display);
                var with = display.Partner is { } partner
                    ? RoomText("record.jointly", OrganizationName(display.OrganizationId == organization.Id ? partner.OrganizationId : display.OrganizationId))
                    : string.Empty;
                var projection = projected is { } count ? RoomText("record.projected", count) : RoomText("record.no_projection");
                yield return (RoomText("record.display", OverviewDate(fixture.Date), FixtureLabel(fixture), LayoutName(display.LayoutId, display.LayoutLabel), with,
                        display.MinimumParticipants, projection),
                    RoomText("record.stamp", Money(paid), OverviewDate(display.ConfirmedOn)), fixture);
            }
            if (_simulator.MatchdayPlanFor(organization.Id, fixture.Id) is { } plan)
            {
                var seats = plan.Capacity is { } capacity ? RoomText("seats.count", capacity) : RoomText("seats.unlimited");
                yield return (RoomText("record.travel", OverviewDate(fixture.Date), FixtureLabel(fixture), OptionLabel(plan.OptionId), seats),
                    RoomText("record.stamp", Money(plan.Cost), OverviewDate(plan.ConfirmedOn)), fixture);
            }
            else if (_simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Away)
            {
                var options = _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id);
                if (options.Count == 0) continue;
                var lastDay = fixture.Date.AddDays(-options.Min(option => option.BookingDays));
                if (lastDay < _world.CurrentDate)
                    yield return (RoomText("record.missed_travel", OverviewDate(fixture.Date), FixtureLabel(fixture), OverviewDate(lastDay)), null, fixture);
            }
        }
    }

    /// <summary>The projected number of the group's own holders for a confirmed display, from today's preview of the same terms.</summary>
    private int? ProjectedHolders(Organization organization, Fixture fixture, Choreography display)
    {
        // Previewed from the organizer's side, with the same partner, so a joined display is counted on the same terms.
        var partner = display.Partner?.OrganizationId;
        var preview = _simulator.PreviewChoreographyOptions(display.OrganizationId, fixture.Id, display.LayoutId)
            .FirstOrDefault(item => item.Layout.Id == display.LayoutId && item.PartnerId == partner);
        return preview?.ProjectedParticipants;
    }

    /// <summary>The most recent played fixture of the club, with what the group's commitments actually produced.</summary>
    private string LatestPlayedRecord(Organization organization)
    {
        var fixture = _world.Fixtures
            .Where(item => item.Result is not null && _simulator.MatchdayVenueFor(organization.Id, item.Id) is not null)
            .OrderByDescending(item => item.Date).FirstOrDefault();
        if (fixture is null) return null;
        var score = fixture.Result is { } result ? $" {result.HomeGoals}–{result.AwayGoals}" : string.Empty;
        var parts = new List<string>();
        if (_simulator.ChoreographyFor(organization.Id, fixture.Id) is { Outcome: { } shown } display)
            parts.Add(RoomText("latest.display", LayoutName(display.LayoutId, display.LayoutLabel), ResultLabel(shown.Result), shown.Participants, display.MinimumParticipants));
        if (_simulator.MatchdayPlanFor(organization.Id, fixture.Id) is { Outcome: { } went } plan)
            parts.Add(RoomText("latest.travel", OptionLabel(plan.OptionId), went.Attendance, went.EligibleRoster));
        if (parts.Count == 0) parts.Add(RoomText("latest.nothing"));
        return RoomText("latest.line", OverviewDate(fixture.Date), FixtureLabel(fixture), score, string.Join(" ", parts));
    }

    private void ConfirmRoomDisplay(FixtureId fixtureId, string layoutId, string label)
    {
        var group=GetSelectedOrganization();
        var message=RoomText("status.confirmed",OrganizationName(group.Id),label);
        if(_fromShow is { } proposal && group.Id==proposal.Owner && proposal.Match==fixtureId && proposal.Layout==layoutId)
        {
            RunRoomCommitment(()=>
            {
                _simulator.ConfirmFollowUp(proposal);
                _fromShow=null;
                return message;
            });
            return;
        }
        RunRoomCommitment(()=>_simulator.Execute(new ConfirmChoreographyCommand(group.Id,fixtureId,layoutId)),message);
    }

    private void ProposeRoomDisplay(FixtureId fixtureId, string layoutId, OrganizationId partnerId) => RunRoomCommitment(() =>
    {
        var proposal = _simulator.ProposeJointChoreography(GetSelectedOrganization().Id, fixtureId, layoutId, partnerId);
        return HistoryText(proposal.HistoryId);
    });

    private void ConfirmRoomTravel(FixtureId fixtureId, string optionId, string label) => RunRoomCommitment(
        () => _simulator.Execute(new ConfirmMatchdayPlanCommand(GetSelectedOrganization().Id, fixtureId, optionId)),
        RoomText("status.booked", OrganizationName(GetSelectedOrganization().Id), label));

    private void RunRoomCommitment(Action command, string message) => RunRoomCommitment(() =>
    {
        command();
        return message;
    });

    private void RunRoomCommitment(Func<string> command)
    {
        try
        {
            var message = command();
            _roomChoice = null;
            _roomFixtureId = null;
            RefreshAll();
            _statusLabel.Text = message;
            FocusRoomStart();
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException or InvalidDataException)
        {
            // Commands validate before mutating; nothing was paid.
            BuildGroupRoom();
            // The exception text is the simulation's own validation message and is shown as given.
            _statusLabel.Text = RoomText("status.not_confirmed", exception.Message);
        }
    }

    /// <summary>Moves keyboard focus to the first enabled control in a rebuilt screen, after the rebuild has settled.</summary>
    private static void FocusFirstIn(Control root) => Callable.From(() =>
    {
        if (IsInstanceValid(root) && root.IsVisibleInTree() && FirstFocusable(root) is { } target && target.IsVisibleInTree())
            target.GrabFocus();
    }).CallDeferred();

    private static Control FirstFocusable(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is BaseButton { Disabled: false, Visible: true } button && button.FocusMode != Control.FocusModeEnum.None) return button;
            if (child is Control { Visible: false }) continue;
            if (FirstFocusable(child) is { } found) return found;
        }
        return null;
    }

    // ---- shared paper and spread elements for the Group Room and the matchday plan ----

    private VBoxContainer Panel(BoxContainer parent, StyleBox style, float ratio)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = ratio };
        TerracePresentation.UseStyle(panel, "panel", style);
        parent.AddChild(panel);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 10);
        panel.AddChild(body);
        return body;
    }

    private static StyleBoxFlat PlanSpreadStyle()
    {
        var style = PaperStyle(TerracePlanView.Spread, TerracePlanView.Spread, 26, 22);
        return style;
    }

    private static StyleBoxFlat MinutesStyle()
    {
        var style = PaperStyle(Sheet, RuleInk, 30, 24);
        style.BorderColor = Ink;
        return style;
    }

    private static StyleBoxFlat RowStyle(bool selected)
    {
        var style = PaperStyle(selected ? new Color("ece4d2") : Sheet, RuleInk, 10, 12);
        style.SetBorderWidthAll(0);
        style.BorderWidthBottom = 1;
        style.BorderWidthLeft = selected ? 5 : 0;
        style.BorderColor = selected ? Ink : RuleInk;
        return style;
    }

    private static void PrimaryStyle(Button button) => button.ThemeTypeVariation = "TerracePrimary";

    /// <summary>A secondary action that reads as a link on paper.</summary>
    private static bool PrintedPage(Control parent)
    {
        for (var surface = parent; surface != null; surface = surface.GetParent() as Control)
        {
            if (surface.HasMeta("printed_paper")) return surface.GetMeta("printed_paper").AsBool();
            if (surface is not PanelContainer panel) continue;
            if (panel.GetThemeStylebox("panel") is not StyleBoxFlat sheet) return false;
            if (sheet.BgColor.A > .9f) return TerraceDesign.RelativeLuminance(sheet.BgColor) > .3f;
        }
        return false;
    }

    private Button RoomLink(Container parent, string text, Action action, bool arrow = true)
    {
        var button = AddButton(parent, arrow ? text + "  →" : text, action);
        button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        button.MouseDefaultCursorShape = CursorShape.PointingHand;
        button.ThemeTypeVariation = PrintedPage(parent) ? TerraceDesign.PaperLink : TerraceDesign.DeskLink;
        return button;
    }

    private void AddStampedRecord(VBoxContainer parent, string text, string stamp, Fixture fixture)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        parent.AddChild(row);
        var binding = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddChild(binding);
        OverviewLabel(binding, text, 19, Ink);
        RoomLink(binding, stamp is null ? RoomText("record.open_fixture", OverviewDate(fixture.Date))
            : Ui("matchday-open-paid", OverviewDate(fixture.Date)), () => OpenMatchday(fixture.Id));
        if (stamp is not null) AddStamp(row, stamp);
        Rule(parent, RuleInk, 1);
    }

    /// <summary>Stamp violet means one thing: a binding payment, with the date it was actually made.</summary>
    private static void AddStamp(Container parent, string text)
    {
        var stamp = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        using var style = new StyleBoxFlat { DrawCenter = false, BorderColor = StampViolet };
        style.SetBorderWidthAll(3);
        style.ContentMarginLeft = style.ContentMarginRight = 10;
        style.ContentMarginTop = style.ContentMarginBottom = 4;
        stamp.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(stamp);
        var label = OverviewLabel(stamp, text.ToUpperInvariant(), 19, StampViolet);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.HorizontalAlignment = HorizontalAlignment.Center;
    }

    private void FieldLine(VBoxContainer parent, string field, string value, string key = null)
    {
        var row = new HBoxContainer();
        if (key != null) row.Name = key;
        row.AddThemeConstantOverride("separation", 14);
        parent.AddChild(row);
        var name = OverviewLabel(row, field, 19, MutedInk);
        name.AutowrapMode = TextServer.AutowrapMode.Off;
        name.CustomMinimumSize = new Vector2(118, 0);
        OverviewLabel(row, value, 19, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    private static void Rule(Container parent, Color colour, int width)
    {
        var rule = new ColorRect { Color = colour, CustomMinimumSize = new Vector2(0, width), MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(rule);
    }

    private Label BoldLabel(Container parent, string text, int size, Color colour)
    {
        var label = OverviewLabel(parent, text, size, colour);
        label.AddThemeFontOverride("font", _labelFont ?? BoldFont);
        return label;
    }

    private Label SpreadLabel(Container parent, string text, int size, Color colour, bool serif = false, bool bold = false)
    {
        var label = serif ? EditorialLabel(parent, text, size, colour) : bold ? BoldLabel(parent, text, size, colour) : OverviewLabel(parent, text, size, colour);
        return label;
    }

    /// <summary>Fixtures as posts on a rail, in date order; the one shown is pressed.</summary>
    private void StyleFixtureTab(Button post)
    {
        post.AddThemeFontOverride("font", _displayFont);
        post.MouseDefaultCursorShape = CursorShape.PointingHand;
        post.AccessibilityName = post.TooltipText;
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
        {
            var selected = state is "pressed" or "hover_pressed";
            var hot = state is "hover" or "hover_pressed";
            var tone = selected ? new Color("e6d6b5") : hot ? new Color("373b3a") : new Color("1a1e20");
            var plate = TerraceDesign.WayfindingStyle(tone, selected ? Burgundy : TerraceDesign.Rule, 1, selected ? 4 : 0, 10, 4);
            TerracePresentation.UseStyle(post, state, plate);
        }
        post.AddThemeColorOverride("font_pressed_color", Ink);
        post.AddThemeColorOverride("font_hover_pressed_color", Burgundy);
        post.AddThemeColorOverride("font_focus_color", post.ButtonPressed ? Ink : TerraceDesign.Text);
        TerracePresentation.UseStyle(post, "focus", TerraceDesign.FocusStyle(TerraceDesign.Focus, 2));
    }

    private void BuildFixtureRail(VBoxContainer parent, Organization organization, FixtureId? current, Action<FixtureId> choose,
        IReadOnlyList<Fixture> fixtures, bool compact = false)
    {
        if (fixtures.Count == 0) return;
        // A short window over the whole calendar, centred on the fixture shown: one row of large posts at any width. Picking an
        // edge post recentres the window, so every fixture through the end of the season stays reachable.
        const int window = 3;
        var at = Math.Max(0, fixtures.ToList().FindIndex(item => item.Id == current));
        var first = Math.Clamp(at - window / 2, 0, Math.Max(0, fixtures.Count - window));
        var shown = fixtures.Skip(first).Take(window).ToList();
        var rail = new HBoxContainer();
        rail.AddThemeConstantOverride("separation", 2);
        parent.AddChild(rail);
        if (first > 0)
            RailCount(rail, RoomText("rail.earlier", first));
        foreach (var fixture in shown)
        {
            var home = _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Home;
            var venue = RoomText(home ? "rail.venue_home" : "rail.venue_away");
            var opponent = ClubTableName(fixture.HomeClubId == organization.ClubId ? fixture.AwayClubId : fixture.HomeClubId);
            var score = fixture.Result is { } result ? $", {result.HomeGoals}–{result.AwayGoals}" : string.Empty;
            var id = fixture.Id;
            var post = new Button
            {
                Text = compact ? $"{(_russian ? fixture.Date.ToString("dd.MM", UiCulture) : OverviewDate(fixture.Date))} · {RoomText(home ? "rail.home" : "rail.away")}"
                    : $"{OverviewDate(fixture.Date)}  ·  {RoomText(home ? "rail.home" : "rail.away")}   /   {opponent}",
                ToggleMode = true,
                ClipText = true,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 54),
                TooltipText = RoomText("rail.tooltip", FixtureLabel(fixture), venue, MatchDate(fixture.Date), score)
            };
            post.SetMeta("fixture_id", fixture.Id.Value.ToString("N"));
            post.SetPressedNoSignal(fixture.Id == current);
            post.AddThemeFontSizeOverride("font_size", compact || GetViewport().GetVisibleRect().Size.X < 1700 ? 18 : 20);
            post.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            StyleFixtureTab(post);
            post.Pressed += () => choose(id);
            rail.AddChild(post);
        }
        var later = fixtures.Count - first - shown.Count;
        if (later > 0)
            RailCount(rail, RoomText("rail.later", later));
    }

    private static void RailCount(Container rail, string text)
    {
        var label = OverviewLabel(rail, text, 18, TerracePlanView.Pencil);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    private static bool IsCrossBorder(string optionId) =>
        optionId is MatchdayPlanCatalog.InternationalRail or MatchdayPlanCatalog.InternationalCoach;

    /// <summary>
    /// True when money is the only obstacle: the simulation checks affordability last, so its "cannot afford" reason means every
    /// other condition passed. Any other reason is shown in the simulation's own words.
    /// </summary>
    private static bool IsShortfallOnly(string reason, decimal price, decimal cash) =>
        price > cash && reason.Contains("cannot afford", StringComparison.Ordinal);

    private string GroundName(Fixture fixture) =>
        Terrace.Application.PilotNames.Ground(_world.GroundIdOf(fixture), _world.VenueOf(fixture).Ground).In(_russian);

    private string Money(decimal value) => CampaignCurrency.Format(value, UiCulture, _russian);

    private string LongDate(DateOnly date) => MatchDate(date);

    // ---- art-direction compositions: --hq-room= ----

    /// <summary>
    /// <c>environment</c> (concept 09, the default: the room photograph with its object points beside the open decision),
    /// <c>editorial</c> or <c>06</c> (editorial stand plan and minutes), <c>people</c> (human organization: the crew beside the
    /// options as cards) or <c>space</c> (the meeting room and its equipment). All four read the same campaign through the same
    /// simulator calls and confirm through the same commands; only placement and emphasis differ.
    /// </summary>
    private enum HqComposition { Environment, Editorial, People, Space }

    private enum RoomOptionShape { Row, Card, Entry }

    private HqComposition? _hqRoom;
    private RoomOptionShape _roomOptionShape = RoomOptionShape.Row;

    private HqComposition RoomComposition => _hqRoom ??= ReadComposition("--hq-room");

    /// <summary>Developer launch argument, as <c>--hq-room=people</c> or <c>--hq-room people</c>. Anything unknown is concept 09.</summary>
    private static HqComposition ReadComposition(string flag)
    {
        var arguments = OS.GetCmdlineUserArgs();
        for (var index = 0; index < arguments.Length; index++)
        {
            string value = null;
            if (arguments[index].StartsWith(flag + "=", StringComparison.Ordinal)) value = arguments[index][(flag.Length + 1)..];
            else if (arguments[index] == flag && index + 1 < arguments.Length) value = arguments[index + 1];
            if (value is null) continue;
            return value.Trim().ToLowerInvariant() switch
            {
                "people" => HqComposition.People,
                "space" => HqComposition.Space,
                "editorial" or "06" => HqComposition.Editorial,
                _ => HqComposition.Environment
            };
        }
        return HqComposition.Environment;
    }

    /// <summary>Wording added by the headquarters compositions (Group Room and Assembly), in both languages.</summary>
    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> HqText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["decision.choose"] = ("Choose one option above. What it pays and what remains are stated here before anything is paid.",
                "Выберите вариант выше. Здесь появятся сумма и остаток — до любой оплаты."),
            ["photo.rented"] = ("Our rented room", "Наша арендованная комната"),
            ["photo.informal"] = ("Where we meet now", "Где мы собираемся сейчас"),

            ["crew.title"] = ("Who can be there", "Кто сможет прийти"),
            ["crew.available"] = ("{0} members free on {1}", "Свободны {1}: {0}"),
            ["crew.unavailable"] = ("Not free that day · {0}", "В этот день заняты · {0}"),
            ["crew.more"] = ("+{0} more in Assembly", "ещё {0} — в собрании"),
            ["crew.nobody"] = ("No member is free for this fixture.", "На этот матч свободных участников нет."),
            ["crew.no_item"] = ("No fixture decision is open, so nobody is being counted.",
                "Открытых решений по матчам нет — считать участников не для чего."),

            ["ledger.title"] = ("Statement of account · {0}", "Выписка по кассе · {0}"),
            ["ledger.balance"] = ("Balance in the cash box", "Остаток в кассе"),
            ["ledger.option"] = ("Entry", "Статья"),
            ["ledger.paid"] = ("Pays", "Платёж"),
            ["ledger.after"] = ("Leaves", "Остаток"),
            ["ledger.on_record"] = ("Entries on record", "Проведённые записи"),

        };

    private string HqUi(string key, params object[] args) => LocalText(HqText, key, args);

    private bool HasRentedRoom(Organization organization) =>
        _world.HeadquartersTenancyOn(organization.Id, _world.CurrentDate) is not null;

    /// <summary>
    /// Concept 06. The place (the room photograph above the stand plan or the fares) faces the minutes, whose compact head lets
    /// the question, every option and the decision line sit in the first screen at 1280×720. The house follows below.
    /// </summary>
    private void BuildEditorialRoom(Organization organization, (Fixture Fixture, bool Display)? item, List<RoomOption> options,
        IReadOnlyList<Fixture> upcoming, bool rented)
    {
        _roomOptionShape = RoomOptionShape.Row;
        var spread = RoomBand();
        var place = Panel(spread, PlanSpreadStyle(), 1f);
        ((Control)place.GetParent()).SizeFlagsVertical = SizeFlags.ShrinkBegin;
        var minutes = Panel(spread, MinutesStyle(), 1.55f);

        AddRoomPhotograph(place, rented, 176);
        BuildRoomPlace(place, organization, item, options, upcoming);
        BuildMinutesHead(minutes, organization);
        BuildMinutesBody(minutes, organization, item, options, upcoming);
        BuildMinutesTrail(minutes, organization, item, upcoming);

        var house = RoomBand();
        var desk = Panel(house, PlanSpreadStyle(), 1f);
        ((Control)desk.GetParent()).SizeFlagsVertical = SizeFlags.ShrinkBegin;
        BuildHeadquartersDesk(desk, organization, leadingRule: false);
        var premises = Panel(house, PlanSpreadStyle(), 1.55f);
        BuildPremisesDecision(premises, organization, leadingRule: false);
    }

    /// <summary>
    /// Human organization. A dark band shows the room beside the group's name and cash; under it the crew free for the fixture
    /// stands beside the options laid out as cards, so "two free, four needed" is read before any price.
    /// </summary>
    private void BuildPeopleRoom(Organization organization, (Fixture Fixture, bool Display)? item, List<RoomOption> options,
        IReadOnlyList<Fixture> upcoming, bool rented)
    {
        _roomOptionShape = RoomOptionShape.Card;
        var band = RoomBand();
        var photo = Panel(band, PlanSpreadStyle(), 0.8f);
        AddRoomPhotograph(photo, rented, 150);
        var identity = Panel(band, PlanSpreadStyle(), 1.6f);
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 18);
        identity.AddChild(line);
        var names = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        names.AddThemeConstantOverride("separation", 2);
        line.AddChild(names);
        SpreadLabel(names, OrganizationName(organization.Id), 34, TerracePlanView.Stock, serif: true);
        SpreadLabel(names, RoomText("minutes.supporters", ClubTableName(organization.ClubId)), 19, TerracePlanView.Pencil);
        var money = new VBoxContainer();
        money.AddThemeConstantOverride("separation", 0);
        line.AddChild(money);
        var cash = EditorialLabel(money, Money(organization.Cash), 46, TerracePlanView.Stock);
        cash.AutowrapMode = TextServer.AutowrapMode.Off;
        cash.HorizontalAlignment = HorizontalAlignment.Right;
        var unit = OverviewLabel(money, RoomText("minutes.cash_unit"), 18, TerracePlanView.Pencil);
        unit.AutowrapMode = TextServer.AutowrapMode.Off;
        unit.HorizontalAlignment = HorizontalAlignment.Right;
        BuildHeadquartersDesk(identity, organization);

        var main = RoomBand();
        var crew = Panel(main, PlanSpreadStyle(), 1f);
        ((Control)crew.GetParent()).SizeFlagsVertical = SizeFlags.ShrinkBegin;
        var minutes = Panel(main, MinutesStyle(), 1.7f);
        BuildRoomCrew(crew, organization, item, options, upcoming);
        BuildMinutesBody(minutes, organization, item, options, upcoming);
        BuildMinutesTrail(minutes, organization, item, upcoming);

        var house = RoomBand();
        var premises = Panel(house, PlanSpreadStyle(), 1f);
        BuildPremisesDecision(premises, organization, leadingRule: false);
    }

    /// <summary>
    /// The meeting place and its furniture lead into the dated statement and comparable payments.
    /// </summary>
    private void BuildSpatialRoom(Organization organization, (Fixture Fixture, bool Display)? item, List<RoomOption> options,
        IReadOnlyList<Fixture> upcoming, bool rented)
    {
        _roomOptionShape = RoomOptionShape.Entry;
        var spread = RoomBand();
        var side = Panel(spread, PlanSpreadStyle(), 1.5f);
        var statement = Panel(spread, LedgerStyle(), 1.1f);
        ((Control)side.GetParent()).SizeFlagsVertical = SizeFlags.ShrinkBegin;

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 16);
        statement.AddChild(head);
        var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titles.AddThemeConstantOverride("separation", 2);
        head.AddChild(titles);
        BoldLabel(titles, HqUi("ledger.title", MatchDate(_world.CurrentDate)).ToUpper(UiCulture), 17, MutedInk);
        EditorialLabel(titles, OrganizationName(organization.Id), 30, Ink);
        var balance = new VBoxContainer();
        balance.AddThemeConstantOverride("separation", 0);
        head.AddChild(balance);
        var caption = OverviewLabel(balance, HqUi("ledger.balance"), 17, MutedInk);
        caption.AutowrapMode = TextServer.AutowrapMode.Off;
        caption.HorizontalAlignment = HorizontalAlignment.Right;
        var cash = EditorialLabel(balance, Money(organization.Cash), 44, Ink);
        cash.AutowrapMode = TextServer.AutowrapMode.Off;
        cash.HorizontalAlignment = HorizontalAlignment.Right;
        Rule(statement, Ink, 2);
        BuildMinutesBody(statement, organization, item, options, upcoming);
        BuildMinutesTrail(statement, organization, item, upcoming);

        AddRoomPhotograph(side, rented, 320);
        BuildRoomRail(side, organization, item, upcoming);
        BuildHeadquartersDesk(side, organization, leadingRule: false);
        BuildPremisesDecision(side, organization);
    }

    private HBoxContainer RoomBand()
    {
        var band = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        band.AddThemeConstantOverride("separation", 24);
        _overview.AddChild(band);
        return band;
    }

    /// <summary>The photograph follows the actual tenancy on today's date, never an offer or a preview.</summary>
    private void AddRoomPhotograph(VBoxContainer parent, bool rented, int height)
    {
        var photograph = RoomPhotograph(rented, height);
        if (photograph is null) return;
        photograph.Name = "hq-room-photograph";
        if (string.IsNullOrEmpty(photograph.TooltipText)) photograph.TooltipText = HqUi(rented ? "photo.rented" : "photo.informal");
        parent.AddChild(photograph);
    }

    /// <summary>Who is free for the open fixture, from the simulator's own matchday roster, each opening their member profile.</summary>
    private void BuildRoomCrew(VBoxContainer crew, Organization organization, (Fixture Fixture, bool Display)? item,
        IReadOnlyList<RoomOption> options, IReadOnlyList<Fixture> upcoming)
    {
        BuildRoomRail(crew, organization, item, upcoming);
        SpreadLabel(crew, HqUi("crew.title"), 30, TerracePlanView.Stock, serif: true);
        if (item is not { } open)
        {
            SpreadLabel(crew, HqUi("crew.no_item"), 19, TerracePlanView.Pencil);
            BuildRoomPlace(crew, organization, null, options, upcoming, withRail: false);
            return;
        }

        var free = _simulator.ProjectedMatchdayMembers(organization.Id, open.Fixture.Id);
        SpreadLabel(crew, HqUi("crew.available", free.Count, OverviewDate(open.Fixture.Date)), 20, TerracePlanView.Pencil);
        if (open.Display)
        {
            _roomPlanCaption = SpreadLabel(crew, string.Empty, 20, TerracePlanView.Stock, bold: true);
            _roomPlan = new TerracePlanView { CompactPattern = true, UnfilledLabel = Ui("ground-missing"), CustomMinimumSize = new Vector2(0, 150) };
            crew.AddChild(_roomPlan);
        }

        if (free.Count == 0) SpreadLabel(crew, HqUi("crew.nobody"), 20, TerracePresentation.Text);
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", 2);
        crew.AddChild(list);
        const int shown = 8;
        foreach (var id in free.Take(shown))
        {
            var status = organization.Members.TryGetValue(id, out var standing) ? MembershipStatusLabel(standing) : string.Empty;
            PersonButton(list, id, status.Length == 0 ? CharacterName(id) : $"{CharacterName(id)} · {status}", dark: true);
        }
        if (free.Count > shown) SpreadLabel(crew, HqUi("crew.more", free.Count - shown), 18, TerracePlanView.Pencil);

        var busy = organization.Members
            .Where(member => member.Value is not (MembershipStatus.Candidate or MembershipStatus.FormerMember or MembershipStatus.ExpelledMember)
                && !free.Contains(member.Key))
            .Select(member => CharacterName(member.Key)).OrderBy(name => name, StringComparer.CurrentCulture).ToList();
        if (busy.Count > 0) SpreadLabel(crew, HqUi("crew.unavailable", string.Join(", ", busy)), 18, TerracePresentation.QuietText);
    }

    /// <summary>A name that opens the member's profile in the Assembly roster; keyboard and pointer reach it as any button.</summary>
    private Button PersonButton(Container parent, CharacterId id, string text, bool dark)
    {
        var button = AddButton(parent, text, () => OpenMemberProfile(id));
        button.Name = $"hq-person-{id.Value}";
        button.Icon = SupporterMark(id);
        button.AddThemeConstantOverride("icon_max_width", 34);
        button.Alignment = HorizontalAlignment.Left;
        button.SizeFlagsHorizontal = dark ? SizeFlags.Fill : SizeFlags.ShrinkBegin;
        button.ClipText = dark;
        button.AddThemeFontSizeOverride("font_size", dark ? 20 : 19);
        var idle = PaperStyle(dark ? TerracePlanView.Spread : Sheet, dark ? TerracePlanView.Dim : RuleInk, 8, 4);
        idle.SetBorderWidthAll(0);
        idle.BorderWidthLeft = 3;
        var hover = PaperStyle(dark ? TerracePresentation.Hover : new Color("e2d7c6"), dark ? TerracePlanView.Stock : Ink, 8, 4);
        hover.SetBorderWidthAll(0);
        hover.BorderWidthLeft = 3;
        button.AddThemeStyleboxOverride("normal", idle);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", hover);
        using var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = dark ? TerracePresentation.Focus : Burgundy };
        focus.SetBorderWidthAll(2);
        button.AddThemeStyleboxOverride("focus", focus);
        var ink = dark ? TerracePlanView.Stock : Ink;
        foreach (var colour in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color" })
            button.AddThemeColorOverride(colour, ink);
        return button;
    }

    private static StyleBoxFlat LedgerStyle()
    {
        var style = PaperStyle(Sheet, Ink, 30, 24);
        style.BorderWidthTop = 6;
        return style;
    }

    private static StyleBoxFlat CardStyle(bool selected)
    {
        var style = PaperStyle(selected ? new Color("ece4d2") : Sheet, selected ? Ink : RuleInk, 14, 12);
        style.SetBorderWidthAll(selected ? 3 : 1);
        return style;
    }

    private static StyleBoxFlat OptionStyle(RoomOptionShape shape, bool selected) =>
        shape == RoomOptionShape.Card ? CardStyle(selected) : RowStyle(selected);

    /// <summary>The option container for the active shape: a stacked list, a grid of cards, or a ledger with column heads.</summary>
    private Container RoomOptionList(VBoxContainer minutes, int count)
    {
        if (_roomOptionShape == RoomOptionShape.Card)
        {
            var grid = new GridContainer { Columns = Math.Clamp(count, 1, 3), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            grid.AddThemeConstantOverride("h_separation", 12);
            grid.AddThemeConstantOverride("v_separation", 12);
            minutes.AddChild(grid);
            return grid;
        }

        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", 0);
        minutes.AddChild(list);
        if (_roomOptionShape == RoomOptionShape.Entry)
        {
            var header = new HBoxContainer();
            header.AddThemeConstantOverride("separation", 16);
            list.AddChild(header);
            LedgerHeading(header, HqUi("ledger.option"), 0, HorizontalAlignment.Left).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            LedgerHeading(header, HqUi("ledger.paid"), 96, HorizontalAlignment.Right);
            LedgerHeading(header, HqUi("ledger.after"), 96, HorizontalAlignment.Right);
        }
        Rule(list, Ink, 1);
        return list;
    }

    private Label LedgerHeading(Container parent, string text, int width, HorizontalAlignment alignment)
    {
        var label = BoldLabel(parent, text.ToUpper(UiCulture), 16, MutedInk);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.HorizontalAlignment = alignment;
        label.CustomMinimumSize = new Vector2(width, 0);
        return label;
    }
}
