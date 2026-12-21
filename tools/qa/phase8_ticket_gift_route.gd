extends "career_path_route.gd"

# A ticket from an actual personal visit, then the receiving association's own museum.
func run() -> void:
    var dir := "terrace-museum-gift-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe ticket slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing main menu"): return
    await scene_changed
    await process_frame
    if not await career_open("Aida Karimova") or not await click("trip-HomeTicket",true): return
    # Leave this group's stand unbooked. Only the personal order can supply the admission.
    if not await click("campaign-career-mode",true): return
    var wishlist := OS.get_cmdline_user_args().has("--wishlist")
    if wishlist and not await start_wishes(): return
    for week in 2:
        if not await click("campaign-advance-week",true): return
    if not await click("campaign-career-mode",true): return
    var before := await read_pointer_save()
    if not check(before.PersonalCareer.Trips[0].Result == 0, "Expected independent attendance"): return
    var collection := OS.get_cmdline_user_args().has("--inventory")
    var held := ""
    if collection:
        if not await click("read-travel-book",true) or not await click("personal-holdings",true):return
        var item := node("personal-holdings-detail") as Label
        if not check(item!=null and item.get_meta("kind","")=="Ticket" and
            node("personal-holdings-pane").get_meta("count",0)==1,"Personal ticket missing before donation"):return
        held=item.get_meta("serial","")
        if not await capture_folio("00-personal.png",item) or not await click("personal-holdings-open",true):return
        if not check(await read_pointer_save()==before,"Inspection changed the ticket"):return
    elif not await click("read-ticket-box",true):return
    if not await click("stub-gift-",true,true): return
    if not await capture("01-review.png") or not await click("stub-keep",true): return
    var kept := await read_pointer_save()
    if not check(before == kept and find_button("stub-offer",true) != null,"Review affected inventory or bids"): return
    if not await click("stub-gift-",true,true) or not await click("stub-donate",true): return
    if not await capture("02-given.png"): return
    var donated := await read_pointer_save()
    if not check(donated.FormatVersion >= 61 and donated.PersonalCareer.TicketGifts.size() == 1 and
        donated.Transactions == before.Transactions and donated.PassportStamps == before.PassportStamps and
        node("stub-museum-owner") != null and node("stub-offer") == null, "Incorrect gift, stamp or payment"): return
    var gift: Dictionary = donated.PersonalCareer.TicketGifts[0]
    var item_id := str(gift.Stub.Id).replace("-","")
    var visit := str(gift.Stub.Fixture.Value).replace("-","")
    if not await click("stub-donation-record",true): return
    if not check(current_record() == gift.Receipt.Value, "Missing private gift receipt"): return
    if not await click("career-source-ticket-box",true) or not await return_to_entry(gift.Receipt.Value): return
    if not await reload_career() or not await click("read-ticket-box",true): return
    if not check(node("stub-offer") == null and node("stub-donate") == null, "Former owner could dispose of a gift"): return
    if collection:
        if not await click("read-travel-book",true) or not await click("personal-holdings",true):return
        if not check(node("personal-holdings-pane").get_meta("count",-1)==0 and node("personal-holdings-detail")==null,
            "The donor still owns this ticket"):return
    if not await click("campaign-career-mode",true) or not await click("nav-museum",true): return
    if collection:
        if not await click("museum-tab-register",true) or not await click("group-holdings",true):return
        var item := node("group-holdings-detail") as Label
        if not check(item!=null and item.get_meta("kind","")=="Ticket" and held==gift.Stub.Id and
            item.get_meta("serial","")==held and node("group-holdings-pane").get_meta("count",0)==1,
            "Group accession changed serial or appeared twice"):return
        if not await capture_folio("02b-group.png",item) or not await click("group-holdings-open",true):return
        if not check(node("museum-record").get_meta("object_id","")==item_id,"Group index opened a different object"):return
    if wishlist:
        await finish_wishes(visit,item_id)
        return
    if OS.get_cmdline_user_args().has("--hq-case"):
        await headquarters_case(gift)
        return
    if not await capture_folio("03-museum.png",node("museum-record")): return
    if not check(node("museum-record").get_meta("object_id","") == item_id and
        node("museum-gift-print").get_meta("fixture_id","") == visit and
        node("museum-recent-paper").get_meta("history_id","") == str(gift.Accession.Value).replace("-",""),
        "Museum showed another object, fixture or donor's private receipt"): return
    if not await click("museum-recent-paper",true) or not await capture("04-accession.png"): return
    if not await click("archive-return-to-source",true): return
    if not check(node("museum-record").get_meta("object_id","") == item_id,"Archive lost its physical object"): return
    if not await click("museum-tab-exhibitions",true) or not await click("museum-exhibition-pick",true): return
    if not await click("museum-exhibition-open",true) or not await capture_folio("05-exhibit.png",node("museum-exhibition")): return
    if not check(node("exhibition-open-"+item_id) != null, "Exhibition lost its ticket"): return
    var opened := await read_pointer_save()
    var record: Array = opened.History.filter(func(h): return h.Type == "MuseumExhibitionOpened")
    if not check(record.size() == 1 and record[0].RelatedEntityIds[1] == gift.Stub.Id and
        opened.Transactions == before.Transactions,"Substituted exhibition object or fee"): return
    if not await click("museum-exhibition-close",true): return
    if not await click("museum-tab-display",true): return
    if not check(node("museum-record").get_meta("object_id","") == item_id and
        (node("museum-custody") as Label).text.contains(choose("In storage","В хранилище")),
        "Closing an exhibit lost the museum's title"): return
    if not await click("museum-gift-match",true) or not await capture("06-match.png"): return
    if not check((node("nav-matchday") as Button).button_pressed, "No matchday source"): return
    print("GODOT TICKET GIFT PASS ", choose("EN","RU"), " ", root.size, " donor, archive, museum, exhibition, fixture")
    root.close_requested.emit()

