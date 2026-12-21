extends "phase8_crew_route.gd"

# One physical flag, two paid fixtures and two dated assignments. The away
# stand is built only when the visiting-end inspector opens after the match.
func flag_title() -> String:
    if OS.get_cmdline_user_args().has("--long-labels"):
        return choose("Last train from the North Bank platform", "Последняя электричка с Северной трибуны")
    return choose("Last train", "Последний поезд")

func flag_day(game: String, visiting: bool) -> bool:
    if not await click("nav-matchday", true): return false
    var rail := node("fixture-binding")
    if not check(rail != null, "Fixture strip missing"): return false
    for day in rail.find_children("*", "Button", true, false):
        if day.get_meta("fixture_id", "") != game.replace("-", ""): continue
        if not day.button_pressed and not await click_button(day): return false
        for i in 4: await process_frame
        if visiting and not await click("travel-open-end", true): return false
        return true
    return check(false, "Flag booking not found in date strip")

func flag_view(game: String, serial: String, visiting: bool, frame: String) -> bool:
    for i in 5: await process_frame
    var stage := node("matchday-stand-stage")
    var key := serial.replace("-", "")
    if not check(stage != null and stage.is_visible_in_tree() and
        stage.get_meta("fixture_id", "") == game.replace("-", "") and
        stage.get_meta("visiting_view", not visiting) == visiting, "Wrong end or game"): return false
    if not await capture_folio(frame, node("stand-camera-bar")): return false
    if OS.get_cmdline_user_args().has("--long-labels"):
        var label := node("stand-personal-banners") as Label
        if label != null:
            print("LONG LABEL ",label.get_global_rect()," viewport=",label.get_viewport_rect()," pixels=",root.size," lines=",label.get_visible_line_count(),"/",label.get_line_count()," font=",label.get_line_height()," min=",label.get_combined_minimum_size()," clip=",label.clip_text," name=",flag_title() in label.text)
        if not check(label != null and flag_title() in label.text and label.is_visible_in_tree() and
            label.get_visible_line_count() >= label.get_line_count() and
            label.get_viewport_rect().encloses(label.get_global_rect()),
            "The historical flag name was lost or clipped on " + frame): return false
    return check(stage.get_meta("hand_flag_count", -1) == 1 and stage.get_meta("hand_flag_painted", -1) == 1 and
        stage.get_meta("hand_flag_serials", PackedStringArray()) == PackedStringArray([key]) and
        not key in stage.get_meta("rail_serials", PackedStringArray()) and stage.get_meta("rail_painted", 0) == 0,
        "Missing assigned flag, wrong serial or simultaneous rail display on " + frame)

func flag_order(state: Dictionary, initial: Dictionary, visiting: bool) -> bool:
    var cloth: Dictionary = state.Banners[0]
    var option := "away-rail" if visiting else "home-banner"
    var plans: Array = state.MatchdayPlans.filter(func(p): return p.OrganizationId == state.SelectedOrganizationId and p.OptionId == option)
    if not check(state.Banners.size() == 1 and cloth.Id == initial.Id and cloth.Cost == 12 and
        cloth.WidthMetres == 2 and cloth.HeightMetres == 1 and cloth.Material == 0 and
        cloth.TransactionId == initial.TransactionId and cloth.CreationHistoryId == initial.CreationHistoryId
        and cloth.get("Cut") == initial.get("Cut") and cloth.Bookings.size() == 1 and
        cloth.Bookings[0].get("HandFlag", false) and cloth.Condition == (92 if visiting else 100)
        and plans.size() == 1 and plans[0].Outcome == null and plans[0].FixtureId == cloth.Bookings[0].FixtureId,
        "Expected the same 2 × 1 m flag booked by hand against the paid fixture"): return false
    var plan: Dictionary = plans[0]
    return check(state.Transactions.filter(func(t): return t.Id == plan.TransactionId and t.Amount == -plan.Cost).size() == 1
        and state.History.filter(func(h): return h.Type == "BannerBooked" and h.Id == cloth.Bookings[0].HistoryId and cloth.Id in h.RelatedEntityIds and plan.FixtureId in h.RelatedEntityIds).size() == 1,
        "Missing or duplicated transport receipt or banner reservation")

