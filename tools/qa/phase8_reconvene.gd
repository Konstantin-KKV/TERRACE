extends "phase8_timeline.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var closed:Dictionary=before.History.filter(func(e):return e.Type=="OrganizationDissolved" and e.RelatedEntityIds[0]==owner)[0]
    var anchor:String=closed.Id.replace("-","")
    var label:=choose("Reconvene the association","Созвать группу")
    var cash:float=before.Organizations.filter(func(o):return o.Id==owner)[0].Cash
    if not await click("nav-overview",true) or not await click("assembly-record",true):return false
    var sheet:=node("archive-open-document") as Control
    if not check(sheet.get_meta("history_id","")==anchor,"Missing prior meeting"):return false
    if not await capture_folio("01-closure.png",node("archive-desk")):return false
    if not await click("nav-overview",true) or not await click(label,false,true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var state:=read_slot()
    var renewed:Dictionary=state.History.filter(func(e):return e.Type=="OrganizationRevived" and e.RelatedEntityIds[0]==owner)[0]
    if not check(renewed.RelatedEntityIds[1]==closed.Id and state.Organizations.filter(func(o):return o.Id==owner)[0].Cash==cash,
        "Broken closure reference or changed cash"):return false
    if not await click("nav-overview",true) or not await click("assembly-record",true):return false
    sheet=node("archive-open-document")
    if not check(sheet.get_meta("history_id","")==renewed.Id.replace("-",""),"Missing new minutes"):return false
    if not await capture_folio("02-meeting.png",node("archive-desk")):return false
    if not await click("lineage-continuity-"+owner.replace("-",""),true):return false
    if not check(sheet.get_meta("history_id","")==anchor,"Lost original closure"):return false
    if not await capture_folio("03-history.png",node("archive-desk")):return false
    print("GODOT ARCHIVE RECONVENED PASS ",owner," ",cash)
    return true
