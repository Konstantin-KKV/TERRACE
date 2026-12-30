extends "assembly_table_route.gd"

# Use the same isolated member fixtures as the council register. Let the normal
# simulation generate every travel quote, payment, identifier and party.
const SAVE := "user://campaign-save.json"
const MIXED := {
    10: [11,370,"8+3"], 11: [11,370,"8+3"],
    21: [23,590,"1×20+3"], 25: [28,780,"1×20+8"],
    30: [31,870,"1×20+8+3"], 50: [51,1370,"2×20+8+3"]
}

func shot(name: String) -> void:
    if not OS.get_cmdline_user_args().has("--qa-draw"):
        await super.shot(name)
        return
    for frame in 3: await process_frame
    var folder := OS.get_environment("TERRACE_CAPTURE_DIR")
    if folder != "" and DisplayServer.get_name() != "headless":
        RenderingServer.force_draw(false)
        check(root.get_texture().get_image().save_png(folder.path_join(name + ".png")) == OK, "Could not capture trip")

func read_state() -> Dictionary:
    if not await press_text("Save","Сохранить"): return {}
    return JSON.parse_string(FileAccess.get_file_as_string(SAVE))

func reload_trip() -> bool:
    if not await press_text("Load","Загрузить"): return false
    var status := named("campaign-status") as Label
    var deadline := Time.get_ticks_msec() + 15000
    var loaded := "Кампания загружена." if ru else "Campaign loaded."
    while status.text != loaded and Time.get_ticks_msec() < deadline: await process_frame
    return check(status.text == loaded, "Cannot load travel fixture: " + status.text)

func select_trip() -> bool:
    if not await select_railway() or not await activate("nav-matchday"): return false
    var fixtures := named("fixture-binding").find_children("*","Button",true,false).filter(func(b):return b.has_meta("fixture_id"))
    if not check(fixtures.size() >= 2, "Missing first away match"): return false
    fixtures[1].grab_focus()
    await key(KEY_SPACE)
    for frame in 4: await process_frame
    return check(named("matchday-fixture-date").get_meta("fixture_date","") == "2026-07-24", "Wrong round")

func figure(field: String, option: String) -> String:
    var number := named("travel-" + field + "-" + option) as Label
    if number == null or not number.is_visible_in_tree() or number.get_line_count() != 1: return ""
    return number.text

func balance(state: Dictionary) -> int:
    for group in state.Organizations:
        if group.Id == state.SelectedOrganizationId: return int(group.Cash)
    return -1

func inspect_offer(total: int, option: String, seats: int, price: int, cash: int) -> bool:
    var code := "travel-preview-" + option
    if not await pointer(code): return false
    var count := mini(total,seats)
    var card := named("travel-fare-book")
    var end := named("travel-ground-estimate") as Label
    var review := named("travel-focus-fare") as Button
    var warning := named("travel-fare-warning") as Label
    if not check(card.get_meta("option") == option and (named(code) as Button).button_pressed
        and end.get_meta("option") == option and str(price) in end.text,
        "Button, estimate and stand disagree for " + option): return false
    for field in ["price","seats","count","balance"]:
        var actual := figure(field,option)
        var wanted := str({"price":price,"seats":seats,"count":"%d / %d" % [count,total],"balance":absi(cash-price)}[field])
        if field in ["price","balance"]:wanted+=("\u00a0ед." if ru else "\u00a0CU")
        if not check(actual == wanted, "%s %s expected %s, got %s" % [option,field,wanted,actual]):return false
    var info:=named("travel-fare-detail") as Label
    if not check(int(info.get_meta("transport_gap",-1))+int(info.get_meta("staff_gap",-1))+
            int(info.get_meta("ticket_gap",-1))==total-count,"Double counted a passenger"):return false
    var reserve:=named("travel-personal-hours") as Label
    if not check(reserve and reserve.get_meta("hours",0)==7 and "7" in reserve.text,"Missing personal time"):return false
    var detail := info.text
    if not check((str(total-count) in detail if count < total else ("Мест хватит всем" if ru else "Seats for everyone") in detail),
        "Forecast shortage mismatch: " + detail):return false
    if not check(review.is_visible_in_tree() == (cash >= price), "Review enabled for wrong balance"):return false
    if price > cash and not check(warning.is_visible_in_tree() and str(price) in warning.text and str(cash) in warning.text,
        "Missing shortfall details " + warning.text):return false
    if option == "away-fleet":
        if not check(figure("fleet",option) == "%d × 20" % ceili(total/20.0), "Coach multiple mismatch"):return false
        await shot("fleet-%03d" % total)
    if option == "away-combined":
        if not check(figure("blocks",option) == MIXED[total][2], "Combined allocation " + figure("blocks",option)):return false
        if not check((("Поезд" if ru else "Rail") in detail) == (total != 25) and
            (("Микроавтобус" if ru else "Minibus") in detail) == (total != 21), "Wrong contract " + detail):return false
        await shot("combined-%03d" % total)
    return true

