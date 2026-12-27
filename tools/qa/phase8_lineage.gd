extends "phase8_timeline.gd"

func capacity(before:Dictionary)->bool:
    var port:=OS.get_cmdline_user_args().has("--port")
    var label:=choose("New club registration","Регистрация нового клуба") if port else choose("Branch independence","Отделение группы")
    if port:
        if not await click("nav-records",true) or not await click("cashbook-archive-index",true):return false
        await time_range(label)
    else:
        if not await charter() or not await click("register-origins",true):return false
    for frame in 9:await process_frame
    var folder:=node("archive-lineage") as VBoxContainer
    var paper:=node("archive-open-document") as Control
    var records:=node("archive-records") as ItemList
    var links:Array=folder.get_children().filter(func(c):return c is Button)
    if not check(folder.is_visible_in_tree() and links.size()==(3 if port else 2),"Missing cross references"):return false
    var origin:String=paper.get_meta("history_id","")
    var go:Button=links[0 if port else 1]
    var id:String=go.get_meta("group","")
    var owner:Dictionary=before.Organizations.filter(func(o):return o.Id.replace("-","")==id)[0]
    var trail:String=go.name
    if not await capture_folio("01-roots.png",node("archive-desk")) or not await click(trail,true):return false
    for frame in 7:await process_frame
    var subject:=node("timeline-subject") as OptionButton
    var event_type:="GroundRenewalFiled" if port else "BranchFounded"
    var initial:Dictionary=before.History.filter(func(r):return r.Type==event_type)[0]
    if not check(records.item_count>=2 and subject.get_item_text(subject.selected)==owner.Name and
        paper.get_meta("history_id","")==initial.Id.replace("-",""),"Wrong historical anchor or subject"):return false
    if not await capture_folio("02-history.png",node("archive-desk")):return false
    if not await click("archive-restore-index",true):return false
    for frame in 8:await process_frame
    if not check(paper.get_meta("history_id","")==origin and (not port or node("archive-search").text==label),"Reading place lost"):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var after:=read_slot()
    if not check(after.History==before.History and after.SelectedOrganizationId==before.SelectedOrganizationId,"Read changed campaign history or player"):return false
    print("GODOT ARCHIVE LINEAGE PASS ",owner.Name," ",id)
    return true
