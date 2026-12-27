extends "phase73_balance_route.gd"

func contribution(before:Dictionary)->bool:
    var stay:=OS.get_cmdline_user_args().has("--stay")
    if not await click("read-membership",true):return false
    var picker:=node("private-departure") as OptionButton
    if not check(picker!=null and picker.item_count==(4 if stay else 5),"Unexpected private reasons"):return false
    if stay:
        return await capture_folio("01-majority.png",picker)
    picker.grab_focus()
    await step(KEY_SPACE)
    var popup:=picker.get_popup()
    if not check(popup.visible,"Reasons did not open"):return false
    for i in picker.item_count:
        if popup.get_focused_item()==4:break
        await step(KEY_DOWN)
    await step(KEY_ENTER)
    if not check(picker.get_selected_id()==4,"Dissent not selected"):return false
    if not check(picker.get_theme_font("font").get_string_size(picker.text,HORIZONTAL_ALIGNMENT_LEFT,
        -1,picker.get_theme_font_size("font_size")).x+30<=picker.size.x,"Clipped reason"):return false
    if not await capture_folio("01-dissent.png",picker) or not await click("role-Resign-",true,true):return false
    if not await click("campaign-save-command",true):return false
    var after:=read_slot()
    var notes:Array=after.History.filter(func(h):return h.Type=="PrivateDepartureReason")
    var entry:Dictionary=after.PersonalCareer.Commitments.back()
    if not check(entry.Kind==5 and int(entry.get("Reason",-1))==3 and after.FormatVersion==222 and
        notes.size()==1 and notes[0].RestrictedTo==[] and notes[0].RelatedEntityIds.size()==4 and
        after.PolicyDisputes==before.PolicyDisputes and after.Transactions==before.Transactions,
        "Changed decision, credit, private note or resignation"):return false
    if not await reload_career() or not await click("campaign-save-command",true):return false
    if not check(after==read_slot(),"Changed on resume"):return false
    if not await click("read-membership",true):return false
    return await capture_folio("02-former.png",node("read-membership"))
