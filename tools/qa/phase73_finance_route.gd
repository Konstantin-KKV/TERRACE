extends "matchday_pointer_route.gd"

# Two genuine debits in a disposable campaign. Check receipts, totals, visibility and the archived fixture after load.
func control(key: String) -> Control:
    return current_scene.find_child(key,true,false) as Control

func copy_of(key: String) -> String:
    var node := control(key) as Label
    return node.text if node != null and node.is_visible_in_tree() else ""

func query(id: String, words: String) -> void:
    var field := control(id) as LineEdit
    field.text = words
    field.text_changed.emit(words)

func near_top(id: String) -> void:
    var target := control(id)
    var page := control("campaign-scroll") as ScrollContainer
    for frame in 5: await process_frame
    page.scroll_vertical += int(target.global_position.y - page.global_position.y) - 5
    for frame in 3: await process_frame

func run() -> void:
    var isolated := "terrace-p73-books-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path), "Save isolation failed"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Startup failed"): return
    await scene_changed
    await process_frame
    if not await click("start-new", true): return
    if not await click(choose("Coordinated flags", "Флаги по секторам")): return
    var unit:=choose("\u00a0CU","\u00a0ед.")
    if not await click(choose("Pay 60"+unit+" and confirm Coordinated flags", "Внести 60"+unit+" и утвердить «Флаги по секторам»")): return
    if not await click(choose("Open paid plan ·", "Открыть оплаченный план ·"), false, true): return
    var menu := control("stand-edition-menu") as OptionButton
    if not check(menu != null and menu.is_visible_in_tree() and menu.item_count == 5,"Missing programme choices"): return
    if OS.get_cmdline_user_args().has("--edition-pair"):
        if await paired_performance(menu):root.close_requested.emit()
        return
    menu.select(4)
    menu.item_selected.emit(4)
    if not check("108" in copy_of("stand-edition-quote") and "892" in copy_of("stand-edition-quote"),"Quote does not reconcile"): return
    if not await click("stand-edition-order",true): return
    var saved := await read_pointer_save()
    if not check(saved.get("Choreographies",[]).size() == 1 and saved.Choreographies[0].Edition.Cost == 48,"Missing paid edition"): return
    var order: Dictionary = saved.Choreographies[0]
    var payment := str(order.Edition.Payment).replace("-","")
    var history := str(order.Edition.Receipt).replace("-","")
    var original := str(order.TransactionId).replace("-","")
    if not await click("stand-edition-receipt",true): return
    for frame in 8: await process_frame
    if not check(control("archive-open-document").get_meta("history_id","") == history and
        "108" in copy_of("archive-paper-facts") and choose("Panorama","Панорама") in copy_of("archive-selected-detail"),"Wrong archive receipt"): return
    await near_top("archive-desk")
    if not await capture("edition-archive.png"): return
    if not await click("archive-payment-" + payment,true): return
    if not check(copy_of("cashbook-spendable") == "892"+unit and "108" in copy_of("cashbook-spending") and
        control("cashbook-count").get_meta("net","") == "-108" and "892" in copy_of("ledger-selected-balance"),
        "Cash, receipt and monthly outflow differ"): return
    var form := control("cashbook-payment-paper")
    if not check(form.get_meta("paper_form","") == "stand-account" and form.get_meta("transaction_id","") == payment and
        form.get_meta("original_transaction_id","") == original and control("payment-stand-combined").get_node("amount").text == "108"+unit,
        "Print and programme not paired"): return
    await near_top("cashbook-receipt")
    if not await capture("edition-ledger.png"): return
    if not await click("cashbook-related-payment",true): return
    if not check(form.get_meta("transaction_id","") == original and "940" in copy_of("ledger-selected-balance"),"Original payment not restored"): return
    if not await click("cashbook-related-payment",true): return
    if not await click("ledger-return-to-index",true): return
    if not check(control("archive-open-document").get_meta("history_id","") == history, "Lost archived receipt"): return
    for words in ["StandEditionOrdered", choose("Panorama","Панорама"), payment.left(8)]:
        query("archive-search",words)
        if not check(control("archive-records").item_count == 1 and control("archive-open-document").get_meta("history_id","") == history,
            "Receipt missing from archive query " + words): return
    if not await click("archive-payment-" + payment,true): return
    var category := control("cashbook-category") as OptionButton
    var index := -1
    for i in range(1,category.item_count):
        if category.get_item_metadata(i) == "StandEdition": index = i
    if not check(index > 0 and category.get_item_text(index) == choose("Stand programme","Программа показа"),"Missing localized filter"): return
    category.select(index)
    category.item_selected.emit(index)
    for words in ["StandEdition", "Panorama", payment.left(8), choose("Stand programme","Программа показа"), "48"]:
        query("cashbook-search", words)
        if not check(control("cashbook-count").get_meta("net","") == "-48" and form.get_meta("transaction_id","") == payment and
            "108" in copy_of("cashbook-spending"),"Filtered payment or monthly balance incorrect " + words): return
    if not await click("ledger-open-record",true): return
    if not check(control("archive-open-document").get_meta("history_id","") == history, "Payment opened wrong record"): return
    if not await click("archive-open-fixture",true): return
    if not check(control("matchday-stand-stage").get_meta("programme","") == "Panorama","Wrong fixture from receipt"): return
    if OS.get_cmdline_user_args().has("--withdraw"):
        if not await click("matchday-cancel-display",true): return
        var dialog := current_scene.find_child("display-withdraw-confirm",true,false) as ConfirmationDialog
        if not check(dialog != null and dialog.visible,"No withdrawal confirmation"): return
        dialog.get_ok_button().grab_focus()
        await process_frame
        for down in [true,false]:
            var event := InputEventKey.new()
            event.keycode = KEY_SPACE
            event.pressed = down
            if is_instance_valid(dialog): dialog.push_input(event,true)
            await process_frame
        var withdrawn := await read_pointer_save()
        if not check(withdrawn.Choreographies[0].Cancellation != null and withdrawn.Transactions == saved.Transactions,
            "Withdrawal reversed or duplicated a payment"): return
        if not await click(choose("Load","Загрузить")) or not await click("nav-records",true): return
        query("archive-search",choose("Stand display withdrawn","Показ на трибуне отменён"))
        if not check("108" in copy_of("archive-selected-detail") and choose("No refund","Без возврата") in copy_of("archive-selected-detail"),
            "Cancellation omitted a paid amount"): return
        await near_top("archive-desk")
        if not await capture("edition-withdrawn.png"): return
        if not await click("archive-payment-" + payment,true): return
        if not check(choose("Withdrawn","Показ отменён") in copy_of("payment-stand-status") and
            copy_of("cashbook-spendable") == "892"+unit, "Cancelled receipt lost its status or changed cash"): return
        print("GODOT PHASE73 WITHDRAWAL PASS ",choose("EN","RU"), " ",root.size," two receipts, 108 retained, 892 available")
        root.close_requested.emit()
        return
    if not await click("campaign-advance-fixture",true): return
    var played := await read_pointer_save()
    if not check(played.Choreographies[0].Edition.Result != null and played.Transactions.filter(
        func(item): return item.Category == "StandEdition").size() == 1,"Missing or duplicate charge after performance"): return
    if not await click(choose("Load","Загрузить")) or not await click("nav-records",true): return
    query("archive-search","StandEditionOrdered")
    if not await click("archive-payment-" + payment,true): return
    if not check(choose("Full programme","Полный показ") in copy_of("payment-stand-status") and
        control("cashbook-payment-paper").get_meta("transaction_id","") == payment, "Missing saved result"): return
    if not await click("ledger-open-paid-fixture",true): return
    if not check(control("matchday-stand-stage").get_meta("edition_result","") == "AsOrdered","Wrong match after load"): return
    print("GODOT PHASE73 FINANCE PASS ",choose("EN","RU"), " ", root.size," print 60 + programme 48, monthly total 108, remaining 892, receipt and fixture reloaded")
    root.close_requested.emit()

