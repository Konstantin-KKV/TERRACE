extends "phase8_rival_column.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var d:Dictionary=before.StandDebates[0]
    var peer:String=d.Owner.Value if d.Other.Value==owner else d.Other.Value
    var source:String=d.Entries.back().Record.Value
    var shared:=OS.get_cmdline_user_args().has("--shared")
    var expired:=OS.get_cmdline_user_args().has("--expired")
    if not await open_letters(peer) or not await click("programme-city-reading",true):return false
    for frame in 7:await process_frame
    var link:=platform_control("readings-column")
    if not check(link!=null and link.get_meta("source","")==source.replace("-",""),"Wrong byline source"):return false
    if not check((platform_control("readings-until")==null)==expired,"Incorrect invitation window"):return false
    if not await capture_folio("01-offer.png",link):return false
    if expired:
        if not check(platform_control("readings-Separate")==null and platform_control("readings-Shared")==null and
            choose("lapsed","истёк") in node("readings-wait").text,"Renewed a stale invitation"):return false
    else:
        if not check((platform_control("readings-Shared")!=null)==shared and platform_control("readings-Separate")!=null,"Wrong credit options"):return false
        if not await click("readings-Shared" if shared else "readings-Separate",true):return false
        var offer:=await read_pointer_save()
        var issue:Dictionary=offer.TwinEditions.back()
        var fees:Array=offer.Transactions.slice(before.Transactions.size())
        if not check(offer.FormatVersion==281 and issue.Column.Record.Value==source and issue.Column.Fixture.Value==d.Column.Fixture.Value and
            issue.Credit==int(shared) and fees.size()==2 and fees.all(func(t):return t.Amount==-35 and t.Category=="Community event") and
            fees[0].Source==owner and fees[1].Source==peer,"Wrong payments, credit or report"):return false
        if not await reload_career() or not check(offer==await read_pointer_save(),"Changed the paid order"):return false
        if shared:
            for day in 3:
                if not await click("campaign-advance-day",true):return false
        elif not await click("campaign-advance-week",true):return false
        var after:=await read_pointer_save()
        var printed:Dictionary=after.TwinEditions.back()
        if not check(printed.Result==1 and printed.Receipt!=null and printed.Agreement==issue.Agreement and
            after.History.any(func(h):return h.Id==printed.Receipt.Value and source in h.RelatedEntityIds and h.RestrictedTo==[owner,peer]),
            "Readings failed to produce a witnessed two-party record"):return false
        if not await reload_career() or not await open_letters(peer) or not await click("programme-city-reading",true):return false
        var bond:=platform_control("readings-bond") as Label
        if not check(bond!=null and (not shared or choose("Friends","Друзья") in bond.text) and
            platform_control("readings-Separate")==null,"No exchange history or missing waiting period"):return false
        if not await capture_folio("02-print.png",platform_control("readings-receipt")):return false
    if not await click("readings-column",true):return false
    for frame in 8:await process_frame
    var paper:=platform_control("archive-open-document")
    if not check(paper!=null and paper.get_meta("history_id","")==source.replace("-",""),"Wrong original source"):return false
    return await capture_folio("03-source.png",paper)
