extends SceneTree
# Photograph the navigable UI in an isolated campaign, including disclosures that
# build their contents on first use. Capture visible titles for a bilingual index.
const NAV := ["overview", "group", "matchday", "relationships", "culture", "museum", "world", "records"]
var folder: String
var body: ScrollContainer
var section := "menu"
var title := ""
var entries: Array = []
var failed := false
var ru := false

# Some desktop compositors stop presenting a window hidden by another QA instance.
# Draw into the real viewport in that case, without waiting for a window swap.
func present_frame() -> void:
    if OS.get_cmdline_user_args().has("--qa-draw"):
        RenderingServer.force_draw(false)
    else:
        await RenderingServer.frame_post_draw

func _initialize() -> void:
    run.call_deferred()

func need(ok: bool, message: String) -> bool:
    if not ok:
        push_error(message)
        failed = true
    return ok

func local(en: String, russian: String) -> String:
    return russian if ru else en

func settle() -> void:
    await process_frame
    await process_frame
    await present_frame()

func named(id: String) -> Node:
    return current_scene.find_child(id, true, false)

# Opt-in review evidence. Active popup contents are separate from the
# obscured campaign. Keep both the full and clipped extents in viewport units.
func pointer_reaches(control: Control, point: Vector2) -> bool:
    var motion := InputEventMouseMotion.new()
    var viewport := control.get_viewport()
    if viewport != root:
        point += Vector2(control.get_window().position)
    motion.position = point
    motion.global_position = point
    root.push_input(motion, true)
    var target := viewport.gui_get_hovered_control()
    return target == control or (target != null and control.is_ancestor_of(target))

func visible_controls() -> Array:
    var rows := []
    var probe := OS.get_cmdline_user_args().has("--probe")
    var scope: Node = current_scene
    # Native menu items belong to the popup, not the covered controls below it.
    for field in current_scene.find_children("*", "OptionButton", true, false):
        var popup: PopupMenu = field.get_popup()
        if not popup.visible: continue
        for i in popup.item_count:
            rows.append({"name": str(field.name) + "/" + str(popup.get_item_id(i)),
                    "class": "PopupMenuItem", "node": str(current_scene.get_path_to(field)),
                    "window": str(field.name), "label": popup.get_item_text(i), "variation": "",
                    "disabled": popup.is_item_disabled(i), "selected": popup.is_item_checked(i)})
        return rows
    for candidate in current_scene.find_children("*", "Window", true, false):
        if candidate.visible and candidate.exclusive:
            scope = candidate
    var strip := scope.find_child("design-job-strip", true, false) as Control
    for control in scope.find_children("*", "Control", true, false):
        if not control.is_visible_in_tree() or control.get_window() != scope.get_window(): continue
        if not (control is BaseButton or control is LineEdit or control is TextEdit or control is Range
                or control is TabBar or control is ItemList or control is FoldableContainer or control is Tree): continue
        var rect: Rect2 = control.get_global_rect()
        var clipped := rect.intersection(control.get_viewport().get_visible_rect())
        var parent = control.get_parent()
        while parent is Control:
            if parent.clip_contents: clipped = clipped.intersection(parent.get_global_rect())
            parent = parent.get_parent()
        if not clipped.has_area(): continue
        # The opaque work order floats in a sibling of the scrolling drawers.
        # Keep covered controls in the inventory, but probe the exposed pixels
        # only. Never trim a side overlap, another page, or the order itself.
        var covered := 0.0
        if strip and strip.is_visible_in_tree() and not strip.is_ancestor_of(control) \
                and strip.get_parent().get_parent().is_ancestor_of(control):
            var cover := strip.get_global_rect()
            if cover.position.y <= clipped.position.y and cover.position.x <= clipped.position.x \
                    and cover.end.x >= clipped.end.x:
                covered = clampf(cover.end.y - clipped.position.y, 0.0, clipped.size.y)
                clipped.position.y += covered
                clipped.size.y -= covered
        var row := {
            "node": str(scope.get_path_to(control)), "class": control.get_class(),
            "name": str(control.name), "variation": str(control.theme_type_variation),
            "rect": [rect.position.x, rect.position.y, rect.size.x, rect.size.y],
            "clipped": [clipped.position.x, clipped.position.y, clipped.size.x, clipped.size.y],
            "focusable": control.focus_mode != Control.FOCUS_NONE,
            "window": str(scope.name)
        }
        if covered > 0.0:
            row.covered_by_work_order = covered
        if control is BaseButton:
            row.disabled = control.disabled
            row.selected = control.button_pressed
            row.states = {}
            for state in ["normal", "pressed", "hover", "hover_pressed", "focus", "disabled"]:
                var face: StyleBox = control.get_theme_stylebox(state)
                row.states[state] = face.get_class() if face != null else "missing"
            row.local_style = control.has_theme_stylebox_override("normal")
            # Move only, never activate a command in the catalogue. Destructive
            # actions and save changes are tested on dedicated isolated routes.
            if probe and not control.disabled and clipped.size.x >= 6 and clipped.size.y >= 6:
                var centre := clipped.get_center()
                row.centre = pointer_reaches(control, centre)
                row.edge = pointer_reaches(control, Vector2(clipped.end.x - 3, centre.y))
        if control is Button:
            row.label = control.text
            if control.autowrap_mode == TextServer.AUTOWRAP_OFF and not control.text.is_empty():
                var font: Font = control.get_theme_font("font")
                var pts: int = control.get_theme_font_size("font_size")
                var text_size := font.get_multiline_string_size(control.text, HORIZONTAL_ALIGNMENT_LEFT, -1, pts)
                var active_style := "disabled" if control.disabled else ("pressed" if control.button_pressed else "normal")
                var margin: Vector2 = control.get_theme_stylebox(active_style).get_minimum_size()
                if control is OptionButton and control.has_theme_icon("arrow"):
                    margin.x += control.get_theme_icon("arrow").get_width() + control.get_theme_constant("h_separation")
                row.text_room = snappedf(rect.size.x - text_size.x - margin.x, 0.1)
        if control is FoldableContainer: row.label = control.title
        rows.append(row)
    if probe:
        var exit_motion := InputEventMouseMotion.new()
        exit_motion.position = Vector2(-1, -1)
        exit_motion.global_position = exit_motion.position
        root.push_input(exit_motion, true)
    return rows