# Continue the same real gift with a paid fit-out, no seeded inventory or room.
func search_objects(key: String, kind: int, expected: int) -> bool:
    var query := node("museum-query") as LineEdit
    var selector := node("museum-criterion") as OptionButton
    if not check(query != null and query.is_visible_in_tree() and selector.is_visible_in_tree(),"No search controls"): return false
    query.text = key
    query.text_changed.emit(query.text)
    await process_frame
    selector.select(kind)
    selector.item_selected.emit(kind)
    await process_frame
    return check((node("museum-list") as ItemList).item_count == expected,"Unexpected search result for "+key+" / "+str(kind))

func headquarters_case(gift: Dictionary) -> void:
    var item_id := str(gift.Stub.Id).replace("-","")
    if not check(node("museum-case-terms") != null and node("museum-pin") == null,"Unfitted room accepted a display"): return
    if not await click("nav-overview",true) or not await click("hq-rent-room",true) or not await click("hq-fit-out-room",true): return
    if not await click("campaign-advance-week",true) or not await click("nav-museum",true): return
    if not await click("museum-tab-register",true): return
    if not await search_objects("Aida Karimova",0,0) or not await search_objects(item_id,2,0): return
    if not await search_objects("#"+item_id.left(9),1,1): return
    if not await capture_folio("03-register.png",node("museum-query")): return
    if not await click("museum-tab-display",true): return
    var before := await read_pointer_save()
    if not await click("museum-pin",true) or not await capture_folio("04-displayed.png",node("museum-record")): return
    var posted := await read_pointer_save()
    var record: Array = posted.History.filter(func(h):return h.Type == "HeadquartersCasePlaced")
    if not check(posted.FormatVersion >= 63 and record.size()==1 and record[0].RelatedEntityIds[3] == gift.Stub.Id and
        posted.Transactions == before.Transactions and posted.PersonalCareer == before.PersonalCareer,
        "Posting changed the object, finances or private records"): return
    if not await click("museum-case-proof",true) or not await click("archive-return-to-source",true): return
    if not check(node("museum-record").get_meta("object_id","") == item_id,"Display evidence lost its object"): return
    if not await click("museum-tab-exhibitions",true): return
    if not check((node("museum-exhibition-pick") as Button).disabled, "One object could occupy two locations"): return
    if not await click("museum-tab-register",true) or not await search_objects("",8,1) or not await search_objects("",10,0): return
    if not await click("nav-overview",true) or not await capture("05-hq.png") or not await click("front-keepsake",true): return
    if not check(node("museum-record").get_meta("object_id","") == item_id and node("museum-unpin") != null,
        "HQ shortcut failed to resolve the displayed object through a stale filter"): return
    if not await reload_career() or not await click("nav-museum",true) or not await click("museum-tab-display",true): return
    var extended := OS.get_cmdline_user_args().has("--long-trail")
    if extended:
        if not await click("museum-unpin",true) or not await click("museum-pin",true):return
    if not await click("museum-unpin",true) or not await click("museum-tab-exhibitions",true): return
    if not await click("museum-exhibition-pick",true) or not await click("museum-exhibition-open",true): return
    if not await click("museum-tab-register",true) or not await search_objects("",9,1): return
    if not await click("museum-tab-display",true) or not await capture_folio("06-show.png",node("museum-record")): return
    var after := await read_pointer_save()
    if not check(node("museum-pin") == null and node("museum-unpin") == null and
        node("museum-record").get_meta("object_id","") == item_id and after.Transactions == before.Transactions and
        after.PersonalCareer == before.PersonalCareer, "Object held in two places, charged or transferred twice"): return
    var header := node("museum-itinerary") as Label
    if not check(header != null and header.is_visible_in_tree() and header.get_meta("count",0)==(6 if extended else 4)
        and header.get_meta("object_id","")==item_id,"Missing or mixed display trail"): return
    var actions := ["Exhibition","Removed","Headquarters","Received"]
    var events := ["MuseumExhibitionOpened","HeadquartersCaseRemoved","HeadquartersCasePlaced","MuseumTicketReceived"]
    if extended:
        actions.insert(3,"Removed")
        actions.insert(4,"Headquarters")
        events.insert(3,"HeadquartersCaseRemoved")
        events.insert(4,"HeadquartersCasePlaced")
    var seen := {}
    for i in actions.size():
        if i==4 and not await click("museum-move-earlier",true):return
        var step := find_button("museum-move-"+str(i%4),true)
        if not check(step != null and step.get_meta("kind","")==actions[i],
            "Mixed same-day moves at "+str(i)):return
        var source: String=step.get_meta("source","")
        if not check(not seen.has(source),"A display move was duplicated"):return
        seen[source]=true
        var notes: Array=after.History.filter(func(h):return h.Id==source)
        if not check(notes.size()==1 and notes[0].Type==events[i] and source!=gift.Receipt.Value
            and gift.Stub.Id in notes[0].RelatedEntityIds,"Unrelated or private event in display trail "+str(i)):return
    if extended:
        if not await capture_folio("07a-early.png",header) or not await click("museum-move-later",true):return
        if not check(find_button("museum-move-0",true).get_meta("kind","")=="Exhibition" and
            find_button("museum-move-later",true).disabled,"Lost latest display page"):return
    if not await capture_folio("07-trail.png",header):return
    if not await click("museum-move-1",true) or not await click("archive-return-to-source",true):return
    if not check(node("museum-record").get_meta("object_id","")==item_id and await read_pointer_save()==after,
        "An earlier move lost the selected ticket or changed custody"):return
    print("GODOT HQ CASE PASS ",choose("EN","RU"), " ",root.size," gift, filters, fit-out, receipt, reload, exhibit")
    root.close_requested.emit()

