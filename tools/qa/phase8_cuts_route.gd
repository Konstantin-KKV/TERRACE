extends "phase8_crew_route.gd"

func copy_cut(source: Dictionary) -> bool:
    if not await click("banner-copy", true): return false
    var unlink := node("banner-unlink") as Button
    return check(unlink != null and unlink.is_visible_in_tree() and not unlink.disabled
        and (node("banner-lettering-input") as LineEdit).text == source.Slogan
        and (node("banner-width-metres") as SpinBox).value == source.WidthMetres,
        "The copy did not start from the selected banner")

func cut_receipts(state: Dictionary) -> bool:
    var owner: String = state.SelectedOrganizationId
    var orders: Array = state.Transactions.filter(func(t): return t.Source == owner and t.Category == "Banner")
    if not check(state.FormatVersion == 170 and state.Banners.size() == 3 and orders.size() == 3,
        "Expected three separately paid cloths"): return false
    var ids := []
    var debits := []
    for cloth in state.Banners:
        var records: Array = state.History.filter(func(h): return h.Type == "BannerCreated" and h.Id == cloth.CreationHistoryId)
        if not check(cloth.OwnerId == owner and not cloth.Id in ids and not cloth.TransactionId in debits
            and cloth.WidthMetres == 3 and cloth.HeightMetres == 1 and cloth.Cost == 18
            and orders.any(func(t): return t.Id == cloth.TransactionId and t.Amount == -18 and t.Date == cloth.CreatedOn)
            and cloth.get("Cut") != null and records.size() == 1 and records[0].Date == cloth.CreatedOn,
            "The copy inherited another item's identity, payment or production record"): return false
        var links: Array = records[0].RelatedEntityIds
        if not check(cloth.Id in links and cloth.TransactionId in links and cloth.Cut.Design in links
            and cloth.Cut.Seal in links, "The paid creation record lost the design or revision seal"): return false
        ids.append(cloth.Id)
        debits.append(cloth.TransactionId)
    var first: Dictionary = state.Banners[0]
    var second: Dictionary = state.Banners[1]
    var third: Dictionary = state.Banners[2]
    return check(first.Cut.get("Parent") == null and second.Cut.Parent.Value == first.Id and third.Cut.Parent.Value == second.Id
        and first.Cut.Design == second.Cut.Design and third.Cut.Design == first.Cut.Design
        and first.Slogan == second.Slogan and third.Slogan != second.Slogan
        and first.Cut.Revision == 1 and second.Cut.Revision == 1 and third.Cut.Revision == 2
        and first.Cut.Seal == second.Cut.Seal and third.Cut.Seal != second.Cut.Seal,
        "Physical copies and edited revisions lost their distinct lineage")

func run() -> void:
    var dir := "terrace-cuts-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path),
        "Unsafe banner copy slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign", "Новая кампания")) or not await bench(): return
    var original := choose("North bridge", "Северный мост")
    var duplicate_name := choose("Night shift", "Ночная смена")
    var revision_name := choose("First tram", "Первый трамвай")
    var lettering := choose("BRIDGE", "МОСТ")
    if not await make_cloth(original, lettering, 3): return
    if not await click("banner-open-booking", true) or not await click("matchday-book-on-ticket-home-banner", true): return
    if not await bench() or not await click("banner-book", true): return
    var booked := await read_pointer_save()
    if not check(booked.Banners.size() == 1 and booked.Banners[0].Bookings.size() == 1
        and booked.MatchdayPlans.size() == 1 and booked.MatchdayPlans[0].OptionId == "home-banner"
        and booked.MatchdayPlans[0].FixtureId == booked.Banners[0].Bookings[0].FixtureId
        and booked.Transactions.filter(func(t): return t.Id == booked.MatchdayPlans[0].TransactionId and t.Amount == -80).size() == 1,
        "Original banner or home plan not booked"): return
    if not await capture_folio("01-original.png", node("banner-copy")): return
    if not await copy_cut(booked.Banners[0]) or not await capture_folio("02-copy.png", node("banner-name-input")): return
    if not await make_cloth(duplicate_name, lettering, 3): return
    var copies := await read_pointer_save()
    if not check(copies.Banners.size() == 2 and copies.Banners[0] == booked.Banners[0] and
        copies.Banners[1].Name == duplicate_name and copies.Banners[1].Bookings == [],
        "Making another cloth changed or copied the original booking"): return
    if not await copy_cut(copies.Banners[1]) or not await make_cloth(revision_name, choose("TRAM", "ТРАМВАЙ"), 3): return
    var paid := await read_pointer_save()
    if not cut_receipts(paid): return
    if not check(paid.Banners.slice(0, 2) == copies.Banners and paid.Banners[2].Bookings == []
        and paid.Banners[2].Name == revision_name and paid.MatchdayPlans == booked.MatchdayPlans
        and paid.Transactions.size() == booked.Transactions.size() + 2, "Editing a new copy rewrote previous work"): return
    if not await capture_folio("03-revision.png", node("banner-copy")): return
    if not await copy_cut(paid.Banners[2]) or not await click("banner-unlink", true): return
    var unlink := node("banner-unlink") as Button
    if not check((unlink == null or not unlink.is_visible_in_tree() or unlink.disabled) and await read_pointer_save() == paid,
        "Discarding a linked draft left a binding, created a record or charged the group"): return
    if not await capture_folio("04-unlinked.png", node("banner-name-input")): return
    var game: String = booked.MatchdayPlans[0].FixtureId
    if not await reload_career() or not await show_cloth_date(game): return
    if not check(await read_pointer_save() == paid, "Reload changed the reservation or copy lineage"): return
    if not await painted(paid, false) or not await capture_folio("05-forecast.png", node("stand-personal-banners")): return
    if not await click("campaign-advance-fixture", true): return
    var played := await read_pointer_save()
    if not cut_receipts(played): return
    var cloth: Dictionary = played.Banners[0]
    var records: Array = played.History.filter(func(h): return h.Type in ["BannerDisplayed", "BannerNotDisplayed"] and game in h.RelatedEntityIds and played.SelectedOrganizationId in h.RelatedEntityIds)
    if not check(played.CurrentDate == "2026-07-10" and cloth.Id == booked.Banners[0].Id and cloth.Bookings == []
        and cloth.Condition == 92 and cloth.Appearances.size() == 1 and cloth.Appearances[0].FixtureId == game
        and cloth.Appearances[0].Wear == 8 and cloth.Appearances[0].Assigned.size() == 1 and
        records.size() == 1 and records[0].Type == "BannerDisplayed" and records[0].Id == cloth.Appearances[0].HistoryId
        and played.Banners.slice(1) == paid.Banners.slice(1) and played.Banners[1].Condition == 100
        and played.Banners[2].Condition == 100, "A second copy appeared, lost condition or inherited the outing"): return
    if not await painted(paid, false) or not await capture_folio("06-raised.png", node("stand-camera-bar")): return
    if not await reload_career() or not await show_cloth_date(game) or not await painted(paid, false): return
    var labels := node("stand-personal-banners") as Label
    if not check(labels != null and labels.is_visible_in_tree() and original in labels.text and
        not duplicate_name in labels.text and not revision_name in labels.text and await read_pointer_save() == played,
        "Historical rail, artwork or payments changed on reread"): return
    if not await capture_folio("07-reloaded.png", labels): return
    if not await inspect_cloths(played, "08"): return
    print("GODOT CUTS PASS ", choose("EN", "RU"), " ", root.size, " copies=3 revisions=2 paid=54 booked=1 raised=1 reload=2")
    root.close_requested.emit()
