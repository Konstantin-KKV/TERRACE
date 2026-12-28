extends "career_path_route.gd"

func saturday() -> bool:
    if not await click("read-city-life",true): return false
    var list := node("city-calendar") as ItemList
    if not check(list != null and list.item_count > 0,"No home schedule"): return false
    list.grab_focus()
    await step(KEY_HOME)
    for i in list.item_count:
        if list.get_item_text(list.get_selected_items()[0]).begins_with("11.07"):
            for frame in 4: await process_frame
            return true
        await step(KEY_DOWN)
    return check(false,"July 11 missing")

func run() -> void:
    var dir := "terrace-town-schedule-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path),"Private slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Missing menu"): return
    await scene_changed
    await process_frame
    if not await career_open("Nikita Lebedev") or not await click("campaign-advance-week",true): return
    if not await saturday(): return
    var link := node("city-sport") as Button
    if not check(link != null and link.text.contains(choose("Wrestling","Борьба")) and link.size.x>200 and link.size.y<110,
        "Expected a readable comparison with wrestling on July 11"): return
    if not await capture_folio("01-choice.png",link) or not await click("city-sport",true): return
    if not await click("sport-consent",true) or not await click("sport-register",true): return
    var held := await read_pointer_save()
    if not check(held.PersonalCareer.Sport[0].Day=="2026-07-11","Wrong class selected"): return
    if not await reload_career() or not await saturday(): return
    var conflict := node("city-reason") as Label
    var alternative := node("city-alternative-0")
    if not check(conflict != null and conflict.text.contains(choose("overlaps","одновременно")) and
        alternative != null and alternative.get_meta("day")=="2026-07-18","Missing conflict or alternative"):return
    if not await capture_folio("02-held.png",alternative): return
    if OS.get_cmdline_user_args().has("--withdraw"):
        if not await click("city-sport",true) or not await click("sport-withdraw",true):return
        if not await click("sport-city",true): return
        var restored := node("city-calendar") as ItemList
        if not check(restored.get_item_text(restored.get_selected_items()[0]).begins_with("11.07") and
            (node("city-reason") as Label).text.contains(choose("Come back","Приходите")),"Date not released"):return
        for i in 3:
            if not await click("campaign-advance-day",true):return
        if not await click("read-city-life",true) or not await click("city-attend",true):return
        var paid := await read_pointer_save()
        if not check(paid.PersonalCareer.Sport[0].Result==1 and paid.PersonalCareer.CityVisits.size()==1 and
            paid.Transactions.all(func(t): return t.Category != "Personal: Municipal court"),"Wrong receipt after release"): return
        if not await capture("03-visit.png"):return
    else:
        if not await click("city-alternative-0",true):return
        var agenda := node("city-calendar") as ItemList
        if not check(agenda.get_item_text(agenda.get_selected_items()[0]).begins_with("18.07"),"Wrong alternative selected"):return
        if not await capture("03-later.png"):return
        var preview := await read_pointer_save()
        if not check(preview.PersonalCareer.Sport==held.PersonalCareer.Sport and preview.Transactions==held.Transactions,
            "Preview changed the original booking or money"): return
    print("GODOT TOWN SCHEDULE PASS ",choose("EN","RU")," ",root.size)
    root.close_requested.emit()
