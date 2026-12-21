extends "phase8_crew_route.gd"

func fill_next() -> bool:
    var title := node("banner-name-input") as LineEdit
    title.text = choose("Station gate", "Вокзал")
    title.text_changed.emit(title.text)
    (node("banner-width-metres") as SpinBox).value = 3
    (node("banner-height-metres") as SpinBox).value = 1
    for i in 5: await process_frame
    var quote := node("banner-cut-order") as Label
    return check(quote != null and quote.is_visible_in_tree() and "36/36" in quote.text and
        choose("short by 3", "не хватает 3") in quote.text and (node("banner-make") as Button).disabled,
        "An extra roll fits without room or the reason is missing")

func run() -> void:
    var dir := "terrace-shelf-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path),
        "Unsafe shelf slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign", "Новая кампания")) or not await bench(): return
    (node("banner-height-metres") as SpinBox).value = 3
    if not await make_cloth(choose("The end", "Наш сектор"), choose("NORTH", "СЕВЕР"), 12): return
    var full := await read_pointer_save()
    if not check(full.Banners.size() == 1 and full.Banners[0].Cost == 216 and full.Banners[0].Status == 0,
        "Expected one 12 × 3 m cloth"): return
    if not await fill_next(): return
    if not check(choose("Confirm a plan", "подтвердите план группы") in (node("banner-crew-advice") as Label).text,
        "Untranslated booking advice"): return
    if not await capture_folio("01-full.png", node("banner-cut-order")): return
    if not check(await read_pointer_save() == full, "A rejected quote changed the ledger"): return
    if not await reload_career() or not await bench() or not await fill_next(): return
    if not await capture_folio("02-reload.png", node("banner-retire")): return
    if not await click("banner-retire", true): return
    var left := await read_pointer_save()
    if not check(left.Transactions == full.Transactions and left.Banners.size() == 1 and
        left.Banners[0].Status == 1 and left.Banners[0].Id == full.Banners[0].Id and
        "0/36" in (node("banner-cut-order") as Label).text,
        "Retirement charged, destroyed the cloth or retained the space"): return
    if not check(choose("kept in the archive", "Баннер в архиве") in (node("banner-crew-advice") as Label).text,
        "Untranslated archive advice"): return
    if not await capture_folio("03-archived.png", node("banner-make")): return
    if not await make_cloth(choose("Station gate", "Вокзал"),choose("EAST", "ВОСТОК"),3): return
    var bought := await read_pointer_save()
    if not check(bought.Banners.size() == 2 and bought.Banners[0] == left.Banners[0] and
        bought.Banners[1].Status == 0 and bought.Banners[1].Cost == 18 and
        bought.Transactions.size() == full.Transactions.size()+1 and bought.Transactions[-1].Amount == -18 and
        bought.Transactions[-1].Id == bought.Banners[1].TransactionId, "Wrong second order or previous receipt changed"): return
    if not await reload_career() or not await bench(): return
    if not check("3/36" in (node("banner-cut-order") as Label).text and await read_pointer_save() == bought,
        "Wrong active area after reopening or duplicated order"): return
    if not await capture_folio("04-shelf.png",node("banner-cut-order")): return
    print("GODOT SHELF PASS ",choose("EN","RU"), " ",root.size," stock=3/36 first=216 second=18 archived=1 reload=2")
    root.close_requested.emit()
