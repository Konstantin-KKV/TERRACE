extends "phase8_self_route.gd"

func show_at(label:String,open:bool) -> bool:
    var fold:=node("biography-particulars") as FoldableContainer
    if not check(fold!=null,"Missing dated profile at "+label):return false
    fold.folded=false
    for i in 4:await process_frame
    var papers:=node("biography-papers") as Label
    return check(papers!=null and label in papers.text and ((node("biography-view-SupporterIndependence")!=null)==open),
        "Later data in earlier entry: "+str(papers.text if papers!=null else "no citizenship"))

func run() -> void:
    var dir:="terrace-dated-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new") or not await career_open("Nikita Lebedev"):return
    if not await click("read-personal-profile",true):return
    if not await fill_field("career-citizenships","North; Юг") or not await fill_field("career-ancestries","Hills"):return
    if not await click("career-identity-save",true):return
    if not check(not (await read_pointer_save()).PersonalCareer.has("Descriptions"),"Private tracking by default"):return
    if not await click("career-origins-log",true) or not await click("profile-tab-1",true):return
    if not await fill_field("self-nation","Union") or not await fill_field("self-culture","Canal; Port"):return
    if not await click("self-commit",true) or not await click("profile-tab-2",true):return
    if not await option("self-view",4) or not await option("self-audience",2) or not await click("self-confirm-view",true):return
    if not await click("profile-tab-0",true):return
    var line:=node("career-citizenships") as LineEdit
    line.grab_focus()
    line.select_all()
    if not await fill_field("career-citizenships","South"):return
    if not check((node("career-origins-log") as Button).disabled,"Unsaved edit could be lost"):return
    if not await click("career-identity-save",true) or not await click("profile-tab-2",true):return
    if not await option("self-view",1) or not await option("self-audience",0) or not await click("self-confirm-view",true):return
    var state:=await read_pointer_save()
    var pages:Array=state.PersonalCareer.Descriptions
    if not check(state.FormatVersion==214 and pages.size()==5 and pages[0].Particulars.Citizenships==["North","Юг"] and
        pages[3].Particulars.Citizenships==["South"],"Chronology did not keep both dates"):return
    if not await reload_career() or not await click("read-career-path",true) or not await click("biography-toggle",true):return
    var rows:=node("career-path-events") as ItemList
    rows.grab_focus()
    await step(KEY_END)
    if not await show_at("South",false) or not await capture_folio("01-private.png",node("career-path")):return
    rows.grab_focus()
    await step(KEY_UP)
    if not await show_at("South",true):return
    await step(KEY_UP)
    if not await show_at("Юг",true) or not await capture_folio("02-earlier.png",node("career-path")):return
    await step(KEY_UP)
    if not await show_at("Юг",false):return
    if not check(state==await read_pointer_save(),"Looking through earlier notes changed the campaign"):return
    if not await click("read-personal-profile",true) or not await click("profile-tab-0",true):return
    if not await click("career-origins-log",true):return
    var paused:=await read_pointer_save()
    if not check(paused.PersonalCareer.Descriptions[-1].Particulars.Closed,"No pause marker"):return
    if not await reload_career() or not check(paused==await read_pointer_save(),"Paused record changed on load"):return
    print("GODOT DATED PROFILE PASS ",root.size," ",choose("EN","RU")," same-day corrections, old public view, later private revision and pause")
    root.close_requested.emit()
