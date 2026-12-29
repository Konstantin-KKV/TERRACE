extends "phase8_rival_column.gd"

func save_reply()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var letters:Array=before.TriggeredEvents.filter(func(d):return d.OrganizationId==owner and d.DefinitionId=="museum-collaboration")
    if not check(letters.size()==2 and letters[0].SelectedChoiceId=="decline-collaboration" and
        letters[1].ResolvedOn==null,"Wrong three-season correspondence"):return false
    var peer:String=letters.back().CounterpartOrganizationId
    var prior:Dictionary=before.History.filter(func(h):return h.Type=="EventResolved" and h.RelatedEntityIds[0]==letters[0].Id)[0]
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor=1.25
        for i in 4:await process_frame
    if not await click("nav-museum",true) or not await click("museum-tab-exhibitions",true):return false
    var picker:=platform_control("museum-exhibition-register") as OptionButton
    if not check(picker!=null and picker.item_count==4,"Wrong number of exhibitions"):return false
    for i in [3,2,1]:
        picker.select(i)
        picker.item_selected.emit(i)
        for j in 6:await process_frame
        var contact:=platform_control("museum-exhibition-contact") as Label
        if not check((platform_control("museum-letter-council")!=null)==(i==1) and
            (contact!=null)==(i!=2),"A different exhibition borrowed this invitation"):return false
        if i==3 and not check(choose("invitation declined","от приглашения отказались") in contact.text and
            "2026" in contact.text,"Prior answer overwritten"):return false
    if not await capture_folio("01-return.png",platform_control("museum-exhibition-contact")):return false
    if not await click("museum-letter-council",true):return false
    for i in 9:await process_frame
    var list:=platform_control("assembly-agenda-list") as ItemList
    var earlier:=platform_control("evening-previous") as Button
    var pay:=platform_control("evening-fund-collaboration") as Button
    var block:=platform_control("council-request-details") as Label
    if not await capture("02-reply.png"):return false
    if not check(list and list.item_count==47 and list.get_item_metadata(list.get_selected_items()[0])==letters[1].Id
        and earlier and earlier.get_meta("source")==prior.Id.replace("-","") and "2026" in earlier.text and
        pay and "1415" in pay.text and block and "Runa Strand" in block.text and "2029" in block.text,
        "Wrong council question, date, old letter or amount"):return false
    var clip:=platform_control("campaign-scroll").get_global_rect()
    for part in [list,earlier,pay,block]:
        if not check(clip.encloses(part.get_global_rect()),"Off screen "+part.name+" "+str(part.get_global_rect())):return false
    var seen:=await save_reply()
    if not check(seen.History==before.History and seen.Transactions==before.Transactions,"Inspection had consequences"):return false
    if OS.get_cmdline_user_args().has("--prior"):
        if not await click("evening-previous",true):return false
        for i in 8:await process_frame
        var past:=platform_control("archive-open-document")
        if not check(past and past.get_meta("history_id","")==prior.Id.replace("-",""),"Wrong prior receipt"):return false
        if not await capture_folio("03-prior.png",past) or not check(seen==await save_reply(),"Reading the refusal changed state"):return false
        print("GODOT RETURN PRIOR PASS ",choose("EN","RU"))
        return true
    if not await click("evening-fund-collaboration",true):return false
    var agreed:=await save_reply()
    if not check(agreed.Transactions.size()==seen.Transactions.size()+1 and agreed.Transactions.back().Amount==-35 and
        agreed.CommunityEvents.back().EventDate=="2029-09-11","Wrong second evening"):return false
    if not await reload_career() or not check(agreed==await save_reply(),"Payment changed on load"):return false
    for i in 2:
        if not await click("campaign-advance-day",true):return false
    var held:=await save_reply()
    var result:Dictionary=held.History.filter(func(h):return h.Type=="MuseumCollaborationHeld").back()
    if not check(result.Date=="2029-09-11" and held.Collectibles.size()==agreed.Collectibles.size()+1 and
        held.Collectibles.back().SourceEventId==agreed.CommunityEvents.back().Id,"Missing delivery"):return false
    if not await reload_career() or not await open_letters(peer):return false
    var folder:=platform_control("dossier-chronology") as FoldableContainer
    folder.folded=false
    for i in 7:await process_frame
    var rows:=platform_control("relationship-timeline") as ItemList
    var search:=platform_control("relationship-history-search") as LineEdit
    var link:=node("relationship-history-source") as Button
    for item in [[choose("declined the invitation","отказалась от совместного вечера"),prior.Id],[choose("Joint reading ·","Совместное чтение ·"),result.Id]]:
        search.text=item[0]
        search.text_changed.emit(search.text)
        for i in 4:await process_frame
        if not check(rows.item_count==1 and link.visible and link.get_meta("source","")==str(item[1]).replace("-",""),
            "Missing filtered evidence "+str(item[0])+" matches="+str(rows.item_count)+" "+rows.get_item_text(0)):return false
    search.text=""
    search.text_changed.emit("")
    for i in 5:await process_frame
    var proof:String=result.Id.replace("-","")
    if not check(link.visible and link.get_meta("source","")==proof,"Lost evidence when clearing filter"):return false
    if not await capture_folio("03-timeline.png",search) or not await click("relationship-history-source",true):return false
    for i in 8:await process_frame
    var doc:=platform_control("archive-open-document")
    var detail:=platform_control("archive-selected-detail") as Label
    if not check(doc and doc.get_meta("history_id","")==proof and detail and "Runa Strand" in detail.text and
        choose("read the stories","Совместное чтение") in detail.text,"Missing source text"):return false
    if not await capture_folio("04-delivery.png",doc) or not check(held==await save_reply(),"Archive modified payment or history"):return false
    print("GODOT RETURN VISIT PASS ",choose("EN","RU")," payment=-35 cases=",letters.size())
    return true
