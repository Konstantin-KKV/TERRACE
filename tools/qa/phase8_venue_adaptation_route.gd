extends "phase8_away_run_route.gd"

func can_adapt() -> bool:
    var action := named("run-adapt") as Button
    return action != null and action.is_visible_in_tree()

func check_branch(before: Dictionary, after: Dictionary) -> bool:
    if not need(after.FormatVersion == 173 and after.CurrentDate == before.CurrentDate and
        after.StandDesigns.size() == 2 and after.StandDesigns[0] == before.StandDesigns[0] and
        after.get("WorkshopProjects", []).size() == 1 and after.Transactions == before.Transactions and
        after.Organizations == before.Organizations and after.MatchdayPlans == before.MatchdayPlans and
        after.Choreographies == before.Choreographies and after.get("GoodsRuns", []) == before.get("GoodsRuns", []),
        "The free branch edited the parent, booked travel, moved cash or ordered a print"): return false
    var parent: Dictionary = before.StandDesigns[0]
    var child: Dictionary = after.StandDesigns[1]
    var entry: Dictionary = after.WorkshopProjects[0]
    var owner: String = after.SelectedOrganizationId
    if not need(child.Id != parent.Id and child.Name != parent.Name and child.OwnerId == owner and
        child.Revisions.size() == 1 and entry.Project == child.Id and entry.Name == child.Name and
        gid(entry.Owner) == gid(owner) and entry.Number == 1 and not entry.Goods and entry.Action == 0 and
        entry.On == before.CurrentDate and entry.get("Adaptation") != null, "Missing saved venue edition"): return false
    var source: Dictionary = parent.Revisions[0]
    var edition: Dictionary = child.Revisions[0]
    var target: Dictionary = entry.Adaptation
    var club: String = before.Organizations.filter(func(o): return o.Id == owner)[0].ClubId
    var games: Array = before.Fixtures.filter(func(f): return f.AwayClubId == club and f.get("Kind", 0) == 0 and f.Date > before.CurrentDate)
    games.sort_custom(func(a, b): return a.Date < b.Date)
    if not need(not games.is_empty(), "No away leg for the rehearsal"): return false
    var game: Dictionary = games[0]
    var host: Dictionary = before.Clubs.filter(func(c): return c.Id == game.HomeClubId)[0]
    if not need(gid(target.Fixture) == gid(game.Id) and gid(target.Venue) == gid(game.get("VenueId", host.HomeVenueId))
        and gid(target.Edition) == gid(edition.HistoryId) and gid(entry.Source) == gid(source.HistoryId)
        and gid(target.Seal).length() == 32 and edition.SectorId == source.SectorId and edition.PrintFormat == source.PrintFormat
        and edition.Rows == source.Rows and edition.Columns == source.Columns and edition.Layers.size() == 3,
        "Wrong ground, fixture, source, print format or edition"): return false
    var hidden := 0
    for i in 3:
        var original: Dictionary = source.Layers[i]
        var fitted: Dictionary = edition.Layers[i].duplicate()
        if fitted.get("Hidden", false):
            hidden += 1
            fitted.erase("Hidden")
        if not need(original.has("LayerId") and fitted == original, "A kept or folded cut changed physical identity"): return false
    if not need(hidden == 1, "The two-person fit must fold one of three cuts"): return false
    var added: Array = after.History.slice(before.History.size())
    return need(after.History.slice(0, before.History.size()) == before.History and added.size() == 2 and
        added[0].Type == "StandDesignCreated" and added[0].Id == edition.HistoryId and child.Id in added[0].RelatedEntityIds and
        added[1].Type == "WorkshopProject" and gid(added[1].Id) == gid(entry.Ticket) and added[1].RestrictedTo == [owner] and
        added[1].Date == entry.On and child.Id in added[1].RelatedEntityIds and source.HistoryId in added[1].RelatedEntityIds,
        "Expected a new drawing and one private register receipt, with unchanged earlier history")

