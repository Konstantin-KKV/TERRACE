extends SceneTree

var game: Control
var russian := false
var failure := false

func _initialize() -> void:
    run.call_deferred()

func expect(value: bool, message: String) -> bool:
    if not value:
        push_error(message)
        failure = true
    return value

func named(id: String) -> Control:
    return game.find_child(id, true, false) as Control

func desk_photo(title: String) -> bool:
    var folder := OS.get_environment("TERRACE_CAPTURE_DIR")
    if folder.is_empty() or DisplayServer.get_name() == "headless": return true
    if OS.get_cmdline_user_args().has("--qa-draw"):
        RenderingServer.force_draw(false)
    else:
        await RenderingServer.frame_post_draw
    return expect(root.get_texture().get_image().save_png(folder.path_join(title + ".png")) == OK, "Could not capture " + title)

func click_centre(widget: Control) -> void:
    var center := widget.get_global_rect().get_center()
    var motion := InputEventMouseMotion.new()
    motion.position = center
    root.push_input(motion, true)
    for down in [true, false]:
        var click := InputEventMouseButton.new()
        click.position = center
        click.button_index = MOUSE_BUTTON_LEFT
        click.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
        click.pressed = down
        root.push_input(click, true)
        # Dispatch both halves of a click in one input batch. A native window swap can
        # otherwise move the host cursor between our synthetic down and release.
    for frame in 4: await process_frame

func click_command(id: String) -> bool:
    var button := named(id) as Button
    if not expect(button != null and button.is_visible_in_tree() and not button.disabled, "Command unavailable: " + id): return false
    var fired := [false]
    button.pressed.connect(func(): fired[0] = true, CONNECT_ONE_SHOT)
    await click_centre(button)
    return expect(fired[0], "Pointer missed " + id)

func inspect_job_strip() -> bool:
    var layers := named("design-layers") as ItemList
    var scroller := named("campaign-scroll") as ScrollContainer
    var window := scroller.get_global_rect()
    var canvas := named("design-canvas")
    var bounds := canvas.get_global_rect()
    var before := scroller.scroll_vertical
    var rack := named("design-rack-scroll") as ScrollContainer
    rack.scroll_vertical = 10000
    for frame in 4: await process_frame
    if not await desk_photo("eight-layers"): return false
    for id in ["design-layer-visibility","design-layer-opacity","design-layer-rotate","design-layer-undo","design-layer-add"]:
        var command := named(id)
        if not expect(window.encloses(command.get_global_rect()) and not rack.is_ancestor_of(command),
            "Stencil browsing displaced " + id): return false
    if not await click_command("design-view-estimate"): return false
    if not await desk_photo("work-order"): return false
    for id in ["design-view-sketch", "design-order-summary", "design-save", "workshop-cut-price", "workshop-holder-roll"]:
        var rect := named(id).get_global_rect()
        if not expect(window.encloses(rect), id + " off-screen in work order " + str(rect) + " vs " + str(window)): return false
    # Returning to the keyboard from a deep estimate must reveal the actual
    # editing control under the pinned order without moving the local rack.
    var add := named("design-layer-add")
    add.grab_focus()
    for frame in 4: await process_frame
    var bar := named("design-job-strip").get_global_rect()
    if not expect(add.has_focus() and window.encloses(add.get_global_rect()) and
        not bar.intersects(add.get_global_rect()), "Job strip hides the keyboard target"): return false
    if not await click_command("design-view-estimate"): return false
    if not await click_command("design-view-sketch"): return false
    rack.scroll_vertical = 0
    print("EDIT quote return ",bounds, " to ",canvas.get_global_rect(), " scroll ",before," to ",scroller.scroll_vertical, " selection ",layers.get_selected_items())
    # Keyboard alignment may have already scrolled down. Sketch returns to the top of the desk.
    bounds.position.y += before
    return expect(scroller.scroll_vertical == 0 and bounds == canvas.get_global_rect() and layers.get_selected_items() == PackedInt32Array([7])
        and layers.item_count == 8, "Work order lost the canvas origin or eighth layer")