func photograph(caption: String) -> void:
    if failed: return
    await settle()
    # Capture the finished document. The motion route samples the moving edge separately.
    var curl := named("paper-curl") as Control
    if curl and curl.visible:
        var deadline := Time.get_ticks_msec() + 2000
        while curl.visible and Time.get_ticks_msec() < deadline:
            await process_frame
        if not need(not curl.visible, "Sheet turn did not finish in " + section): return
        await settle()
    var compact := OS.get_cmdline_user_args().has("--compact")
    var file := "%03d-%s.%s" % [entries.size() + 1, section, "jpg" if compact else "png"]
    var img := root.get_texture().get_image()
    var path := folder.path_join(file)
    var result := img.save_jpg(path, 0.91) if compact else img.save_png(path)
    if not need(result == OK, "Could not write " + file): return
    if OS.get_cmdline_user_args().has("--controls"):
        var inventory := FileAccess.open(path + ".json", FileAccess.WRITE)
        if not need(inventory != null, "Could not write control inventory"): return
        inventory.store_string(JSON.stringify(visible_controls()))
        inventory.close()
    var sheet_title := caption if OS.get_cmdline_user_args().has("--primary") else title
    entries.append({"file": file, "section": section, "title": sheet_title, "view": caption, "width": img.get_width(), "height": img.get_height()})

func press(button: Button) -> bool:
    if not need(button != null and button.is_visible_in_tree() and not button.disabled, "Unavailable command in " + section):
        return false
    button.grab_focus()
    var start := Time.get_ticks_usec()
    button.pressed.emit()
    var action := Time.get_ticks_usec() - start
    await settle()
    if OS.get_cmdline_user_args().has("--controls") and is_instance_valid(button):
        print("CATALOGUE COMMAND ", button.name, " action_ms=", action / 1000.0, " settled_ms=", (Time.get_ticks_usec() - start) / 1000.0)
    return true

func caption_button(caption: String) -> Button:
    for button in current_scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and button.text == caption: return button
    return null

func align(c: Control) -> void:
    if body and is_instance_valid(body) and body.is_ancestor_of(c):
        body.scroll_vertical += roundi(c.global_position.y - body.global_position.y)
        await settle()

func overview_pages() -> void:
    body.scroll_vertical = 0
    await photograph(title)
    var bar := body.get_v_scroll_bar()
    var page := 1
    while body.scroll_vertical < roundi(bar.max_value - bar.page):
        var old := body.scroll_vertical
        body.scroll_vertical = mini(old + maxi(1, roundi(body.size.y * 0.88)), roundi(bar.max_value - bar.page))
        await settle()
        if body.scroll_vertical - old < 40: break
        page += 1
        await photograph(title + " · " + str(page))
    body.scroll_vertical = 0

