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
    for week in 2:
        if not await click("campaign-advance-week",true): return
    if not await click("campaign-career-mode",true): return
    var before := await read_pointer_save()
    if not check(before.PersonalCareer.Trips[0].Result == 0, "Expected independent attendance"): return
    if not await click("read-ticket-box",true) or not await click("stub-gift-",true,true): return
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
    if not await click("campaign-career-mode",true) or not await click("nav-museum",true): return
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
