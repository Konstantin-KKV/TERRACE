extends "phase8_depot_placement_route.gd"

func run()->void:
    var dir:="terrace-rota-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var switch_jobs:=OS.get_cmdline_user_args().has("--switch")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Aida Karimova") or not await click("read-day",true):return
    if not await click("civil-ParcelCounter",true) or not await click("campaign-advance-week",true):return
    if not await click("read-day",true):return
    var initial:=find_button("work-PartTime",true)
    if not check(initial.get_meta("pay_cents")==3800,"Wrong original forecast"):return
    if not await capture_folio("01-before.png",initial) or not await click("campaign-career-mode",true):return
    if not await depot() or not await click("depot-follow",true):return
    if not await click("campaign-career-mode",true) or not await click("read-day",true):return
    if not check(find_button("work-PartTime",true).get_meta("pay_cents")==2550,"Cancelled work still in payroll"):return
    if not await capture_folio("02-notice.png",node("civil-notice")):return
    var notice:=await read_pointer_save()
    if not check(notice.FormatVersion==128 and notice.PersonalCareer.ParcelLoss.Closed=="2026-07-10" and
        notice.PersonalCareer.ParcelLoss.Issued=="2026-07-08" and
        notice.History.filter(func(h):return h.Type=="PrivateParcelReassignment" and h.RestrictedTo==[]).size()==1,
        "Loss not bound to the depot calendar"):return
    if not await reload_career() or not await click("read-career-path",true):return
    if not await capture_folio("03-history.png",node("parcel-journal")):return
    if not await click("career-source-day",true):return
    for i in 2:
        if not await click("campaign-advance-day",true):return
    if not await click("read-day",true):return
    var parcels:=find_button("civil-ParcelCounter",true)
    var books:=find_button("civil-LibraryDesk",true)
    if not check(parcels!=null and parcels.disabled and books!=null and not books.disabled and
        books.get_meta("first_pay_cents")==1800 and node("civil-base").get_meta("base_cents")==2250,"Library blocked or depot still hiring"):return
    if not await capture_folio("04-choice.png",parcels):return
    if switch_jobs and not await click("civil-LibraryDesk",true):return
    for i in 2:
        if not await click("campaign-advance-week",true):return
    if not await click("read-day",true):return
    var outcome:=await read_pointer_save()
    var wages:Array=outcome.Transactions.filter(func(t):return t.Category=="Personal: Weekly pay")
    if not check(wages.size()==3 and wages[0].Amount==30 and wages[1].Amount==25.5 and
        wages[2].Amount==(18 if switch_jobs else 22.5) and
        outcome.PersonalCareer.Postings.size()==(2 if switch_jobs else 1),"Wrong midweek pay or second contract"):return
    if not await capture_folio("05-pay.png",find_button("work-PartTime",true)):return
    if not await reload_career():return
    var readback:=await read_pointer_save()
    if not check(readback.PersonalCareer==outcome.PersonalCareer and readback.Transactions==outcome.Transactions,
        "Reassignment changed on reload"):return
    print("GODOT PARCEL NOTICE PASS ",choose("EN","RU")," ",root.size," switch=",int(switch_jobs),
        " cents=2550 next=",int(wages[2].Amount*100)," reload=1")
    root.close_requested.emit()
