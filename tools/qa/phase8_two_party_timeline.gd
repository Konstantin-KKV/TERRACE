extends "phase8_rival_column.gd"

func capacity(before:Dictionary)->bool:
    var d:Dictionary=before.StandDebates[0]
    var owner:String=before.SelectedOrganizationId
    var peer:String=d.Owner.Value if d.Other.Value==owner else d.Other.Value
    var letters:=OS.get_cmdline_user_args().has("--letters")
    var topic:="TwinEditionReported" if letters else "CupEntrySuspended"
    if OS.get_cmdline_user_args().has("--minutes"):topic="StandProgrammeDebate"
    var expected:Dictionary=before.History.filter(func(h):return h.Type==topic).back()
    if not await open_letters(peer):return false
    var folder:=platform_control("dossier-chronology") as FoldableContainer
    folder.folded=false
    for frame in 7:await process_frame
    var days:=platform_control("contact-dates")
    var count:=int(days.get_meta("days"))
    if not check(count==(4 if letters else 2),"Unexpected distinct contact days "+str(count)):return false
    var rows:=platform_control("relationship-timeline") as ItemList
    var search:=platform_control("relationship-history-search") as LineEdit
    var link:=node("relationship-history-source") as Button
    search.text="not-a-known-party"
    search.text_changed.emit(search.text)
    await process_frame
    if not check(not link.visible,"Stale link on an empty filter"):return false
    search.text=expected.Date
    search.text_changed.emit(search.text)
    var key:String=expected.Id.replace("-","")
    var index:=-1
    for i in rows.item_count:
        if not rows.is_item_selectable(i):continue
        rows.select(i)
        rows.item_selected.emit(i)
        if link.visible and link.get_meta("source","")==key:
            index=i
            break
    if not check(index>=0,"Missing source "+topic):return false
    search.text=""
    search.text_changed.emit("")
    for frame in 5:await process_frame
    if not check(link.visible and link.get_meta("source","")==key,"Selected record lost on filter change"):return false
    if not await capture_folio("01-days.png",days) or not await capture_folio("02-link.png",link):return false
    if not await click("relationship-history-source",true):return false
    for frame in 9:await process_frame
    var paper:=platform_control("archive-open-document")
    if not check(paper!=null and paper.get_meta("history_id","")==key,"Wrong source ID"):return false
    if not await capture_folio("03-proof.png",paper) or not await click("campaign-save-command",true):return false
    var after:=read_slot()
    return check(before.History==after.History and before.Transactions==after.Transactions,"Browsing changed history")
