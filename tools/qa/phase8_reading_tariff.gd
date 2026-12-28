extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var args:=OS.get_cmdline_user_args()
    var regular:="--full" in args
    var late:="--late" in args
    var quick:="--early" in args
    if not await click("nav-group",true) or not await click("council-open-roll",true):return false
    for frame in 8:await process_frame
    if "--past" in args:
        if not check(platform_control("visit-season-pay")==null and platform_control("visit-season-offer")==null,"Lapsed fare still offered"):return false
        var local:="--berlin" in args
        var proof:Dictionary=before.ArchiveVisits.back().Answer.Concession
        if not await capture_folio("04-past.png",node("visit-season-exchange")):return false
        if not await click("visit-season-local" if local else "visit-season-exchange",true):return false
        for frame in 10:await process_frame
        var doc:=platform_control("archive-open-document")
        var source:String=proof.Local.Value if local else proof.Exchange.Value
        if not check(doc!=null and doc.get_meta("history_id","")==source.replace("-",""),"Wrong supporting receipt"):return false
        if not await capture_folio("05-proof.png",doc):return false
        return check(await read_pointer_save()==before,"Reading changed prior proof")
    var drive:="--drive" in args
    if not drive:
        if not check(platform_control("visit-season-offer")!=null and platform_control("visit-earlier")!=null,"Missing spring tariff"):return false
        if not await capture_folio("01-dates.png",node("visit-season-offer")):return false
        if not await click("visit-earlier" if quick else "visit-book",true):return false
        var host:=await read_pointer_save()
        if not check(host.Transactions.size()==before.Transactions.size()+1 and host.Transactions.back().Amount==-35,"Incorrect host charge"):return false
        if not await click("desk-switch",true):return false
        for frame in 8:await process_frame
    var host_state:=await read_pointer_save()
    var invite:Dictionary=host_state.ArchiveVisits.back()
    var wait:=int((Time.get_unix_time_from_datetime_string(invite.Day)-Time.get_unix_time_from_datetime_string(host_state.CurrentDate))/86400)
    if late:
        while wait>5:
            if not await click("campaign-advance-day",true):return false
            wait-=1
        if not await click("nav-group",true) or not await click("council-open-roll",true):return false
        for frame in 8:await process_frame
    var fare:=platform_control("visit-season-pay") as Button
    var full:=platform_control("visit-pay") as Button
    if not check(full!=null and full.disabled==drive and (fare==null)==(late or quick) and (fare==null or not fare.disabled),"Wrong fare availability"):return false
    if not await capture_folio("02-reply.png",full):return false
    var reduced:=not (regular or late or quick)
    if not await click("visit-season-pay" if reduced else "visit-pay",true):return false
    var paid:=await read_pointer_save()
    var payment:Dictionary=paid.Transactions.back()
    if not check(payment.Amount==(-30 if reduced else -60) and payment.Source==paid.SelectedOrganizationId and
        payment.Source==invite.Room.Value and (payment.Source==before.SelectedOrganizationId)==drive and
        (paid.FormatVersion==300)==reduced and
        (paid.ArchiveVisits.back().Answer.get("Concession")!=null)==reduced,"Bad travel receipt"):return false
    if not await reload_career() or not check(paid==await read_pointer_save(),"Reservation changed"):return false
    while wait>0:
        if not await click("campaign-advance-week" if wait>=7 else "campaign-advance-day",true):return false
        wait-=7 if wait>=7 else 1
        for frame in 8:await process_frame
    if not await click("nav-group",true) or not await click("council-open-roll",true):return false
    for frame in 8:await process_frame
    var held:=await read_pointer_save()
    if not check(held.ArchiveVisits.back().Result==0 and held.ArchiveVisits[0]==before.ArchiveVisits[0] and
        (platform_control("visit-season-local")!=null)==reduced and held.Transactions.count(payment)==1,"Wrong delegation"):return false
    if drive:
        var drives:Array=held.CommunityEvents.filter(func(m):return m.OrganizationId==payment.Source and m.Kind==1)
        if not check(drives.size()>0 and drives.back().Outcome.Result==1,"Lost drive"):return false
    return await capture_folio("03-held.png",node("visit-result"))
