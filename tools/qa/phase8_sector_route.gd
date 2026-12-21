extends "phase8_personal_stand_route.gd"

# Seed: homeplace333/paid.json. Each run uses its own copy of the same ticket.
# Default Public, --gallery or --level. --release gives the Level seat back.
func sector_position(stage: Control, sector: String, released: bool) -> bool:
    var alone := int(not released)
    if not check(stage.get_meta("known_group", -1) == 3 - alone and
        stage.get_meta("known_independent", -1) == alone and stage.get_meta("known_entries", -1) == 3 and
        stage.get_meta("ordinary_place", -1) == alone and stage.get_meta("background_marks", 0) > 0 and
        stage.get_meta("ordinary_section", "missing") == ("" if released else sector) and
        stage.get_meta("crowd_is_illustrative", false), "Wrong known admissions or ordinary spectator"): return false
    if released: return true
    var depth := float(stage.get_meta("ordinary_row", -1.0))
    match sector:
        "Gallery": return check(depth >= 0.08 and depth < 0.46, "Gallery row outside upper tiers: " + str(depth))
        "Public": return check(depth >= 0.46 and depth < 0.76, "Public row outside middle tiers: " + str(depth))
        "Level": return check(depth >= 0.76 and depth <= 1.0, "Step-free row outside lower tiers: " + str(depth))
    return check(false, "Unknown home section")

func contribution(before: Dictionary) -> bool:
    var args := OS.get_cmdline_user_args()
    var released := args.has("--release")
    var sector := "Level" if released or args.has("--level") else ("Gallery" if args.has("--gallery") else "Public")
    var caption := choose("Public stand", "Зрительская трибуна")
    if sector == "Level": caption = choose("Step-free", "Без ступеней")
    if sector == "Gallery": caption = choose("Photo gallery", "Фотогалерея")
    var holder: String = before.PersonalCareer.CharacterId.Value
    var group: String = before.SelectedOrganizationId
    var ticket: Dictionary = before.PersonalCareer.Trips[0]
    var game: String = ticket.FixtureId.Value
    if not check(before.CurrentDate == "2026-07-05" and ticket.Cost == 22 and ticket.Result == null and
        ticket.get("Place") == null, "Expected an unused home ticket before the July 10 match"): return false
    if not await click("post-" + game, true) or not await click("end-mine-" + sector.to_lower(), true): return false
    var held := await read_pointer_save()
    var place: Dictionary = held.PersonalCareer.Trips[0].Place
    if not check(place.Number == 1 and place.Section == ["Public", "Gallery", "Level"].find(sector) and
        place.get("Released") == null and held.MatchdayPlans == before.MatchdayPlans and
        held.Transactions == before.Transactions, "Invalid private exchange or new charge"): return false
    if not await reload_career() or not await click("post-" + game, true): return false
    var stub := platform_control("end-mine-stub") as Label
    if not check(stub != null and caption in stub.text, "Seat name lost on the private ticket"): return false
    if not await capture_folio("01-issued.png", stub): return false
    if released and not await click("end-mine-release", true): return false
    if not await click("campaign-advance-week", true): return false
    var settled := await read_pointer_save()
    var paid: Dictionary = settled.PersonalCareer.Trips[0]
    var party: Array = settled.MatchdayPlans.filter(func(p): return p.OrganizationId == group and p.FixtureId == game)
    var own: Array = settled.PassportStamps.filter(func(t): return t.FixtureId == game and t.CharacterId == holder)
    var fares: Array = settled.Transactions.filter(func(t): return t.Source == holder and t.Category == "Personal: Home ticket")
    if not check(settled.CurrentDate == "2026-07-12" and paid.Id == ticket.Id and paid.Result == int(released) and
        paid.Place.Section == place.Section and (paid.Place.get("Released") != null) == released and
        party.size() == 1 and party[0].Outcome.AttendeeIds.size() == (3 if released else 2) and
        party[0].Outcome.AttendeeIds.has(holder) == released and own.size() == 1 and
        own[0].get("PersonalTripId") == (null if released else ticket.Id.Value) and
        fares.size() == 1 and fares[0].Id == ticket.TransactionId and fares[0].Amount == -ticket.Cost,
        "Seat exchange duplicated the fare, the stamp or the group attendee"): return false

    if not await reload_career() or not await click("campaign-career-mode", true): return false
    if not await click("nav-matchday", true): return false
    var found := false
    for b in node("fixture-binding").find_children("*", "Button", true, false):
        if b.get_meta("fixture_id", "") == game.replace("-", ""):
            if not b.button_pressed and not await click_button(b): return false
            found = true
            break
    for i in 4: await process_frame
    var stage := platform_control("matchday-stand-stage")
    var gate := platform_control("stand-gate-record") as Label
    var seats := platform_control("end-group-seats")
    if not check(found and stage != null and stage.get_meta("fixture_id", "") == game.replace("-", "") and
        seats != null and seats.get_meta("entered", -1) == int(not released),
        "The historical fixture did not retain the seat scan"): return false
    if not check((gate != null and caption in gate.text) != released, "Historical gate has the wrong section"): return false
    if not await capture_folio("02-history.png", gate if gate != null else seats): return false
    if not await click("stand-open-review", true): return false
    for i in 5: await process_frame
    var window := current_scene.find_child("stand-review", true, false) as Window
    if not check(window != null and window.visible and window.is_ancestor_of(stage),
        "Review lost the selected historical stage"): return false
    var evidence := window.find_child("review-gate-record", true, false) as Label
    if not check((evidence != null and caption in evidence.text) != released and
        (evidence == null or (evidence.is_visible_in_tree() and gate != null and evidence.text == gate.text and
        Rect2(Vector2.ZERO, window.size).encloses(evidence.get_global_rect()))),
        "Review gate label is wrong or clipped"): return false
    if window.get_meta("playing", false): await review_key(window, KEY_SPACE)
    var depth := -1.0
    var played := false
    for i in 3:
        if not await review_action(window, "review-next"): return false
        for frame in 5: await process_frame
        var moment := str(window.get_meta("moment", ""))
        if not check(not window.get_meta("playing", true) and (i != 0 or moment == "Entrance"),
            "Review skipped entrance or resumed during seat inspection"): return false
        if not sector_position(stage, sector, released): return false
        if i == 0:
            depth = float(stage.get_meta("ordinary_row", -1.0))
            if not await capture("03-entrance.png"): return false
        elif not released and not check(is_equal_approx(float(stage.get_meta("ordinary_row")), depth),
            "An ordinary spectator changed rows during the match"): return false
        if moment == "Play":
            played = true
            if not await capture("04-play.png"): return false
            break
    if not check(played, "No live play after entrance"): return false
    if not await review_action(window, "review-close"): return false
    for i in 4: await process_frame
    var after := await read_pointer_save()
    if not check(after.Transactions == settled.Transactions and after.PassportStamps == settled.PassportStamps and
        after.MatchdayPlans == settled.MatchdayPlans and after.PersonalCareer.Trips == settled.PersonalCareer.Trips and
        after.History == settled.History, "Review mutated admission, payment or records"): return false
    print("SECTOR ROW ", depth)
    print("GODOT SECTOR PASS ", choose("EN", "RU"), " ", root.size, " sector=", sector,
        " released=", int(released), " entries=3")
    return true