func inspect_revision_strip() -> bool:
    if not expect(not named("design-view-revisions").visible, "Comparison offered with a single revision"): return false
    if not await activate(named("design-layer-duplicate")): return false
    if not await activate(named("design-save")): return false
    for frame in 5: await process_frame
    if not await click_command("design-view-revisions"): return false
    if not await desk_photo("revisions"): return false
    var window := named("campaign-scroll").get_global_rect()
    var edge := named("design-job-strip").get_global_rect().end.y
    for id in ["workshop-revision-proof-earlier", "workshop-revision-proof-earlier-grid",
        "workshop-revision-proof-latest-grid","workshop-revision-proof-terms","workshop-revision-proof-changed"]:
        var rect := named(id).get_global_rect()
        if not expect(window.encloses(rect) and rect.position.y >= edge, "Clipped comparison " + id + " " + str(rect)): return false
    if not await click_command("design-view-sketch"): return false
    return expect(window.encloses(named("design-canvas").get_global_rect()), "Could not return from comparison")

func activate(target: Button) -> bool:
    if not expect(target != null and target.is_visible_in_tree() and not target.disabled, "Cannot use " + str(target) + (" / " + target.tooltip_text if target != null else "")):
        return false
    target.grab_focus()
    await process_frame
    if not expect(root.gui_get_focus_owner() == target, "Keyboard focus on " + str(target.name)):
        return false
    var fired := [false]
    target.pressed.connect(func(): fired[0] = true, CONNECT_ONE_SHOT)
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        root.push_input(event)
        await process_frame
    return expect(fired[0], "Key did not activate " + str(target))

func find_button(label: String) -> Button:
    for child in game.find_children("*", "Button", true, false):
        if child.text == label and child.is_visible_in_tree():
            return child
    return null

func draw_three_cards() -> bool:
    var canvas := named("design-canvas")
    var scroll := named("campaign-scroll") as ScrollContainer
    var pointer_only := "--from-pointer" in OS.get_cmdline_user_args()
    if not pointer_only: canvas.grab_focus()
    # The first edit relays out both the virtual print ruler and the button flow.
    # Measure after layout settles, before replaying real mouse input.
    for i in 4: await process_frame
    if not pointer_only: scroll.ensure_control_visible(canvas)
    for i in 2: await process_frame
    # In the pilot's lower block the ruler spans twelve supporter positions.
    var bounds: Rect2 = canvas.get_meta("print_rect")
    var cell := bounds.size.x / 12
    var origin := canvas.get_global_rect().position + bounds.position
    var initial := origin + Vector2(cell / 2.0, bounds.size.y / 8.0)
    var end := initial + Vector2(cell * 2, 0)
    if not await desk_photo("blank-workbench"): return false
    if not expect(canvas.is_visible_in_tree() and scroll.get_global_rect().encloses(canvas.get_global_rect()),
        "Canvas is outside the viewport: %s vs %s" % [canvas.get_global_rect(), scroll.get_global_rect()]): return false
    var motion := InputEventMouseMotion.new()
    motion.position = initial
    root.push_input(motion, true)
    var press := InputEventMouseButton.new()
    press.button_index = MOUSE_BUTTON_LEFT
    press.button_mask = MOUSE_BUTTON_MASK_LEFT
    press.position = initial
    press.pressed = true
    var position := canvas.global_position
    root.push_input(press, true)
    await process_frame
    motion = InputEventMouseMotion.new()
    motion.position = end
    motion.relative = end - initial
    motion.button_mask = MOUSE_BUTTON_MASK_LEFT
    root.push_input(motion, true)
    await process_frame
    if not expect(position == canvas.global_position, "Work surface moved mid-drag"): return false
    var release := InputEventMouseButton.new()
    release.button_index = MOUSE_BUTTON_LEFT
    release.position = end
    release.pressed = false
    root.push_input(release, true)
    await process_frame
    var layers := named("design-layers") as ItemList
    return expect(layers.item_count == 1, "Pointer did not place the three-card stencil")

