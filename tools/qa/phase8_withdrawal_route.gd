extends "phase8_followup_route.gd"

func decide(note:String,commit:bool)->bool:
    if not await click("matchday-cancel-display",true):return false
    var dialog:=current_scene.find_child("display-withdraw-confirm",true,false) as ConfirmationDialog
    if not check(dialog!=null and dialog.visible and "140" in dialog.dialog_text
        and choose("No refund","Возврата нет") in dialog.dialog_text,"Missing price or terms"):return false
    var reason:=dialog.find_child("withdrawal-reason",true,false) as LineEdit
    if not check(reason!=null and reason.is_visible_in_tree() and reason.text.is_empty()
        and reason.size.x>320 and reason.max_length>note.length(),"Missing, cramped or stale note field"):return false
    reason.grab_focus()
    reason.insert_text_at_caret(note)
    for frame in 3:await process_frame
    var action:=dialog.get_ok_button() if commit else dialog.get_cancel_button()
    if not check(reason.text==note and not action.disabled and action.is_visible_in_tree(),
        "Could not choose the withdrawal action"):return false
    if commit and DisplayServer.get_name()!="headless":
        var sub:=OS.get_environment("TERRACE_CAPTURE_DIR").path_join("dialog")
        if not check(DirAccess.make_dir_recursive_absolute(sub)==OK,"Dialog directory missing"):return false
        var path:=sub.path_join("confirmation.png")
        await RenderingServer.frame_post_draw
        var viewport:Viewport=root if dialog.is_embedded() else dialog
        if not check(viewport.get_texture().get_image().save_png(path)==OK,"Native confirmation capture failed"):return false
    if dialog.is_embedded():
        var visible_rect:=root.get_visible_rect()
        var popup:=Rect2(Vector2(dialog.position),Vector2(dialog.size))
        print("POPUP ",popup," visible=",visible_rect)
        if not visible_rect.encloses(popup):
            for content in dialog.find_children("*","Control",true,false):
                print(content.name," ",content.size," min=",content.get_combined_minimum_size())
        if not check(visible_rect.encloses(popup) and popup.position.y>=37 and
            Rect2(Vector2.ZERO,popup.size).encloses(action.get_global_rect()),"Unreachable dialog buttons"):return false
    action.grab_focus()
    await process_frame
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=KEY_SPACE
        event.pressed=down
        if is_instance_valid(dialog):dialog.push_input(event,true)
        await process_frame
    for frame in 5:await process_frame
    return check(not is_instance_valid(dialog) or not dialog.visible,"Stuck in the dialog")

func contribution(before:Dictionary)->bool:
    var custom:=OS.get_cmdline_user_args().has("--written")
    var msg:=choose("Wet cards. Leave the banner up.","Карточки промокли. Оставляем баннер.")
    var stored:=msg if custom else "Organizer withdrew the display before matchday."
    var visible:=msg if custom else choose("The organizer withdrew the display before matchday.","Организатор снял показ до матча.")
    var old:Dictionary=before.Choreographies[0]
    var game:String=old.FixtureId
    if not await click("campaign-career-mode",true) or not await read_show(game):return false
    if not await decide(msg,false):return false
    var kept:=await read_pointer_save()
    if not check(kept.Choreographies==before.Choreographies and kept.Transactions==before.Transactions,
        "Back changed the order"):return false
    if not await decide("  "+msg+"  " if custom else "",true):return false
    var after:=await read_pointer_save()
    var record:Dictionary=after.Choreographies[0]
    if not check(record.Cancellation!=null and record.Cancellation.Reason==stored and
        record.ConfirmationHistoryId==old.ConfirmationHistoryId and after.Transactions==before.Transactions
        and after.MatchdayPlans==before.MatchdayPlans,"Withdrawal changed a debit, order or party"):return false
    if not await reload_career() or not await read_show(game):return false
    var posted:=platform_control("stand-withdrawal") as Label
    if not check(posted!=null and visible in posted.text and platform_control("matchday-cancel-display")==null,
        "Withdrawal not final after reload"):return false
    if not await capture_folio("01-withdrawn.png",posted):return false
    if not await click("stand-withdrawal-source",true):return false
    for frame in 4:await process_frame
    var detail:=node("archive-selected-detail") as Label
    if not check(detail!=null and visible in detail.text and "140" in detail.text,"Original note or total lost"):return false
    if not await capture_folio("02-archive.png",detail):return false
    if not await click("campaign-advance-week",true):return false
    var end:=await read_pointer_save()
    var party:Array=end.MatchdayPlans.filter(func(p):return p.FixtureId==game and p.OrganizationId==before.SelectedOrganizationId)
    if not check(end.CurrentDate=="2026-07-12" and end.Choreographies[0].Outcome==null
        and end.Choreographies[0].Cancellation==record.Cancellation and party.size()==1
        and party[0].Outcome.AttendeeIds.size()==3,"Withdrawal changed attendance or counted as a show"):return false
    if not await reload_career() or not await read_show(game):return false
    var stage:=platform_control("matchday-stand-stage")
    if not check(stage!=null and is_zero_approx(stage.get_meta("coverage",-1.0))
        and visible in platform_control("stand-withdrawal").text and platform_control("stand-next-offer")!=null,
        "Missing reason, false deployment or no alternative"):return false
    if not await capture_folio("03-ground.png",platform_control("stand-withdrawal")):return false
    print("GODOT WITHDRAWAL PASS ",choose("EN","RU")," ",root.size," written=",int(custom)," attended=3 deployed=0")
    return true