func inspect_inset(expected:int,tag:String)->bool:
    if not await activate("visiting-detail-switch"):return false
    for frame in 6:await process_frame
    var inset:=named("visiting-detail")
    var marks:=named("visiting-marks")
    var faces:=named("visiting-people")
    if not check(inset and inset.is_visible_in_tree() and marks and marks.get_meta("people",-1)==expected
        and not marks.has_meta("quota") and not marks.get_meta("actual",true)
        and root.get_visible_rect().encloses(inset.get_global_rect()) and
        faces.find_children("*","TextureRect",true,false).size()==mini(expected,6),
        "Bad visiting inset %d "%expected+str(inset.get_global_rect() if inset else null)):return false
    if expected>6:
        var more:=named("visiting-more") as Label
        if not check(more and more.get_line_count()==1 and more.text=="+"+str(expected-6),"Wrapped count"):return false
    await shot(tag)
    if not await activate("visiting-detail-switch"):return false
    for frame in 4:await process_frame
    var chosen:=named("travel-preview-"+str(named("travel-fare-book").get_meta("option")))
    return check(chosen and chosen.has_focus() and named("campaign-scroll").get_global_rect().encloses(chosen.get_global_rect()),
        "Closing away section lost fare focus")

func cancel_fleet(paid: Dictionary, refund: int) -> bool:
    if not await select_trip() or not await activate("matchday-cancel-travel"):return false
    var dialog := current_scene.find_child("cancel-away-travel-dialog",true,false) as ConfirmationDialog
    if not check(dialog != null and dialog.visible,"No cancellation confirmation"):return false
    dialog.get_ok_button().pressed.emit()
    for frame in 4: await process_frame
    var cancelled := await read_state()
    var credit: Dictionary = cancelled.Transactions.back()
    if not check(cancelled.Transactions.size() == paid.Transactions.size()+1 and credit.Amount == refund
        and balance(cancelled) == balance(paid)+refund and cancelled.MatchdayPlans.back().Cancellation.RefundTransactionId == credit.Id,
        "Expected one refund for half the contract"):return false
    if not await activate("nav-records") or not await activate("read-receipts"):return false
    var category := named("cashbook-category") as OptionButton
    for i in category.item_count:
        if category.get_item_metadata(i) == credit.Category:
            category.select(i)
            category.item_selected.emit(i)
            break
    var receipt := named("cashbook-receipt")
    var rows := named("cashbook-movements") as ItemList
    var debit_id := str(paid.MatchdayPlans.back().TransactionId).replace("-","")
    var credit_id := str(credit.Id).replace("-","")
    if not check(rows.item_count == 1 and receipt.get_meta("transaction_id") == credit_id,
        "Credit note missing under refund filter"):return false
    if not await activate("cashbook-related-payment"):return false
    if not check(category.selected == 0 and rows.item_count == 2 and receipt.get_meta("transaction_id") == debit_id
        and rows.get_item_metadata(rows.get_selected_items()[0]) == debit_id, "Credit note did not reveal the original filtered debit"):return false
    if not await activate("cashbook-related-payment") or not check(receipt.get_meta("transaction_id") == credit_id,
        "Debit did not restore the related credit"):return false
    if not await reload_trip():return false
    var saved := await read_state()
    return check(saved.MatchdayPlans == cancelled.MatchdayPlans and saved.Transactions == cancelled.Transactions
        and balance(saved) == balance(cancelled), "Reload lost the refund or changed the original payment")

