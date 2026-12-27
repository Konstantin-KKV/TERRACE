extends "phase8_circuit_portraits_route.gd"

func run() -> void:
    var profile := "terrace-cast-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private profile missing"):return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Start menu"):return
    await scene_changed
    await process_frame
    if not await click("sandbox-open",true) or not await click("sandbox-play",true):return
    await settle_founders()
    if not await click("campaign-career-mode", true):return
    var clubs := node("career-club") as OptionButton
    clubs.select(0)
    clubs.item_selected.emit(0)
    await settle_founders()
    var candidates := node("career-candidate") as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with("Lee Fallon"):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    await settle_founders()
    if not await click(choose("Begin as ", "Начать за: ")+"Lee Fallon"):return
    if not await click("read-personal-profile",true):return
    await settle_founders()
    if not check(profile_print().get_meta("portrait_kind")=="initials","Unexpected original"):return
    if not await click("campaign-save-command",true):return
    var before:=await read_pointer_save()
    var draft:=choose("Grey scarf","Серый шарф")
    (node("career-appearance") as LineEdit).text=draft
    if not await click("portrait-options",true) or not await click("portrait-pick-267",true):return
    await settle_founders()
    if not check(profile_print().get_meta("portrait_cell",0)==267 and (node("career-appearance") as LineEdit).text==draft,
        "Unrelated profile edit lost"):return
    if not await capture_folio("01-chosen.png",profile_print()):return
    if not await click("campaign-save-command",true):return
    var after:=await read_pointer_save()
    if not check(after==before,"Changed campaign by choosing a portrait"):return
    if not await reload_career() or not await click("read-personal-profile",true):return
    await settle_founders()
    if not check(profile_print().get_meta("portrait_cell",0)==267,"Portrait lost on reload"):return
    if OS.get_cmdline_user_args().has("--campaign-portrait"):
        if not await click("portrait-options",true) or not await click("portrait-mode",true) or not await click("portrait-pick-266",true):return
        var saved:=await read_pointer_save()
        if not check(saved.PersonalCareer.Portraits.size()==1 and saved.PersonalCareer.Portraits[0].Number==266,
            "Campaign selection not recorded"):return
        if not await reload_career() or not await click("read-personal-profile",true):return
        if not check(profile_print().get_meta("portrait_cell",0)==266,"Device overrode the campaign"):return
        if not await click("portrait-options",true) or not await click("portrait-restore",true):return
        if not check(profile_print().get_meta("portrait_cell",0)==267,"Previous device preference lost"):return
        if not await click("portrait-mode",true):return
    elif not await click("portrait-options",true):return
    if not await click("portrait-restore",true):return
    await settle_founders()
    if not check(profile_print().get_meta("portrait_kind")=="initials","Original not restored"):return
    if not await capture_folio("02-return.png",profile_print()):return
    print("GODOT LOCAL PORTRAIT PASS ",choose("EN","RU")," ",root.size," initials P-267 reload restored")
    root.close_requested.emit()