# Only the first of two requests gets a physical ticket. No extra order for the second.
var wanted_away := ""

func wishes() -> bool:
    if not await click("museum-tab-register",true): return false
    return node("museum-wishes").is_visible_in_tree() or await click("museum-wish-toggle",true)

func select_target(id: String,state: String) -> bool:
    var selector := node("museum-wish-match") as OptionButton
    for i in selector.item_count:
        if selector.get_item_metadata(i) != id: continue
        selector.select(i)
        selector.item_selected.emit(i)
        await process_frame
        var note := node("museum-wish-state")
        return check(note.get_meta("fixture_id","")==id and note.get_meta("state","")==state,"Wrong fixture state for "+id+" expected "+state)
    return check(false,"Missing museum target "+id)

func start_wishes() -> bool:
    var before := await read_pointer_save()
    if not await click("nav-museum",true) or not await wishes(): return false
    if not await click("museum-wish-add",true): return false
    var picker := node("museum-wish-match") as OptionButton
    wanted_away = str(picker.get_item_metadata(1))
    if not await select_target(wanted_away,"New") or not await click("museum-wish-add",true): return false
    if not await capture_folio("00-waiting.png",node("museum-wish-match")): return false
    var asked := await read_pointer_save()
    var records: Array = asked.History.filter(func(h):return h.Type == "MuseumTicketWanted")
    if not check(records.size()==2 and before.PersonalCareer == asked.PersonalCareer and asked.Transactions == before.Transactions and
        records[0].RelatedEntityIds.size()==2 and records[1].RelatedEntityIds.size()==2,"Request created an object, purchase or personal link"): return false
    return await click("nav-overview",true)

func finish_wishes(home: String,item: String) -> void:
    if not await wishes() or not await select_target(home,"Acquired"): return
    if not await capture_folio("03-received.png",node("museum-wish-object")) or not await click("museum-wish-object",true): return
    if not check(node("museum-record").get_meta("object_id","")==item,"Wishlist opened the wrong item"): return
    if not await click("nav-overview",true): return
    for week in 4:
        if not await click("campaign-advance-week",true): return
    var before_reload := await read_pointer_save()
    if not check(before_reload.CurrentDate=="2026-08-12" and not before_reload.PersonalCareer.IsPersonalMode,
        "Expected the group checkpoint after both collecting windows"): return
    if not await reload_career() or not await capture("04-hq.png"): return
    if not await click("nav-museum",true) or not await wishes(): return
    if not await select_target(wanted_away,"Missed") or not await capture_folio("04-missed.png",node("museum-wish-state")): return
    var after := await read_pointer_save()
    if not check(node("museum-wish-object")==null and node("museum-wish-add")==null and
        node("museum-wish-withdraw")==null and after.PersonalCareer.TicketGifts.size()==1,"Expired goal manufactured an accession or reopened"): return
    if not await select_target(home,"Acquired") or not await click("museum-wish-record",true): return
    if not await click("archive-return-to-source",true): return
    if not check(node("museum-record").get_meta("object_id","")==item,"Archive lost target after reload"): return
    print("GODOT MUSEUM WISHLIST PASS ",choose("EN","RU"), " ",root.size," request, gift, expiry, reload, archive")
    root.close_requested.emit()
