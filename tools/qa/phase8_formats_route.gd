extends "phase8_crew_route.gd"

func select_cloth(key: String, index: int, keyboard := false) -> bool:
    var picker := node("banner-" + key) as OptionButton
    if not check(picker != null and picker.is_visible_in_tree() and not picker.disabled and
        picker.item_count > index, "Missing cutting option " + key): return false
    if keyboard:
        picker.grab_focus()
        await process_frame
        await step(KEY_SPACE)
        var menu := picker.get_popup()
        if not check(menu.visible, "No cutting menu for " + key): return false
        for i in picker.item_count:
            if menu.get_focused_item() == index: break
            await step(KEY_DOWN)
        await step(KEY_ENTER)
    else:
        picker.select(index)
        picker.item_selected.emit(index)
    for frame in 5: await process_frame
    return check(picker.selected == index, "Unstable cutting choice " + key)

func fit_cloth(width: int, height: int, mount: String, carriers: int) -> bool:
    var fit := node("banner-fit") as Label
    var cloth := node("banner-fabric")
    if not check(fit != null and fit.is_visible_in_tree() and not fit.text.is_empty() and
        fit.get_meta("mount", "") == mount and fit.get_meta("carriers", -1) == carriers,
        "Missing mounting method or incorrect crew for " + mount): return false
    return check(cloth != null and cloth.is_visible_in_tree() and cloth.size.y > 0 and
        absf(cloth.size.x - cloth.size.y * float(width) / height) <= 1.0,
        "Distorted workshop preview for " + mount)

func price_cut(width: int, height: int, mount: String, carriers: int, material: int, price: int) -> bool:
    if not fit_cloth(width, height, mount, carriers): return false
    var quote := node("banner-cut-order") as Label
    var amount := choose(str(price) + " units", "Стоимость: " + str(price))
    return check((node("banner-width-metres") as SpinBox).value == width and
        (node("banner-height-metres") as SpinBox).value == height and
        (node("banner-material") as OptionButton).selected == material and
        quote != null and quote.is_visible_in_tree() and amount in quote.text and
        not (node("banner-make") as Button).disabled, "Size, fabric or price mismatch for " + mount)

func mounted_drop(paid: Dictionary) -> bool:
    if not await painted(paid, false): return false
    var stage := node("matchday-stand-stage")
    return check(stage.get_meta("rail_artifact", "") == paid.Banners[0].Id.replace("-", "") and
        stage.get_meta("hand_flag_count", 0) == 0, "The drop moved to another cloth or a flagpole")