func chapter(caption: String, anchor: Control, content: Control) -> void:
    await align(anchor)
    await photograph(caption)
    var page := 1
    while content.get_global_rect().end.y > body.get_global_rect().end.y + 48:
        var old := body.scroll_vertical
        body.scroll_vertical += roundi(body.size.y * 0.88)
        await settle()
        if body.scroll_vertical - old < 40: break
        page += 1
        await photograph(caption + " · " + str(page))

func explore(node: Node) -> void:
    if not is_instance_valid(node) or failed: return
    if node is CanvasItem and not node.is_visible_in_tree(): return
    if node is TabContainer:
        var tabs := node as TabContainer
        var opened := tabs.current_tab
        for i in tabs.get_tab_count():
            if tabs.is_tab_hidden(i) or tabs.is_tab_disabled(i): continue
            tabs.current_tab = i
            await settle()
            await chapter(tabs.get_tab_title(i), tabs, tabs.get_tab_control(i))
            await explore(tabs.get_tab_control(i))
        if opened >= 0: tabs.current_tab = opened
        await settle()
        return
    if node is FoldableContainer:
        var fold := node as FoldableContainer
        var was_folded := fold.folded
        fold.folded = false
        if was_folded: fold.folding_changed.emit(false)
        await settle()
        await chapter(fold.title, fold, fold)
        for child in fold.get_children(): await explore(child)
        if is_instance_valid(fold): fold.folded = was_folded
        await settle()
        return
    if node is OptionButton and node.name == &"career-duty-kind":
        var options := node as OptionButton
        var selected := options.selected
        for i in options.item_count:
            if options.is_item_disabled(i): continue
            options.select(i)
            options.item_selected.emit(i)
            await settle()
            await align(options)
            await photograph(options.get_item_text(i))
        options.select(selected)
        options.item_selected.emit(selected)
        return
    if node is Control:
        for child in node.get_children(): await explore(child)

