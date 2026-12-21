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
    if OS.get_cmdline_user_args().has("--compare"):
        var compare_key := "shirt-compare-"+serial
        var baseline := await read_pointer_save()
        if not await click(compare_key,true):return
        for frame in 5: await process_frame
        var left := node("shirt-pair-current") as Control
        var right := node("shirt-pair-owned") as Control
        var close := find_button("shirt-pair-close",true)
        if not check(left!=null and right!=null and left.is_visible_in_tree() and right.is_visible_in_tree()
            and left.get_meta("serial","")!=right.get_meta("serial","") and right.get_meta("serial","")==slips[2].Piece.Serial
            and left.get_meta("club","A")==right.get_meta("club","B") and close!=null and close.has_focus()
            and left.find_child("shirt-diagram",true,false)!=null and right.find_child("shirt-diagram",true,false)!=null
            and left.get_global_rect().end.x<=right.global_position.x and right.get_global_rect().end.x<=root.get_visible_rect().size.x+1,
            "Comparison lost the selected lot, private holding, drawings, focus or width"):return
        if not await capture_folio("08b-comparison.png",close) or not await click("shirt-pair-close",true):return
        if not check(find_button(compare_key,true).has_focus() and (node("shirt-unconfirmed") as Button).button_pressed
            and not (node("shirt-comparison") as Control).visible and await read_pointer_save()==baseline,
            "Comparison changed the filter, purchase, search evidence or profile"):return
    if not await click("shirt-owned-" + serial,true): return
    if not check((node("shirt-choice-PlayerIssued") as Button).button_pressed and
        (node("shirt-serial") as Label).text.contains(serial), "Personal shelf opened a different shirt"): return
    var restored := await read_pointer_save()
    if not check(restored.PersonalCareer.ShirtSlips == slips and sold.Transactions == restored.Transactions and
        restored.PersonalCareer.Charity.Auctions[0].Result.Buyer != slips[2].Customer and
        text_visible(choose("Ticket sold for","Билет продан за")) and node("shirt-owner") != null and node("shirt-Purchase") == null,
        "Shirt history, demand or title failed after ticket sale and reload"): return
    if OS.get_cmdline_user_args().has("--sell"):
        if not await resale(restored,serial):return
    print("GODOT SHIRT PROVENANCE PASS ",choose("EN","RU")," ",root.size," 3 receipts, fee 3 + 3, purchase ",slips[2].Piece.Ask)
    root.close_requested.emit()

func resale(previous: Dictionary, serial: String) -> bool:
    if not check(node("shirt-refusal")!=null and node("shirt-sell")==null,"Buying table should close on Thursday"):return false
    for i in 2:
        if not await click("campaign-advance-day",true):return false
    if not await click("read-shirt-counter",true) or not await click("shirt-choice-PlayerIssued",true):return false
    var before:=await read_pointer_save()
    if not check(previous.PersonalCareer.ShirtSlips==before.PersonalCareer.ShirtSlips,"Changed ownership while waiting"):return false
    if not await click("shirt-sell",true):return false
    if not check(root.gui_get_focus_owner()==node("shirt-keep"),"Offer focused an irreversible sale"):return false
    if not await click("shirt-keep",true):return false
    if not check(before==await read_pointer_save(),"Viewing a price transferred ownership"):return false
    if not await click("shirt-sell",true) or not await capture("09-offer.png"):return false
    if not await click("shirt-sell-confirm",true):return false
    var sold:=await read_pointer_save()
    var transfers:Array=sold.PersonalCareer.get("ShirtTransfers",[])
    if not check(transfers.size()==1 and sold.FormatVersion==84 and sold.PersonalCareer.ShirtSlips==before.PersonalCareer.ShirtSlips
        and sold.Transactions.size()==before.Transactions.size()+1 and sold.Transactions[-1].Amount==transfers[0].Paid
        and sold.Transactions[-1].Id==transfers[0].Credit and transfers[0].Paid>0 and transfers[0].TillBefore>=transfers[0].Paid
        and transfers[0].Auction==before.PersonalCareer.Charity.Auctions[0].Result.Record,"Unsupported payout or ticket link"):return false
    if not await reload_career() or not await click("read-shirt-counter",true) or not await click("shirt-choice-PlayerIssued",true):return false
    if not check(node("shirt-owned-"+serial)==null and node("shirt-dealer-title")!=null and node("shirt-Purchase")==null
        and node("shirt-sell")==null and node("shirt-Trace")==null,"Former owner kept the shirt"):return false
    if not check(node("shirt-compare-"+serial)==null and node("shirt-comparison")==null,
        "An item transferred to the shop stayed in the comparison shelf"):return false
    if not await capture("10-title.png") or not await click("shirt-sale-source",true):return false
    if not await source_payment(transfers[0].Receipt.Value,transfers[0].Credit,"11-credit"):return false
    if not await click("resale-purchase",true):return false
    if not check(current_record()==transfers[0].Purchase.Value and sold==await read_pointer_save(),"Broken title chain"):return false
    print("GODOT RESALE PASS ",choose("EN","RU")," ",root.size," visits=1 sales=1 credit=",transfers[0].Paid," prior=linked")
    return true
