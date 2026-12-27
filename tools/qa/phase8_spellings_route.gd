extends "phase8_former_homes_route.gd"

func run() -> void:
    var dir:="terrace-spelling-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new") or not await career_open("Vera Antonova"):return
    if not await click("read-personal-profile",true):return
    if not await fill_field("career-citizenships","France; Brazil") or not await fill_field("career-ancestries","Brittany; Bahia"):return
    if not await click("career-identity-save",true) or not await click("profile-tab-1",true):return
    var before:=await read_pointer_save()
    if not await earlier() or not await fill_field("private-given","Áron") or not await fill_field("private-family","Nagy"):return
    if not await fill_field("private-en","Aron Nagy") or not await fill_field("private-ru","Арон Надь"):return
    if not await click("private-order",true):return
    var names:=node("private-name-preview") as Label
    if not check("Nagy Áron" in names.text and "Aron Nagy" in names.text and "Арон Надь" in names.text,"No distinct spellings"):return
    if not await capture_folio("01-order.png",names) or not await click("self-commit",true):return
    var written:=await read_pointer_save()
    if not check(written.FormatVersion==217 and written.PersonalCareer.Descriptions[0].Description.PrivateNames.FamilyFirst and
        written.Characters==before.Characters and written.PersonalCareer.Identity==before.PersonalCareer.Identity,"Different player"):return
    if not await reload_career() or not await click("read-career-path",true) or not await click("biography-toggle",true):return
    var rows:=node("career-path-events") as ItemList
    rows.grab_focus()
    await step(KEY_HOME)
    if not check((node("biography-holder") as Label).text=="Vera Antonova","Earlier entry changed"):return
    await step(KEY_END)
    if not check((node("biography-holder") as Label).text==choose("Aron Nagy","Арон Надь"),"Locale-specific name lost"):return
    if not await capture_folio("02-date.png",node("career-path")) or not await click("read-personal-profile",true):return
    if not await click("profile-sharing",true):return
    var book:=(node("sharing-current") as Label).text
    if not check("Nagy" not in book and "Надь" not in book and "Brazil" not in book,"Private variants in public book"):return
    if not check(written==await read_pointer_save(),"Reading old entries changed data"):return
    print("GODOT SPELLINGS PASS ",root.size," ",choose("EN","RU")," stable ID, family first, local spelling and private chronology")
    root.close_requested.emit()
