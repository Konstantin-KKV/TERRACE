extends "career_path_route.gd"

func preview(aim:int,destination:String)->bool:
    var picker:=node("career-direction-picker") as OptionButton
    picker.select(aim)
    picker.item_selected.emit(aim)
    for frame in 4:await process_frame
    var next:=find_button("career-direction-visit",true)
    var note:=node("career-direction-note") as Label
    return check(picker.get_selected_id()==aim and picker.tooltip_text==picker.get_item_text(aim)
        and next and next.get_meta("page","")==destination and next.is_visible_in_tree()
        and note and note.visible and note.text.length()>0 and
        next.get_global_rect().end.x<=root.get_visible_rect().end.x,
        "Direction without real destination "+str(aim)+" "+destination)

func run()->void:
    var dir:="terrace-way-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var member:=OS.get_cmdline_user_args().has("--member")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Aida Karimova" if member else "Nikita Lebedev"):return
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor=1.25
        for frame in 6:await process_frame
    if not await click("read-career-path",true):return
    var before:=await read_pointer_save()
    var me:String=before.PersonalCareer.CharacterId.Value
    if not check(node("career-current-aim").get_meta("aim")==0 and
        (find_button("career-office-review",true)!=null)==member,"Unasked goal or candidacy"):return
    if not await capture("01-cover.png"):return
    var office:="duties" if find_button("read-duties",true) else "membership"
    var destinations:=["day","travel-book",office,office,"membership","travel-book",office,"day",
        "membership","travel-book","travel-book","day","sport"]
    for aim in destinations.size():
        if not await preview(aim,destinations[aim]):return
    if not await preview(11,"day"):return
    if not await capture_folio("02-choice.png",node("career-direction-visit")):return
    if not await click("career-direction-visit",true) or not check(find_button("read-day",true).button_pressed,
        "Direction did not open the day"):return
    if not check(await read_pointer_save()==before,"Preview recorded a goal or charged time"):return
    if member:
        if not await click("read-career-path",true) or not await click("career-office-review",true):return
        if not check(before==await read_pointer_save(),"Inspecting nomination recorded an answer"):return
        if not await click("office-no",true):return
    if not await click("read-career-path",true) or not await preview(11,"day"):return
    if not await click("career-direction-save",true):return
    if not check(node("career-current-aim").get_meta("aim")==11,"Missing pinned direction"):return
    if not await preview(0,"day") or not check(find_button("career-direction-save",true).disabled,
        "Second change in a day was allowed"):return
    if not await click("career-direction-visit",true) or not await click("act-Volunteer",true):return
    if not await click("campaign-advance-day",true) or not await click("read-career-path",true):return
    if not await capture("03-after-shift.png") or not await preview(0,"day"):return
    if not await click("career-direction-save",true):return
    var done:=await read_pointer_save()
    var career:Dictionary=done.PersonalCareer
    if not check(career.CharacterId.Value==me and career.Aims.size()==2 and career.Aims[0].Aim==11 and
        career.Aims[1].Aim==0 and (not member or career.OfficeChoices.size()==1 and career.OfficeChoices[0].Decline)
        and done.Organizations.all(func(o):return o.get("LeaderId")!=me) and
        done.Organizations.map(func(o):return o.Members.get(me))==before.Organizations.map(func(o):return o.Members.get(me)),
        "Direction lost a role, nomination reply or daily record"):return
    if not await reload_career() or not await click("read-career-path",true):return
    if not check(node("career-current-aim").get_meta("aim")==0 and done==await read_pointer_save(),"Reload lost goal history"):return
    print("GODOT PHASE 9.1 DIRECTION PASS member=",member," goals=13 preview=free shift=1 changes=2 reload=1")
    root.close_requested.emit()