func try_materials() -> bool:
    var offer := named("workshop-alternatives") as FoldableContainer
    var cost := named("workshop-cut-price") as Label
    var deadline := named("workshop-order-window") as Label
    if not expect(offer != null and offer.is_visible_in_tree() and cost != null
        and deadline != null and deadline.text.contains("2026"), "Selected layer has no comparisons or dated estimate"): return false
    var original := cost.text
    var scroll := named("campaign-scroll") as ScrollContainer
    (named("design-supply-scroll") as ScrollContainer).ensure_control_visible(offer)
    await process_frame
    var tab := offer.get_global_rect().get_center()
    var motion := InputEventMouseMotion.new()
    motion.position = tab
    root.push_input(motion, true)
    for down in [true, false]:
        var click := InputEventMouseButton.new()
        click.position = tab
        click.button_index = MOUSE_BUTTON_LEFT
        click.pressed = down
        root.push_input(click, true)
        await process_frame
    await process_frame
    if not expect(not offer.folded, "Could not open material quotations with pointer"): return false
    var foil := named("workshop-compare-foil") as Button
    var swatch := named("design-material-foil") as Button
    if not expect(foil != null and foil.is_visible_in_tree() and foil.text.contains("/100")
        and cost.text == original and swatch != null and not swatch.button_pressed,
        "Quotation changed the draft or omitted the alternative quality: " + (foil.text if foil != null else "missing foil") + " / " + original + " -> " + cost.text): return false
    (named("design-supply-scroll") as ScrollContainer).ensure_control_visible(foil)
    await process_frame
    if not await desk_photo("material-comparison"): return false
    if not await activate(foil): return false
    if not expect(swatch.button_pressed and cost.text != original, "Selecting foil did not change the cut or estimate"): return false
    if not await activate(named("design-layer-undo")): return false
    offer.folded = true
    return expect(cost.text == original and not swatch.button_pressed, "Undo failed to restore the previous material and cost")

func key_input(key: Key) -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = key
        event.pressed = down
        root.push_input(event)
        await process_frame

func inspect_sheet() -> bool:
    var canvas := named("design-canvas")
    var rack := named("design-detail-scroll") as ScrollContainer
    for frame in 6: await process_frame
    var bounds := canvas.get_global_rect()
    var scroll := named("campaign-scroll") as ScrollContainer
    var before := scroll.scroll_vertical
    var pitch := named("design-print-pitch") as Label
    if not expect("12 × 4" in pitch.text and ("2,83" if russian else "2.83") in pitch.text and "3 " in pitch.text,
        "Grid and metre dimensions disagree: " + pitch.text): return false
    for pair in [["design-cut-measures","cut-size"], ["design-technical-drawer","print-size"]]:
        var drawer := named(pair[0]) as FoldableContainer
        rack.ensure_control_visible(drawer)
        for frame in 3: await process_frame
        print("INSPECT ",pair[0]," work ",bounds," page ",scroll.get_global_rect()," pan ",before,
            " well ",rack.get_global_rect()," target ",drawer.get_global_rect()," screen ",root.get_visible_rect())
        if not expect(scroll.get_global_rect().encloses(drawer.get_global_rect()),
            "Inspector is below the campaign viewport "+pair[0]):return false
        await click_centre(drawer)
        if not expect(not drawer.folded, "Unable to open " + pair[0]): return false
        if not await desk_photo(pair[1]): return false
        var top := drawer.get_global_rect().position.y
        var pane := rack.get_global_rect()
        if not expect(top >= pane.position.y - 1 and top + 76 <= pane.end.y and
            bounds == canvas.get_global_rect() and before == scroll.scroll_vertical,
            "Opened inspector was not revealed in its own well: " + pair[0] + " " + str(top) + " vs " + str(pane)): return false
        drawer.folded = true
        rack.scroll_vertical = 0
        for frame in 3: await process_frame
    var technical := named("design-technical-drawer") as FoldableContainer
    technical.folded = false
    for i in 4: await process_frame
    var guide := named("design-guides") as Button
    guide.grab_focus()
    for i in 3: await process_frame
    if not expect(guide.has_focus() and rack.get_global_rect().encloses(guide.get_global_rect()) and
        bounds == canvas.get_global_rect() and before == scroll.scroll_vertical,
        "Editing print dimensions displaced the work surface"): return false
    technical.folded = true
    rack.scroll_vertical = 0
    canvas.grab_focus()
    var initial: Rect2 = canvas.get_meta("print_rect")
    for step in 3: await key_input(KEY_EQUAL)
    var magnified: Rect2 = canvas.get_meta("print_rect")
    print("ZOOM ", initial, magnified, " WORK ", bounds, canvas.get_global_rect(), " pan ", before, " ", scroll.scroll_vertical, " bench ", named("design-bench").get_global_rect(), " job ", named("design-job-strip").get_global_rect())
    if not expect(magnified.size.x > initial.size.x * 1.8 and canvas.get_global_rect() == bounds,
        "Zoom should magnify the print, not enlarge the page"): return false
    var start := bounds.get_center()
    var delta := Vector2(-60, -35)
    for down in [true,false]:
        var event := InputEventMouseButton.new()
        event.button_index = MOUSE_BUTTON_MIDDLE
        event.button_mask = MOUSE_BUTTON_MASK_MIDDLE if down else 0
        event.position = start if down else start + delta
        event.pressed = down
        root.push_input(event,true)
        await process_frame
        if down:
            var pan := InputEventMouseMotion.new()
            pan.position = start + delta
            pan.relative = delta
            pan.button_mask = MOUSE_BUTTON_MASK_MIDDLE
            root.push_input(pan,true)
            await process_frame
    var shifted: Rect2 = canvas.get_meta("print_rect")
    if not expect(shifted.position.x < magnified.position.x - 20 and shifted.size == magnified.size,
        "Middle drag did not pan a magnified print"): return false
    await key_input(KEY_0)
    return expect(initial == canvas.get_meta("print_rect") and (named("design-layers") as ItemList).item_count == 1,
        "Resetting the view changed a layer or shifted the artwork")

