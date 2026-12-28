extends "phase8_platform_route.gd"

func check_union_receipt(payment:String,filename:String)->bool:
    var key:=payment.replace("-","")
    if not await click("archive-payment-"+key,true):return false
    var slip:=platform_control("cashbook-receipt")
    if not check(slip!=null and slip.get_meta("transaction_id","")==key,"Receipt on the wrong side"):return false
    if not await capture_folio(filename,slip) or not await click("ledger-open-record",true):return false
    for i in 7:await process_frame
    return check(platform_control("archive-payment-"+key)!=null,"Return to the joint minutes failed")

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var decline:=OS.get_cmdline_user_args().has("--opposed")
    var label:=choose("Reconvene the association","Созвать группу")
    var source:Dictionary=before.Organizations.filter(func(o):return o.Id==owner)[0]
    var host:Dictionary=before.Organizations.filter(func(o):return o.ClubId==source.ClubId and o.Id!=owner)[0]
    if not await click("nav-overview",true):return false
    if not check(platform_control("union-open-0")!=null and platform_control("union-vote-0")==null and
        find_button(label,false,true)!=null,"Independent assembly or consent step missing"):return false
    if not await click("union-open-0",true):return false
    var terms:=platform_control("union-terms-0") as Label
    if not check(terms!=null and terms.text.contains(str(int(source.Cash))) and terms.size.x>130 and terms.size.y<325,
        "Unclear transfer terms"):return false
    if not await capture_folio("01-terms.png",platform_control("hq-journal")):return false
    if not await click("union-open-0",true) or not await click("campaign-save-command",true):return false
    var cancelled:=read_slot()
    if not check(cancelled.get("Unions")==null and cancelled.Transactions==before.Transactions and
        cancelled.Organizations==before.Organizations,"Preview moved money or members"):return false
    if not await click("union-open-0",true) or not await click("union-vote-0",true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var state:=read_slot()
    var signature:Dictionary=state.Unions[0]
    var signers:Dictionary=signature.Terms
    if not check(state.FormatVersion==262 and signers.From.Value==owner and signers.Host.Value==host.Id and
        signers.Volunteers.size()==3 and signature.Entries.size()==(0 if decline else 3),
        "Wrong approval or missing names"):return false
    var paid:Array=state.Transactions.filter(func(t):return t.Category=="Association consolidation")
    var a:Dictionary=state.Organizations.filter(func(o):return o.Id==owner)[0]
    var b:Dictionary=state.Organizations.filter(func(o):return o.Id==host.Id)[0]
    if not check(paid.size()==(0 if decline else 2) and a.Cash==(source.Cash if decline else 0) and
        a.Cash+b.Cash==source.Cash+host.Cash and b.LeaderId==host.LeaderId,"Repeated payment or changed office"):return false
    if not await click("nav-overview",true):return false
    var result:=platform_control("union-report") as Label
    if not check(result!=null and platform_control("union-open-0")==null and
        (find_button(label,false,true)!=null)==decline and (platform_control("union-host")!=null)==(not decline),
        "Closed roll reopened or rejected vote blocks revival"):return false
    if not await capture_folio("02-result.png",platform_control("hq-journal")) or not await click("union-minutes",true):return false
    for frame in 7:await process_frame
    var current:=platform_control("archive-selected-detail") as Label
    if not check(current!=null and current.text.contains(host.Name) and
        platform_control("lineage-continuity-"+owner.replace("-",""))!=null,"Missing original association"):return false
    if not decline and not check(platform_control("archive-payment-"+str(signature.Debit).replace("-",""))!=null and
        platform_control("archive-payment-"+str(signature.Credit).replace("-",""))==null,"Wrong outgoing ledger side"):return false
    if not await capture_folio("03-minutes.png",current):return false
    if not decline and not await check_union_receipt(signature.Debit,"03b-debit.png"):return false
    if not await click("lineage-continuity-"+owner.replace("-",""),true):return false
    var closure:=node("archive-open-document") as Control
    if not check(closure.get_meta("history_id","")==str(signers.Closure.Value).replace("-",""),"Wrong prior closure"):return false
    if not await click("nav-overview",true):return false
    if decline:
        if not await click(label,false,true):return false
    else:
        if not await click("union-host",true) or not await click("nav-overview",true):return false
        if not check(platform_control("union-received")!=null and platform_control("hq-closed-room")==null,
            "Receiving register unavailable"):return false
        if not await click("union-received",true):return false
        for frame in 7:await process_frame
        if not check(platform_control("archive-payment-"+str(signature.Credit).replace("-",""))!=null and
            platform_control("archive-payment-"+str(signature.Debit).replace("-",""))==null,"Wrong ledger side"):return false
        if not await capture_folio("04-host.png",platform_control("archive-selected-detail")):return false
        if not await check_union_receipt(signature.Credit,"05-credit.png"):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true) or not await reload_career():return false
    var later:=read_slot()
    if not check(later.SelectedOrganizationId==(owner if decline else host.Id) and later.Unions==state.Unions and
        later.Transactions.filter(func(t):return t.Category=="Association consolidation")==paid,
        "Archive or cash changed after a week"):return false
    print("GODOT UNION ",not decline," ",a.Cash," ",b.Cash)
    return true
