extends "phase8_camera_agreement.gd"

func capacity(before:Dictionary)->bool:
    var args:=OS.get_cmdline_user_args()
    var pending:=args.has("--pending")
    var ten:=args.has("--ten")
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    for i in 12:await process_frame
    var events:=node("community-event-archive") as ItemList
    var collection:=node("community-collectibles") as ItemList
    var event_count:int=before.CommunityEvents.filter(func(d):return d.OrganizationId==before.SelectedOrganizationId).size()
    if not check(events and collection and events.item_count==event_count+1 and events.is_visible_in_tree()==(event_count>0),"Wrong register size"):return false
    print("B03 dates ",event_count," ",events.get_global_rect()," objects ",collection.item_count," ",collection.get_global_rect())
    if not await capture("01-programme.png"):return false
    var clip:Rect2=node("campaign-scroll").get_global_rect()
    if event_count:
        if not await click("programme-next",true):return false
        for i in 12:await process_frame
        var font:=events.get_theme_font("font")
        var w:=font.get_string_size(events.get_item_text(0),HORIZONTAL_ALIGNMENT_LEFT,-1,events.get_theme_font_size("font_size")).x
        if not check(w+22<events.size.x and clip.encloses(events.get_global_rect()),"Summary unavailable "+str(w,events.get_global_rect(),clip)):return false
    else:
        if not check(platform_control("programme-next")==null and platform_control("programme-ledger")==null,"Ghost events"):return false
    if pending:
        var role:=platform_control("crew-role")
        if not check(root.gui_get_focus_owner()==role,"No shortcut to open work"):return false
        if not await choose_worker("Nikita",0):return false
        var details:=platform_control("crew-details") as Label
        var terms:=platform_control("crew-assignment")
        print("B03 terms ",terms.get_global_rect()," clip ",clip)
        if not check(events.size.y<116 and terms and clip.encloses(terms.get_global_rect()) and details and "17 → 14" in details.text,
            "Missing terms "+str(terms.get_global_rect(),clip)):return false
        if not await capture("02-shift.png"):return false
    elif ten:
        if not check(root.gui_get_focus_owner()==events and events.size.y<=276 and collection.size.y<=260 and collection.item_count==40,"Missing archive"):return false
        if not await capture("02-history.png"):return false
        for pressed in [true,false]:
            var key:=InputEventKey.new()
            key.keycode=KEY_END
            key.pressed=pressed
            root.push_input(key)
            await process_frame
        for i in 5:await process_frame
        if not check(events.is_selected(event_count),"End did not reach oldest event"):return false
        if not await click("community-event-artifact",true):return false
        for i in 6:await process_frame
        var source=events.get_item_metadata(event_count)
        var record=before.CommunityEvents.filter(func(d):return d.Id==source)
        if not check(record.size()==1 and collection.get_selected_items().size()==1 and
            collection.get_item_metadata(collection.get_selected_items()[0])==record[0].Outcome.CollectibleId and
            clip.encloses(collection.get_global_rect()) and collection.has_focus(),"Wrong memento after End"):return false
        if not await capture("03-first-memento.png"):return false
        if not await click("programme-next",true):return false
        for i in 6:await process_frame
        for pressed in [true,false]:
            var key:=InputEventKey.new()
            key.keycode=KEY_HOME
            key.pressed=pressed
            root.push_input(key)
            await process_frame
        if not check(events.is_selected(1),"Home selected the summary or no event"):return false
    elif args.has("--cups"):
        if not check(collection.item_count==2 and choose("Cups · 2","Турниры · 2") in events.get_item_text(0),"Missing cups"):return false
        for row in 2:
            collection.select(row)
            collection.item_selected.emit(row)
            var medal:String=collection.get_item_metadata(row)
            var event:Dictionary=before.CommunityEvents.filter(func(d):return d.get("Outcome")!=null and d.Outcome.get("CollectibleId")==medal)[0]
            var note:=platform_control("community-artifact-note") as Label
            var place:=int(event.Outcome.TournamentPlace)
            var label:=choose("Tournament place %d of four","Место %d из 4")%place
            var rank:=choose("Place %d/4","Место %d из 4")%place
            var date_row:=row+2
            if not check(note and label in note.text and rank in events.get_item_text(date_row) and
                events.get_item_metadata(date_row)==event.Id and rank in events.get_item_tooltip(date_row),
                "Lost tournament result "+str(note.text)):return false
        if not await capture_folio("02-results.png",collection):return false
    else:
        if not await capture_folio("02-opening.png",platform_control("collection-choose-event")):return false
        if not await click("collection-choose-event",true):return false
        for i in 6:await process_frame
        if not check(platform_control("community-programme-kind").has_focus(),"No return to planning"):return false
    if not await click("read-ranking",true) or not await click("read-programme",true):return false
    for i in 6:await process_frame
    return check(node("community-event-archive")==events and events.is_visible_in_tree()==(event_count>0),"Lost dates after switching papers")