# Four further states (workshop, paid plan, wide stand, outcome) come from --club-print.
func primary() -> bool:
    if not await press(named("start-new") as Button): return false
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
        await settle()
    body = named("campaign-scroll") as ScrollContainer
    if not need(body != null, "Missing workspace"): return false
    for area in ["overview", "group", "relationships", "world", "records", "museum", "culture", "matchday"]:
        section = area
        if not await press(named("nav-" + area) as Button): return false
        body.scroll_vertical = 0
        if OS.get_cmdline_user_args().has("--field-notes") and area == "overview":
            var scarf := named("hq-wall-scarf") as Control
            var kit := not OS.get_cmdline_user_args().has("--without-local-kit")
            if not need((scarf != null and scarf.is_visible_in_tree()) == kit, "Wrong room textile for this plate"): return false
        if area == "culture":
            section = "media"
            var tabs := named("workshop-tabs") as TabContainer
            tabs.current_tab = 3
            await settle()
            var headline := named("fanzine-title") as LineEdit
            headline.text = local("The last carriage", "Последний вагон")
            headline.text_changed.emit(headline.text)
            var article := named("fanzine-text") as TextEdit
            article.text = local("From the top row you can see the station roof. Keep the ticket with your copy for the return trip.",
                "С верхнего ряда видно крышу вокзала. Сохраните билет и этот номер на обратную дорогу.")
            article.text_changed.emit()
            await settle()
            await align(named("fanzine-proof"))
        if area == "matchday":
            section = "travel"
            var select := named("matchday-fixture-picker") as OptionButton
            if not need(select.item_count > 1, "Missing next trip"): return false
            select.select(1)
            select.item_selected.emit(1)
            await settle()
            if not need(named("travel-departure-board") != null, "No away journey"): return false
        if area == "world":
            await align(named("world-atlas"))
        await photograph(section)
        if area == "group":
            section = "roster"
            var book := named("group-register") as FoldableContainer
            book.folded = false
            await settle()
            if not await press(named("group-register-page-1") as Button): return false
            await align(book)
            await photograph(section)
        if area == "world":
            var query := named("atlas-find") as LineEdit
            var city := named("world-atlas-city-title") as Label
            var initial := city.text
            if OS.get_cmdline_user_args().has("--atlas-reflow"):
                var plot := named("world-atlas-map") as Control
                var bounds := body.get_global_rect()
                if not need(bounds.encloses(plot.get_global_rect()), "The full atlas is not visible after alignment"): return false
                var departures := named("atlas-departures")
                if not need(departures != null and departures.get_child_count() > 1, "Missing mapped trips"): return false
                var trip := departures.get_child(1) as Button
                var map_size := plot.size
                if not await press(trip): return false
                if not need(city.text != initial and trip.text.contains(city.text) and plot.size == map_size,
                    "Destination %s -> %s (%s), rect %s -> %s" % [initial, city.text, trip.text, map_size, plot.size]): return false
                initial = city.text
            query.text = "123-no-location"
            query.text_changed.emit(query.text)
            if not need(named("atlas-matches").find_children("*","Button",true,false).is_empty() and city.text == initial, "Empty query changed city"): return false
            query.text = "Saint Petersburg"
            query.text_changed.emit(query.text)
            query.text_submitted.emit(query.text)
            await settle()
            if not need(city.text == local("Saint Petersburg","Санкт-Петербург") and query.text == "", "City search failed: "+city.text): return false
            section = "calendar"
            if not await press(named("world-atlas-week-book") as Button): return false
            var dates := named("week-book-range") as Label
            var start := dates.text
            if not await press(named("week-book-month-forward") as Button) or not need(start != dates.text,"Month did not change"): return false
            if not await press(named("week-book-month-back") as Button) or not need(start == dates.text,"Month did not return"): return false
            if OS.get_cmdline_user_args().has("--field-notes"):
                if not await press(named("week-book-next") as Button): return false
                var date := named("week-tab-2026-07-10") as Button
                if not await press(date): return false
                var day := named("week-book-day-2026-07-10") as Control
                if not need(day != null and day.has_focus() and day.get_global_rect().intersects(body.get_global_rect()), "Date tab missed its match"): return false
                if not await press(named("week-book-today") as Button) or not need(dates.text == start, "Failed to return to this week"): return false
            await align(named("dated-calendar"))
            await photograph(section)
    section = "career"
    if not await press(named("campaign-career-mode") as Button): return false
    var candidates := named("career-candidate") as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with("Elena Sokolova"):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    await settle()
    var begin: Button
    for button in current_scene.find_children("*","Button",true,false):
        if button.is_visible_in_tree() and "Elena Sokolova" in button.text and button.text.begins_with(local("Begin as","Начать за")):
            begin = button
    if not await press(begin): return false
    body.scroll_vertical = 0
    await photograph(section)
    section = "passport"
    if not await press(named("jump-career-passport") as Button): return false
    var passport := named("career-passport") as Control
    if not need(body.get_global_rect().intersects(passport.get_global_rect()),"Passport shortcut missed: %s vs %s" % [body.get_global_rect(), passport.get_global_rect()]): return false
    await align(passport)
    await photograph(section)
    return need(entries.size() == 14 and not failed,"Incomplete primary views")

# Review the same isolated, pre-generated campaign at several ages.
# No assignment or passage of time is performed by this route.
func season_photo(key: String, anchor: Control = null) -> void:
    section = key
    title = key
    if anchor != null:
        await align(anchor)
    await photograph(key)

