extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var run:Dictionary=before.GoodsRuns[0]
    var reopen:=OS.get_cmdline_user_args().has("--reopen")
    var stored:=OS.get_cmdline_user_args().has("--stored")
    var shop:=run.get("Stall")!=null and run.get("Returned")==null
    var advance:=run.get("Deposit")!=null
    var cash=before.Organizations.filter(func(o):return o.Id==owner)[0].Cash
    if not await click("nav-overview",true):return false
    var stock:=platform_control("assembly-stock") as Label
    if not check(stock!=null and stock.size.y<162 and stock.size.x>130 and run.Owner.Value==owner,"Missing inventory"):return false
    if reopen or stored:
        if not check(platform_control("assembly-hold")==null and platform_control("assembly-record")!=null,
            "Settled stock still held the association open"):return false
        if not check(platform_control("hq-closed-room")!=null and platform_control("hq-lease-proof")==null and
            platform_control("hq-workshop-order")==null and platform_control("hq-agenda")==null,
            "Closed room still sells a future order"):return false
        if not await capture_folio("01-closed.png",platform_control("hq-journal")):return false
        if not check(platform_control("hq-return-cover")==null and platform_control("hq-closed-archive")!=null,
            "Missing link to the original archive"):return false
        if not await click("hq-last-order",true):return false
        var proof:=node("archive-open-document") as Control
        if not check(proof!=null and proof.get_meta("history_id","")==str(run.Receipt.Value).replace("-",""),
            "Workroom points to a different order"):return false
        if not await capture_folio("01a-original.png",node("archive-selected-detail")):return false
        if not await click("nav-overview",true) or not await click("assembly-record",true):return false
        var last:Array=before.History.filter(func(h):return h.Type=="OrganizationDissolved" and h.RelatedEntityIds[0]==owner)
        if not check(last.size()==1 and node("archive-open-document").get_meta("history_id","")==str(last[0].Id).replace("-",""),
            "Missing notice"):return false
        if not reopen:return true
        if not await click("nav-overview",true) or not await click(choose("Reconvene the association","Созвать группу"),false,true):return false
        if not await click("campaign-save-command",true) or not await reload_career():return false
        var revived:=read_slot()
        var new_roll:Array=revived.History.filter(func(h):return h.Type=="OrganizationRevived" and h.RelatedEntityIds[0]==owner)
        if not check(revived.GoodsRuns==before.GoodsRuns and revived.Transactions==before.Transactions and
            revived.Organizations.filter(func(o):return o.Id==owner)[0].Cash==cash and new_roll.size()==1 and
            new_roll[0].RelatedEntityIds[1]==last[0].Id,"Stock, treasury or assembly lost"):return false
        if not await click("nav-overview",true) or not await capture_folio("02-reopened.png",platform_control("hq-journal")):return false
        if not check(platform_control("hq-lease-proof")!=null and platform_control("hq-closed-room")==null and
            platform_control("assembly-stock")!=null,"The revived register did not restore ordinary actions"):return false
        print("GODOT REOPENED ",cash," run=",run.Id)
        return true
    if not check(platform_control("assembly-hold")!=null and platform_control("assembly-record")==null,
        "Unsettled order allowed closure"):return false
    var order:=platform_control("assembly-order-0") as Button
    if not check(order!=null and order.size.x>85,"Missing contract"):return false
    if not await capture_folio("01-hold.png",platform_control("hq-journal")) or not await click("assembly-order-0",true):return false
    var document:=node("archive-open-document") as Control
    var reference:String=before.History.filter(func(h):return h.Type=="StockConsigned")[0].Id if shop else run.Receipt.Value
    if not check(document!=null and document.get_meta("history_id","")==reference.replace("-",""),"Wrong contract"):return false
    if not await capture_folio("02-order.png",node("archive-selected-detail")):return false
    if not await click("campaign-advance-week",true) or not await click("nav-overview",true):return false
    if not check(platform_control("assembly-hold")==null and platform_control("assembly-record")==null,
        "Expected settlement before next monthly review"):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var after:=read_slot()
    var job:Dictionary=after.GoodsRuns[0]
    if not check(job.Id==run.Id and job.Owner==run.Owner and (job.get("Returned")!=null)==shop and
        (job.Stop!=null)==advance and (advance or job.Lots.size()==6),"Order remains unsettled"):return false
    if not await click("nav-overview",true) or not await capture_folio("03-settled.png",platform_control("hq-journal")):return false
    print("GODOT ASSEMBLY HOLD ",shop," ",advance," ",job.Lots.size())
    return true