func run() -> void:
    var dir := "terrace-formats-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path),
        "Unsafe banner formats slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign", "Новая кампания")) or not await bench(): return
    var title := choose("South tower", "Южная башня")
    var slogan := choose("SOUTH", "ЮГ")
    var title_input := node("banner-name-input") as LineEdit
    var lettering := node("banner-lettering-input") as LineEdit
    title_input.text = title
    title_input.text_changed.emit(title)
    lettering.text = slogan
    lettering.text_changed.emit(slogan)
    if not await select_cloth("format", 1, true) or not price_cut(6, 1, "rail", 2, 0, 36): return
    if not await capture_folio("01-rail.png", node("banner-format")): return
    if not await select_cloth("material", 2) or not await select_cloth("format", 3): return
    if not price_cut(2, 1, "flag", 1, 0, 12): return
    if not await capture_folio("02-flag.png", node("banner-format")): return
    (node("banner-width-metres") as SpinBox).value = 4
    for frame in 4: await process_frame
    if not check((node("banner-format") as OptionButton).selected == 0 and
        node("banner-fit").get_meta("mount", "") == "rail", "Manual resizing retained a flag prescription"): return
    if not await select_cloth("material", 1) or not await select_cloth("format", 3): return
    if not price_cut(2, 1, "flag", 1, 1, 24): return
    if not await select_cloth("material", 0) or not await select_cloth("format", 2): return
    if not price_cut(2, 3, "drop", 1, 0, 36): return
    if not check(title_input.text == title and lettering.text == slogan, "Changing cut erased the artwork"): return
    if not await capture_folio("03-drop.png", node("banner-format")): return
    if not await click("banner-make", true) or not await click("banner-open-booking", true): return
    if not await click("matchday-book-on-ticket-home-banner", true) or not await bench(): return
    if not fit_cloth(2, 3, "drop", 1) or not await click("banner-book", true): return
    var paid := await read_pointer_save()
    if not check(paid.Banners.size() == 1 and paid.MatchdayPlans.size() == 1, "Expected one order and one home plan"): return
    var cloth: Dictionary = paid.Banners[0]
    var plan: Dictionary = paid.MatchdayPlans[0]
    var debits: Array = paid.Transactions.filter(func(t): return t.Source == paid.SelectedOrganizationId)
    if not check(cloth.Name == title and cloth.Slogan == slogan and cloth.WidthMetres == 2 and cloth.HeightMetres == 3 and
        cloth.Material == 0 and cloth.Cost == 36 and cloth.Condition == 100 and cloth.Appearances == [] and
        cloth.Bookings.size() == 1 and not cloth.Bookings[0].get("HandFlag", false) and
        cloth.Bookings[0].FixtureId == plan.FixtureId and plan.OptionId == "home-banner" and plan.Outcome == null and
        debits.size() == 2 and debits.any(func(t): return t.Category == "Banner" and t.Id == cloth.TransactionId and t.Amount == -36) and
        debits.any(func(t): return t.Id == plan.TransactionId and t.Amount == -80), "Wrong paid cloth or spurious charge"): return
    if not await show_cloth_date(plan.FixtureId) or not await mounted_drop(paid): return
    if not await capture_folio("04-forecast.png", node("stand-camera-bar")): return
    if not await click("campaign-advance-fixture", true): return
    var played := await read_pointer_save()
    var raised: Dictionary = played.Banners[0]
    var home: Array = played.MatchdayPlans.filter(func(p): return p.Id == plan.Id)
    if not check(raised.Id == cloth.Id and raised.Bookings == [] and raised.Appearances.size() == 1 and
        raised.Condition == 92 and home.size() == 1 and home[0].Outcome != null and
        played.Transactions.filter(func(t): return t.Source == paid.SelectedOrganizationId) == debits,
        "Missing real appearance, incorrect wear or second charge"): return
    var lift: Dictionary = raised.Appearances[0]
    if not check(lift.Carriers == 1 and lift.get("Assigned", []).size() == 1 and
        lift.Assigned[0] in home[0].Outcome.AttendeeIds and lift.FixtureId == plan.FixtureId and
        not lift.get("HandFlag", false) and lift.Wear == 8 and
        played.History.any(func(h): return h.Type == "BannerDisplayed" and h.Id == lift.HistoryId and cloth.Id in h.RelatedEntityIds) and
        played.Memories.filter(func(m): return m.HistoricalEventId == lift.HistoryId and m.CharacterId == lift.Assigned[0]).size() == 1,
        "The one-person drop did not reach its actual carrier's record"): return
    if not await mounted_drop(paid) or not await capture_folio("05-raised.png", node("stand-camera-bar")): return
    if not await reload_career() or not await show_cloth_date(plan.FixtureId) or not await mounted_drop(paid): return
    if not await bench() or not fit_cloth(2, 3, "drop", 1): return
    if not check(node("banner-fabric").tooltip_text == slogan, "Reload showed a blank sample instead of the paid cloth"): return
    if not await capture_folio("06-reloaded.png", node("banner-format")): return
    if not check(played == await read_pointer_save(), "Reopening changed cloth dimensions, assignment or money"): return
    print("GODOT BANNER FORMATS PASS ", choose("EN", "RU"), " ", root.size, " 2x3 paid=36 holders=1 wear=8 reload=1")
    root.close_requested.emit()