func flag_record(state: Dictionary, reserved: Dictionary, visiting: bool) -> bool:
    var before: Dictionary = reserved.Banners[0]
    var game: String = before.Bookings[0].FixtureId
    var cloth: Dictionary = state.Banners[0]
    var plans: Array = state.MatchdayPlans.filter(func(p): return p.OrganizationId == state.SelectedOrganizationId and p.FixtureId == game)
    var debits: Array = state.Transactions.filter(func(t): return t.Source == state.SelectedOrganizationId and t.Category == "Banner")
    if not check(state.CurrentDate == ("2026-07-24" if visiting else "2026-07-10") and
        state.Banners.size() == 1 and cloth.Id == before.Id and cloth.get("Cut") == before.get("Cut")
        and cloth.Bookings == [] and cloth.Appearances.size() == 1 + int(visiting)
        and cloth.Appearances.slice(0, int(visiting)) == before.Appearances
        and cloth.Condition == (78 if visiting else 92) and plans.size() == 1 and plans[0].Outcome != null and
        debits.size() == 1 and debits[0].Id == cloth.TransactionId and debits[0].Amount == -12,
        "The flag was replaced, charged twice or lost the original outing"): return false
    var shown: Dictionary = cloth.Appearances[-1]
    if not check(shown.FixtureId == game and shown.Date == state.CurrentDate and shown.get("HandFlag", false)
        and shown.Venue == plans[0].Venue and shown.Wear == (14 if visiting else 8)
        and shown.ConditionAfter == cloth.Condition and shown.Carriers == 1 and shown.Assigned.size() == 1
        and shown.Assigned[0] in plans[0].Outcome.AttendeeIds, "Wrong flag holder, wear or appearance mode"): return false
    var records: Array = state.History.filter(func(h): return h.Type == "BannerDisplayed" and cloth.Id in h.RelatedEntityIds and game in h.RelatedEntityIds)
    var memories: Array = state.Memories.filter(func(m): return m.HistoricalEventId == shown.HistoryId)
    return check(records.size() == 1 and records[0].Id == shown.HistoryId and memories.size() == 1
        and memories[0].CharacterId == shown.Assigned[0], "Flag memory belongs to someone else")

func run() -> void:
    var dir := "terrace-flags-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path),
        "Unsafe flag slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign", "Новая кампания")) or not await bench(): return
    if not await make_cloth(flag_title(), choose("NORTH", "СЕВЕР"), 2): return
    if not await click("banner-open-booking", true) or not await click("matchday-book-on-ticket-home-banner", true): return
    if not await bench(): return
    var hand := find_button("banner-hand-flag", true)
    var rail := find_button("banner-book", true)
    if not check(hand != null and not hand.disabled and rail != null and not rail.disabled,
        "A small cloth should offer both a rail and a handheld booking"): return
    if not await capture_folio("01-flag.png", hand) or not await click_button(hand): return
    var paid := await read_pointer_save()
    var initial: Dictionary = paid.Banners[0]
    if not flag_order(paid, initial, false): return
    var home: String = initial.Bookings[0].FixtureId
    if not await flag_day(home, false) or not await flag_view(home, initial.Id, false, "02-forecast.png"): return
    if not await click("campaign-advance-fixture", true): return
    var played := await read_pointer_save()
    if not flag_record(played, paid, false) or not await flag_view(home, initial.Id, false, "03-home.png"): return
    if not await reload_career() or not check(await read_pointer_save() == played, "Home record changed on load"): return
    if not await click("nav-matchday", true) or not await click(choose("24 Jul", "24 июля"), false, true): return
    if not await click("travel-preview-away-rail", true) or not await click("travel-pay-away-rail", true): return
    if not await bench() or not await click("banner-hand-flag", true): return
    var train := await read_pointer_save()
    if not flag_order(train, initial, true) or not check(train.Banners[0].Appearances == played.Banners[0].Appearances,
        "Booking the flag away changed the home appearance"): return
    var away: String = train.Banners[0].Bookings[0].FixtureId
    if not await flag_day(away, false) or not await capture_folio("04-rail.png", node("matchday-ticket-title")): return
    if not await click("campaign-advance-fixture", true): return
    var final := await read_pointer_save()
    if not flag_record(final, train, true) or not await click("travel-open-end", true): return
    if not await flag_view(away, initial.Id, true, "05-away.png"): return
    if not await reload_career() or not await flag_day(away, true): return
    if not await flag_view(away, initial.Id, true, "06-reloaded.png"): return
    if not check(await read_pointer_save() == final, "Reviewing the visiting end repeated billing or flag wear"): return
    if not await inspect_cloths(final, "07"): return
    if OS.get_cmdline_user_args().has("--restore-cloth"):
        if not await bench() or not await click("banner-restore",true): return
        var repaired := await read_pointer_save()
        var piece: Dictionary = repaired.Banners[0]
        if not check(piece.Condition==100 and piece.Restorations.size()==1 and
            repaired.Transactions.size()==final.Transactions.size()+1 and
            piece.Trail.slice(0,-1)==final.Banners[0].Trail and piece.Trail.back().HistoryId==piece.Restorations[0].HistoryId.Value,
            "Missing payment or conservation trail"): return
        for key in ["Id","Name","Cut","Material","OwnerId","CreatorId","CreationHistoryId","TransactionId","Appearances"]:
            if not check(piece[key]==final.Banners[0][key],"Conservation rewrote "+key): return
        var bill: Dictionary = repaired.Transactions.back()
        var repair: Dictionary = piece.Restorations[0]
        if not check(bill.Id==repair.TransactionId and bill.Amount==-repair.Cost and repair.Cost==5 and repair.Cost<piece.Cost and
            bill.Date==repair.On and repair.PreviousCondition==78 and repair.RestoredCondition==100 and
            find_button("banner-restore",true)==null,"Double charge or mismatched conservation receipt"): return
        if not await reload_career() or not await inspect_cloths(repaired,"08"): return
        print("GODOT CLOTH CONSERVATION PASS condition=100 payments=1 uses=2")
    var marker := "LONG FLAG" if OS.get_cmdline_user_args().has("--long-labels") else "FLAGS"
    print("GODOT ", marker, " PASS ", choose("EN", "RU"), " ", root.size, " made=12 home=1 away=1 condition=78 reload=2")
    root.close_requested.emit()
