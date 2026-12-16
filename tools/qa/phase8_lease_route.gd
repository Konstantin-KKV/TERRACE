extends "career_path_route.gd"

func desk()->bool:
    if node("field-account")!=null and node("field-account").is_visible_in_tree():return true
    if not await click("nav-world",true):return false
    return await click("world-open-exchange",true)

func offer(program:String)->Button:
    for button in current_scene.find_children("*","Button",true,false):
        if button.is_visible_in_tree() and str(button.get_meta("program_kind",""))==program and str(button.get_meta("partner_id",""))=="20000000-0000-0000-0000-000000000003":
            return button
    return null

func after_ruling(_saved:Dictionary)->bool:
    return true

func run()->void:
    var support:=OS.get_cmdline_user_args().has("--fund")
    var dir:="terrace-field-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")) or not await desk():return
    var invitation:=offer("VisitAbroad")
    if not check(invitation!=null and not invitation.disabled,"Missing Northport proposal"):return
    if not await click_button(invitation) or not await capture_folio("01-terms.png",node("field-intro")):return
    if not await click("field-enroll",true):return
    if not check(offer("HostExchange")==null and offer("VisitAbroad")==null,"Could still schedule during review"):return
    if not await capture_folio("02-review.png",node("field-account")):return
    if not await click("exchange-lead-matchday",true):return
    if not await click("travel-preview-international-rail",true) or not await click("travel-focus-fare",true):return
    if not await click("matchday-book-in-details-international-rail",true):return
    for i in 2:
        if not await click("campaign-advance-week",true):return
    if not await desk():return
    var assessment:=await read_pointer_save()
    var file:Dictionary=assessment.NorthportLease
    if not check(assessment.FormatVersion==111 and file.Assessment.Attended==2 and file.Grant==null and file.Ruling==null and
        assessment.InternationalPrograms[0].Outcome.Participants.size()==2 and node("field-grant")!=null,"Missing actual visitors"):return
    if not await capture_folio("03-bill.png",node("field-account")):return
    if support and not await click("field-grant",true):return
    var before:=await read_pointer_save()
    if not await reload_career() or not await desk():return
    if not check((node("field-grant")!=null)!=support,"Grant option did not survive reload"):return
    if not await capture_folio("04-choice.png",node("field-account")):return
    for i in 2:
        if not await click("campaign-advance-week",true):return
    if not await desk():return
    var stored:=await read_pointer_save()
    var grants:Array=stored.Transactions.filter(func(t):return t.Category=="Restricted ground renewal")
    var ruling:Dictionary=stored.NorthportLease.Ruling
    if not check(ruling.Renewed==support and grants.size()==int(support) and (not support or grants[0].Amount==-20)
        and before.InternationalPrograms==stored.InternationalPrograms and stored.NorthportLease.Assessment==file.Assessment,
        "Incorrect lease outcome or lost visitor record"):return
    if not await reload_career() or not await desk():return
    var key:=str(ruling.Id.Value).replace("-","")
    if not check((offer("HostExchange")!=null)==support and (not support or not offer("HostExchange").disabled) and node("field-grant")==null and
        str(node("field-account").get_meta("source",""))==key,"Wrong registration or ruling after reload"):return
    if not await capture_folio("05-verdict.png",node("field-account")):return
    if not await click("field-source",true):return
    if not check(str(node("archive-open-document").get_meta("history_id","")).replace("-","")==key,"Wrong hearing record"):return
    if not await capture_folio("06-public.png",node("archive-open-document")):return
    print("GODOT FIELD LEASE PASS ",root.size," ",choose("EN","RU")," paid=",support," visitors=2 gap=20 reload=2 receipt=1")
    if not await after_ruling(stored):return
    root.close_requested.emit()
