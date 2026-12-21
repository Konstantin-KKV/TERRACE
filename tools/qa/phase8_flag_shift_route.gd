extends "phase8_flags_route.gd"

# A real 2 m flag and a paid display share a home fixture. Both arrivals
# support the display. The first is also the booked flag carrier.
func shift_order(layout: String) -> bool:
    if not await click(choose("Bookings, partners and designs for any fixture",
        "Бронь, партнёры и эскизы по матчам"),false,true): return false
    var partner := node("matchday-display-partner-picker") as OptionButton
    if not check(partner != null and partner.item_count > 0, "Missing solo display option"): return false
    partner.select(0)
    partner.item_selected.emit(0)
    var picker := node("matchday-layout-picker") as OptionButton
    if not check(picker != null and picker.is_visible_in_tree(), "Missing layout selection"): return false
    for i in picker.item_count:
        if str(picker.get_item_metadata(i)) != layout: continue
        picker.select(i)
        picker.item_selected.emit(i)
        for frame in 3: await process_frame
        if not await capture_folio("01-order.png",node("home-order-sheet")): return false
        return await click("matchday-choreography-commit",true)
    return check(false,"The paid display is unavailable: " + layout)

func shift_press(window: Window, key: String) -> bool:
    var action := window.find_child(key,true,false) as Button
    if not check(action != null and not action.disabled and action.is_visible_in_tree(), "Missing " + key): return false
    action.grab_focus()
    await process_frame
    if not check(window.gui_get_focus_owner() == action, "No review focus for " + key): return false
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        window.push_input(event)
        await process_frame
    for i in 5: await process_frame
    if OS.get_cmdline_user_args().has("--qa-draw"): RenderingServer.force_draw(false)
    return true

func shift_stage(stage: Control, serial: String, deployed: bool, cards: bool) -> bool:
    var key := serial.replace("-","")
    var extent := (0.5 if cards else 1.0) if deployed else 0.0
    if not cards or not deployed:
        if not check(stage.get_meta("panel_lower_lines",0)==0 and stage.get_meta("panel_lower_cuts",0)==0 and
            stage.get_meta("panel_lower_grips",0)==0,"A card line remained during a flag or an empty replay moment"): return false
    if not check(stage.get_meta("hand_flag_count",-1) == 1 and stage.get_meta("hand_flag_shared",-1) == 1 and
        stage.get_meta("hand_flag_serials",PackedStringArray()) == PackedStringArray([key]) and
        not key in stage.get_meta("rail_serials",PackedStringArray()) and stage.get_meta("rail_painted",0) == 0 and
        stage.get_meta("hand_flag_painted",-1) == int(not deployed),
        "Paid flag vanished, moved to the rail or competed for an occupied pair of hands"): return false
    return check(stage.get_meta("rendered_people",-1) == 2 and stage.get_meta("positioned_holders",-1) == 2 and
        absf(float(stage.get_meta("visible_extent",-1.0))-extent) < 0.01 and
        stage.get_meta("deployed_cells",-1) == (24 if deployed else 0) and
        stage.get_meta("visible_gripping_hands",-1) == (4 if deployed else 0) and
        stage.get_meta("handheld_flags",-1) == (2 if deployed and not cards else 0) and
        stage.get_meta("fixed_flag_sockets",-1) == (22 if deployed and not cards else 0),
        "Display coverage, crew or rigging changed while switching duties")

