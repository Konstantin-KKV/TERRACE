extends "phase8_role_journey.gd"

func run()->void:
    var dir:="terrace-departure-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var flags:=OS.get_cmdline_user_args()
    var reason:=2 if "--alone" in flags else (3 if "--transfer" in flags else (0 if "--plain" in flags else 1))
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new") or not await click("start-new",true) or not await click("campaign-career-mode",true):return
    if not await applicant("Mikhail Orlov") or not await click("application-start",true):return
    for i in 2:
        if not await click("read-membership",true) or not await click("person-MeetSupporter-"+SPONSOR_ID,true):return
        if not await next_days(1):return
    if not await click("read-membership",true) or not await click("role-HelpGroup-",true,true):return
    if not await next_days(1) or not await click("read-membership",true):return
    if not await option("private-departure",reason) or not await capture_folio("01-choice.png",node("private-departure")):return
    if not await click("role-Resign-",true,true):return
    var exit_data:=await read_pointer_save()
    var entry:Dictionary=exit_data.PersonalCareer.Commitments.back()
    if not check(entry.Kind==5 and int(entry.get("Reason",-1))==reason-1 and
        (exit_data.FormatVersion==208)==(reason!=0),"Changed reason or version"):return
    if not await reload_career() or not check(exit_data==await read_pointer_save(),"Changed after load"):return
    if reason==1:
        if not await next_days(7) or not await click("read-day",true):return
        if not check(node("leaving-offer")==null,"Quiet week interrupted"):return
    if not await next_days(1) or not await click("read-day",true):return
    if not check(node("leaving-offer")!=null and (node("leaving-call") as Button).visible and
        (node("leaving-credit") as Button).visible==(reason!=2),"Wrong private or public response"):return
    if not await capture_folio("02-reply.png",node("leaving-call")) or not await click("leaving-call",true):return
    var saved:=await read_pointer_save()
    if not check(saved.PersonalCareer.Farewells.size()==1 and not saved.PersonalCareer.Farewells[0].ThankGroup,"Unexpected thanks"):return
    if not await reload_career() or not check(saved==await read_pointer_save(),"Reply changed"):return
    print("GODOT DEPARTURE PASS ",root.size," ",choose("EN","RU")," choice ",reason)
    root.close_requested.emit()