func pull(start: Vector2, delta: Vector2) -> void:
    var start_us := Time.get_ticks_usec()
    for down in [true,false]:
        var pointer := InputEventMouseButton.new()
        pointer.button_index = MOUSE_BUTTON_LEFT
        pointer.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
        pointer.position = start if down else start + delta
        pointer.pressed = down
        root.push_input(pointer,true)
        await process_frame
        if down:
            var motion := InputEventMouseMotion.new()
            motion.position = start + delta
            motion.relative = delta
            motion.button_mask = MOUSE_BUTTON_MASK_LEFT
            root.push_input(motion,true)
            await process_frame

    print("EDIT drag_three_frames_us=",Time.get_ticks_usec() - start_us)

func inspect_cuts() -> bool:
    var canvas := named("design-canvas")
    var layers := named("design-layers") as ItemList
    var fields := named("design-cut-measures").find_children("*", "SpinBox", true, false)
    var grid := named("design-grid") as Button
    var was_grid := grid.button_pressed
    if not await activate(grid) or not expect(grid.button_pressed != was_grid, "Grid did not toggle"): return false
    if not await activate(grid): return false
    canvas.grab_focus()
    await key_input(KEY_ESCAPE)
    if not expect(layers.get_selected_items().is_empty(), "Esc left a cut selected"): return false
    var area: Rect2 = canvas.get_meta("print_rect")
    var origin := canvas.get_global_rect().position + area.position
    var pitch := area.size / Vector2(12,4)
    await pull(origin + pitch * Vector2(1.5, 0.5), pitch * Vector2(2.2,1.2))
    if not expect(layers.get_selected_items() == PackedInt32Array([0]) and fields[0].value == 2 and fields[1].value == 3,
        "Click and drag did not select and snap to row 2 seat 3"): return false
    await pull(origin + pitch * Vector2(5,2), pitch * Vector2(1.85, 0.85))
    if not expect(fields[2].value == 5 and fields[3].value == 2, "Corner handle did not resize to 5 × 2"): return false
    if not await activate(named("design-align-right")): return false
    if not expect(fields[1].value == 8, "Alignment missed the right edge"): return false
    var undo := named("design-layer-undo") as Button
    for move in 3:
        if not await activate(undo): return false
    if not expect(fields[0].value == 1 and fields[1].value == 1 and fields[2].value == 3 and fields[3].value == 1,
        "Undo of alignment, resize and drag did not restore original cut"): return false
    var show := named("design-layer-visibility") as Button
    if not await activate(show) or not expect(layers.get_item_icon_modulate(0).a < 0.5,"Hidden thumbnail was not dimmed"): return false
    if not await activate(show): return false
    for layer in 7:
        if not await activate(named("design-layer-duplicate")): return false
    if not expect(layers.item_count == 8 and layers.get_selected_items() == PackedInt32Array([7])
        and layers.get_item_icon(7) != null, "Unable to inspect the eighth layer"): return false
    if not await inspect_job_strip(): return false
    canvas.grab_focus()
    await key_input(KEY_ESCAPE)
    var title := named("design-inspector-title") as Label
    if not expect(layers.get_selected_items().is_empty() and title and title.text==("Выберите слой" if russian else "Select a layer")
        and (named("design-ink") as OptionButton).disabled, "Full inspector offered an impossible ninth layer"): return false
    await key_input(KEY_PAGEDOWN)
    if not expect(layers.is_selected(7) and not (named("design-ink") as OptionButton).disabled, "Last layer is no longer editable"):return false
    var order := InputEventKey.new()
    order.keycode = KEY_PAGEDOWN
    order.pressed = true
    if OS.get_name() == "macOS": order.meta_pressed = true
    else: order.ctrl_pressed = true
    root.push_input(order)
    await process_frame
    order.pressed = false
    root.push_input(order)
    if not expect(layers.get_selected_items() == PackedInt32Array([6]), "Layer order unchanged"): return false
    await key_input(KEY_DELETE)
    if not expect(layers.item_count == 7, "Delete did not remove the selected layer"): return false
    for change in 9:
        if not await activate(undo): return false
    return expect(layers.item_count == 1 and layers.is_selected(0), "Undo stack lost the original layer")