func check_register() -> bool:
    var groups := named("campaign-group") as OptionButton
    for i in groups.item_count:
        if groups.get_item_text(i) == "Railway Terrace Group":
            groups.select(i)
            groups.item_selected.emit(i)
            await settle()
            break
    if not need(groups.get_item_text(groups.selected) == "Railway Terrace Group", "Missing long-running group"): return false
    if not await press(named("nav-group") as Button): return false
    var register := named("group-register") as FoldableContainer
    register.folded = false
    await settle()
    if not await press(named("group-register-page-1") as Button): return false
    await settle()
    var list := named("group-register-members") as ItemList
    if not need(list != null, "Missing members"): return false
    print("REGISTER total=",list.item_count," first=",list.get_item_text(0))
    if not need(list.item_count >= 10, "Expected long-running organization"): return false
    var portraits := {}
    var members := {}
    var count := 0
    for row in list.item_count:
        list.select(row)
        list.ensure_current_is_visible()
        list.item_selected.emit(row)
        await process_frame
        var file := named("group-register-profile")
        var identity: TextureRect
        for image in file.find_children("*","TextureRect",true,false):
            if image.has_meta("portrait_id"): identity = image as TextureRect
        if not need(identity != null and identity.texture == list.get_item_icon(row),
                "Profile differs from its member list portrait at row %d" % row): return false
        var id: String = identity.get_meta("portrait_id")
        if not need(not members.has(id), "Repeated member ID"): return false
        members[id] = true
        if identity.get_meta("portrait_kind") == "photograph":
            var face := identity.texture as AtlasTexture
            if not need(face != null and face.atlas != null and Rect2(Vector2.ZERO,face.atlas.get_size()).encloses(face.region),
                    "Missing atlas or out-of-bounds face"): return false
            var key := str(face.atlas.get_instance_id())+str(face.region)
            if not need(not portraits.has(key), "Repeated portrait coordinates"): return false
            portraits[key] = id
            count += 1
        if row in [0,3,list.item_count/2,list.item_count - 1]:
            await season_photo("identity-%03d"%row,named("group-register-sheet") as Control)
            if not need(list.size.y <= 840, "Member index too high"): return false
            for link in file.find_children("*","Button",true,false):
                if not need(link.size.y < 140 and link.size.x > 36, "Collapsed history link"): return false
    var search := named("group-register-search") as LineEdit
    var first := list.get_item_text(0)
    for term in [first,"__absent_member__", ""]:
        search.text = term
        search.text_changed.emit(term)
        await settle()
        if term == first and not need(list.item_count == 1 and list.get_item_text(0) == first, "Member filter lost match"): return false
        if term == "__absent_member__" and not need(list.item_count == 0 and not named("group-register-profile").find_children("*","TextureRect",true,false).size(), "Leaked stale profile"): return false
    if not need(list.item_count == members.size(), "Clearing search lost members"): return false
    if OS.get_cmdline_user_args().has("--all-register-photos"):
        if not need(count == members.size() and portraits.size() == count, "Long register includes a missing photograph"): return false
    if not need(count > 8, "Additional portraits missing from the long register"): return false
    print("REGISTER photographed=",count," distinct=",portraits.size()," members=",members.size())
    return true

func season_review() -> bool:
    var setup := named("start-setup") as FoldableContainer
    setup.folded = false
    setup.folding_changed.emit(false)
    await season_photo("formats")
    setup.folded = true
    setup.folding_changed.emit(true)
    await settle()
    var resume := named("start-continue") as Button
    if not need(resume != null and resume.visible, "Missing saved season"): return false
    resume.pressed.emit()
    await scene_changed
    var deadline := Time.get_ticks_msec() + 120000
    while current_scene.has_node("campaign-loading") and Time.get_ticks_msec() < deadline:
        await process_frame
    var status := named("campaign-status") as Label
    if not need(status != null and status.text == local("Campaign loaded.", "Кампания загружена."), "Season not loaded"): return false
    root.content_scale_factor = 1.25 if OS.get_cmdline_user_args().has("--large-ui") else 1.0
    await settle()
    body = named("campaign-scroll") as ScrollContainer
    if OS.get_cmdline_user_args().has("--visit-archive"): return await visit_archive()
    if OS.get_cmdline_user_args().has("--portrait-register"): return await check_register()
    var news_only := OS.get_cmdline_user_args().has("--news-only")
    for area in NAV:
        if news_only and area != "records": continue
        if not await press(named("nav-" + area) as Button): return false
        body.scroll_vertical = 0
        await season_photo(area)
        if area == "group":
            var register := named("group-register") as FoldableContainer
            register.folded = false
            await settle()
            for i in 3:
                if not await press(named("group-register-page-" + str(i)) as Button): return false
                await season_photo(["charter","members","inventory"][i], register)
        elif area == "relationships":
            var listing := named("relationship-network-list-mode") as CheckButton
            listing.button_pressed = true
            await season_photo("contacts", named("relationship-network") as Control)
        elif area == "culture":
            var tabs := named("workshop-tabs") as TabContainer
            for i in range(1,5):
                tabs.current_tab = i
                await settle()
                await season_photo(["","banners","group-passport","fanzines","chants"][i], tabs)
        elif area == "museum":
            for page in ["register","display"]:
                if not await press(named("museum-tab-" + page) as Button): return false
                await season_photo("museum-" + page)
        elif area == "world":
            await season_photo("atlas", named("world-atlas") as Control)
            var week := named("dated-calendar") as FoldableContainer
            week.folded = false
            week.folding_changed.emit(false)
            await settle()
            if not need(named("week-book-strip") != null, "The week is blank"): return false
            await season_photo("week", week)
        elif area == "records":
            await season_photo("archive", named("archive-desk") as Control)
            var newspaper := named("news-desk") as FoldableContainer
            newspaper.folded = false
            newspaper.folding_changed.emit(false)
            await settle()
            if not need(named("news-masthead") != null, "Missing news headings"): return false
            var dateline := named("news-date") as Label
            if not need(dateline != null and dateline.get_line_count() == 1, "Newspaper date wrapped"): return false
            print("SEASON DOCUMENTS READY")
            await season_photo("news", newspaper)
            if news_only: return not failed
    if not await press(named("campaign-career-mode") as Button): return false
    body.scroll_vertical = 0
    await season_photo("career")
    for key in ["career-duties", "career-identity", "career-cashbook", "career-passport", "career-diary-pages"]:
        var target := named(key) as Control
        if not need(target != null and target.is_visible_in_tree(), "Missing page " + key): return false
        if target is FoldableContainer and target.folded:
            target.folded = false
            target.folding_changed.emit(false)
            await settle()
        if key == "career-duties":
            var paper := named("career-duty-paper")
            if paper != null and not need(paper.get_child_count() > 0, "Empty duty details in the diary"): return false
        await season_photo(key, target)
    return need(entries.size() == 31 and not failed, "Incomplete season review")

