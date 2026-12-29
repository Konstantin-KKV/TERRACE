extends "phase8_relief_route.gd"

# Two orders, one paid home plan, no extra games or relief shifts. Place both
# reservations on the same day so the first booking wins even when names sort differently.
func make_cloth(title: String, slogan: String, width: int) -> bool:
    var title_field := node("banner-name-input") as LineEdit
    title_field.text = title
    title_field.text_changed.emit(title)
    var lettering := node("banner-lettering-input") as LineEdit
    lettering.text = slogan
    lettering.text_changed.emit(slogan)
    (node("banner-width-metres") as SpinBox).value = width
    return await click("banner-make", true)

func show_cloth_date(game: String) -> bool:
    if not await click("nav-matchday", true): return false
    var rail := node("fixture-binding")
    if not check(rail != null, "Missing date binding"): return false
    for day in rail.find_children("*", "Button", true, false):
        if day.get_meta("fixture_id", "") != game.replace("-", ""): continue
        if not day.button_pressed and not await click_button(day): return false
        for i in 5: await process_frame
        var stage := node("matchday-stand-stage")
        return check(stage != null and stage.get_meta("fixture_id", "") == game.replace("-", ""),
            "The banner view switched fixtures")
    return check(false, "Paid home game not found")

func cloth_records(state: Dictionary, paid: Dictionary, small: bool) -> bool:
    var plan: Dictionary = paid.MatchdayPlans[0]
    var parties: Array = state.MatchdayPlans.filter(func(p): return p.Id == plan.Id)
    if not check(state.CurrentDate == "2026-07-10" and state.get("StandBreaks", []) == [] and
        parties.size() == 1 and parties[0].Outcome != null and parties[0].Outcome.AttendeeIds.size() == 2,
        "Expected two actual arrivals, no relief and the original home date"): return false
    var attendees: Array = parties[0].Outcome.AttendeeIds
    var assigned := []
    for i in 2:
        var cloth: Dictionary = paid.Banners[i]
        var live: Array = state.Banners.filter(func(b): return b.Id == cloth.Id)
        var raised := i == 0 or small
        var kind := "BannerDisplayed" if raised else "BannerNotDisplayed"
        var records: Array = state.History.filter(func(h): return h.Type in ["BannerDisplayed", "BannerNotDisplayed"] and cloth.Id in h.RelatedEntityIds and plan.FixtureId in h.RelatedEntityIds)
        if not check(live.size() == 1 and live[0].Bookings == [] and records.size() == 1 and
            records[0].Date == state.CurrentDate and records[0].Type == kind and
            live[0].Trail[-1].HistoryId == records[0].Id and live[0].Appearances.size() == int(raised),
            "Wrong reservation, appearance or provenance for " + cloth.Name): return false
        var memories: Array = state.Memories.filter(func(m): return m.HistoricalEventId == records[0].Id)
        if not raised:
            if not check(live[0].Condition == 100 and memories.is_empty(),
                "The rolled banner lost condition or received a false carrying memory"): return false
            continue
        var appearance: Dictionary = live[0].Appearances[0]
        var count := 1 if small else 2
        if not check(appearance.FixtureId == plan.FixtureId and appearance.Date == state.CurrentDate
            and appearance.HistoryId == records[0].Id and appearance.Carriers == count
            and appearance.get("Assigned", []).size() == count and memories.size() == count
            and live[0].Condition == 92 and appearance.ConditionAfter == 92 and appearance.Wear == 8,
            "Incorrect carriers, memories or wear for " + cloth.Name): return false
        for holder in appearance.Assigned:
            if not check(holder in attendees and not holder in assigned and
                memories.filter(func(m): return m.CharacterId == holder).size() == 1,
                "Carrier missing from the gate, assigned twice or credited to a different person"): return false
            assigned.append(holder)
    var owner: String = paid.SelectedOrganizationId
    var debits: Array = state.Transactions.filter(func(t): return t.Source == owner)
    return check(assigned.size() == 2 and debits == paid.Transactions.filter(func(t): return t.Source == owner),
        "Incomplete assignment or additional billing at the gate")

func painted(paid: Dictionary, small: bool) -> bool:
    for frame in 6: await process_frame
    var stage := node("matchday-stand-stage")
    var orders := PackedStringArray([paid.Banners[0].Id.replace("-", "")])
    if small: orders.append(paid.Banners[1].Id.replace("-", ""))
    return check(stage != null and stage.get_meta("rail_serials", PackedStringArray()) == orders and
        stage.get_meta("rail_painted", 0) == orders.size() and stage.get_meta("rail_support","")=="FrontBanner",
        "Wrong support, count or order of individually painted banners")

