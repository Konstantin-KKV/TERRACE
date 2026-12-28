extends "phase8_linked_season.gd"

func lettering(field_name:String,words:String)->bool:
    var field:=named_control(field_name) as LineEdit
    if not check(field!=null and field.is_visible_in_tree(),"No field "+field_name):return false
    field.grab_focus()
    field.select_all()
    await type_query(root,words)
    for i in 4:await process_frame
    return check(field.text==words,"Did not enter "+words)

func switch_country(de:bool,previous:Dictionary)->bool:
    if not await click("nav-culture",true):return false
    var source:="cut-barge-v1" if de else "cut-platform-clock-v1"
    var other:="cut-platform-clock-v1" if de else "cut-barge-v1"
    var title:=choose("Paper barge","Бумажная баржа") if de else choose("Platform clock","Часы на перроне")
    var stamp:=named_control("design-template-local") as Button
    var layers:=named_control("design-layers") as ItemList
    if not check(stamp!=null and stamp.is_visible_in_tree() and stamp.get_meta("stencil_id","")==source and
        title in stamp.tooltip_text and stamp.icon!=null and layers.item_count==0,"Local sheet missing or blank"):return false
    if not await capture_folio("07-rack.png",stamp):return false
    if not await ibai_choice("design-stencil-family",4):return false
    if not await lettering("design-find-stencil",choose("barge","баржа") if de else choose("clock","часы")):return false
    if not check(stamp.is_visible_in_tree() and not named_control("design-template-station").is_visible_in_tree()
        and not named_control("design-template-floodlights").is_visible_in_tree(),"Wrong local search"):return false
    if not await click("design-template-local",true):return false
    if not check(layers.item_count==5 and (stamp.disabled or not stamp.is_visible_in_tree()),"Local layer overwrite"):return false
    for i in 5:
        if not check(layers.get_item_icon(i)!=null and source in layers.get_item_tooltip(i),"Uncredited cut "+str(i)):return false
    if not await click("design-layer-undo",true):return false
    if not check(layers.item_count==0 and await campaign_data()==previous,"One undo did not unwind the full draft"):return false
    if not await click("design-template-local",true) or not await lettering("design-name-input",title):return false
    if not await capture_folio("08-proof.png",named_control("design-canvas")):return false
    if not await click("design-save",true):return false
    var saved:=await campaign_data()
    if not check(saved.StandDesigns.size()==1 and saved.Transactions==previous.Transactions and
        saved.Choreographies==previous.Choreographies and saved.StandDesigns[0].Revisions[0].Layers.all(
            func(item):return item.StencilId==source),"Saving changed the cash or lost provenance"):return false
    if not await click("workshop-review-saved-design",true) or not await click("matchday-choreography-commit",true):return false
    var paid:=await campaign_data()
    if not check(paid.Choreographies.size()==1,"Wrong order count"):return false
    var order:Dictionary=paid.Choreographies[0]
    var price:=63 if de else 48
    if not check(order.Cost==price and order.Design.Revision==1 and paid.Transactions.size()==saved.Transactions.size()+1,
        "Expected a single payment of "+str(price)+", got "+str(order.Cost)):return false
    if not await capture("09-paid.png") or not await restore_campaign():return false
    if not check(await campaign_data()==paid,"Booking changed after reload"):return false
    var day:="2026-08-09" if de else "2026-07-18"
    var days:=int((Time.get_unix_time_from_datetime_string(day)-Time.get_unix_time_from_datetime_string(paid.CurrentDate))/86400)
    if not await weeks(floori(days/7.0)):return false
    for i in days%7:
        if not await click("campaign-advance-day",true):return false
    var finished:=await campaign_data()
    var result:Dictionary=finished.Choreographies.filter(func(c):return c.Id==order.Id)[0].Outcome
    if not check(finished.CurrentDate==day and result.ResolvedOn==day and result.Result==2 and
        result.OrganizerParticipantIds.size()==(6 if de else 3),"The paid edition never reached the stand"):return false
    if not await click("nav-culture",true) or not await change_stand("Rani voz" if de else "Der Papierkahn"):return false
    if not await click("nav-culture",true):return false
    var alternate:=named_control("design-template-local") as Button
    if not check(named_control("design-find-stencil").get("text")=="","Another desk inherited the search"):return false
    if not check(alternate.is_visible_in_tree() and alternate.get_meta("stencil_id","")==other and not alternate.disabled,
        "Previous country's drawing offered after switch"):return false
    if not await capture_folio("10-other.png",alternate):return false
    var last:=await campaign_data()
    if not check(last.SelectedOrganizationId!=previous.SelectedOrganizationId and last.StandDesigns==saved.StandDesigns and
        last.Choreographies==finished.Choreographies and last.Transactions==finished.Transactions,
        "Changing country replaced a receipt"):return false
    if not await change_stand("Der Papierkahn" if de else "Rani voz"):return false
    var expected:=choose("barge","баржа") if de else choose("clock","часы")
    if not check(named_control("design-find-stencil").get("text")==expected and
        named_control("design-template-local").get_meta("stencil_id","")==source,"Return lost the first desk's search"):return false
    if not await capture_folio("11-back.png",named_control("design-find-stencil")):return false
    print("GODOT LOCAL CUT PASS ",choose("EN","RU")," ",source," date=",day," price=",price,
        " holders=",result.OrganizerParticipantIds.size()," other=",other)
    return true
