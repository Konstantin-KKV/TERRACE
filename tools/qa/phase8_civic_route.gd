extends "career_path_route.gd"

# Seed 2 is a paired admission control. No game state is seeded except via the start menu.
func rules() -> bool:
    if node("access-inquiry") != null and node("access-inquiry").is_visible_in_tree(): return true
    if not await click("nav-world",true): return false
    return await click("world-open-rules",true)

func run() -> void:
    var isolated := "terrace-civic-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path),"Unsafe civic slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Missing menu"): return
    await scene_changed
    (node("start-setup") as FoldableContainer).folded = false
    var selector := node("start-format") as OptionButton
    var civic := -1
    for i in selector.item_count:
        if selector.get_item_text(i) == choose("Pilot · civic life","Пилот · жизнь страны"): civic = i
    if not check(civic >= 0 and not node("start-civic-pace").visible,"Unexpected civic defaults"): return
    selector.select(civic)
    selector.item_selected.emit(civic)
    (node("start-seed") as LineEdit).text = "2"
    for frame in 4: await process_frame
    if not check(node("start-civic-pace").is_visible_in_tree() and (node("start-civic-pace") as OptionButton).selected == 1,
        "No institutional pacing control"): return
    if not await capture("01-start.png") or not await click("start-new",true): return
    if not await click("nav-world",true) or not await click("world-open-chronicle",true): return
    if not await capture("02-opening.png"): return
    if not await click("civic-country-1",true) or not await capture("03-neighbour.png"): return
    if not await click("world-open-rules",true) or not await click("ownership-follow",true): return
    if not await click("civic-hearing-source",true) or not await click("civic-access",true): return
    for i in 3:
        if not await click("campaign-advance-week",true): return
    if not await rules(): return
    var ruling := find_button("access-ruling",true)
    if not check(ruling != null and not ruling.get_meta("effective"),"No transitional period"): return
    if not await capture_folio("04-hearing.png",ruling): return
    var first := await read_pointer_save()
    if not check(first.FormatVersion >= 80 and first.CivicLife.size() == 2 and
        first.ClubTransitions[0].AccessReviews[0].Decision.After == 5,"Unexpected initial ruling"): return
    if not await reload_career() or not await rules(): return
    for i in 2:
        if not await click("campaign-advance-week",true): return
    if not await rules(): return
    if not check(find_button("access-ruling",true).get_meta("effective"),"Ruling did not come into force"): return
    if not await click("nav-matchday",true) or not await click("matchday-book-on-ticket-home-banner",true): return
    if not await click("campaign-advance-fixture",true): return
    var paid := await read_pointer_save()
    var plans: Array = paid.MatchdayPlans.filter(func(p): return p.OrganizationId == paid.SelectedOrganizationId and p.Outcome != null)
    if not check(plans.size() == 1 and plans[0].Outcome.AttendeeIds.size() == 2 and plans[0].Cost > 0,
        "Lifted admission did not lead to two real entries"): return
    if not await capture("05-visit.png"): return
    for i in 8:
        if not await click("campaign-advance-week",true): return
    if not await click("nav-world",true) or not await click("world-open-chronicle",true): return
    var year := node("civic-year") as OptionButton
    if not check(year.item_count == 2,"Missing first October review"): return
    year.select(0)
    year.item_selected.emit(0)
    for frame in 4: await process_frame
    if not await capture("06-october.png"): return
    var current := str(node("civic-publication").get_meta("source"))
    if not await click("civic-prior-hearing",true): return
    if not check(str(node("civic-publication").get_meta("source")) == first.CivicLife[0].Record.Value,
        "Consultation did not return to its original dated context"): return
    year = node("civic-year") as OptionButton
    year.select(0)
    year.item_selected.emit(0)
    for frame in 4: await process_frame
    if not await click("civic-record",true): return
    var document := node("archive-open-document")
    if not check(document != null and document.is_visible_in_tree() and
        str(document.get_meta("history_id","")) == current.replace("-",""),"Wrong chronicle archive document"): return
    if not await capture_folio("07-archive.png",document): return
    var final := await read_pointer_save()
    if not check(final.CivicLife.size() == 4 and final.CivicLife[2].Previous == first.CivicLife[0].Record and
        final.CivicLife[2].Signals.Admissions >= 2 and final.CivicLife[3].Previous == first.CivicLife[1].Record,
        "Lost receipts or countries crossed"): return
    if not await reload_career() or not await click("nav-world",true) or not await click("world-open-chronicle",true): return
    if not check((node("civic-year") as OptionButton).item_count == 2,"Reload lost the October review"): return
    print("GODOT CIVIC PASS ",choose("EN","RU")," ",root.size," independently dated reviews, two admitted and reload")
    root.close_requested.emit()