func trip(baseline: String,total: int) -> bool:
    var fixture := roster_fixture(baseline,total)
    if fixture.is_empty(): return false
    var file := FileAccess.open(SAVE,FileAccess.WRITE)
    file.store_string(fixture)
    file.close()
    if not await reload_trip() or not await select_trip(): return false
    var before := await read_state()
    if before.is_empty(): return false
    var cash := balance(before)
    var units := ceili(total/20.0)
    var fares := {"away-rail":[3,90], "away-charter":[8,280]}
    if total > 8:
        fares["away-fleet"] = [units * 20,units * 500]
        if MIXED.has(total): fares["away-combined"] = MIXED[total]
        for field in ["price","balance","count","seats"]:
            var row := named("travel-" + field + "-away-rail")
            for other in fares:
                var peer := named("travel-" + field + "-" + other)
                if not check(row != null and peer != null and absf(row.global_position.y-peer.global_position.y) <= 2,
                    "Misaligned comparison row " + field):return false
    elif not check(named("travel-preview-away-fleet") == null, "Small party has an unnecessary fleet quote"): return false
    if not check((named("travel-preview-away-combined") != null) == MIXED.has(total),"Wrong mixed fare availability"):return false
    for option in fares:
        if not await inspect_offer(total,option,fares[option][0],fares[option][1],cash):return false
    if total in [3,21,200]:
        if not await inspect_inset(mini(total,fares[fares.keys().back()][0]),"list-%03d"%total):return false
    var chosen := "away-combined" if total in [11,21] else "away-fleet" if total == 10 else "away-charter" if total in [8,50] else "away-rail"
    var expected: Array = fares[chosen]
    if not await pointer("travel-preview-" + chosen) or not await pointer("travel-focus-fare"):return false
    var book := "matchday-book-in-details-" + chosen
    if not check(named(book) != null and named(book).has_focus(), "Wrong confirmation action for " + chosen):return false
    var preview := await read_state()
    if not check(preview.Transactions == before.Transactions and preview.MatchdayPlans == before.MatchdayPlans
        and balance(preview) == cash, "Preview charged or reserved money"):return false
    if not await activate(book):return false
    var paid := await read_state()
    if not check(paid.MatchdayPlans.size() == before.MatchdayPlans.size()+1 and paid.Transactions.size() == before.Transactions.size()+1
        and balance(paid) == cash-expected[1], "Booking must add exactly one debit"):return false
    var plan: Dictionary = paid.MatchdayPlans.back()
    if not check(plan.OptionId == chosen and plan.Capacity == expected[0] and plan.Cost == expected[1]
        and plan.TransactionId == paid.Transactions.back().Id, "Filed terms differ from the selected quote"):return false
    if not await reload_trip():return false
    var saved := await read_state()
    if not check(saved.MatchdayPlans == paid.MatchdayPlans and saved.Transactions == paid.Transactions and balance(saved) == balance(paid),
        "Reload changed seats, money or booking"):return false
    if chosen == "away-combined":
        if not await select_trip():return false
        var terms := named("travel-paid-detail") as Label
        if not check(terms != null and str(expected[1]) in terms.text and ("Поезд" if ru else "Rail") in terms.text,
            "Reload lost the filed allocation"):return false
        await shot("paid-combined-%03d" % total)
    if total in [10,11,21] and not await cancel_fleet(saved,int(expected[1])/2):return false
    print("GODOT AWAY PARTY ",total," paid ",chosen," seats=",plan.Capacity," cost=",plan.Cost)
    return true

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    var folder := "terrace-capacity-%d-%d" % [OS.get_process_id(),Time.get_ticks_usec()]
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", folder)
    if not check(ProjectSettings.globalize_path(SAVE).get_base_dir().get_file() == folder and not FileAccess.file_exists(SAVE), "Unsafe test path"):
        quit(1)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    await set_scale()
    if not await select_railway() or not await press_text("Save","Сохранить"):
        quit(1)
        return
    var baseline := FileAccess.get_file_as_string(SAVE)
    for total in [10,11,21,25,30,50,200,3,8]:
        if not await trip(baseline,total):
            quit(1)
            return
    if not failed: print("GODOT TRAVEL CAPACITY PASS ", "RU" if ru else "EN", " 3, 8, 10, 11, 21, 25, 30, 50, 200 · rail, minibus, fleet, combined, shortage, payment, refund and reload")
    quit(1 if failed else 0)
