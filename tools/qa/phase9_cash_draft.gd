extends "phase9_cash_input.gd"

func type_draft(line:LineEdit,raw:String)->void:
    line.grab_focus()
    await ready_day()
    if not line.is_editing():
        await key(KEY_ENTER)
        await ready_day()
    line.select_all()
    for ch in raw:
        for down in [true,false]:
            var event:=InputEventKey.new()
            event.unicode=ch.unicode_at(0)
            event.keycode=event.unicode
            event.pressed=down
            root.push_input(event,true)
            await process_frame

func review()->bool:
    if not await go("nav-records") or not await go("read-audit"):return false
    var spend:=named("cashbook-spend") as Button
    var amount:=named("cashbook-expense-amount") as SpinBox
    var line:=amount.get_line_edit()
    var purpose:=spend.get_parent().get_child(1) as LineEdit
    var note:=local("Newspaper paper","Газетная бумага")
    purpose.text=note
    var prior:=OS.get_cmdline_user_args().has("--prior")
    if "--repeat" in OS.get_cmdline_user_args():
        amount.value=17.35
        if not await activate(spend) or not await activate(spend) or not await go("campaign-save-command"):return false
        var control:Dictionary=JSON.parse_string(FileAccess.get_file_as_string("user://campaign-save.json"))
        var duplicate:Array=control.Transactions.filter(func(t):return t.Category=="Organizational expense" and t.Source==control.SelectedOrganizationId)
        if not verify(duplicate.size()==2 and duplicate.all(func(t):return t.Destination==note and is_equal_approx(t.Amount,-17.35)),
            "No duplicate on control"):return false
        print("GODOT CASH DUPLICATE CONTROL PASS ",duplicate.size())
        return true
    var accepted:=0
    var count:=0
    for raw in [local("17.356","17,356"),"40+20","1e2","6*8","25/2","100+0"]:
        count+=1
        await type_draft(line,raw)
        if not verify(line.text==raw.replace(",",".") and line.is_editing(),"Keystrokes did not reach editor "+raw):return false
        print("DRAFT RAW ",raw," line=",line.text," focus=",line.has_focus()," disabled=",spend.disabled)
        if not prior and not verify(spend.disabled and text_of("cashbook-spendable")==units_of("1000"),"Invalid live draft "+raw):return false
        if count%2:await key(KEY_ENTER)
        else:purpose.grab_focus()
        await ready_day()
        print("DRAFT ",raw," -> ",line.text," value=",amount.value," enabled=",not spend.disabled)
        if not spend.disabled:accepted+=1
        if not prior:
            if not verify(spend.disabled and line.text==raw.replace(",",".") and text_of("cashbook-spendable")==units_of("1000"),
                "Changed amount enabled or hidden"):return false
            if not verify(local("decimal places","знаков после запятой") in text_of("cashbook-expense-preview") and
                spend.accessibility_description==text_of("cashbook-expense-preview"),"Missing entry explanation"):return false
            # A queued activation must hit the same guard as the disabled button.
            spend.pressed.emit()
            await ready_day()
            if not verify(spend.disabled and purpose.text==note and text_of("cashbook-spendable")==units_of("1000"),
                "Stale action charged or cleared a rejected entry"):return false
        if count==1 and not await shot("01-invalid",line):return false
    if prior:
        print("UNSAFE ",accepted)
        if not verify(accepted==count,"Different control behavior"):return false
        print("GODOT CASH DRAFT CONTROL PASS ",accepted," unsafe re-enablings")
        return true
    if "--switch" in OS.get_cmdline_user_args():
        for i in 2:
            var language:=named("interface-language") as OptionButton
            if not verify(language!=null,"Missing language selector"):return false
            ru=not ru
            language.select(1 if ru else 0)
            language.item_selected.emit(language.selected)
            await ready_day()
            spend=named("cashbook-spend")
            amount=named("cashbook-expense-amount")
            line=amount.get_line_edit()
            purpose=spend.get_parent().get_child(1)
            if not verify(spend.disabled and line.text=="100+0" and purpose.text==note,"Language change enabled a rejected amount"):return false
        if not await go("nav-records") or not await go("read-audit"):return false
    await type_draft(line,local("17.35","17,35"))
    await key(KEY_ENTER)
    await ready_day()
    if not verify(not spend.disabled and is_equal_approx(amount.value,17.35),"Correction not accepted"):return false
    if not await shot("02-valid",line) or not await activate(spend) or not await activate(spend):return false
    if not verify(purpose.text.is_empty() and purpose.has_focus() and
        local("Enter the spending purpose first","Укажите назначение расхода") in text_of("campaign-status"),
        "Repeated key submitted twice"):return false
    if not await go("campaign-save-command"):return false
    var saved:Dictionary=JSON.parse_string(FileAccess.get_file_as_string("user://campaign-save.json"))
    var entries:Array=saved.Transactions.filter(func(t):return t.Category=="Organizational expense" and t.Source==saved.SelectedOrganizationId)
    if not verify(entries.size()==1 and is_equal_approx(entries[0].Amount,-17.35) and entries[0].Destination==note,
        "Expected exactly one corrected debit"):return false
    if not await go("campaign-load-command"):return false
    await ready_day()
    if not await go("nav-records") or not await day_ok("2026-07-01",local("1000 → 982.65","1000 → 982,65")):return false
    print("GODOT CASH DRAFT PASS ",local("EN","RU")," scale=",root.content_scale_factor)
    return true
