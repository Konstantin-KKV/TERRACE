extends "phase8_rival_column.gd"

func calendar(kind:int,days:int)->bool:
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var selector:=platform_control("community-programme-kind") as OptionButton
    var offset:=platform_control("community-programme-days") as SpinBox
    if not check(selector!=null and offset!=null,"Missing programme date"):return false
    selector.select(kind)
    selector.item_selected.emit(kind)
    offset.value=days
    for frame in 7:await process_frame
    return true

func capacity(before:Dictionary)->bool:
    var d:Dictionary=before.StandDebates[0]
    var guest:String=before.SelectedOrganizationId
    var peer:String=d.Owner.Value
    if not check(guest==d.Other.Value,"The guest must decide"):return false
    if OS.get_cmdline_user_args().has("--conflict"):
        if not await calendar(0,3):return false
        var warning:=platform_control("community-forecast") as Label
        if not check(warning!=null and "28" in warning.text and not node("community-reserve").disabled,"No warning on overlapping dates"):return false
        if not await capture_folio("01-warning.png",warning) or not await click("community-reserve",true):return false
        var ordered:=await read_pointer_save()
        if not check(ordered.Transactions.back().Amount==-35 and ordered.CommunityEvents.back().EventDate==d.Entries.back().Due,
            "The separate booking did not go through"):return false
        if not await reload_career():return false
        for day in 3:
            if not await click("campaign-advance-day",true):return false
        var clash:=await read_pointer_save()
        var decision:Dictionary=clash.StandDebates[0]
        if not check(clash.FormatVersion==280 and decision.Entries.back().People.size()==2 and
            decision.Ruling.Conflict.Value==ordered.CommunityEvents.back().Id,"Missing clash notice"):return false
        if not await reload_career() or not await open_letters(peer):return false
        if not check(platform_control("cup-review")==null,"Review too soon"):return false
        if not await capture_folio("02-restriction.png",platform_control("cup-notice")):return false
        if not await click("cup-paper",true):return false
        for frame in 8:await process_frame
        var note:=platform_control("archive-open-document")
        if not check(note!=null and note.get_meta("history_id","")==decision.Ruling.Notice.Value.replace("-",""),"Wrong notice"):return false
        return await capture_folio("03-notice.png",note)
    var lapse:=OS.get_cmdline_user_args().has("--lapse")
    if not await calendar(2,6):return false
    var reason:=platform_control("community-date-note") as Label
    if not check(reason!=null and choose("Relationships","Отношения") in reason.text and node("community-reserve").disabled,"Cup hold is not enforced"):return false
    if not await capture_folio("01-hold.png",reason):return false
    if not await open_letters(peer):return false
    if not check((platform_control("cup-review")==null)==lapse,"Wrong return conditions"):return false
    if not await capture_folio("02-review.png",platform_control("cup-terms")):return false
    if not await click("campaign-advance-day" if lapse else "cup-review",true):return false
    var after:=await read_pointer_save()
    var end:Dictionary=after.StandDebates[0].Ruling.Return
    var history:Dictionary=after.History.filter(func(h):return h.Id==end.Record.Value)[0]
    if not check(history.Type==("CupEntryElapsed" if lapse else "CupEntryRestored") and (end.Evidence==null)==lapse and
        history.RestrictedTo==[guest,peer] and (lapse or after.Transactions==before.Transactions),"Wrong review or extra payment"):return false
    if not await reload_career() or not await open_letters(peer):return false
    if not check(platform_control("cup-review")==null and platform_control("cup-return")!=null,"Duplicated review"):return false
    if not await capture_folio("03-return.png",platform_control("cup-notice")):return false
    if not await calendar(2,6):return false
    var days:=platform_control("community-programme-days") as SpinBox
    for n in range(6,16):
        if not node("community-reserve").disabled:break
        days.value=n+1
        await process_frame
    if not check(not node("community-reserve").disabled,"No entry after return"):return false
    if not await click("community-reserve",true):return false
    var paid:=await read_pointer_save()
    if not check(paid.Transactions.back().Amount==-65 and paid.CommunityEvents.back().OrganizationId==guest,"Cup fee not charged once"):return false
    if not await reload_career():return false
    return check(paid==await read_pointer_save(),"Cup ruling did not survive second load")
