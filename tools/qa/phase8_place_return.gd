extends "phase8_sandbox_route.gd"

func run() -> void:
    var profile:="terrace-place-return-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private profile missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    await process_frame
    if not await click("sandbox-open",true) or not await click("sandbox-play",true):return
    for frame in 12:await process_frame
    var before:=await read_pointer_save()
    if not await click("nav-world",true):return
    var field:=named_control("atlas-find") as LineEdit
    var results:=named_control("atlas-matches") as VBoxContainer
    field.text="a"
    field.text_changed.emit(field.text)
    for frame in 6:await process_frame
    var front:Array=[]
    for child in results.get_children():
        if child.has_meta("city"):front.append(child.get_meta("city"))
    if not check(front.size()==6,"First page must have six matches "+str(front)):return
    if not await click("atlas-search-next",true):return
    var dest:=results.get_child(1) as Button
    if not check(dest!=null and dest.has_meta("city") and not dest.get_meta("city") in front,"Page overlap"):return
    var city:=str(dest.get_meta("city"))
    var count:=named_control("atlas-search-count") as Label
    if not check(count.get_line_count()==1 and count.size.x>40 and count.size.y<50,"Page count collapsed or wrapped"):return
    if not await capture_folio("01-next.png",field):return
    if not await click(str(dest.name),true):return
    if not check(field.text.is_empty() and not results.visible and city in (named_control("atlas-city-file") as Label).text,
        "Directory missed the actual selected city "+city):return
    if not await capture_folio("02-place.png",field):return
    if not await click("atlas-search-return",true):return
    var focused:=root.gui_get_focus_owner()
    if not check(field.text=="a" and focused!=null and focused.get_meta("city","")==city and
        (named_control("atlas-search-count") as Label).text.begins_with("7"),"Did not restore query, page and result focus"):return
    if not await capture_folio("03-return.png",field):return
    if not await click("atlas-search-previous",true):return
    if not check(results.get_child(0).get_meta("city","")==front[0],"Did not return to first page"):return
    field.text="rio cobre"
    field.text_changed.emit(field.text)
    for frame in 3:await process_frame
    field.grab_focus()
    await key_in(root,KEY_ENTER)
    for frame in 5:await process_frame
    if not check("Río Cobre" in (named_control("atlas-city-file") as Label).text,"Accent-insensitive Enter lost the city"):return
    if not check(before==await read_pointer_save(),"Search changed the campaign"):return
    if not select_group(choose("Sandbox   /   ","Песочница   /   ")+"Railway Terrace Group") or not await click("nav-world",true):return
    if not check(not named_control("atlas-search-return").is_visible_in_tree() and field.text.is_empty(),"Search leaked to a different observer"):return
    print("GODOT PLACE RETURN PASS ",choose("EN","RU")," ",root.size," ",city," Río Cobre")
    root.close_requested.emit()
