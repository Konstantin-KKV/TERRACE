extends "phase8_self_route.gd"

func run() -> void:
    var dir:="terrace-after-shift-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new") or not await career_open("Nikita Lebedev"):return
    if not await click("read-personal-profile",true):return
    var firm:=OS.get_cmdline_user_args().has("--firm")
    if not await click("profile-tab-2",true) or not await option("self-view",0) or not await option("self-audience",2):return
    if firm and not await option("self-confidence",2):return
    if not await click("self-confirm-view",true) or not await click("read-city-life",true):return
    if not await click("city-attend",true) or not await click("city-stay",true):return
    var voice:=node("shift-voice-SupporterIndependence") as Label
    if not check(voice!=null and "Mikhail Orlov" in voice.text,"Missing the host’s open view"):return
    if not check((node("shift-Reconsider-SupporterIndependence")==null)==firm,"Unexpected confidence threshold"):return
    if not await capture_folio("01-shift.png",voice):return
    var before:=await read_pointer_save()
    if not await reload_career() or not await click("read-city-life",true):return
    if not await click("shift-"+("SetAside" if firm else "Reconsider")+"-SupporterIndependence",true):return
    if not check(node("shift-view-recorded")!=null and node("shift-voice-SupporterIndependence")==null,"Repeated discussion"):return
    var saved:=await read_pointer_save()
    var pages:Array=saved.PersonalCareer.Descriptions
    if not check(saved.FormatVersion==216 and pages.size()==2 and pages[0]==before.PersonalCareer.Descriptions[0] and
        pages[1].View.Audience==0 and pages[1].View.Value==(-2 if firm else -1) and pages[1].View.Salience==(0 if firm else 1) and
        saved.Transactions==before.Transactions and saved.PersonalCareer.Activities==before.PersonalCareer.Activities,"Work or belief changed twice"):return
    if not await reload_career() or not await click("read-personal-profile",true) or not await click("profile-tab-2",true):return
    if not check(choose("Independence from","Независимость от") not in (node("self-preview") as Label).text,"Private reflection exposed"):return
    if not await click("read-career-path",true) or not await click("biography-toggle",true):return
    var rows:=node("career-path-events") as ItemList
    rows.grab_focus()
    await step(KEY_END)
    if not check(node("shift-source")!=null,"Missing historical source") or not await capture_folio("02-note.png",node("career-path")):return
    if not check(saved==await read_pointer_save(),"Looking up a source altered the record"):return
    print("GODOT SHARED SHIFT PASS ",root.size," ",choose("EN","RU")," firm=",firm," visits=1")
    root.close_requested.emit()
