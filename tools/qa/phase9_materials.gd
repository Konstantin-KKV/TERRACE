extends "phase8_platform_route.gd"

func before_order(before:Dictionary)->bool:
    if not await click("nav-matchday",true):return false
    if not await click(choose("Bookings, partners and designs for any fixture","Бронь, партнёры и эскизы по матчам"),false,true):return false
    var picker:=platform_control("matchday-layout-picker") as OptionButton
    var partner:=platform_control("matchday-display-partner-picker") as OptionButton
    if not check(picker!=null and partner!=null,"Missing order controls"):return false
    var checked:=0
    for i in picker.item_count:
        var choice:=str(picker.get_item_metadata(i))
        if choice not in ["coordinated-flags","card-stripes"]:continue
        picker.select(i)
        picker.item_selected.emit(i)
        partner.select(0)
        partner.item_selected.emit(0)
        for j in 6:await process_frame
        var offer:=platform_control("home-order-offer") as Label
        var price:="60" if choice=="coordinated-flags" else "140"
        var balance:=platform_control("home-order-balance") as Label
        var full:float=before.Organizations.filter(func(o):return o.Id==before.SelectedOrganizationId).front().Cash
        if not check(offer and price in offer.text and balance and str(int(full)-int(price)) in balance.text,"Credit counted before completion"):return false
        if not await capture_folio("00-"+price+".png",platform_control("home-order-sheet")):return false
        checked+=1
    if not check(checked==2,"Did not quote both orders"):return false
    if partner.item_count>1:
        partner.select(1)
        partner.item_selected.emit(1)
        for j in 6:await process_frame
        var notice:=platform_control("home-order-offer") as Label
        if not check(notice and choose("Outside","не оплатит") in notice.text,"Joint order eligible"):return false
        if not await capture_folio("00-joint.png",platform_control("home-order-sheet")):return false
    var state:=await read_pointer_save()
    return check(state.get("Transactions",[]).size()==before.Transactions.size() and state.Choreographies.is_empty(),"Preview charged the group")

func capacity(before:Dictionary)->bool:
    if "--before-order" in OS.get_cmdline_user_args():return await before_order(before)
    var owner:String=before.SelectedOrganizationId
    var order:Dictionary=before.Choreographies.filter(func(c):return c.OrganizationId==owner).front()
    var cash:float=before.Organizations.filter(func(o):return o.Id==owner).front().Cash
    var uid:String=order.Id.replace("-","")
    var debit:String=order.TransactionId.replace("-","")
    var claim:="materials-claim-"+uid
    if not await click("nav-group",true):return false
    var price:=platform_control("materials-terms-"+uid) as Label
    var offer:=platform_control(claim) as Button
    if not check(price and offer and offer.get_meta("debit")==debit and str(int(cash)) in price.text and
        str(int(cash+order.Cost)) in price.text and str(int(order.Cost)) in offer.text,"Missing explicit quote"):return false
    if not await capture_folio("01-offer.png",platform_control("council-last-decision")):return false
    var area:=node("campaign-scroll") as ScrollContainer
    area.ensure_control_visible(offer)
    for i in 4:await process_frame
    if not check(area.get_global_rect().grow(1).encloses(offer.get_global_rect()) and
        area.get_global_rect().grow(1).encloses(price.get_global_rect()),"Decision separated from terms"):return false
    if not await click("materials-check-"+uid,true):return false
    if not await on_posting(debit,"02-expense"):return false
    if not await click("nav-group",true) or not await click(claim,true):return false
    if not check(platform_control(claim)==null and platform_control("materials-settled")!=null,"Missing settlement"):return false
    if not await capture_folio("03-settled.png",platform_control("materials-settled")):return false
    var after:=await read_pointer_save()
    if not check(after.get("FormatVersion",0)==313,"No saved reimbursement"):return false
    var actual:Dictionary=after.Choreographies.filter(func(c):return c.Id==order.Id).front()
    var receipt:Dictionary=actual.ClubPayment
    var entries:Array=after.Transactions.filter(func(t):return t.Id==receipt.Transfer)
    var papers:Array=after.History.filter(func(h):return h.Id==receipt.Receipt.Value)
    var balance:float=after.Organizations.filter(func(o):return o.Id==owner).front().Cash
    if not check(after.Transactions.size()==before.Transactions.size()+1 and entries.size()==1 and entries[0].Amount==order.Cost
        and entries[0].Destination==owner and balance==cash+order.Cost and papers.size()==1 and papers[0].RestrictedTo==[owner]
        and papers[0].RelatedEntityIds.has(order.TransactionId) and papers[0].RelatedEntityIds.has(receipt.Agreement.Value),
        "Money or visibility drift"):return false
    var credit:String=receipt.Transfer.replace("-","")
    if not await reload_career() or not await click("nav-group",true):return false
    if not check(platform_control(claim)==null,"Double claim on reload") or not await click("materials-credit",true):return false
    if not await on_posting(credit,"04-credit"):return false
    var link:=platform_control("ledger-open-record")
    if not check(link and link.get_meta("history_id","")==str(receipt.Receipt.Value).replace("-",""),"Missing route back to receipt"):return false
    if not await click("cashbook-related-payment",true) or not await on_posting(debit,"05-original"):return false
    if not await click("nav-group",true) or not await click("materials-history",true):return false
    for i in 14:await process_frame
    var record:=platform_control("archive-payment-"+credit)
    if not check(record and platform_control("archive-payment-"+debit),"Missing linked documents"):return false
    if not await capture_folio("06-record.png",record) or not await click("archive-payment-"+credit,true):return false
    if not await on_posting(credit,"07-from-register"):return false
    print("MATERIALS ",cash," +",order.Cost," = ",balance," on ",receipt.PaidOn)
    return true

func on_posting(id:String,tag:String)->bool:
    for frame in 7:await process_frame
    var paper:=platform_control("cashbook-receipt")
    if not check(paper and paper.get_meta("transaction_id","")==id,"Wrong payment "+tag):return false
    return await capture_folio(tag+".png",paper)
