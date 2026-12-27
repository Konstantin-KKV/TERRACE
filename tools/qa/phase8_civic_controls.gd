extends "career_path_route.gd"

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
    (node("start-seed") as LineEdit).text = "23"
    for frame in 4: await process_frame
    if not check(node("start-civic-pace").is_visible_in_tree() and (node("start-civic-pace") as OptionButton).selected == 1,
        "No institutional pacing control"): return
    var low:bool="--rare" in OS.get_cmdline_user_args()
    var reform:=node("start-civic-reform") as OptionButton
    var swings:=node("start-civic-swings") as OptionButton
    if not check(reform!=null and swings!=null and reform.selected==0 and swings.selected==0,"Missing presets"):return
    reform.select(1 if low else 3)
    reform.item_selected.emit(reform.selected)
    swings.select(3 if low else 1)
    swings.item_selected.emit(swings.selected)
    reform.grab_focus()
    for i in 6:await process_frame
    if not await capture("01-settings.png"):return
    if not check(reform.is_visible_in_tree() and swings.is_visible_in_tree() and not
        reform.get_global_rect().intersects(swings.get_global_rect()),"Settings overlap"):return
    if not await click("start-new",true):return
    if not await click("nav-world",true) or not await click("world-open-chronicle",true):return
    var first:=await read_pointer_save()
    if not check(first.FormatVersion==228 and first.CivicLife.size()==2,"Settings lost at launch"):return
    for i in 14:
        if not await click("campaign-advance-week",true):return
    var next:=await read_pointer_save()
    if not check(next.CivicLife.size()==4 and next.CurrentDate=="2026-10-07","No first review"):return
    for item in next.CivicLife:
        if not check(item.Charter.Reviews==(1 if low else 3) and item.Charter.Swings==(3 if low else 1),
            "Wrong settings after publication"):return
    if not await reload_career() or not await click("nav-world",true) or not await click("world-open-chronicle",true):return
    var tuning:=node("civic-settings") as Label
    if not check(tuning!=null and choose("Reform frequency","Частота реформ") in tuning.text and
        next==await read_pointer_save(),"Changed after reload"):return
    if not await capture_folio("02-mandate.png",node("civic-direction")):return
    if not await click("civic-country-1",true):return
    if not await capture_folio("03-partner.png",node("civic-settings")):return
    print("GODOT CIVIC CONTROLS PASS ",choose("EN","RU")," rare=",low," source=",next.CivicLife[2].Record.Value)
    root.close_requested.emit()
