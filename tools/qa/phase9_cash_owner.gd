extends "phase9_cash_draft.gd"

func review()->bool:
    var prior:=OS.get_cmdline_user_args().has("--prior")
    var restore:=OS.get_cmdline_user_args().has("--restore")
    if not await go("campaign-save-command") or not await go("nav-records") or not await go("read-audit"):return false
    var spend:=named("cashbook-spend") as Button
    var spin:=named("cashbook-expense-amount") as SpinBox
    var reason:=spend.get_parent().get_child(1) as LineEdit
    var note:=local("Private order for the first group","Заявка первой группы")
    reason.text=note
    await type_draft(spin.get_line_edit(),local("17.35","17,35"))
    await key(KEY_ENTER)
    await ready_day()
    if not verify(not spend.disabled and is_equal_approx(spin.value,17.35),"Cannot prepare first draft"):return false
    var picker:=named("campaign-group") as OptionButton
    var initial:String=picker.get_selected_metadata()
    if restore:
        if not await go("campaign-load-command"):return false
        await ready_day()
    else:
        if not verify(picker.item_count>=2 and picker.is_visible_in_tree(),"No second group"):return false
        picker.grab_focus()
        await key(KEY_SPACE)
        var popup:=picker.get_popup()
        await key(KEY_DOWN if picker.selected+1<picker.item_count else KEY_UP)
        await key(KEY_ENTER)
        await ready_day()
        if not verify(not popup.visible and picker.get_selected_metadata()!=initial,"No group change"):return false
    spend=named("cashbook-spend")
    spin=named("cashbook-expense-amount")
    reason=spend.get_parent().get_child(1)
    print("CASH BOUNDARY ",restore," retained=",reason.text==note," spin=",spin.value)
    if prior:
        if not verify(reason.text==note and is_equal_approx(spin.value,17.35),"No leak on control"):return false
        print("GODOT CASH BOUNDARY CONTROL PASS")
        return true
    if not verify(reason.text=="" and is_equal_approx(spin.value,100.0),"Leaked a pending expense"):return false
    if not await go("nav-records") or not await go("read-audit"):return false
    var balance:=text_of("cashbook-spendable")
    if not await activate(spend):return false
    if not verify(reason.has_focus() and text_of("cashbook-spendable")==balance,"Posted the previous draft"):return false
    if not await shot("01-owner",reason) or not await go("campaign-save-command"):return false
    var data:Dictionary=JSON.parse_string(FileAccess.get_file_as_string("user://campaign-save.json"))
    if not verify((data.SelectedOrganizationId==initial)==restore and data.Transactions.all(func(t):return t.Destination!=note),
        "Wrong owner or unauthorized debit"):return false
    print("GODOT CASH BOUNDARY PASS ",local("EN","RU")," reload=",restore)
    return true