# Run twice with identical campaign inputs, adding --without-extras in the
# control. The confirmation click is the only difference before matchday.
func paired_performance(menu:OptionButton)->bool:
    var paid:=not OS.get_cmdline_user_args().has("--without-extras")
    var before:=await read_pointer_save()
    var target:String=before.Choreographies[0].FixtureId
    var folder:=OS.get_environment("TERRACE_CAPTURE_DIR")
    for option in [1,2,3,4,0,4]:
        menu.select(option)
        menu.item_selected.emit(option)
        for frame in 3:await process_frame
        if not check(control("stand-edition-order").disabled==(option==0),"Free option was chargeable or approved pack inaccessible"):return false
    if not check(before==await read_pointer_save(),"Trying a programme changed the world"):return false
    if paid:
        if not await click("stand-edition-order",true):return false
    else:
        menu.select(0)
        menu.item_selected.emit(0)
    var filed:=await read_pointer_save()
    if not check(filed.Transactions.size()==before.Transactions.size()+int(paid) and
        (filed.Choreographies[0].get("Edition")!=null)==paid,"Wrong order before match"):return false
    if not await click("campaign-advance-fixture",true):return false
    var after:=await read_pointer_save()
    var result:Dictionary=after.Choreographies[0]
    var fees:Array=after.Transactions.filter(func(t):return t.Category=="StandEdition")
    if not check(result.Outcome!=null and fees.size()==int(paid) and
        (not paid or fees[0].Id==result.Edition.Payment and fees[0].Amount==-48),"Charge or performance missing"):return false
    if not await click(choose("Load","Загрузить")) or not await click("nav-matchday",true):return false
    var found:=false
    for b in control("fixture-binding").find_children("*","Button",true,false):
        if b.get_meta("fixture_id","")==target.replace("-",""):
            if not b.button_pressed and not await click_button(b):return false
            found=true
            break
    var stage:=control("matchday-stand-stage")
    if not check(found and stage and stage.get_meta("programme")==("Panorama" if paid else "")
        and stage.get_meta("edition_result")==("AsOrdered" if paid else ""),"Unpaid atmosphere or missing paid effect"):return false
    await near_top("stand-camera-bar")
    if not await capture("return.png") or not check(after==await read_pointer_save(),"Replay mutated campaign"):return false
    if folder!="":
        var evidence:=FileAccess.open(folder.path_join("edition.json"),FileAccess.WRITE)
        evidence.store_string(JSON.stringify({"before":before,"result":result,"price":48 if paid else 0}))
        evidence.close()
    print("GODOT PHASE 9.1 EDITION PASS paid=",paid," grade=",result.Outcome.Quality," fixture=",target)
    return true
