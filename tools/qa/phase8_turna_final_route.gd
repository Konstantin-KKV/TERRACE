extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var games:Array=before.Fixtures.filter(func(f):return f.Id.begins_with("8e0b0000-"))
    var final:Dictionary=games.back()
    if not check(before.FormatVersion==142 and before.CircuitOrigin.Key=="terrace-turna" and games.size()==5 and
        final.Result==null and final.Date=="2027-05-23" and final.VenueId!=null and
        before.History.filter(func(h):return h.Type=="PromotionPlayoffDraw").size()==3,"Missing neutral final"):return false
    if not await click("nav-world",true):return false
    var line:=node("promotion-status") as Label
    if not check(line!=null and choose("Waiting","ждёт") in line.text and node("promotion-game-5")!=null,
        "Third place must wait for the other finalist"):return false
    if not await capture_folio("01-before.png",line):return false
    if not await click("promotion-game-5",true) or not await click("match-programme",true):return false
    var venue:=node("programme-venue") as Label
    if not check(venue!=null and choose("NEUTRAL GROUND","НЕЙТРАЛЬНОЕ ПОЛЕ") in venue.text,"Final venue lost"):return false
    if not check(text_visible(choose("Local bus","Рейсовый автобус")) and not text_visible(choose("Train ·","Поезд ·")),
        "Wrong public fare at the neutral ground"):return false
    if not await capture_folio("02-final.png",node("programme-origin")):return false
    var solo:=OS.get_cmdline_user_args().has("--single-seat")
    if solo:
        if not await click("match-programme",true):return false
        if not await click("travel-preview-playoff-seat",true):return false
        if not check(text_visible(choose("Only one travels","Едет один человек")) and
            find_button("travel-pay-shared-bus",true)==null and find_button("travel-pay-playoff-seat",true)!=null,
            "The original treasury only covers one seat"):return false
        if not await capture_folio("02a-seat.png",node("travel-departure-board")):return false
        if not await click("travel-pay-playoff-seat",true):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await click("nav-world",true):return false
    var after:=read_slot()
    var seasons:Array=after.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-000b"))
    var moved:Array=after.History.filter(func(h):return h.Type=="LeagueDivisionChanges")
    line=node("promotion-status") as Label
    if not check(seasons.size()==4 and seasons[1].FixtureIds.size()==380 and seasons[2].FixtureIds.size()==306 and
        seasons[3].FixtureIds.size()==380 and moved.size()==1 and after.Fixtures.any(func(f):return f.Id==final.Id and f.Result!=null) and
        seasons[2].ParticipantClubIds.has(final.AwayClubId) and not seasons[2].ParticipantClubIds.has(final.HomeClubId) and
        line!=null and choose("Promoted","выходит") in line.text,"Wrong winner or altered table after reload"):return false
    if not await capture_folio("03-winner.png",line):return false
    var plans:Array=after.MatchdayPlans.filter(func(p):return p.OrganizationId==before.SelectedOrganizationId and p.FixtureId==final.Id)
    if not solo and not check(plans.is_empty(),"An unconfirmed fare became a real ticket"):return false
    if solo:
        if not check(plans.size()==1 and plans[0].OptionId=="playoff-seat" and plans[0].Capacity==1 and
            is_equal_approx(plans[0].Cost,27.84) and plans[0].Outcome.AttendeeIds.size()==1 and plans[0].Outcome.LeftBehindIds.size()==3 and
            after.Transactions.filter(func(t):return t.Id==plans[0].TransactionId and t.Amount==-plans[0].Cost).size()==1,
            "Wrong single receipt or group attendance"):return false
        if not await click("promotion-game-5",true) or not await click("match-programme",true):return false
        if not check(text_visible(choose("Representing the group","От группы приехал один человек")),
            "Missing matchday witness"):return false
        if not await capture_folio("04-stand.png",node("programme-origin")):return false
        print("GODOT PLAYOFF SEAT PASS ",choose("EN","RU")," ",root.size," travelled=1 missed=3 paid=27.84 reload=1")
    print("GODOT TURNA FINAL PASS ",choose("EN","RU")," ",root.size," promoted=4 games=5 reload=1")
    return true
