extends "phase8_application_route.gd"

func run()->void:
    var source:=OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir:="terrace-opening-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source) and
        save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    var checksum:=FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())==OK and
        DirAccess.copy_absolute(source,save_path)==OK,"Could not isolate opening"):return
    var flags:=OS.get_cmdline_user_args()
    russian=flags.has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign","Продолжить кампанию")):return
    if not await wait_for("nav-group") or not await click("campaign-career-mode",true):return
    var index:=0
    var names:=["Kiril Savich","Katsiaryna Luzh","Nina Rudak","Volha Melnik"]
    for i in names.size():
        if "--opening="+str(i) in flags:index=i
    var role:=5+index
    var unchanged:=await read_pointer_save()
    if not await option("career-route",role+1):return
    for frame in 6:await process_frame
    if not await applicant(names[index]) or not await edit():return
    if not check((node("career-opening") as OptionButton).selected==[0,1,0,2][index] and
        (node("application-goal") as OptionButton).get_selected_id()==[5,2,5,11][index],"Wrong regional terms"):return
    (node("application-details") as FoldableContainer).folded=true
    for frame in 4:await process_frame
    if not await capture_folio("01-route.png",node("career-route-title")):return
    if not await click("application-start",true):return
    var start:=await read_pointer_save()
    if not check(start.FormatVersion==224 and start.PersonalCareer!=null and
        start.PersonalCareer.StartAs.Route==role and start.Organizations==unchanged.Organizations and
        start.Relationships==unchanged.Relationships,"Role rewrote the world"):return
    if not await click("read-membership",true):return
    if not await capture_folio("02-meet.png",node("first-stand-title")) or not await click("first-stand-meet",true):return
    var meet:=await read_pointer_save()
    if not check(meet.PersonalCareer.Commitments.size()==1 and meet.PersonalCareer.Commitments[0].Hours==2 and
        node("first-stand-shift")==null,"Instant or uncharged partnership"):return
    if not await reload_career() or not await click("campaign-advance-day",true) or not await click("read-membership",true):return
    if not await capture_folio("03-work.png",node("first-stand-title")):return
    var before:=await read_pointer_save()
    if not await click("first-stand-shift",true):return
    var after:=await read_pointer_save()
    var c:Dictionary=after.PersonalCareer
    var work:Dictionary=c.Commitments.back()
    if not check(work.Hours==3 and work.Kind==3 and work.OpeningPair.Peer==c.Commitments[0].Counterpart and
        c.Health==before.PersonalCareer.Health-2 and before.Organizations==after.Organizations and
        after.StandMinutes==before.StandMinutes and after.PassportStamps==before.PassportStamps,"Invalid paired work"):return
    if not await reload_career() or not await click("read-membership",true):return
    if not check(node("first-stand-done")!=null and node("first-stand-shift")==null and
        after==await read_pointer_save() and FileAccess.get_sha256(source)==checksum,"Receipt did not survive load"):return
    if not await capture_folio("04-receipt.png",node("first-stand-done")):return
    print("GODOT OPENING PASS ",choose("EN","RU")," ",names[index]," 2h+3h health -2 reload=2")
    root.close_requested.emit()