# The register sorts translated titles. Match the physical item by saved id, never row order.
func inspect_cloths(state: Dictionary, prefix: String) -> bool:
    if not await click("nav-museum", true) or not await click("museum-tab-register", true): return false
    var rows := node("museum-list") as ItemList
    if not check(rows != null and rows.is_visible_in_tree(), "Missing cloth register"): return false
    var original: Dictionary = state.Banners[0]
    for index in state.Banners.size():
        var cloth: Dictionary = state.Banners[index]
        var key: String = cloth.Id.replace("-", "")
        var selected := -1
        for row in rows.item_count:
            if str(rows.get_item_metadata(row)).replace("-", "") == key: selected = row
        if not check(selected >= 0, "Paid cloth missing from register " + cloth.Name): return false
        rows.select(selected)
        rows.item_selected.emit(selected)
        for tick in 4: await process_frame
        var item := node("museum-record")
        var label := node("museum-cloth-edition") as Label
        var credit := node("museum-cloth-origin") as Label
        var rights := node("museum-cloth-rights") as Label
        var source := ""
        if cloth.Cut.get("Parent") != null: source = cloth.Cut.Parent.Value.replace("-", "")
        var edition: Array = state.Banners.filter(func(b): return b.Cut.Design == cloth.Cut.Design and b.Cut.Revision == cloth.Cut.Revision)
        var serial := edition.find(cloth) + 1
        var uses: Array = cloth.Appearances
        var flags := uses.filter(func(a): return a.get("HandFlag", false)).size()
        if not check(item != null and item.get_meta("object_id", "") == key and label != null
            and label.is_visible_in_tree() and label.get_meta("item", "") == key
            and label.get_meta("owner", "") == cloth.OwnerId.replace("-", "")
            and label.get_meta("maker", "") == cloth.CreatorId.replace("-", "")
            and label.get_meta("author", "") == original.CreatorId.replace("-", "")
            and label.get_meta("design", "") == cloth.Cut.Design.replace("-", "")
            and label.get_meta("revision", -1) == cloth.Cut.Revision and label.get_meta("source", "?") == source
            and label.get_meta("quantity", -1) == edition.size() and label.get_meta("serial", -1) == serial
            and label.get_meta("active", -1) == edition.size() and label.get_meta("condition", -1) == cloth.Condition
            and label.get_meta("material", -1) == cloth.Material and label.get_meta("uses", -1) == uses.size()
            and label.get_meta("hand_flags", -1) == flags and label.get_meta("rail", -1) == uses.size() - flags,
            "Wrong edition, ownership, use or wear for " + cloth.Name): return false
        if not check(key.left(8).to_upper() in label.text and ("r%d" % int(cloth.Cut.Revision)) in label.text
            and ("%d/%d" % [serial, edition.size()]) in label.text and credit != null and credit.is_visible_in_tree()
            and original.Id.replace("-", "").left(8).to_upper() in credit.text
            and (source == "" or (source.left(8).to_upper() in credit.text and state.Banners[index - 1].Name in credit.text))
            and label.get_meta("rights", "") == "unverified" and rights != null and rights.is_visible_in_tree()
            and choose("unverified", "не проверены") in rights.text,
            "Inscription, source credit or rights missing for " + cloth.Name): return false
        var archive := node("museum-catalogue")
        if not check(archive != null and archive.find_children("museum-lift-*", "Label", true, false).size() == uses.size(),
            "Display history leaked across cloths"): return false
        for lift in uses:
            var record: String = lift.HistoryId.replace("-", "")
            var caption := node("museum-lift-" + record) as Label
            var hand: bool = lift.get("HandFlag", false)
            var mode := choose("Hand flag", "Ручной флаг") if hand else choose("Rail", "На ограде")
            if not check(caption != null and caption.is_visible_in_tree() and mode in caption.text
                and caption.get_meta("mount", "") == ("flag" if hand else "rail")
                and caption.get_meta("history_id", "") == record and caption.get_meta("fixture", "") == lift.FixtureId.replace("-", "")
                and caption.get_meta("user", "") == state.SelectedOrganizationId.replace("-", ""),
                "Missing or misattributed deployment " + record): return false
            if hand and not await capture_folio(prefix + "-use-" + lift.Date + ".png", caption): return false
        if not await capture_folio(prefix + "-item-" + str(index + 1) + ".png", label): return false
    return check(await read_pointer_save() == state, "Museum inspection changed inventory, bookings or finance")

