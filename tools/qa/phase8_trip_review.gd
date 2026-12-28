extends "phase8_rival_column.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var prior:Dictionary=before.StandDebates[0]
    var peer:String=prior.Other.Value
    var sign:=not OS.get_cmdline_user_args().has("--wait")
    var member:String=before.Opening.Recorder.Value
    if not await open_letters(peer):return false
    var note:=platform_control("pause-terms") as Label
    if not check(note!=null and member!="" and "Mikhail Orlov" in note.text and platform_control("pause-return")!=null,"Missing trip review"):return false
    if not await capture_folio("01-review.png",note):return false
    if OS.get_cmdline_user_args().has("--brief"):
        var initial:=note.text
        if not node("presentation-open").is_visible_in_tree() and not await click("campaign-tools",true):return false
        if not await set_notices(false,true):return false
        note=platform_control("pause-terms") as Label
        if not check(note!=null and note.text!=initial and choose("One group trip on hold","Пауза на один выезд") in note.text and
            "Mikhail Orlov" in note.text and platform_control("pause-return")!=null,"Missing live change to notices"):return false
        if not await capture_folio("01-brief.png",note):return false
    if sign and not await click("pause-return",true):return false
    var submitted:=await read_pointer_save()
    var file:Dictionary=submitted.StandDebates[0]
    if not check(submitted.FormatVersion==287 and file.has("ReturnDesk")==sign and
        submitted.Transactions==before.Transactions and submitted.Opening==before.Opening,"Wrong signature or second payment"):return false
    if OS.get_cmdline_user_args().has("--cancel"):
        if not await click("pause-trip",true) or not await click("matchday-cancel-travel",true):return false
        var dialog:=current_scene.find_child("cancel-away-travel-dialog",true,false) as ConfirmationDialog
        if not check(dialog!=null and dialog.visible,"No refund review"):return false
        dialog.get_ok_button().pressed.emit()
        for frame in 8:await process_frame
        var cancelled:=await read_pointer_save()
        var booking:Dictionary=cancelled.MatchdayPlans.filter(func(p):return p.OrganizationId==owner)[0]
        if not check(booking.Cancellation.Refund==45 and cancelled.Transactions.size()==before.Transactions.size()+1 and
            cancelled.StandDebates[0].get("ReturnDesk")==file.get("ReturnDesk"),"Lost signature or wrong refund"):return false
        if not await reload_career() or not await open_letters(peer):return false
        var text:=platform_control("pause-terms") as Label
        if not check(text!=null and choose("booking cancelled","бронь отменена") in text.text and
            platform_control("pause-return")==null and (platform_control("pause-paper")!=null)==sign,
            "Cancelled booking still offers a trip"):return false
        return await capture_folio("02-cancelled.png",text)
    if sign:
        if not check(file.ReturnDesk.Returning.Value==member and
            (file.ReturnDesk.Signer.Value!=member)==OS.get_cmdline_user_args().has("--successor"),"Stale office"):return false
        if not await click("pause-source",true):return false
        var doc:=platform_control("archive-open-document")
        if not check(doc!=null and doc.get_meta("history_id","")==str(file.ReturnDesk.Service.Value).replace("-",""),"Wrong supporting work"):return false
        if not await capture_folio("02-service.png",doc):return false
    if not await reload_career():return false
    for i in 3:
        if not await click("campaign-advance-week",true):return false
    var end:=await read_pointer_save()
    var target:String=before.MatchdayPlans.filter(func(p):return p.OrganizationId==owner)[0].FixtureId
    var attendees:Array=end.MatchdayPlans.filter(func(p):return p.FixtureId==target and p.OrganizationId==owner)[0].Outcome.AttendeeIds
    if not check((member in attendees)==sign and end.StandDebates[0].get("ReturnDesk")==file.get("ReturnDesk"),"Attendance contradicts review"):return false
    if not await reload_career() or not await open_letters(peer):return false
    if not await capture_folio("03-trip.png",node("pause-terms")):return false
    print("TRIP-REVIEW confirmed=",sign," attendees=",attendees.size())
    if not sign:return true
    if not await click("pause-paper",true):return false
    var paper:=platform_control("archive-open-document")
    return await capture_folio("04-review.png",paper)

func pref_key(panel:Window,id:String) -> bool:
    var command:=panel.find_child("presentation-"+id,true,false) as Button
    if not check(command!=null and command.is_visible_in_tree() and not command.disabled,
        "Expected an enabled preference "+id):return false
    command.grab_focus()
    await process_frame
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.pressed=down
        event.keycode=KEY_SPACE
        panel.push_input(event,true)
        await process_frame
    for i in 8:await process_frame
    return true

func set_notices(before:bool,apply:bool)->bool:
    if not await click("presentation-open",true):return false
    var panel:=current_scene.find_child("presentation-settings",true,false) as ConfirmationDialog
    var setting:=panel.find_child("presentation-brief-notices",true,false) as CheckButton
    if not check(setting!=null and setting.button_pressed==before and not setting.tooltip_text.is_empty(),
        "Missing, reset or unexplained preference"):return false
    if not await pref_key(panel,"brief-notices"):return false
    var available:=root.get_visible_rect()
    if not check(setting.button_pressed!=before and Rect2(Vector2.ZERO,panel.size).encloses(setting.get_global_rect()) and
        available.encloses(Rect2(panel.position,panel.size)),"Preference or dialog clipped "+str([available,panel.position,panel.size,setting.get_global_rect(),setting.button_pressed])):return false
    if not await pref_key(panel,"apply" if apply else "cancel"):return false
    var config:=ConfigFile.new()
    if not check(config.load("user://presentation.cfg")==OK and
        config.get_value("presentation","brief_notices",-1)==int(not before if apply else before),
        "Invalid saved preference"):return false
    return true