func run() -> void:
    folder = OS.get_environment("TERRACE_CAPTURE_DIR")
    ru = OS.get_cmdline_user_args().has("--language=ru")
    var dir := "terrace-catalogue-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    if not need(DisplayServer.get_name() != "headless" and folder.is_absolute_path() and DirAccess.dir_exists_absolute(folder) and ProjectSettings.globalize_path("user://campaign-save.json").get_base_dir().get_file() == dir, "Need a native viewport and a destination for an isolated campaign"):
        quit(1)
        return
    var review := OS.get_cmdline_user_args().has("--season-review")
    if review:
        var source := OS.get_environment("TERRACE_QA_SEASON")
        var copy := ProjectSettings.globalize_path("user://campaign-save.json")
        DirAccess.make_dir_recursive_absolute(copy.get_base_dir())
        if not need(source.is_absolute_path() and not FileAccess.file_exists(copy) and DirAccess.copy_absolute(source, copy) == OK, "Could not isolate season"):
            quit(1)
            return
    root.gui_embed_subwindows = true
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
        await settle()
    title = local("Start menu", "Главное меню")
    await photograph(title)
    if not await press(named("presentation-open") as Button): quit(1); return
    var dialog := named("presentation-settings") as Window
    if not need(dialog != null and dialog.visible, "Display and sound did not open"): quit(1); return
    await photograph(local("Display and sound", "Экран и звук"))
    (dialog as ConfirmationDialog).get_cancel_button().pressed.emit()
    await settle()
    if not need(not is_instance_valid(dialog) or not dialog.visible, "Display dialog still covers the format selector"):
        quit(1)
        return
    if review:
        if not await season_review(): quit(1); return
        finish()
        return
    if OS.get_cmdline_user_args().has("--primary"):
        if not await primary(): quit(1); return
        finish()
        return
    var setup := named("start-setup") as FoldableContainer
    setup.folded = false
    await settle()
    var format := named("start-format") as OptionButton
    for i in format.item_count:
        format.select(i)
        format.item_selected.emit(i)
        await photograph(format.get_item_text(i))
    format.select(0)
    format.item_selected.emit(0)
    if not await press(named("start-new") as Button): quit(1); return
    body = named("campaign-scroll") as ScrollContainer
    if not need(body != null, "Campaign did not launch"): quit(1); return
    for key in NAV:
        section = key
        var button := named("nav-" + key) as Button
        if not await press(button): quit(1); return
        title = button.text
        await overview_pages()
        await explore(body)
        if key == "group":
            var minutes := named("read-minutes") as Button
            if not await press(minutes): quit(1); return
            body.scroll_vertical = 0
            await settle()
            await photograph(minutes.text)
            if not await press(named("minutes-to-agenda") as Button): quit(1); return
        if key == "culture":
            for page in ["programme", "ranking"]:
                var entry := named("read-" + page) as Button
                if not await press(entry): quit(1); return
                body.scroll_vertical = 0
                await settle()
                await photograph(entry.text)
                if not await press(named("workshop-back") as Button): quit(1); return
        if key == "world":
            var papers := named("world-supplement") as TabContainer
            for id in ["world-open-table", "world-open-exchange", "world-open-rules", "world-open-economy", "world-open-week", "world-open-grounds"]:
                var link := named(id) as Button
                if not link.is_visible_in_tree(): continue
                if not await press(link): quit(1); return
                await chapter(papers.get_tab_title(papers.current_tab), named("world-back-map"), papers.get_current_tab_control())
            if not await press(named("world-back-map") as Button): quit(1); return
        print("CATALOGUED ", key, " ", entries.size())
    section = "museum"
    var museum := named("nav-museum") as Button
    if not await press(museum): quit(1); return
    title = museum.text
    for target in ["display", "register", "exhibitions", "editions"]:
        var tab := named("museum-tab-" + target) as Button
        if not need(tab != null, "Missing museum page: " + target): quit(1); return
        if tab.is_visible_in_tree() and not tab.disabled:
            if not await press(tab): quit(1); return
            await photograph(tab.text)
    section = "career"
    if not await press(named("campaign-career-mode") as Button): quit(1); return
    title = local("Supporter selection", "Выбор участника")
    await overview_pages()
    var choices := named("career-candidate") as OptionButton
    for i in choices.item_count:
        if choices.get_item_text(i).begins_with("Elena Sokolova"):
            choices.select(i)
            choices.item_selected.emit(i)
            break
    await settle()
    var begin: Button
    for button in current_scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and "Elena Sokolova" in button.text:
            if button.text.begins_with("Begin as") or button.text.begins_with("Начать за"): begin = button
    if not await press(begin): quit(1); return
    title = local("Personal career", "Личная карьера")
    await overview_pages()
    await explore(body)
    if not await press(named("campaign-career-mode") as Button): quit(1); return
    section = "menu"
    title = local("Save slots", "Ячейки сохранений")
    if not await press(caption_button(local("Save", "Сохранить"))): quit(1); return
    if not await press(named("campaign-main-menu") as Button): quit(1); return
    var leave := named("leave-campaign") as ConfirmationDialog
    if not need(leave != null and leave.visible, "Missing return-to-menu decision"): quit(1); return
    await photograph(local("Return to the main menu", "Возвращение в главное меню"))
    leave.get_ok_button().pressed.emit()
    await settle()
    if not need(named("start-continue") != null, "No resume action on returning to menu"): quit(1); return
    await photograph(local("Continue a saved campaign", "Продолжение сохранённой кампании"))
    var slots := named("start-save-slot") as OptionButton
    slots.show_popup()
    await photograph(local("Save slots", "Выбор ячейки"))
    slots.get_popup().hide()
    if not await press(named("start-new") as Button): quit(1); return
    if not await press(caption_button(local("Save", "Сохранить"))): quit(1); return
    var replace := named("replace-campaign-save") as ConfirmationDialog
    if not need(replace != null and replace.visible, "Missing slot replacement decision"): quit(1); return
    await photograph(local("Replace saved campaign", "Замена сохранения"))
    replace.get_cancel_button().pressed.emit()
    if failed: quit(1); return
    finish()

