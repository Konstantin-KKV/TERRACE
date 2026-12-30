extends "phase9_daybook.gd"

func review()->bool:
    if not await go("nav-records") or not await go("read-audit"):return false
    var spend:=named("cashbook-spend") as Button
    var amount:=named("cashbook-expense-amount") as SpinBox
    var line:=amount.get_line_edit()
    var purpose:=spend.get_parent().get_child(1) as LineEdit
    purpose.text=""
    if not await activate(spend):return false
    if not verify(purpose.has_focus() and text_of("cashbook-spendable")==units_of("1000") and
        local("Enter the spending purpose first","Укажите назначение расхода") in text_of("campaign-status"),
        "Empty purpose charged or failed silently"):return false
    line.grab_focus()
    await ready_day()
    line.select_all()
    for ch in local("17.35","17,35"):
        for down in [true,false]:
            var event:=InputEventKey.new()
            event.unicode=ch.unicode_at(0)
            event.keycode=event.unicode
            event.pressed=down
            root.push_input(event,true)
            await process_frame
    print("CASH ENTRY ",line.text," value=",amount.value)
    if not verify(local("982.65","982,65") in text_of("cashbook-expense-preview") and text_of("cashbook-spendable")==units_of("1000"),
        "No preview during typing"):return false
    await key(KEY_ENTER)
    await ready_day()
    print("CASH COMMITTED ",line.text," value=",amount.value," ",text_of("cashbook-expense-preview"))
    if not verify(is_equal_approx(amount.value,17.35) and local("982.65","982,65") in text_of("cashbook-expense-preview")
        and text_of("cashbook-spendable")==units_of("1000"),"Wrong amount committed from native typing"):return false
    var note:=local("Newspaper paper","Газетная бумага")
    purpose.text=note
    if not await shot("01-input",line) or not await activate(spend) or not await go("campaign-save-command"):return false
    var saved:Dictionary=JSON.parse_string(FileAccess.get_file_as_string("user://campaign-save.json"))
    var entries:Array=saved.Transactions.filter(func(t):return t.Category=="Organizational expense" and t.Source==saved.SelectedOrganizationId)
    if not verify(entries.size()==1 and is_equal_approx(entries[0].Amount,-17.35) and entries[0].Destination==note and purpose.text.is_empty(),
        "Expected exactly one group debit"):return false
    if not await go("campaign-load-command"):return false
    await ready_day()
    if not await go("nav-records") or not await day_ok("2026-07-01",local("1000 → 982.65","1000 → 982,65")):return false
    if not await shot("02-after",named("cashbook-day-review")):return false
    print("GODOT CASH ENTRY PASS ",local("EN","RU")," scale=",root.content_scale_factor)
    return true