func inspect_branch(state: Dictionary) -> bool:
    if not await use("design-projects"): return false
    var register := current_scene.find_child("project-register", true, false) as Window
    var list := named("project-index") as OptionButton
    var credit := named("project-credit") as Label
    if not need(register != null and register.visible and list != null and list.item_count == 2 and
        credit != null and credit.is_visible_in_tree(), "Missing project register or edition"): return false
    var source: String = state.StandDesigns[0].Name
    var venue := gid(state.WorkshopProjects[0].Adaptation.Venue)
    for row in [1, 0, 1]:
        var index := -1
        for i in list.item_count:
            if list.get_item_text(i).begins_with(str(state.StandDesigns[row].Name) + "   /   r1"): index = i
        if not need(index >= 0, "Missing saved r1 in register"): return false
        list.select(index)
        list.item_selected.emit(index)
        for i in 4: await process_frame
        if not need(gid(credit.get_meta("venue", "")) == (venue if row == 1 else "") and
            (row == 0 or source + " r1" in credit.text) and named("project-uses").get_meta("shown", -1) == 0,
            "Venue credit leaked onto the parent, lost its source or claimed a display"): return false
    if not await shot("04-register"): return false
    var bounds := Rect2(Vector2.ZERO, register.size)
    for child in register.find_children("project-*", "Control", true, false):
        var control := child as Control
        if control.is_visible_in_tree() and not need(bounds.encloses(control.get_global_rect()), "Clipped " + str(control.name)): return false
    var open := named("project-open") as Button
    if not need(open != null and open.is_visible_in_tree() and not open.disabled, "Cannot open the adapted edition"): return false
    open.grab_focus()
    await process_frame
    for down in [true, false]:
        if not is_instance_valid(register): break
        var key := InputEventKey.new()
        key.keycode = KEY_SPACE
        key.pressed = down
        register.push_input(key)
        await process_frame
    for i in 5: await process_frame
    return need((named("design-name-input") as LineEdit).text == state.StandDesigns[1].Name and
        (named("design-layers") as ItemList).item_count == 3, "The register opened a different board")

func exercise() -> void:
    if not await activate(button("New campaign", "Новая кампания")): return
    if current_scene.find_child("nav-culture", true, false) == null: await scene_changed
    if not await use("nav-culture"): return
    var title := named("design-name-input") as LineEdit
    title.text = local("Three bands", "Три полосы")
    title.text_changed.emit(title.text)
    if not await use("design-cut-cards"): return
    if not await use("design-cut-cards") or not await use("design-align-right"): return
    if not await use("design-cut-cards") or not await use("design-align-bottom"): return
    if not await use("design-away-study") or not await read_sheet() or not await tap("reduced", true) or not await tap("review"): return
    if not need(not can_adapt(), "Unsaved layers offered a venue edition") or not await tap("back") or not await tap("close"): return
    if not await use("design-save"): return
    var before := await snapshot()
    var draft := impression()
    if not need(before.StandDesigns.size() == 1 and before.StandDesigns[0].Revisions.size() == 1 and
        before.get("WorkshopProjects", []) == [], "Expected only the signed r1"): return
    if not await use("design-away-study") or not await read_sheet() or not await tap("reduced", true): return
    if not need(not can_adapt() and named("run-trip").get_meta("booking", "") == "" and
        named("run-trip").get_meta("crew") == 2 and named("run-sight").get_meta("pieces") == 20,
        "Expected a forecast with two available helpers and no tickets"): return
    if not await frame("01-reduced") or not await tap("review"): return
    if not need(can_adapt() and impression() == draft, "No adaptation offer or review modified the source"): return
    if not await frame("02-confirm"): return
    # Two independent five-column bays. The two blank columns must remain open.
    var stage := named("run-stage")
    if not need(stage.get_meta("panel_bays", -1) == 2 and stage.get_meta("panel_posts", -1) == 4 and
        stage.get_meta("panel_lower_lines", -1) == 2 and stage.get_meta("panel_lower_cuts", -1) == 10 and
        stage.get_meta("panel_lower_grips", -1) == 2 and stage.get_meta("suspended_panels", -1) == 20 and
        stage.get_meta("positioned_holders", -1) == 2 and stage.get_meta("rendered_people", -1) == 2,
        "Expected two separate card lines attached to the two real holders"): return
    if not await tap("adapt"): return
    if not need((not is_instance_valid(sheet) or not sheet.visible) and impression() == draft,
        "Adaptation overwrote the current board or left confirmation open"): return
    var after := await snapshot()
    if not check_branch(before, after) or not await shot("03-parent", named("design-layers")): return
    if not await restore() or not need(await snapshot() == after, "Reload changed the branch or booked a trip"): return
    if not await inspect_branch(after) or not await shot("05-edition", named("design-layers")): return
    if not need(await snapshot() == after, "Reading the venue credit wrote another receipt"): return
    print("GODOT VENUE ADAPTATION PASS ", root.size, " ", local("EN", "RU"), " source=1 child=1 cuts=3 folded=1 paid=0 reload=1")
