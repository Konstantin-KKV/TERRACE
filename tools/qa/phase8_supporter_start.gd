extends "phase8_application_route.gd"

func run() -> void:
    var dir:="terrace-profile-start-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new"):return
    if not await acceptance_profile():return
    var flags:=OS.get_cmdline_user_args()
    if "--direct" in flags:
        var note:=node("start-slot-state") as Label
        var button:=node("start-supporter") as Button
        if not check(note!=null and button!=null and note.text.contains(choose("Practice","Практика")) and
            note.text.contains(choose("World editor","редакторе мира")) and note.text.contains(choose("continue","продолжить")) and
            button.accessibility_description.length()>15 and button.is_visible_in_tree(),"Missing first actions"):return
        for frame in 6:await process_frame
        if not await capture("00-menu.png"):return
        if not await click("start-supporter",true) or not await wait_for("career-route"):return
    else:
        if not await click("start-new",true) or not await click("campaign-career-mode",true):return
    if not check(not FileAccess.file_exists(save_path),"Career selection already wrote a save"):return
    var id:=0
    var names:=["Nikita Lebedev","Aida Karimova","Vera Antonova","Yuri Gromov","Pavel Morozov"]
    var roles:=["--casual","--active","--volunteer","--artist","--organizer"]
    for i in roles.size():
        if roles[i] in flags:id=i
    var unchanged:=await read_pointer_save()
    if not check(unchanged.get("PersonalCareer")==null and unchanged.CurrentDate=="2026-07-01","An opening chose a person or spent time"):return
    if not await option("career-route",id+1):return
    for frame in 6:await process_frame
    if not await applicant(names[id]) or not await edit():return
    var goal:int=[1,11,11,2,4][id]
    var job:int=[0,1,2,0,0][id]
    if not check((node("career-opening") as OptionButton).selected==job and
        (node("application-goal") as OptionButton).get_selected_id()==goal,"Wrong opening or goal"):return
    (node("application-details") as FoldableContainer).folded=true
    for frame in 4:await process_frame
    if not await capture_folio("01-route.png",node("career-route-title")):return
    if not acceptance_bounds(node("career-route-title")):return
    if not await click("application-start",true):return
    var data:=await read_pointer_save()
    if not check(data.FormatVersion==205 and data.PersonalCareer!=null,"Missing start"):return
    var c:Dictionary=data.PersonalCareer
    if not check(c.StartAs.Route==id and c.Aims[0].Aim==goal and c.StartAs.Person==c.CharacterId and
        (c.Opening if c.get("Opening")!=null else 0)==job and unchanged.Characters==data.Characters and
        unchanged.Organizations==data.Organizations and unchanged.Relationships==data.Relationships,
        "Role changed cast, seats, connections or employment"):return
    if not await reload_career() or not check(data==await read_pointer_save(),"Changed after load"):return
    if not await click("read-career-path",true) or not await click("career-path-Life",true):return
    var rows:=node("career-path-events") as ItemList
    for i in rows.item_count:
        rows.select(i)
        rows.item_selected.emit(i)
        for frame in 4:await process_frame
        if node("story-start-route")!=null:break
    if not check(node("story-start-route")!=null,"Missing opening context"):return
    if not await capture_folio("02-proof.png",node("story-start-route")):return
    if not acceptance_bounds(node("story-start-route")):return
    print("GODOT ROLE PASS ",root.size," ",choose("EN","RU")," ",names[id]," contacts ",c.StartAs.Known)
    root.close_requested.emit()
