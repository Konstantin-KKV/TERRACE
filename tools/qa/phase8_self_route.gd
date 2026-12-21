extends "phase8_study_council_route.gd"

func fill_field(key: String,text: String) -> bool:
    var input := node(key) as LineEdit
    if not check(input != null and input.is_visible_in_tree() and input.editable,"Missing "+key):return false
    input.grab_focus()
    for i in text.length():
        var event := InputEventKey.new()
        event.unicode = text.unicode_at(i)
        event.pressed = true
        root.push_input(event)
        event = event.duplicate()
        event.pressed = false
        root.push_input(event)
    await process_frame
    return check(input.text == text,"Failed to input "+key)

func run() -> void:
    var profile := "terrace-self-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new") or not await career_open("Aida Karimova"):return
    if not await click("read-personal-profile",true):return
    if not await capture("00-biography.png"):return
    if not await fill_field("career-citizenships","North; South") or not await fill_field("career-ancestries","West; East"):return
    if not await click("career-identity-save",true) or not await click("profile-tab-1",true):return
    if not await fill_field("self-culture","Harbour; Canal") or not await fill_field("self-region","Old port"):return
    if not await fill_field("self-faith","Personal") or not await fill_field("self-tradition","Winter feast"):return
    if not await fill_field("self-practice","Family evenings"):return
    if not await option("self-home",1) or not await option("self-politics",2):return
    if not await click("self-share-place",true) or not await capture("01-profile.png"):return
    if not await click("self-commit",true) or not await click("profile-tab-2",true):return
    var preview := (node("self-preview") as Label).text
    if not check("Old port" in preview and "Harbour" not in preview and "Personal" not in preview and "Winter" not in preview,"Exposure mismatch"):return
    if not await option("self-view",4) or not await option("self-confidence",2):return
    if not await click("self-confirm-view",true) or not await capture("02-private.png"):return
    if not check(choose("Independence from","Независимость от") not in (node("self-preview") as Label).text,"Private view shown"):return
    if not await option("self-audience",2) or not await click("self-confirm-view",true):return
    var state := await read_pointer_save()
    var entries: Array = state.PersonalCareer.get("Descriptions",[])
    if not check(state.FormatVersion==57 and entries.size()==3 and entries[1].View.Audience==0 and entries[2].View.Audience==2 and entries[2].View.Value==2,"Revisions lost"):return
    if not check(state.PersonalCareer.Identity.Citizenships.size()==2 and state.PersonalCareer.Identity.Ancestries.size()==2,"Lost identity fields"):return
    if not await click("campaign-load-command",true) or not await click("read-personal-profile",true):return
    if not await click("profile-tab-2",true):return
    if not check(choose("Independence from","Независимость от") in (node("self-preview") as Label).text,"Public view lost after reload"):return
    if not await capture("03-disclosed.png") or not await click("profile-tab-1",true):return
    if not check((node("self-practice") as LineEdit).text=="Family evenings" and (node("self-politics") as OptionButton).selected==2,"Private fields altered"):return
    if not await click("read-career-path",true) or not await capture("04-chronology.png"):return
    print("GODOT SELF PASS ",choose("EN","RU")," ",root.size," two citizenships, private belief, voluntary disclosure and reload")
    root.close_requested.emit()