func inspect_stand() -> bool:
    var inspector := named("design-inspect") as Button
    var proof := named("design-sector-proof")
    var initial := proof.get_global_rect()
    var venue: String = proof.get_meta("preview_venue", "")
    if not await activate(inspector): return false
    for i in 3: await process_frame
    var panel := game.find_child("design-inspection", true, false) as Window
    if not expect(panel != null and panel.visible and proof.get_window() == panel and proof.size.y > initial.size.y,
        "Full-screen preview did not reuse the working stand"): return false
    if not await desk_photo("full-window-proof"): return false
    var escape := InputEventKey.new()
    escape.keycode = KEY_ESCAPE
    escape.pressed = true
    root.push_input(escape)
    for i in 4: await process_frame
    return expect(proof.get_window() == root and inspector.has_focus() and proof.get_global_rect() == initial
        and proof.get_meta("preview_venue","") == venue, "Esc failed to restore the previous camera and focus")

func exercise() -> void:
    if not await activate(named("nav-culture")):
        return
    var title := named("design-name-input") as LineEdit
    title.text = "Quarter turn" if not russian else "Поворот сектора"
    title.text_changed.emit(title.text)
    var kind := named("design-element-kind") as OptionButton
    for index in kind.item_count:
        if kind.get_item_metadata(index) == "Cards":
            kind.select(index)
            kind.item_selected.emit(index)
            break
    if not await draw_three_cards() or not await inspect_sheet() or not await inspect_cuts() or not await try_materials() or not await activate(named("design-layer-rotate")):
        return
    if not await activate(named("design-layer-duplicate")):
        return
    var opacity := named("design-layer-opacity") as OptionButton
    var half := opacity.get_item_index(50)
    opacity.select(half)
    opacity.item_selected.emit(half)
    if not await activate(named("design-layer-undo")):
        return
    if not expect(opacity.get_selected_id() == 100, "Undo lost prior layer coverage"):
        return
    if not await activate(named("design-layer-redo")):
        return
    if not expect(opacity.get_selected_id() == 50, "Redo did not restore coverage"):
        return
    var canvas := named("design-canvas")
    canvas.grab_focus()
    (named("campaign-scroll") as ScrollContainer).ensure_control_visible(canvas)
    await process_frame
    if not await desk_photo("workshop-transforms-%s" % ("ru" if russian else "en")): return
    # Both views must work with a live draft. Never reload from the last saved revision.
    var zoom := named("design-zoom") as OptionButton
    var zoom_start := Time.get_ticks_usec()
    zoom.select(1)
    zoom.item_selected.emit(1)
    print("EDIT zoom_dispatch_us=",Time.get_ticks_usec() - zoom_start)
    var proof := named("design-sector-proof")
    var preview_width := proof.size.x
    var layers_list := named("design-layers") as ItemList
    var selected := layers_list.get_selected_items()
    if not await activate(named("design-view-stage")): return
    await process_frame
    if not expect(not canvas.is_visible_in_tree() and proof.is_visible_in_tree()
        and proof.size.x > preview_width * 1.4 and not (named("preview-drawer") as FoldableContainer).folded,
        "Stand mode must enlarge the live preview and expose the venue controls"): return
    if not await desk_photo("sector-expanded-%s" % ("ru" if russian else "en")): return
    if not await inspect_stand(): return
    if not await activate(named("design-view-sketch")): return
    await process_frame
    if not expect(canvas.is_visible_in_tree() and zoom.selected == 1 and opacity.get_selected_id() == 50
        and layers_list.item_count == 2 and layers_list.get_selected_items() == selected,
        "View switch lost zoom, layers, selection or coverage"): return
    if not await activate(named("design-save")) or not await activate(find_button("Сохранить" if russian else "Save")):
        return
    var snapshot: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("user://campaign-save.json"))
    var designs: Array = snapshot.get("StandDesigns", [])
    if not expect(designs.size() == 1, "Saved workshop design count"):
        return
    var revisions: Array = designs[0].get("Revisions", [])
    if not expect(revisions.size() == 1, "Saved workshop revision count"):
        return
    var layers: Array = revisions[0].get("Layers", [])
    if not expect(layers.size() == 2 and layers[0].get("QuarterTurns") == 1 and layers[1].get("QuarterTurns") == 1
        and layers[0].get("Width") == 1 and layers[0].get("Height") == 3 and layers[0].get("TransparencyPercent", 0) == 0 and layers[1].get("TransparencyPercent") == 50,
        "Rotated original and duplicate lost their registered coverage"):
        return
    if OS.get_cmdline_user_args().has("--compare-revisions") and not await inspect_revision_strip(): return
    if not await activate(find_button("Загрузить" if russian else "Load")):
        return
    print("GODOT WORKSHOP TRANSFORM PASS: draw, zoom, pan, drag, snap, resize, align, eight layers, order, delete, visibility, rotate, compare and undo, coverage, full screen, save/load, ", "RU" if russian else "EN")

