extends "phase8_match_sky_route.gd"

# From the paid 10 July show, follow the calendar to the next home match.
# A load may focus the next away game. Walk the three visible date posts back
# to the requested home date instead of setting the client's active fixture.
func choose_home(game: Dictionary) -> bool:
    var fid: String = game.Id.replace("-", "")
    if not await click("nav-matchday", true): return false
    for attempt in 5:
        var rail := node("fixture-binding")
        if not check(rail != null, "Missing date binding"): return false
        var first: Button
        for b in rail.find_children("*", "Button", true, false):
            if not b.has_meta("fixture_id"): continue
            if first == null: first = b
            if b.get_meta("fixture_id") != fid: continue
            if not b.button_pressed and not await click_button(b): return false
            for i in 3: await process_frame
            var stage := node("matchday-stand-stage")
            return check(stage != null and stage.get_meta("fixture_id", "") == fid and
                not stage.get_meta("visiting_view", true), "Wrong game or end after selecting "+game.Date)
        if first == null or first.button_pressed or not await click_button(first): break
    return check(false, "Home fixture not reachable "+game.Date)

func match_result_id(state: Dictionary, game: Dictionary) -> String:
    var linked := [game.Id, game.HomeClubId, game.AwayClubId]
    var results: Array = state.History.filter(func(h): return h.Type == "FixtureResult" and h.Date == game.Date and h.RelatedEntityIds == linked)
    return results[0].Id.replace("-", "") if results.size() == 1 else ""

func stage_facts() -> Dictionary:
    var stage := node("matchday-stand-stage")
    var menu := node("matchday-light") as OptionButton
    if stage == null or menu == null or menu.selected != 6 or not stage.get_meta("fixture_light", false): return {}
    return {"venue": stage.get_meta("preview_venue", ""), "sky": stage.get_meta("fixture_sky", ""),
        "hour": stage.get_meta("fixture_hour", -1), "seed": stage.get_meta("event_seed", -1),
        "occasion": stage.get_meta("occasion", ""), "density": stage.get_meta("public_fraction", -1.0),
        "holders": stage.get_meta("known_holders", -1), "extent": stage.get_meta("coverage", -1.0)}

func check_score(state: Dictionary, game: Dictionary) -> bool:
    var target := node("stand-score-source") as Button
    var source := match_result_id(state, game)
    return check(target != null and not source.is_empty() and target.get_meta("source", "") == source
        and ("%d–%d" % [game.Result.HomeGoals, game.Result.AwayGoals]) in target.text,
        "Result link differs from simulation on "+game.Date)

func reaction(game: Dictionary, image: String, printed: bool) -> bool:
    if not await click("stand-open-review", true): return false
    for i in 4: await process_frame
    var window := current_scene.find_child("stand-review", true, false) as Window
    var stage := node("matchday-stand-stage")
    var beat := node("review-moment") as OptionButton
    var home: int = game.Result.HomeGoals
    var away: int = game.Result.AwayGoals
    var expected := 8 if home > away else (3 if home == away else 6)
    if not check(window != null and window.visible and beat != null and stage != null and
        beat.item_count == 7 + int(printed) + int(home > 0) + int(away > 0),
        "Wrong number of moments for the recorded goals and print"): return false
    if not await sky_pick(beat, beat.item_count-2): return false
    if not check(window.get_meta("moment") == "Whistle", "Missing final whistle"): return false
    if not await gate_button(window, "review-next"): return false
    for i in 4: await process_frame
    if not check(window.get_meta("moment") == "Response" and stage.get_meta("crowd_mood") == expected
        and stage.get_meta("night") and stage.get_meta("visible_extent") == 0.0,
        "Goal response or night scene wrong on "+game.Date): return false
    if not image.is_empty() and not await capture(image): return false
    if not await gate_button(window, "review-close"): return false
    for i in 4: await process_frame
    return true

func capacity(before: Dictionary) -> bool:
    var wet := OS.get_cmdline_user_args().has("--rain")
    var july: Dictionary = before.Fixtures[0]
    var next: Array = before.Fixtures.filter(func(f): return f.HomeClubId == july.HomeClubId and f.Date == "2026-08-07")
    if not check(next.size() == 1 and next[0].Result == null and july.Date == "2026-07-10"
        and july.Result.HomeGoals == 3 and july.Result.AwayGoals == 1, "Expected the completed July show"): return false
    var club: Dictionary = before.Clubs.filter(func(c): return c.Id == july.HomeClubId)[0]
    var site: String = july.get("VenueId", club.HomeVenueId)
    if not check(site == next[0].get("VenueId", club.HomeVenueId) and
        before.Venues.any(func(v): return v.Id == site and v.Name == "North Bank Ground"), "Not the same ground"): return false
    if not await choose_home(july) or not check_score(before, july): return false
    var original := stage_facts()
    if not check(not original.is_empty() and not original.venue.is_empty() and original.hour == 19 and
        original.sky == ("Rain" if wet else "Clear") and original.holders == 2 and original.extent == 1.0,
        "July conditions or paid deployment missing"): return false
    if not await capture_folio("01-july.png", node("stand-camera-bar")) or not await reaction(july, "02-win.png", true): return false

    if not await choose_home(next[0]): return false
    var forecast := stage_facts()
    if not check(not forecast.is_empty() and forecast.venue == original.venue and forecast.sky == "Cloud"
        and forecast.hour == 20 and forecast.seed != original.seed and node("stand-score-source") == null,
        "August forecast reused the July result or venue changed"): return false
    if not await capture_folio("03-forecast.png", node("stand-camera-bar")): return false
    for i in 4:
        if not await click("campaign-advance-week", true): return false
    var settled := await read_pointer_save()
    var august: Dictionary = settled.Fixtures.filter(func(f): return f.Id == next[0].Id)[0]
    if not check(settled.CurrentDate == august.Date and august.Result != null and august.Result.HomeGoals == (0 if wet else 3)
        and august.Result.AwayGoals == (0 if wet else 4) and settled.Choreographies[0] == before.Choreographies[0],
        "Wrong settled date, score or original print"): return false
    if not await choose_home(august) or not check_score(settled, august): return false
    var later := stage_facts()
    if not check(not later.is_empty() and later.venue == original.venue and later.sky == forecast.sky
        and later.hour == forecast.hour and later.seed == forecast.seed and later.extent == 0.0
        and match_result_id(settled, august) != match_result_id(before, july), "August reused the old home display"): return false
    print("SAME GROUND ", original, " / ", later)
    if not await capture_folio("04-august.png", node("stand-camera-bar")) or not await reaction(august, "05-reaction.png", false): return false
    if not await reload_career(): return false
    if not await choose_home(august) or not check_score(settled, august) or not check(stage_facts() == later,
        "August conditions changed on reload"): return false
    if not await reaction(august, "", false): return false
    if not await choose_home(july) or not check_score(before, july) or not check(stage_facts() == original,
        "Earlier attendance, weather or design changed after August"): return false
    if not await reaction(july, "06-original.png", true): return false
    var after := await read_pointer_save()
    if not check(after.Transactions == settled.Transactions and after.History == settled.History
        and after.MatchdayPlans == settled.MatchdayPlans and after.Fixtures == settled.Fixtures
        and after.Choreographies == settled.Choreographies, "A visit to an earlier result changed settlement"): return false
    print("GODOT GROUND RETURN PASS ", choose("EN","RU"), " ", root.size,
        " score=3-1/", "0-0 response=8/3" if wet else "3-4 response=8/6", " reload=1")
    return true
