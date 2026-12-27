extends "phase8_role_journey.gd"

func show_meeting() -> bool:
    var fold:=node("local-founding") as FoldableContainer
    if not check(fold!=null,"Missing local meeting"):return false
    fold.folded=false
    for frame in 6:await process_frame
    return true

func run() -> void:
    var dir:="terrace-petition-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var autonomy:=1 if "--local" in OS.get_cmdline_user_args() else 0
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new") or not await click("start-new",true) or not await click("campaign-career-mode",true):return
    if not await option("career-route",3) or not await applicant("Vera Antonova") or not await option("career-opening",0):return
    if not await click("application-start",true) or not await click("read-membership",true):return
    if not check(node("local-founding")==null,"Nonmember can petition"):return
    if not await click("role-Apply-",true,true) or not await click("person-SeekSponsor-"+SPONSOR_ID,true):return
    if not await next_days(3) or not await click("read-membership",true) or not await show_meeting():return
    if not check((node("local-founding-apply") as Button).disabled,"Meeting without service"):return
    if not await capture_folio("01-service.png",node("local-founding-apply")):return
    if not await click("role-HelpGroup-",true,true) or not await next_days(1):return
    if not await click("read-membership",true) or not await show_meeting():return
    if not await option("local-founding-terms",autonomy) or not await capture_folio("02-meeting.png",node("local-founding-apply")):return
    var before:=await read_pointer_save()
    if not await click("local-founding-apply",true):return
    var after:=await read_pointer_save()
    if not check(after.FormatVersion==207 and after.RegionalBranches.size()==1,"No recorded branch"):return
    var link:Dictionary=after.RegionalBranches[0]
    var g:Dictionary=after.Organizations.filter(func(o):return o.Id==link.BranchOrganizationId)[0]
    var member=after.PersonalCareer.CharacterId.Value
    var meeting:Dictionary=after.PersonalCareer.Commitments.back()
    if not check(g.LeaderId==member and g.Members.size()==3 and link.Autonomy==autonomy and
        meeting.Petition.Branch.Value==g.Id and meeting.Hours==3 and
        after.Transactions.size()==before.Transactions.size()+1 and after.Transactions.back().Amount==-6 and
        after.Transactions.back().Source==member and before.PersonalCareer.StartAs==after.PersonalCareer.StartAs and
        node("local-founding")==null,"Wrong applicant, seat, terms or ledger"):return
    if not await capture_folio("03-branch.png",node("local-founding-result")):return
    if not await reload_career() or not check(after==await read_pointer_save(),"Branch or original person changed after reload"):return
    if not await click("read-career-path",true) or not await click("career-path-Groups",true):return
    var list:=node("career-path-events") as ItemList
    list.select(0)
    list.item_selected.emit(0)
    for frame in 6:await process_frame
    if not await capture_folio("04-archive.png",node("career-path-detail")):return
    print("GODOT LOCAL MEETING PASS ",root.size," ",choose("EN","RU")," autonomy ",autonomy," members ",g.Members.size())
    root.close_requested.emit()