func lettering() -> void:
    if not await activate(named("nav-culture")): return
    var design := named("design-name-input") as LineEdit
    design.text = "Над воротами" if russian else "Above the gate"
    design.text_changed.emit(design.text)
    var kind := named("design-element-kind") as OptionButton
    for i in kind.item_count:
        if kind.get_item_metadata(i) == "Text":
            kind.select(i)
            kind.item_selected.emit(i)
            break
    var letters := named("design-lettering") as LineEdit
    if not expect(letters != null and letters.is_visible_in_tree(), "Missing editable lettering"): return
    var word := "ДОМ" if russian else "END"
    letters.text = word
    letters.text_changed.emit(word)
    if not await activate(named("design-layer-add")): return
    var proof := named("design-sector-proof")
    if not expect(proof.accessibility_description == word, "Far stand lost the edited lettering: " + proof.accessibility_description): return
    if not await activate(named("design-save")) or not await activate(find_button("Сохранить" if russian else "Save")): return
    var state: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("user://campaign-save.json"))
    if not expect(state.StandDesigns[0].Revisions[0].Layers[0].Text == word, "Saved lettering differs from the print"): return
    var folder := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not folder.is_empty() and DisplayServer.get_name() != "headless":
        (named("campaign-scroll") as ScrollContainer).scroll_vertical = 0
        for frame in 4: await process_frame
        if not await desk_photo("lettering"): return
    print("GODOT WORKSHOP LETTERING PASS: editable grid, opposite stand and saved layer share ", word)

func run() -> void:
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var isolated := "terrace-workshop-layers-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    if not expect(ProjectSettings.globalize_path("user://campaign-save.json").get_base_dir().get_file() == isolated, "Unsafe save directory"):
        quit(1)
        return
    if change_scene_to_file("res://MainScene.tscn") != OK:
        quit(1)
        return
    await scene_changed
    game = current_scene
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
        await process_frame
        await process_frame
    await process_frame
    if OS.get_cmdline_user_args().has("--lettering"):
        await lettering()
    else:
        await exercise()
    quit(1 if failure else 0)
