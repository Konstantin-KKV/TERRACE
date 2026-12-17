extends "career_path_route.gd"

func run()->void:
    var dir:="terrace-office-reply-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var retire:=OS.get_cmdline_user_args().has("--retire")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Mikhail Orlov" if retire else "Aida Karimova"):return
    if not await click("read-membership",true):return
    var initial:=await read_pointer_save()
    var me:String=initial.PersonalCareer.CharacterId.Value
    var group:String=initial.SelectedOrganizationId
    if retire:
        if not check(node("office-no")==null,"Current leader offered a refusal instead of stepping down"):return
        if not await click("role-Retire-",true,true):return
        var waiting:=find_button("role-ReturnToActivity-",true,true)
        if not check(waiting!=null and waiting.disabled and not find_button("role-HelpGroup-",true,true),
            "Immediate return or active duty during retirement"):return
        if not await capture_folio("01-break.png",waiting):return
        var paused:=await read_pointer_save()
        if not check(paused.PersonalCareer.IsRetired and paused.PersonalCareer.CharacterId.Value==me,"Missing veteran"):return
        if not await reload_career() or not await click("campaign-advance-week",true):return
        if not await click("read-membership",true) or not await click("role-ReturnToActivity-",true,true):return
        var back:=await read_pointer_save()
        var seat:Dictionary=back.Organizations.filter(func(o):return o.Id==group)[0]
        if not check(back.CurrentDate=="2026-07-08" and not back.PersonalCareer.IsRetired and
            seat.Members[me]==5 and seat.get("LeaderId")!=me,"Recovered the office automatically"):return
    if not check(node("office-no")!=null,"Missing choice"):return
    if not await capture_folio("02-eligible.png",node("office-no")):return
    var before:=await read_pointer_save()
    if not await click("office-no",true):return
    if not await capture_folio("03-declined.png",node("office-yes")):return
    var after:=await read_pointer_save()
    if not check(after.FormatVersion==126 and after.PersonalCareer.OfficeChoices.size()==1 and
        after.PersonalCareer.OfficeChoices[0].Decline and after.Transactions==before.Transactions and
        after.Organizations==before.Organizations and after.Relationships==before.Relationships and
        after.PersonalCareer.Reputation==before.PersonalCareer.Reputation,"Refusal changed standing or budget"):return
    if not await reload_career() or not await click("read-membership",true):return
    if not check(node("office-yes")!=null and node("office-no")==null,"Refusal lost on reload"):return
    if not await click("role-HelpGroup-",true,true):return
    var target:=root.gui_get_focus_owner()
    if not check(target!=null and not str(target.name).begins_with("role-"),"Focus moved to a binding role decision"):return
    if not await capture_folio("04-work.png",node("office-yes")):return
    if not retire and not await click("office-yes",true):return
    var done:=await read_pointer_save()
    var current:Dictionary=done.Organizations.filter(func(o):return o.Id==group)[0]
    var proofs:Array=done.History.filter(func(r):return r.Type=="PrivateOfficePreference")
    if not check(done.PersonalCareer.CharacterId.Value==me and current.get("LeaderId")!=me and
        done.PersonalCareer.Commitments[-1].Kind==3 and proofs.size()==(1 if retire else 2) and
        done.PersonalCareer.OfficeChoices[-1].Decline==retire,"Lost identity, extra candidacy or workshop duty failed"):return
    print("GODOT OFFICE REPLY PASS ",choose("EN","RU")," ",root.size," break=",int(retire)," replies=",proofs.size()," shift=1 leader=0")
    root.close_requested.emit()
