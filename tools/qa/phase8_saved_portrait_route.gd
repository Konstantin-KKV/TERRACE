extends "phase8_self_route.gd"

func face() -> TextureRect:
    for img in node("career-identity").find_children("*","TextureRect",true,false):
        if img.has_meta("portrait_id"):return img as TextureRect
    return null

func run() -> void:
    var dir:="terrace-plate-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new") or not await career_open("Nikita Lebedev"):return
    if not await click("read-personal-profile",true):return
    if not await fill_field("career-languages","English; Italian") or not await fill_field("career-citizenships","North; South"):return
    if not await fill_field("career-ancestries","West; East") or not await click("career-identity-save",true):return
    var original:=hash(face().texture.get_image().get_data())
    var before:=await read_pointer_save()
    if not await click("portrait-options",true):return
    if not await capture_folio("01-plates.png",face()):return
    var pick:=node("portrait-pick-267") as Button
    if not check(pick!=null and pick.icon!=null and before==await read_pointer_save(),"Missing plate or browsing made a decision"):return
    var alternate:=hash(pick.icon.get_image().get_data())
    if not await fill_field("career-appearance","Blue coat") or not await click("portrait-pick-267",true):return
    if not check(alternate!=original and hash(face().texture.get_image().get_data())==alternate and
        (node("career-appearance") as LineEdit).text=="Blue coat","Wrong plate or lost draft"):return
    if not await click("career-identity-save",true) or not await click("portrait-options",true) or not await click("portrait-pick-266",true):return
    var filed:=await read_pointer_save()
    if not check(filed.FormatVersion==189 and filed.PersonalCareer.Portraits.size()==2 and
        filed.PersonalCareer.Identity.Citizenships==before.PersonalCareer.Identity.Citizenships and
        filed.PersonalCareer.Identity.Ancestries==before.PersonalCareer.Identity.Ancestries and
        filed.PersonalCareer.Identity.Appearance=="Blue coat" and before.Characters==filed.Characters and before.Transactions==filed.Transactions,
        "Editing an illustration affected the person, profile or finances"):return
    if not await reload_career() or not await click("read-personal-profile",true):return
    if not check(face().get_meta("portrait_cell",0)==266 and not FileAccess.file_exists("user://circuit-portraits-v1.cfg"),
        "Portrait depends on local preferences"):return
    if not await capture_folio("02-reload.png",face()) or not await click("read-career-path",true) or not await click("biography-toggle",true):return
    var rows:=node("career-path-events") as ItemList
    rows.grab_focus()
    await step(KEY_END)
    if not check(node("portrait-record")!=null and node("portrait-record").get_meta("plate",0)==266,"Wrong latest portrait"):return
    await step(KEY_UP)
    if not check(node("portrait-record")!=null and node("portrait-record").get_meta("plate",0)==267 and
        hash((node("portrait-record") as TextureRect).texture.get_image().get_data())==alternate and
        hash((node("biography-cover") as TextureRect).texture.get_image().get_data())==alternate,
        "A later portrait rewrote the old record"):return
    if not await capture_folio("03-archive.png",node("career-path")):return
    rows.grab_focus()
    await step(KEY_HOME)
    if not check(hash((node("biography-cover") as TextureRect).texture.get_image().get_data())==original,
        "An illustration was applied before its first entry"):return
    if not await click("read-personal-profile",true):return
    if not await click("portrait-options",true) or not await click("portrait-restore",true):return
    var closed:=await read_pointer_save()
    if not await reload_career() or not await click("read-personal-profile",true):return
    if not check(hash(face().texture.get_image().get_data())==original and closed.PersonalCareer.Portraits.size()==3 and
        closed.PersonalCareer.Portraits.back().Number==0 and closed.PersonalCareer.Identity==filed.PersonalCareer.Identity,
        "Original artwork or earlier choices lost on restore"):return
    if not await capture_folio("04-original.png",face()):return
    print("GODOT SAVED PORTRAIT PASS ",choose("EN","RU")," ",root.size," P-267 P-266 original and historical records")
    root.close_requested.emit()
