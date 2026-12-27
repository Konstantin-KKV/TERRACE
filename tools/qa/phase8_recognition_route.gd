extends "career_path_route.gd"

func open_sources() -> bool:
    if not await click("read-career-path",true):return false
    var fold:=node("career-recognition") as FoldableContainer
    if not check(fold!=null,"Missing recognition page"):return false
    fold.folded=false
    for frame in 6:await process_frame
    return check(node("recognition-events")!=null,"No linked entries in recognition")

func run() -> void:
    var dir:="terrace-credit-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Start menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Nikita Lebedev"):return
    for week in 4:
        if week>0 and not await click("campaign-advance-week",true):return
        if not await click("read-day",true) or not await click("act-Volunteer",true):return
    var data:=await read_pointer_save()
    var c:Dictionary=data.PersonalCareer
    if not check(c.Activities.size()==4 and c.Reputation==10,"Wrong annual credit"):return
    if not await reload_career() or not await open_sources():return
    var events:=node("recognition-events") as ItemList
    if not check(events.item_count==4 and node("recognition-explained").get_meta("annual")==10 and
        choose("No leadership office","Руководящих должностей") in (node("career-office-fact") as Label).text,
        "Work erased by annual cap or attributed to office"):return
    for i in 4:
        if not check(events.get_item_metadata(i)==c.Activities[3-i].RecordId.Value,"Wrong shift reference"):return
    events.grab_focus()
    await step(KEY_END)
    var first:String=c.Activities[0].RecordId.Value
    if not check(node("recognition-source").get_meta("source")==first,"Keyboard lost first event"):return
    if not await capture_folio("01-service.png",node("career-recognition")) or not await click("recognition-source",true):return
    if not check(current_record()==first,"Opened another shift") or not await capture_folio("02-first.png",node("career-path")):return
    if not check(await read_pointer_save()==data,"Opening a source changed recognition or finances"):return
    print("GODOT RECOGNITION PASS ",root.size," ",choose("EN","RU")," four shifts, 10/10, independent, oldest source")
    root.close_requested.emit()
