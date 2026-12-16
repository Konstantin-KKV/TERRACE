extends "career_path_route.gd"

# Fresh personal career, one real admission and the pilot shop's actual supplier records.
func run() -> void:
    var dir := "terrace-shirt-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe collection slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing main menu"): return
    await scene_changed
    await process_frame
    if not await career_open("Nikita Lebedev") or not await click("trip-HomeTicket", true): return
    if not check(node("read-shirt-counter") == null, "Advance booking generated a shirt rack"): return
    for week in 2:
        if not await click("campaign-advance-week", true): return
    if not await click("read-ticket-box",true) or not await capture("00-admission.png"): return
    if not await click("stub-shirts",true) or not await click("shirt-choice-HistoricalOriginal",true): return
    if not check(absf(node("shirt-diagram").get_global_rect().position.y - node("shirt-choice-Replica").get_global_rect().end.y) < 120,
        "Collapsed dealer heading above the catalogue drawing"): return
    if not await capture("01-claim.png") or not await click("shirt-Purchase",true): return
    if not check(root.gui_get_focus_owner() == node("shirt-cancel"), "Purchase focused the debit first"): return
    if not await capture("02-review.png") or not await click("shirt-cancel",true): return
    var first := await read_pointer_save()
    if not check(not first.PersonalCareer.has("ShirtSlips") and first.FormatVersion < 79, "A cancelled order left a receipt"): return
    if not await click("shirt-Trace",true) or not await click("shirt-confirm",true): return
    if not await capture("03-contradiction.png"): return
    if not check(node("shirt-Purchase") == null and node("shirt-owner") == null and text_visible(choose("Conflicting records","Документы противоречат")),
        "A known false claim remained for sale"): return
    var paid := await read_pointer_save()
    var trace: Dictionary = paid.PersonalCareer.ShirtSlips[0]
    if not check(paid.FormatVersion >= 79 and trace.Action == 0 and trace.Document.Source == 1 and
        trace.Piece.Fixture == first.PersonalCareer.Trips[0].FixtureId and paid.Transactions.back().Amount == -3 and
        trace.Debit == paid.Transactions.back().Id, "Missing register history or payment"): return
    if not await click("read-career-path",true) or not await click("career-path-Life",true): return
    if not check(current_record() == trace.Record.Value, "Missing personal register entry"): return
    if not await source_payment(trace.Record.Value,trace.Debit,"04-fee"): return
    if not await click("career-source-shirt-counter",true): return
    if not check((node("shirt-choice-HistoricalOriginal") as Button).button_pressed, "Another lot opened from history"): return
    if not await return_to_entry(trace.Record.Value): return
    if not await click("campaign-advance-day",true) or not await click("read-shirt-counter",true): return
    if not await click("shirt-choice-PlayerIssued",true) or not await click("shirt-Trace",true): return
    if not await click("shirt-confirm",true) or not await capture("05-inconclusive.png"): return
    if not check(text_visible(choose("Insufficient evidence","Недостаточно данных")) and node("shirt-Purchase") != null and
        node("shirt-Trace") == null,"A missing document became a certificate or a repeat fee"): return
    if not await click("shirt-Purchase",true) or not await click("shirt-confirm",true): return
    if not await capture("06-owned.png"): return
    if not check(node("shirt-owner") != null and node("shirt-Purchase") == null,"No private ownership after debit"): return
    var acquired := await read_pointer_save()
    var slips: Array = acquired.PersonalCareer.ShirtSlips
    if not check(slips.size() == 3 and slips[1].Piece == slips[2].Piece and slips[1].Document.Source == 0 and
        slips[2].Action == 1 and slips[2].Document == null and
        acquired.Transactions.back().Amount == -slips[2].Piece.Ask and acquired.Transactions.back().Id == slips[2].Debit,
        "Purchase duplicated, repriced or certified the item"): return
    if not await click("shirt-record-Purchase",true): return
    if not check(current_record() == slips[2].Record.Value,"Purchase linked to a different object"): return
    if not await source_payment(slips[2].Record.Value,slips[2].Debit,"06b-debit"): return
    if not await click("career-source-shirt-counter",true): return
    if not await click("shirt-ticket",true) or not await click("stub-offer",true): return
    if not await click("campaign-advance-week",true) or not await click("read-ticket-box",true): return
    if not check(node("stub-owner") != null,"The auction did not settle separately"): return
    if not await click("stub-shirts",true) or not await capture("07-demand.png"): return
    var sold := await read_pointer_save()
    if not await reload_career() or not await click("read-shirt-counter",true): return
    if not await click("shirt-choice-PlayerIssued",true) or not await capture("08-reloaded.png"): return
    var serial := str(slips[2].Piece.Serial).left(8).to_upper()
    if not await click("shirt-choice-Replica",true) or not await click("shirt-unconfirmed",true): return
    if not await click("shirt-owned-" + serial,true): return
    if not check((node("shirt-choice-PlayerIssued") as Button).button_pressed and
        (node("shirt-serial") as Label).text.contains(serial), "Personal shelf opened a different shirt"): return
    var restored := await read_pointer_save()
    if not check(restored.PersonalCareer.ShirtSlips == slips and sold.Transactions == restored.Transactions and
        restored.PersonalCareer.Charity.Auctions[0].Result.Buyer != slips[2].Customer and
        text_visible(choose("Ticket sold for","Билет продан за")) and node("shirt-owner") != null and node("shirt-Purchase") == null,
        "Shirt history, demand or title failed after ticket sale and reload"): return
    print("GODOT SHIRT PROVENANCE PASS ",choose("EN","RU")," ",root.size," 3 receipts, fee 3 + 3, purchase ",slips[2].Piece.Ask)
    root.close_requested.emit()