func shift_review(game: String, serial: String, cards: bool) -> bool:
    if not await flag_day(game,false): return false
    var stage := node("matchday-stand-stage")
    var note := node("stand-flag-rotation") as Label
    if not check(stage != null and stage.is_visible_in_tree() and not stage.get_meta("visiting_view",true) and
        stage.get_meta("fixture_id","") == game.replace("-","") and note != null and note.is_visible_in_tree() and
        choose("before and after","до и после") in note.text.to_lower(),
        "No duty rotation on the recorded home game"): return false
    if not await capture_folio("02-record.png",node("stand-camera-bar")): return false
    if not shift_stage(stage,serial,true,cards) or not await click("stand-open-review",true): return false
    for i in 4: await process_frame
    var window := current_scene.find_child("stand-review",true,false) as Window
    if not check(window != null and window.visible and window.is_ancestor_of(stage) and
        window.get_meta("moment","") == "Arrival", "Review lost the paid home display"): return false
    if window.get_meta("playing",false) and not await shift_press(window,"review-play"): return false
    var feet := PackedVector2Array()
    var heights := PackedFloat32Array()
    for item in [["Entrance","03-entrance.png"],["Display","04-display.png"],["Play","05-play.png"]]:
        if not await shift_press(window,"review-next"): return false
        if not check(window.get_meta("moment","") == item[0] and not window.get_meta("playing",true),
            "Wrong replay moment at " + item[0]): return false
        if not shift_stage(stage,serial,item[0] == "Display",cards): return false
        if feet.is_empty():
            feet = stage.get_meta("holder_feet",PackedVector2Array())
            heights = stage.get_meta("holder_heights",PackedFloat32Array())
            if not check(feet.size() == 2 and heights.size() == 2 and feet[0].distance_to(feet[1]) > heights[0],
                "Two distinct holders were not visible"): return false
        elif not check(stage.get_meta("holder_feet") == feet and stage.get_meta("holder_heights") == heights,
            "The flag carrier moved to a different position during the lift"): return false
        if not await capture(item[1]): return false
    if not await shift_press(window,"review-close"): return false
    return check(not is_instance_valid(window) or not window.visible,"Review stayed open") and shift_stage(stage,serial,true,cards)

func run() -> void:
    var dir := "terrace-flag-shift-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path),
        "Unsafe flag rotation slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var cards := OS.get_cmdline_user_args().has("--partial")
    var layout := "card-stripes" if cards else "coordinated-flags"
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")) or not await bench(): return
    if not await make_cloth(flag_title(),choose("NORTH","СЕВЕР"),2): return
    if not await click("banner-open-booking",true) or not await click("matchday-book-on-ticket-home-banner",true): return
    if not await bench() or not await click("banner-hand-flag",true): return
    var booked := await read_pointer_save()
    var flag: Dictionary = booked.Banners[0]
    if not flag_order(booked,flag,false): return
    var home: String = flag.Bookings[0].FixtureId
    if not await flag_day(home,false) or not await shift_order(layout): return
    var paid := await read_pointer_save()
    if not check(paid.Choreographies.size() == 1 and paid.Banners == booked.Banners and
        paid.MatchdayPlans == booked.MatchdayPlans,"The choreography replaced an existing booking"): return
    var order: Dictionary = paid.Choreographies[0]
    var costs: Array = paid.Transactions.filter(func(t): return t.Source == paid.SelectedOrganizationId and t.Category == "Choreography")
    if not check(order.LayoutId == layout and order.FixtureId == home and order.Outcome == null and
        order.Cost == (140 if cards else 60) and order.MinimumParticipants == (4 if cards else 2) and
        costs.size() == 1 and costs[0].Id == order.TransactionId and costs[0].Amount == -order.Cost,
        "Expected one paid display on the same home plan"): return
    if not await reload_career() or not check(await read_pointer_save() == paid,"Pending orders changed on load"): return
    if not await click("campaign-advance-fixture",true): return
    var played := await read_pointer_save()
    if not flag_record(played,paid,false): return
    var appearance: Dictionary = played.Banners[0].Appearances[0]
    var parties: Array = played.MatchdayPlans.filter(func(p): return p.OrganizationId == paid.SelectedOrganizationId and p.FixtureId == home)
    var shows: Array = played.Choreographies.filter(func(c): return c.Id == order.Id)
    if not check(parties.size() == 1 and parties[0].Outcome.AttendeeIds.size() == 2 and shows.size() == 1 and
        shows[0].Outcome != null and shows[0].Outcome.Result == (1 if cards else 2) and
        shows[0].Outcome.OrganizerParticipantIds == parties[0].Outcome.AttendeeIds and
        shows[0].Outcome.PartnerParticipantIds == [] and appearance.Assigned == [parties[0].Outcome.AttendeeIds[0]] and
        played.Transactions.filter(func(t): return t.Source == paid.SelectedOrganizationId and t.Category == "Choreography") == costs,
        "The named bearer did not share the real display, or settlement changed the payment"): return
    if not await reload_career() or not await shift_review(home,flag.Id,cards): return
    if not check(await read_pointer_save() == played,"Replaying the flag and display mutated the saved campaign"): return
    print("GODOT FLAG SHIFT PASS ",choose("EN","RU")," ",root.size," layout=",layout,
        " holders=2 painted=1/0/1 wear=8 reload=2")
    root.close_requested.emit()
