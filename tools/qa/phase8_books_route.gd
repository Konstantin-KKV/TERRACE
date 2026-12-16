extends "phase8_loan_route.gd"

func show_forecast(name:String,month:String,pay:bool)->bool:
    if not await click("nav-records",true) or not await click("read-audit",true):return false
    var line:=node("budget-projection") as Label
    if not check(line!=null and line.is_visible_in_tree(),"Missing dues forecast"):return false
    var projected:=choose("Dues 40 · To parent 20 · Retained 20","Взносы 40 · В штаб 20 · Останется 20") if pay else choose("Dues 0 · To parent 0 · Retained 0 · Collection paused","Взносы 0 · В штаб 0 · Останется 0 · Сбор приостановлен")
    if not check(line.text==month+" · "+projected,"Dues forecast mismatch "+line.text):return false
    return await capture_folio(name+".png",line)

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var pay:=OS.get_cmdline_user_args().has("--pay")
    var initial:int=540 if pay else 552
    if not check(before.Organizations.filter(func(o):return o.Id==owner)[0].Cash==initial,"Wrong constitution or opening balance"):return false
    if not await show_forecast("00-reserve","01.09.2051",false):return false
    if not await super.capacity(before):return false
    if not await show_forecast("07-forecast","01.10.2051",pay):return false
    for week in 3:
        if not await click("campaign-advance-week",true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var final:=read_slot()
    var cash:int=final.Organizations.filter(func(o):return o.Id==owner)[0].Cash
    if not check(final.CurrentDate=="2051-10-02" and cash==initial-70+int(pay)*40 and
        final.Transactions.slice(0,before.Transactions.size())==before.Transactions,"Balance or old books changed "+str(cash)):return false
    for date in ["2051-09-01","2051-10-01"]:
        var income:Array=final.Transactions.filter(func(t):return t.Date==date and t.Category=="Membership dues" and t.Destination==owner)
        var paid:Array=final.Transactions.filter(func(t):return t.Date==date and t.Category=="Branch remittance" and t.Source==owner)
        if not check(income.size()==int(pay) and paid.size()==int(pay) and (not pay or
            (income[0].Amount==40 and paid[0].Amount==-20)),"Remittance without a collection or missing income"):return false
    var votes:Array=final.History.filter(func(h):return h.Type=="MembershipDuesResumed" and h.RestrictedTo==[owner] and h.Date>before.CurrentDate)
    if not check(votes.size()==int(pay) and (not pay or votes[0].Date=="2051-09-01"),"Wrong timing or duplicate resumption"):return false
    if not await show_forecast("08-reopened","01.11.2051",pay):return false
    if pay:
        var label:=choose("Branch remittance","Отчисления в штаб")
        if not check(label in node("cashbook-last-receipt").text,"Untranslated collection"):return false
        if not await click("cashbook-last-receipt",true):return false
        var detail:=node("ledger-selected-detail") as Label
        var due:Dictionary=final.Transactions.filter(func(t):return t.Date=="2051-10-01" and t.Category=="Branch remittance" and t.Source==owner)[0]
        if not check(detail.is_visible_in_tree() and node("read-receipts").button_pressed and
            node("ledger-selected-amount").text.begins_with("−20") and label in detail.text and
            detail.text.ends_with(choose("To · ","Кому · ")+"Northport Stand Assembly") and
            node("cashbook-receipt").get_meta("transaction_id")==due.Id.replace("-",""),"Wrong recipient or posting "+detail.text):return false
        if not await capture_folio("09-entry.png",detail):return false
    print("GODOT READING DUES PASS ",root.size," ",choose("EN","RU")," opening=",initial," final=",cash," months=2 resumed=",votes.size()," reload=4")
    return true
