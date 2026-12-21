extends "phase8_print_guest_route.gd"

# A real two-coast trip and a named local drawing. The credited designer
# and Erik are distinct people. Only the guest must attend the evening.
func exhibition_choice(key: String, index: int) -> bool:
    var menu := node(key) as OptionButton
    if not check(menu!=null and menu.is_visible_in_tree() and index>=0 and index<menu.item_count,
        "Missing selection "+key): return false
    if not menu.disabled:
        menu.select(index)
        menu.item_selected.emit(index)
        for i in 4: await process_frame
    return check(menu.selected==index,"Wrong selection in "+key)

func workshop_key(key: String) -> bool:
    var target := find_button(key,true)
    if not check(target!=null and not target.disabled,"Missing enabled workshop control "+key): return false
    return await keyboard_button(target)

func run() -> void:
    var isolated := "terrace-guest-show-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==isolated and not FileAccess.file_exists(save_path),"Unsafe show slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"): return
    await scene_changed
    (node("start-setup") as FoldableContainer).folded=false
    for i in 3: await process_frame
    var selector := node("start-format") as OptionButton
    var civic := -1
    for i in selector.item_count:
        if selector.get_item_text(i)==choose("Pilot · civic life","Пилот · жизнь страны"): civic=i
    if not await exhibition_choice("start-format",civic) or not await exhibition_choice("start-coasts",1): return
    (node("start-seed") as LineEdit).text="15"
    for i in 4: await process_frame
    if not await click("start-new",true) or not await exchanges() or not await click("coast-visit",true): return
    if not await click("exchange-lead-matchday",true) or not await click("travel-preview-international-rail",true): return
    if not await click("travel-focus-fare",true) or not await click("matchday-book-in-details-international-rail",true): return
    for i in 3:
        if not await click("campaign-advance-week",true): return
    var met := await read_pointer_save()
    if not check(met.InternationalPrograms.size()==1 and met.InternationalPrograms[0].Cost==60 and
        met.InternationalPrograms[0].Outcome.Participants.size()==2,"No real paid crossing"): return
    if not await exchanges() or not await click("guest-house",true): return
    var host_state := await read_pointer_save()
    var stay: Dictionary = host_state.PrintStay
    var host: String = stay.Host.Value
    var people: Array = host_state.Characters.filter(func(c):return c.Name=="Erik Vale")
    if not check(people.size()==1 and stay.Crossing.Value==met.InternationalPrograms[0].Outcome.HistoryId and
        host_state.Transactions.back().Id==stay.Charge and host_state.Transactions.back().Amount==-90 and
        host_state.Transactions.back().Category=="Northport print lodging" and stay.Decision==null,"Unexpected lodging or guest"): return
    var guest: String = people[0].Id
    if not await reload_career() or not await exchanges(): return
    if not check(find_button("guest-session",true)!=null and (find_button("guest-exhibit",true)==null or find_button("guest-exhibit",true).disabled),
        "Ordinary evening missing or an unsigned print can already be booked"): return
    if not await capture_folio("01-stay.png",node("guest-grant")) or not await click("nav-culture",true): return
    var title := choose("Two shores","Два берега")
    var field := node("design-name-input") as LineEdit
    field.text=title
    field.text_changed.emit(title)
    var author := node("design-author") as OptionButton
    if not check(author!=null and author.selected==0 and author.item_count>=2,"No collective default or named designer"): return
    var credit := author.get_item_text(1)
    if not await exhibition_choice("design-author",1) or not await workshop_key("design-cut-cards"): return
    if not check(author.selected==1,"Adding a layer discarded author choice"): return
    if not await capture_folio("02-author.png",author) or not await workshop_key("design-save"): return
    var origin := await read_pointer_save()
    if not check(origin.StandDesigns.size()==host_state.StandDesigns.size()+1 and origin.StandDesigns.back().Revisions.size()==1 and
        origin.Transactions==host_state.Transactions and (origin.get("GuestShows")==null or origin.GuestShows.is_empty()),"A sketch spent money or booked a show"): return
    var design: Dictionary = origin.StandDesigns.back()
    var first: Dictionary = design.Revisions[0]
    var artist := str(design.DesignerId)
    var group: Dictionary = origin.Organizations.filter(func(o):return o.Id==host)[0]
    var creators: Array = origin.Characters.filter(func(c):return c.Id==artist)
    if not check(design.Name==title and design.OwnerId==host and artist!=guest and group.Members.has(artist) and
        creators.size()==1 and creators[0].Name in credit and first.Number==1 and first.Layers.size()==1 and
        origin.History.any(func(h):return h.Id==first.HistoryId and h.Type=="StandDesignCreated" and h.RelatedEntityIds==[design.Id,host,artist]),"Wrong host drawing or author credit"): return
    if not await exchanges(): return
    var prints := node("guest-print") as OptionButton
    if not check(prints!=null and prints.item_count>0,"No eligible edition"): return
    var which := -1
    for i in prints.item_count:
        if title in prints.get_item_text(i): which=i
    if not await exhibition_choice("guest-print",which): return
    var share := node("guest-share") as CheckButton
    var exhibit := find_button("guest-exhibit",true)
    if not check(share!=null and not share.button_pressed and exhibit!=null and exhibit.disabled and
        find_button("guest-session",true)!=null,"Expected opt-in and separate ordinary session"): return
    if not await click("guest-share",true) or not check(not exhibit.disabled,"Consent did not unlock the reservation"): return
    if not await click("guest-share",true) or not check(exhibit.disabled,"Revoked consent left payment enabled"): return
    if not check(await read_pointer_save()==origin,"Considering or revoking consent wrote a payment or history"): return
    if not await click("guest-share",true) or not await capture_folio("03-permission.png",prints): return
    if not await click("guest-exhibit",true): return
    var booked := await read_pointer_save()
    if not check(booked.FormatVersion>=176 and booked.get("GuestShows",[]).size()==1 and
        booked.CommunityEvents.size()==origin.CommunityEvents.size()+1 and booked.Transactions.size()==origin.Transactions.size()+1 and
        booked.StandDesigns==origin.StandDesigns and booked.PrintStay==stay and booked.Collectibles==origin.Collectibles,
        "The reservation bypassed the ordinary event, mutated the source or credited work early"): return
    var show: Dictionary = booked.GuestShows[0]
    var offer: Dictionary = show.Offer
    var evening: Dictionary = booked.CommunityEvents.back()
    var charge: Dictionary = booked.Transactions.back()
    var owner: Dictionary = booked.Organizations.filter(func(o):return o.Id==host)[0]
    if not check(offer.Host.Value==host and offer.Design.Value==design.Id and offer.Designer.Value==artist and
        offer.Edition.Value==first.HistoryId and offer.Opening==stay.Opening and offer.BookedOn==booked.CurrentDate and
        offer.Date==evening.EventDate and offer.Cost==35 and show.get("Outcome")==null and show.Session.Value==evening.Id and
        evening.OrganizationId==host and evening.Kind==0 and evening.Scale==0 and evening.Cost==35 and evening.Outcome==null and
        evening.TransactionId==charge.Id and charge.Category=="Community event" and charge.Amount==-35 and
        charge.Source==host and owner.Cash==group.Cash-35,"Mismatched first edition, payer or local session"): return
    var links := [host,design.Id,first.HistoryId,artist,guest,stay.Opening.Value,stay.Crossing.Value,stay.Accord.Value,evening.Id]
    var permits: Array = booked.History.filter(func(h):return h.Type=="NorthportGuestPrintPermit")
    if not check(permits.size()==1 and permits[0].Id==show.Permission.Value and permits[0].RestrictedTo==[host] and
        permits[0].RelatedEntityIds==links+[evening.SchedulingHistoryId,charge.Id,offer.Seal] and
        not booked.History.any(func(h):return h.Type=="NorthportGuestPrintShown"),
        "Missing private permission or a public showing before the evening"): return
    if not await exchanges() or not check(find_button("guest-session",true)==null and
        find_button("guest-exhibit",true)==null and node("guest-pending")!=null,"Second booking is still available"): return
    if not await capture_folio("04-booked.png",node("guest-grant")) or not await click("nav-culture",true): return
    var layers := node("design-layers") as ItemList
    if not check(layers.item_count==1 and (node("design-name-input") as LineEdit).text==title and
        not node("design-author").is_visible_in_tree(),"The booked edition or fixed artist was lost"): return
    layers.select(0)
    layers.item_selected.emit(0)
    for i in 3: await process_frame
    if not await workshop_key("design-align-right") or not await workshop_key("design-save"): return
    var changed := await read_pointer_save()
    var revised: Dictionary = changed.StandDesigns.filter(func(d):return d.Id==design.Id)[0]
    if not check(revised.Revisions.size()==2 and revised.DesignerId==artist and revised.Revisions[0]==first and
        revised.Revisions[1].Layers[0].Column!=first.Layers[0].Column and revised.Revisions[1].HistoryId!=first.HistoryId and
        changed.GuestShows==booked.GuestShows and changed.CommunityEvents==booked.CommunityEvents and
        changed.Transactions==booked.Transactions,"Editing r2 replaced the r1 permit, event or charge"): return
    if not await capture_folio("05-new-cut.png",node("design-canvas")) or not await reload_career(): return
    if not check(await read_pointer_save()==changed,"Reload changed the pending edition"): return
    if not await click("campaign-advance-week",true) or not await exchanges(): return
    var final := await read_pointer_save()
    var session: Dictionary = final.CommunityEvents.filter(func(e):return e.Id==evening.Id)[0]
    if not check(final.GuestShows.size()==1 and final.GuestShows[0].Offer==offer and
        final.GuestShows[0].Permission==show.Permission and final.GuestShows[0].Session==show.Session and
        final.GuestShows[0].get("Outcome")!=null and final.GuestShows[0].Outcome.Shown and
        session.Outcome!=null and session.Outcome.Result==1 and session.Outcome.Date==offer.Date and
        session.Outcome.Participants.size()==3 and guest in session.Outcome.Participants and
        session.Outcome.CollectibleId!=null and final.StandDesigns==changed.StandDesigns,
        "Expected an actual evening attended by Erik with one earned collectible"): return
    var archive: Array = final.Collectibles.filter(func(c):return c.SourceEventId==evening.Id)
    var records: Array = final.History.filter(func(h):return h.Type=="NorthportGuestPrintShown")
    var fees: Array = final.Transactions.filter(func(t):return t.Category=="Community event" and t.Source==host)
    var old_fees: Array = origin.Transactions.filter(func(t):return t.Category=="Community event" and t.Source==host)
    if not check(records.size()==1 and records[0].Id==final.GuestShows[0].Outcome.Record.Value and
        records[0].get("RestrictedTo")==null and records[0].Date==offer.Date and
        records[0].RelatedEntityIds==links+[session.Outcome.HistoryId,session.Outcome.CollectibleId] and
        archive.size()==1 and archive[0].Id==session.Outcome.CollectibleId and archive[0].OwnerId==host and
        fees==old_fees+[charge] and final.History.filter(func(h):return h.Type=="NorthportGuestPrintPermit")==permits and
        not final.History.any(func(h):return h.Type=="NorthportGuestPrintMissed"),
        "The first edition is not publicly credited, has a duplicate fee or lost its permission"): return
    if not await reload_career() or not await exchanges(): return
    if not check(find_button("guest-session",true)!=null and find_button("guest-exhibit",true)==null and
        find_button("guest-catalog",true)!=null and (node("guest-count") as Label).text.ends_with("1 / 2"),
        "The same design was offered twice, or the ordinary evening disappeared"): return
    if not await capture_folio("06-show.png",node("guest-grant")) or not await click("guest-catalog",true): return
    for i in 8: await process_frame
    var paper := node("archive-open-document")
    if not check(paper!=null and paper.get_meta("history_id","")==str(records[0].Id).replace("-",""),
        "Catalog did not link to the exhibition receipt"): return
    var proof := node("archive-guest-print") as GridContainer
    var description := (node("archive-selected-detail") as Label).text
    if not check(proof!=null and proof.is_visible_in_tree() and proof.get_child_count()>0 and
        proof.get_meta("edition","")==str(first.HistoryId).replace("-","") and title in description and
        creators[0].Name in description and "Erik Vale" in description and "r1" in description and
        "r2" not in description and "35" not in description,"Catalog lost the paid r1 or included private terms"): return
    if not await capture_folio("07-catalog.png",paper) or not check(await read_pointer_save()==final,
        "Reading the reloaded exhibit wrote a second payment or changed the study"): return
    print("GODOT GUEST SHOW PASS ",choose("EN","RU")," ",root.size," r1=shown r2=unshown fee=35 participants=3")
    root.close_requested.emit()