func finish() -> void:
    var manifest := FileAccess.open(folder.path_join("screens.json"), FileAccess.WRITE)
    if not need(manifest != null, "Cannot write screen index"): quit(1); return
    manifest.store_string(JSON.stringify(entries, "  "))
    manifest.close()
    print("GODOT SCREEN CATALOGUE PASS · ", entries.size(), " · ", root.size)
    root.close_requested.emit()

# --season-review --visit-archive, with the isolated 50-year regional benchmark.
func visit_archive() -> bool:
    var groups := named("campaign-group") as OptionButton
    var found := false
    for i in groups.item_count:
        if groups.get_item_text(i) == "Breakwater Supporters' Union":
            groups.select(i)
            groups.item_selected.emit(i)
            found = true
            break
    await settle()
    if not need(found, "Unrecognized long-running reference campaign"): return false
    if not await press(named("nav-museum") as Button) or not await press(named("read-visits") as Button): return false
    var past := named("album-index") as ItemList
    if not need(past != null and named("album-spread").is_visible_in_tree() and past.item_count == 287, "Large album not present"): return false
    print("PASSPORT count ", past.item_count)
    await season_photo("visits")
    var roster := named("album-roster") as Button
    var names := named("album-attendees") as Label
    if not need(roster != null and not roster.button_pressed, "Expected long roster switch"): return false
    var preview := names.text
    roster.button_pressed = true
    await settle()
    if not need(names.text.length() > preview.length(), "Failed to show all 50 supporters"): return false
    await season_photo("all-attendees")
    roster.button_pressed = false
    await settle()
    if not need(names.text == preview, "Roster did not collapse"): return false
    var filter := named("album-away") as CheckButton
    if not need(filter != null and filter.visible, "No away filter"): return false
    var initial := past.item_count
    filter.button_pressed = true
    await settle()
    if not need(past.item_count < initial and past.item_count > 0, "Invalid away filter"): return false
    print("AWAY count ", past.item_count)
    await season_photo("away-only")
    filter.button_pressed = false
    await settle()
    if not need(past.item_count == initial, "Initial album size changed"): return false
    var finder := named("album-find") as Button
    finder.grab_focus()
    for down in [true, false]:
        var toggle_find := InputEventKey.new()
        toggle_find.keycode = KEY_SPACE
        toggle_find.pressed = down
        root.push_input(toggle_find)
        await process_frame
    await settle()
    if not need(named("album-filters").is_visible_in_tree(),"Archive controls did not open"): return false
    var started := Time.get_ticks_usec()
    for field in ["year", "season", "competition", "venue", "event"]:
        var box := named("album-"+field) as OptionButton
        if not need(box != null and box.item_count >= 2, "Missing " + field): return false
        var item := 2 if field == "event" else box.item_count-1
        box.select(item)
        box.item_selected.emit(item)
        await settle()
        if not need(past.item_count > 0 and past.item_count <= initial and
                (field == "competition" or past.item_count < initial), "Unfiltered visit index: "+field): return false
        print("VISIT FILTER ",field," ",past.item_count)
        if field in ["year","venue","event"]: await season_photo("index-"+field)
        box.select(0)
        box.item_selected.emit(0)
    var query := named("album-query") as LineEdit
    query.text = "nothingshouldmatchthis"
    query.text_changed.emit(query.text)
    await settle()
    if not need(past.item_count == 0 and named("album-open-match")==null, "Stale selection on empty search"): return false
    await season_photo("empty-search")
    if not await press(named("album-reset") as Button): return false
    finder.grab_focus()
    for down in [true, false]:
        var toggle_find := InputEventKey.new()
        toggle_find.keycode = KEY_SPACE
        toggle_find.pressed = down
        root.push_input(toggle_find)
        await process_frame
    await settle()
    if not need(past.item_count == initial,"Reset did not restore tickets"): return false
    print("VISIT SEARCH with screenshots ms=", (Time.get_ticks_usec()-started)/1000.0)
    var sticker := named("visit-sticker-*") as Button
    if not need(sticker != null, "Missing first-visit sticker"): return false
    var id := str(sticker.name).trim_prefix("visit-sticker-")
    if not await press(sticker): return false
    await season_photo("sticker")
    if not need(str(named("album-open-match").get_meta("fixture_id")) == id, "Sticker opened the wrong fixture"): return false
    for recent in [true, false]:
        past = named("album-index") as ItemList
        past.grab_focus()
        for down in [true, false]:
            var event := InputEventKey.new()
            event.keycode = KEY_HOME if recent else KEY_END
            event.pressed = down
            root.push_input(event)
        await settle()
        var expected: int = 0 if recent else initial-1
        if not need(past.is_selected(expected), "Wrong chronological extreme"): return false
        if not await press(named("album-open-match") as Button): return false
        var members := named("ticket-roster") as Button
        if not need((members != null) == recent, "Current membership bled into old ticket"): return false
        await season_photo("ticket-new" if recent else "ticket-old")
        if recent:
            if not need("50" in members.text, "Wrong header on long roster"): return false
            members.button_pressed = true
            await settle()
            await season_photo("expanded-ticket")
            members.button_pressed = false
        var programme := named("match-programme") as Button
        programme.grab_focus()
        for down in [true, false]:
            var event := InputEventKey.new()
            event.keycode = KEY_SPACE
            event.pressed = down
            root.push_input(event)
            await process_frame
        await settle()
        await season_photo("report-new" if recent else "report-old")
        var toggle := named("programme-roster") as Button
        if not need((toggle != null) == recent, "Wrong attendance in match report"): return false
        if recent:
            toggle.button_pressed = true
            await settle()
            await season_photo("expanded-report")
            toggle.button_pressed = false
        if not await press(named("programme-visit") as Button): return false
        if not need((named("album-index") as ItemList).is_selected(expected), "Round trip lost ticket"): return false
    print("HISTORY PASSPORT TEST PASS")
    return not failed