func run() -> void:
    var dir := "terrace-crew-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path),
        "Unsafe crew slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var small := OS.get_cmdline_user_args().has("--short")
    var width := 3 if small else 6
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign", "Новая кампания")) or not await bench(): return
    var first := choose("Wharf gate", "Причал")
    var second := choose("East bank", "Берег")
    if not await make_cloth(first, choose("WHARF", "ПРИЧАЛ"), width): return
    if not await click("banner-open-booking", true) or not await click("matchday-book-on-ticket-home-banner", true): return
    if not await bench() or not await click("banner-book", true): return
    if not await capture_folio("01-first.png", node("banner-book")): return
    if not await make_cloth(second, choose("EAST", "ВОСТОК"), width): return
    var advice := node("banner-crew-advice") as Label
    var expected := "1/1" if small else "0/2"
    if not check(advice != null and advice.is_visible_in_tree() and expected in advice.text.replace(" ", "")
        and not (node("banner-book") as Button).disabled,
        "Missing availability or the forecast blocked a legal booking. Expected " + expected): return
    if not await capture_folio("02-advice.png", node("banner-book")) or not await click("banner-book", true): return
    var paid := await read_pointer_save()
    if not check(paid.Banners.size() == 2 and paid.Banners[0].Name == first and paid.Banners[1].Name == second
        and paid.MatchdayPlans.size() == 1 and paid.MatchdayPlans[0].OptionId == "home-banner"
        and paid.MatchdayPlans[0].Cost == 80 and paid.MatchdayPlans[0].Outcome == null,
        "Missing one of the banners or a single home booking"): return
    var plan: Dictionary = paid.MatchdayPlans[0]
    var costs: Array = paid.Transactions.filter(func(t): return t.Source == paid.SelectedOrganizationId)
    if not check(costs.size() == 3 and costs.any(func(t): return t.Id == plan.TransactionId and t.Amount == -80),
        "Unexpected home plan payment"): return
    for cloth in paid.Banners:
        if not check(cloth.Bookings.size() == 1 and cloth.Bookings[0].FixtureId == plan.FixtureId and
            cloth.WidthMetres == width and cloth.HeightMetres == 1 and cloth.Material == 0 and
            cloth.Condition == 100 and cloth.Appearances == [] and cloth.Cost == width * 6 and
            costs.any(func(t): return t.Id == cloth.TransactionId and t.Category == "Banner" and t.Amount == -cloth.Cost),
            "Wrong cloth, paint cost or dated reservation"): return
    if not await show_cloth_date(plan.FixtureId): return
    var one: String = paid.Banners[0].Id.replace("-", "")
    var two: String = paid.Banners[1].Id.replace("-", "")
    var stage := node("matchday-stand-stage")
    var warning := node("stand-crew-short-" + two) as Label
    if not check(node("stand-crew-short-" + one) == null and
        ((small and warning == null) or (not small and warning != null and warning.is_visible_in_tree()
        and second in warning.text and stage.get_meta("rail_artifact", "") == one)),
        "Preview put the wrong cloth on the rail or missed the shortage"): return
    if not await painted(paid, small): return
    if not await capture_folio("03-forecast.png", node("stand-personal-banners")): return
    if not await click("campaign-advance-fixture", true): return
    var played := await read_pointer_save()
    if not cloth_records(played, paid, small): return
    var labels := node("stand-personal-banners") as Label
    if not check(labels != null and labels.is_visible_in_tree() and first in labels.text and (second in labels.text) == small,
        "The played view did not use the actual appearances"): return
    if not await painted(paid, small): return
    if not await capture_folio("04-match.png", node("stand-camera-bar")): return
    if not await reload_career() or not await show_cloth_date(plan.FixtureId): return
    var copy := await read_pointer_save()
    if not check(copy == played, "Reload reassigned holders, changed condition or repeated settlement"): return
    if not cloth_records(copy, paid, small): return
    if not check((node("stand-personal-banners") as Label).text.contains(first) and
        ((node("stand-personal-banners") as Label).text.contains(second) == small),
        "Wrong cloth after reopening the match"): return
    if not await painted(paid, small): return
    if not await capture_folio("05-reloaded.png", node("stand-personal-banners")): return
    print("GODOT CREW PASS ", choose("EN", "RU"), " ", root.size, " width=", width, " raised=", 1 + int(small),
        " rolled=", int(not small), " assigned=2 reload=1")
    root.close_requested.emit()
