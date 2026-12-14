extends SceneTree

var ru := false
var failed := false
var folder: String

func _initialize() -> void:
    run.call_deferred()

func expect(ok: bool, message: String) -> bool:
    if not ok:
        push_error(message)
        failed = true
    return ok

func local(en: String, translated: String) -> String:
    return translated if ru else en

func named(id: String) -> Control:
    return current_scene.find_child(id, true, false) as Control if current_scene else null

func key(code: Key) -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        root.push_input(event)
        await process_frame

func press(id: String) -> bool:
    var button := named(id) as Button
    if not expect(button != null and button.is_visible_in_tree() and not button.disabled, "Missing document action: " + id):
        return false
    button.grab_focus()
    await key(KEY_SPACE)
    await process_frame
    return true

func shot(name: String, anchor: Control) -> void:
    if not expect(anchor != null and anchor.is_visible_in_tree(), "Missing capture target " + name):
        return
    var scroller := named("campaign-scroll") as ScrollContainer
    scroller.scroll_vertical += roundi(anchor.global_position.y - scroller.global_position.y)
    await process_frame
    await process_frame
    if folder.is_empty() or DisplayServer.get_name() == "headless":
        return
    var curl := named("paper-curl")
    for frame in 120:
        if not curl or not curl.visible: break
        await process_frame
    if not expect(not curl or not curl.visible, "Sheet turn did not end"):
        return
    if OS.get_cmdline_user_args().has("--qa-draw"):
        RenderingServer.force_draw(false)
    else:
        await RenderingServer.frame_post_draw
    expect(root.get_texture().get_image().save_png(folder.path_join(name + ".png")) == OK, "Could not capture " + name)

func press_caption(en: String, translated: String) -> bool:
    for button in current_scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and not button.disabled and button.text == local(en, translated):
            button.grab_focus()
            await key(KEY_SPACE)
            return true
    return expect(false, "Missing document command: " + en)

func receipt(kind: String, state: String) -> bool:
    var list := named("cashbook-movements") as ItemList
    var page := named("cashbook-receipt")
    for pos in list.item_count:
        list.select(pos)
        list.item_selected.emit(pos)
        if str(page.get_meta("receipt_kind", "")) != kind:
            continue
        var transaction := str(page.get_meta("transaction_id"))
        var link := named("ledger-open-record")
        var event := str(link.get_meta("history_id"))
        await shot(state, list.get_parent().get_parent().get_parent() as Control)
        if not expect(not event.is_empty(), "Missing filing ID") or not await press("ledger-open-record"):
            return false
        if not expect(str(named("archive-open-document").get_meta("history_id")) == event, "Wrong archived payment"):
            return false
        await shot(state + "-on-file", named("archive-desk"))
        if kind == "premises":
            if not await press("archive-restore-index"): return false
            var restored := named("archive-search") as LineEdit
            if not expect(restored.text == local("Campaign started", "Начало кампании") and (named("archive-records") as ItemList).has_focus(), "Archive did not restore the filtered index"): return false
            if not await press("ledger-open-record"): return false
        if not await press("archive-return-to-source"):
            return false
        return expect(list.has_focus() and str(page.get_meta("transaction_id")) == transaction, "Did not return to selected payment")
    return expect(false, "Missing receipt kind: " + kind)

func print_issue(title: String, copy: String, proof: String) -> bool:
    var tabs := named("workshop-tabs") as TabContainer
    tabs.current_tab = 3
    await process_frame
    var title_field := named("fanzine-title") as LineEdit
    var text_field := named("fanzine-text") as TextEdit
    if not title_field.is_visible_in_tree():
        if not await press("fanzine-write"): return false
    title_field.text = title
    title_field.text_changed.emit(title)
    text_field.text = copy
    text_field.text_changed.emit()
    (named("fanzine-byline") as OptionButton).select(1)
    (named("fanzine-byline") as OptionButton).item_selected.emit(1)
    await shot(proof, named("fanzine-proof"))
    if not await press("fanzine-print"): return false
    await shot(proof + "-printed", named("fanzine-reader"))
    var left := named("fanzine-issue-detail") as Label
    var right := named("fanzine-edition-right-column") as Label
    if not expect(right != null and right.is_visible_in_tree() == (copy.length() >= 220), "Wrong column count for a signed issue"): return false
    if right.is_visible_in_tree() and not expect(absf(left.global_position.y - right.global_position.y) < 3, "The two edition columns start on different lines"): return false
    var layout := named("fanzine-edition-reading-copy")
    if not expect(layout != null and layout.is_visible_in_tree() == right.is_visible_in_tree(), "Unexpected reader option"): return false
    if right.is_visible_in_tree():
        var columns := [left.text, right.text]
        if not await press("fanzine-edition-reading-copy"): return false
        if not expect(not right.is_visible_in_tree() and left.text == copy, "Reader lost the original text"): return false
        await shot(proof + "-reader", named("fanzine-reader"))
        if not await press("fanzine-edition-reading-copy"): return false
        if not expect(right.is_visible_in_tree() and [left.text, right.text] == columns, "Column break changed"): return false
    if OS.get_cmdline_user_args().has("--covers"):
        var prior := [left.text, right.text]
        if not await press("fanzine-edition-cover"): return false
        var jacket := named("fanzine-edition-jacket")
        if not expect(jacket.is_visible_in_tree() and not left.is_visible_in_tree(), "Missing sleeve"): return false
        await shot(proof + "-cover", named("fanzine-reader"))
        if not await press("fanzine-edition-cover"): return false
        if not expect(left.is_visible_in_tree() and [left.text,right.text] == prior, "Cover replaced article"): return false
    var receipt_link := named("fanzine-receipt")
    var archive_link := named("fanzine-edition-archive")
    if not expect(receipt_link.size.x > 100 and archive_link.size.x > 100 and archive_link.size.y < 115, "Edition provenance links collapsed to an unreadable strip"): return false
    return true

func exhibits(mature := false) -> void:
    if not await press("nav-museum") or not await press("museum-first-banner"): return
    var title := named("banner-name-input") as LineEdit
    var banner_name := local("Cloth from the footbridge", "Полотнище с перехода")
    title.text = banner_name
    title.text_changed.emit(banner_name)
    var lettering := named("banner-lettering-input") as LineEdit
    lettering.text = local("FOOTBRIDGE END", "СЕКТОР У МОСТА")
    lettering.text_changed.emit(lettering.text)
    if OS.get_cmdline_user_args().has("--inner"):
        await shot("14-cut", named("banner-fabric"))
    if not await press("banner-make") or not await press("nav-museum"): return
    var item := str(named("museum-record").get_meta("object_id"))
    await shot("08-first-object", named("museum-title"))
    if not await press("museum-creation-record"): return
    await shot("09-object-source", named("archive-desk"))
    if not await press("archive-return-to-source"): return
    expect(str(named("museum-record").get_meta("object_id")) == item and (named("museum-title") as Label).text == banner_name, "Returning changed the museum object")

    if OS.get_cmdline_user_args().has("--inner"):
        if not await press("museum-tab-exhibitions") or not await press("museum-exhibition-pick"): return
        await shot("15-hanging-plan", named("museum-exhibition"))
        if not await press("museum-exhibition-open"): return
        await shot("16-open", named("museum-exhibition"))
        var labels := named("exhibition-accessions")
        var links := labels.find_children("exhibition-open-*", "Button", true, false)
        if not expect(links.size() == 1, "Exhibition should have one linked label"): return
        if not await press(links[0].name): return
        if not expect(str(named("museum-record").get_meta("object_id")) == item, "Wrong exhibition object"): return
        if not await press("museum-exhibition-close"): return
        await shot("17-filed", named("museum-exhibition"))
    if not mature: return
    if not await press("nav-culture") or not await press("banner-open-booking"): return
    if not await press("matchday-book-on-ticket-home-banner") or not await press("nav-culture"): return
    if not await press_caption("Book banner for fixture", "Назначить баннер на матч") or not await press_caption("To next fixture", "К матчу"): return
    if not await press("nav-culture") or not await press("banner-restore") or not await press("nav-museum"): return
    var trail := named("museum-custody-record")
    if not expect(str(named("museum-record").get_meta("object_id")) == item and trail != null and named("museum-latest-restoration") != null, "Mature accession lost its repair or history"): return
    await shot("10-object-after-restoration", named("museum-title"))
    await shot("11-chain-of-custody", trail)
    var links := trail.find_children("*", "Button", true, false)
    if not expect(links.size() >= 3, "The object's history did not link its successive records"): return
    var link := links.back() as Button
    var filed := str(link.get_meta("history_id"))
    link.grab_focus()
    await key(KEY_SPACE)
    await process_frame
    if not expect(str(named("archive-open-document").get_meta("history_id")) == filed, "Wrong event at the end of the chain"): return
    await shot("12-latest-custody-record", named("archive-desk"))
    if not await press("archive-return-to-source"): return
    expect(str(named("museum-record").get_meta("object_id")) == item, "Mature object selection changed")
    if OS.get_cmdline_user_args().has("--shelf"):
        var shelf := named("museum-shelf")
        if not expect(shelf != null and shelf.get_child_count() > 0, "Empty shelf after accession"): return
        if not await press(str(shelf.get_child(0).name)): return
        if not expect(str(named("museum-record").get_meta("object_id")) == item, "Shelf selected another accession"): return

func page_tour() -> void:
    var number := 0
    for route in [
        ["group", "council", ["constitution", "leadership", "admissions", "branches"]],
        ["relationships", "evidence", ["iceberg", "dossier", "chronicle", "internal"]],
        ["culture", "workshop", ["bench", "programme", "ranking"]],
        ["records", "accounts", ["receipts", "audit", "archive", "newspaper"]]
    ]:
        if not await press("nav-" + route[0]): return
        var back := named(route[1] + "-back")
        for file in route[2]:
            if not await press("read-" + file): return
            if not expect(back.is_visible_in_tree() and named(route[1] + "-page").is_visible_in_tree(), "Missing page " + file): return
            if file == "bench":
                var tabs := named("workshop-tabs") as TabContainer
                for tab in 5:
                    tabs.current_tab = tab
                    await process_frame
                    number += 1
                    if tab == 2 and not expect(named("workshop-upcoming").is_visible_in_tree() and named("workshop-upcoming").get_child_count() > 0, "Empty passport lost upcoming fixtures"): return
                    await shot("%02d-bench-%d" % [number,tab],back)
            else:
                number += 1
                await shot("%02d-%s" % [number,file],back)
        if not await press(route[1] + "-back"): return
        if not expect(not back.is_visible_in_tree() and named(route[1] + "-summary").is_visible_in_tree(), "Return failed " + route[1]): return
    if not await press("nav-museum") or not await press("museum-first-banner"): return
    var title := named("banner-name-input") as LineEdit
    title.text = local("The railway end", "У железной дороги")
    title.text_changed.emit(title.text)
    var slogan := named("banner-lettering-input") as LineEdit
    slogan.text = local("DEPOT", "ДЕПО")
    slogan.text_changed.emit(slogan.text)
    if not await press("banner-make") or not await press("nav-museum"): return
    for tab in ["display","register","exhibitions"]:
        if not await press("museum-tab-" + tab): return
        if tab == "exhibitions":
            if not await press("museum-exhibition-pick") or not await press("museum-exhibition-open"): return
        number += 1
        await shot("%02d-%s" % [number,tab],named("collection-back"))
    if not await press("collection-back"): return
    if not await press("nav-world"): return
    for tab in ["week","grounds"]:
        if not await press("world-open-" + tab): return
        number += 1
        await shot("%02d-%s" % [number,tab],named("world-back-map"))
    if not await press("world-back-map"): return
    if not await press("campaign-career-mode"): return
    var candidates := named("career-candidate") as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with("Elena Sokolova"):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    await process_frame
    if not await press_caption("Begin as Elena Sokolova", "Начать за: Elena Sokolova"): return
    var balance := named("career-day-balance") as Label
    if not expect(balance != null and balance.is_visible_in_tree() and not balance.text.is_empty(),"Missing personal free time"): return
    await shot("24-diary", named("journal-summary"))
    if not await press("career-plan-day") or not await press("read-duties"): return
    var requirements := named("career-duty-progress") as Label
    if not expect(requirements != null and requirements.is_visible_in_tree() and requirements.text.count("/") >= 2,"Missing study and travel thresholds"): return
    if not await press("career-duty-next-step"): return
    if not expect(named("act-Study").is_visible_in_tree() and root.gui_get_focus_owner()==named("act-Study"),"Study route lost the requested activity"): return
    if not await press("read-duties") or not await press("career-duty-away-fixtures"): return
    if not expect(named("journal-page").find_children("passport-plan-*","Button",true,false).size()>0,"Travel requirement lost passport"): return
    for file in ["day","duties","personal-money","travel-book","membership","personal-log"]:
        if not await press("read-" + file): return
        number += 1
        await shot("%02d-%s" % [number,file],named("journal-back"))
    if not await press("journal-back"): return
    if not await press("read-travel-book"): return
    var plans := named("journal-page").find_children("passport-plan-*", "Button", true, false)
    if not expect(plans.size() > 0, "Passport has no next trip"): return
    if not await press(plans[0].name): return
    if not expect(named("career-fixture-page").is_visible_in_tree() and named("journal-back").is_visible_in_tree(), "Passport lost schedule"): return
    if not await press("read-duties"): return
    var kind := named("career-duty-kind") as OptionButton
    kind.select(1)
    kind.item_selected.emit(1)
    var issue := named("career-duty-title") as LineEdit
    var copy := named("career-duty-copy") as TextEdit
    issue.text = local("From the terrace", "С трибуны")
    issue.text_changed.emit(issue.text)
    copy.text = local("An entry from the first day.", "Первая запись с трибуны.")
    copy.text_changed.emit()
    if not await press("read-day") or not await press("read-duties"): return
    if not expect(is_instance_valid(issue) and issue.is_visible_in_tree() and issue.text == local("From the terrace", "С трибуны"), "Changing pages lost the draft"): return
    if not await press("career-duty-print"): return
    if not expect(named("journal-back").is_visible_in_tree() and named("career-duty-paper").is_visible_in_tree(), "Lost duties after printing"): return
    await shot("31-duty-printed",named("journal-back"))
    if not await press("campaign-career-mode"): return
    if not await press("nav-culture") or not await press("read-bench"): return
    if not await print_issue(local("Summer trains", "Летние электрички"), local("A page for the away train.", "На выезд по железной дороге."), "32-proof"): return
    if not await press("nav-museum") or not await press("museum-tab-editions"): return
    await shot("33-editions",named("collection-back"))
    if not await press("nav-records") or not await press("read-receipts"): return
    if not expect(named("cashbook-receipt").is_visible_in_tree(), "Missing paid receipt"): return
    await shot("34-paid",named("accounts-back"))
    if not await press("read-archive"): return
    var search := named("archive-search") as LineEdit
    search.text = "2099-12-30"
    search.text_changed.emit(search.text)
    if not await press("read-audit") or not await press("read-archive"): return
    if not expect(search.text == "2099-12-30", "Lost query while switching books"): return
    if not await press("archive-clear-filters"): return
    await shot("35-index",named("accounts-back"))
    await key(KEY_ESCAPE)
    if not expect(named("accounts-summary").is_visible_in_tree(), "Escape failed to return from archive"): return
    if not await press("nav-group") or not await press("assembly-raise-club-funded-materials"): return
    if not await press("assembly-review-action") or not await press("read-leadership"): return
    if not expect(named("assembly-policy-commitment").is_visible_in_tree(), "Missing leadership terms"): return
    await shot("36-vote",named("council-back"))

func inner_pages() -> void:
    if not await press("nav-group"): return
    var admin := named("assembly-administration") as FoldableContainer
    admin.folded = false
    await process_frame
    var members := named("assembly-franchise") as FoldableContainer
    members.folded = false
    await shot("01-voters", members)
    await shot("02-prospects", named("admissions-file"))
    await shot("03-branches", named("branch-office"))
    if not await press("nav-world"): return
    var world := named("world-supplement") as TabContainer
    var back := named("world-back-map")
    var links := ["world-open-table", "world-open-exchange", "world-open-rules", "world-open-economy"]
    for i in 4:
        if not await press(links[i]): return
        if not expect(world.is_visible_in_tree() and world.current_tab == i and not named("world-atlas").is_visible_in_tree(), "World paper did not replace atlas"): return
        await shot(["04-standings","05-exchange","06-club","07-economy"][i], back)
    if not await press("world-back-map"): return
    if not expect(named("world-atlas").is_visible_in_tree() and not world.is_visible_in_tree(), "Map return failed"): return
    var scroll := named("campaign-scroll") as ScrollContainer
    var origin := named("calendar-open-exchange")
    origin.grab_focus()
    # On a tall viewport the calendar link can already be visible at offset zero.
    # Deliberately leave the top before testing a return to a scrolled page.
    scroll.scroll_vertical = 96
    await process_frame
    scroll.ensure_control_visible(origin)
    await process_frame
    var from := scroll.scroll_vertical
    if not await press("calendar-open-exchange"): return
    await key(KEY_ESCAPE)
    for frame in 3: await process_frame
    if not expect(origin.has_focus() and from > 0 and abs(scroll.scroll_vertical - from) <= 2,
        "Back from exchange lost calendar focus or scroll position %d to %d" % [from, scroll.scroll_vertical]): return
    if not await press("nav-culture"): return
    var tabs := named("workshop-tabs") as TabContainer
    tabs.current_tab = 4
    await process_frame
    var motif := named("chant-motif") as OptionButton
    var score := named("chant-score")
    var initial := score.accessibility_name
    motif.select(1)
    motif.item_selected.emit(1)
    if not expect(score.accessibility_name != initial, "Motif did not change the rehearsal score"): return
    await shot("10-echo", tabs)
    if not await press("read-programme"): return
    await shot("11-programme", named("community-planner"))
    if not await press("workshop-back"): return
    tabs.current_tab = 3
    await process_frame
    var terms := named("fanzine-terms") as FoldableContainer
    terms.folded = false
    await process_frame
    if not await press("press-run-100"): return
    if not expect((named("fanzine-copies") as OptionButton).get_selected_id() == 100, "Tariff failed to change quantity"): return
    await shot("12-tariff", named("fanzine-print-order"))
    if not await press("nav-records"): return
    var search := named("archive-search") as LineEdit
    search.text = "2099-12-30"
    search.text_changed.emit(search.text)
    if not await press("archive-clear-filters"): return
    if not expect(search.text.is_empty() and search.has_focus() and (named("archive-records") as ItemList).item_count > 0, "Archive index did not recover"): return
    await shot("13-budget", named("budget-desk"))
    await exhibits()
    if failed: return
    if not await press("nav-group") or not await press("assembly-raise-club-funded-materials"): return
    if not await press("assembly-review-action"): return
    await shot("18-council", named("leadership-file"))
    await shot("19-ballot", named("assembly-policy-commitment"))
    if not await press("nav-world"): return
    for i in [2,3]:
        if not await press(links[i]): return
        var control := "ownership-follow" if i == 2 else "depot-follow"
        var choice := named(control) as Button
        if not expect(choice != null and not choice.disabled, "Missing notice " + control): return
        if not await press(control): return
        if not expect(named(control) == null, "Notice was not opened"): return
        await shot("20-ownership" if i == 2 else "21-depot", back)
    if not expect(named("depot-away-action").get_meta("fixture_id") == named("season-away-action").get_meta("fixture_id"), "Depot and map disagree on away game"): return
    if not await press("world-open-rules"): return
    var home := (named("club-home-plan") as Button).text.trim_suffix("  →")
    if not await press("club-home-plan"): return
    if not expect((named("matchday-ticket-title") as Label).text == home, "Club notice opened a different game"): return

func working_day() -> void:
    if not await press("nav-records"): return
    await shot("01-cash-at-opening", named("cashbook-opening"))
    if not await press("nav-overview") or not await press("hq-rent-room") or not await press("nav-records"): return
    await shot("02-rent-due", named("cashbook-opening"))
    if OS.get_cmdline_user_args().has("--daily"):
        var opened := named("cashbook-receipt")
        var previous := str(opened.get_meta("transaction_id", ""))
        if not await press("cash-day-2026-07-01"): return
        var breakdown := named("cashbook-breakdown")
        if not expect(breakdown.is_visible_in_tree() and breakdown.get_child_count() == 2, "Expected rent and deposit"): return
        var choice := breakdown.get_child(0) as Button
        if str(choice.get_meta("transaction_id")) == previous:
            choice = breakdown.get_child(1) as Button
        var posting := str(choice.get_meta("transaction_id"))
        choice.grab_focus()
        await key(KEY_SPACE)
        await process_frame
        if not expect(named("cashbook-movements").has_focus() and previous != posting and str(opened.get_meta("transaction_id")) == posting, "Wrong daily receipt"): return
        await shot("02-daily", opened)
    var search := named("archive-search") as LineEdit
    search.text = local("Campaign started", "Начало кампании")
    search.text_changed.emit(search.text)
    if not await receipt("premises", "03-room-receipt") or not await press("nav-culture"): return
    var body := local("We kept the first train ticket. Meet us under the bridge.", "Мы сохранили билет на первую электричку. Встретимся под мостом.")
    if not await print_issue(local("Before the turnstiles", "До турникетов"), body, "04-short-proof"): return
    if not await press("nav-records") or not await receipt("print", "05-print-receipt"): return
    var advance: Button
    for candidate in current_scene.find_children("*", "Button", true, false):
        if candidate.text == local("+7 days", "+7 дней") and candidate.is_visible_in_tree():
            advance = candidate
    if not expect(advance != null, "Missing weekly advance"): return
    advance.grab_focus()
    await key(KEY_SPACE)
    if not await press("nav-culture"): return
    var long_copy := local("The railway bridge was our meeting place long before the group rented a room. Everyone remembered a different journey: the Thursday train, the lost gloves, the letter posted from the last station. ", "У железнодорожного моста мы встречались задолго до того, как у группы появилась своя комната. Каждый запомнил что-то своё: четверговую электричку, забытые перчатки, письмо, отправленное с конечной станции. ")
    var paragraphs := "\n\n".join([long_copy + body, long_copy + body, long_copy + body])
    if not await print_issue(local("From the last station", "С конечной станции"), paragraphs, "06-long-proof"): return
    if not await press("fanzine-edition-archive"): return
    await shot("07-edition-file", named("museum-edition-sheet"))
    if OS.get_cmdline_user_args().has("--covers"):
        if not await press("museum-edition-cover"): return
        await shot("07-museum-cover", named("museum-edition-sheet"))
        if not await press("museum-edition-cover"): return
    await exhibits()
    if OS.get_cmdline_user_args().has("--room-proof"):
        var accession := str(named("museum-record").get_meta("object_id"))
        if not await press("nav-overview"): return
        var fabric := named("hq-current-banner")
        var exposure := named("hq-exposure") as ColorRect
        var light := named("hq-light-study") as OptionButton
        if not expect(fabric != null and str(fabric.get_meta("banner_id")).replace("-", "") == accession, "Wrong banner on the wall"): return
        if not expect(light != null and exposure != null and named("hq-clippings") != null, "Missing room details"): return
        for index in [0, 2, 1]:
            light.select(index)
            light.item_selected.emit(index)
            await process_frame
            if not expect(int(exposure.get_meta("light")) == index and (exposure.color.a == 0) == (index == 1), "Room lighting state"): return
            await shot("12-room-" + str(index), named("hq-stage-premises"))
            if not expect(fabric.size.x > 0 and fabric.size.y > 0, "Empty wall banner"): return
            for point in fabric.get_parent().get_children():
                if point is Button and point.is_visible_in_tree():
                    if not expect(not fabric.get_global_rect().intersects(point.get_global_rect()), "Label over banner: " + str(point.name)): return
        if not await press("hq-open-cloth"): return
        if not expect(str(named("museum-record").get_meta("object_id")) == accession, "Fabric opened another accession"): return
        if not await press("nav-overview") or not await press("hq-open-pin"): return
        if not expect(named("fanzine-reader").is_visible_in_tree(), "Pinned issue did not open"): return
    if not await press("nav-records") or not await press("budget-review-books"): return
    var report := named("budget-oversight-report") as Label
    if not expect(report.text.contains(local("Report by category (ledger):", "Проводки по статьям")) and report.text.contains(local("Review:", "Ревизия.")), "Missing localized budget and review entries"): return
    if ru and not expect(not report.text.contains("Report by category") and not report.text.contains("No member keeps accounts"), "Russian report retained English operating labels"): return
    await shot("13-budget-oversight", report)
    var review := str(named("budget-review-file").get_meta("history_id"))
    if not await press("budget-review-file"): return
    expect(not review.is_empty() and str(named("archive-open-document").get_meta("history_id")) == review, "Budget did not open its own dated review")

func long_walk() -> void:
    if not await press("nav-records") or not await press("cashbook-archive-index"): return
    var records := named("archive-records") as ItemList
    var search := named("archive-search") as LineEdit
    var file := named("archive-open-document")
    if not expect(records.item_count == 80, "Long file did not fill its first page"): return
    print("Archive at 2076 opening from 2026: ", records.get_item_text(0))
    if not expect(records.get_item_text(0).begins_with("2076-"), "Prepared campaign did not reach 2076"): return
    await shot("01-latest-index", named("archive-desk"))
    if not await press("archive-next-page"): return
    await shot("02-following-page", named("archive-desk"))
    records.grab_focus()
    await key(KEY_DOWN)
    await key(KEY_ENTER)
    var selected := str(file.get_meta("history_id"))
    await shot("03-read-selected-entry", named("archive-desk"))
    if not await press("nav-overview") or not await press("nav-records") or not await press("cashbook-archive-index"): return
    if not expect(records.has_focus() and str(file.get_meta("history_id")) == selected, "Original index selection lost on return"): return
    await shot("04-returned-to-entry", named("archive-desk"))
    search.grab_focus()
    search.text = "2026-07-01"
    search.text_changed.emit(search.text)
    await key(KEY_ENTER)
    await key(KEY_ENTER)
    if not expect(file.has_focus() and (named("archive-selected-date") as Label).text == search.text, "Date search opened another record"): return
    await shot("05-opening-day-record", named("archive-desk"))
    await key(KEY_ESCAPE)
    if not expect(records.has_focus(), "Escape did not return to original index"): return
    await shot("06-back-to-dated-index", named("archive-desk"))

func press_and_paper() -> void:
    (named("start-new") as Button).pressed.emit()
    await scene_changed
    await process_frame
    if not await press("nav-records") or not await press("read-newspaper"): return
    var edge := named("paper-curl")
    if not expect(edge and edge.visible and edge.size.x > 0 and edge.size.y > 0
            and edge.mouse_filter == Control.MOUSE_FILTER_IGNORE and edge.focus_mode == Control.FOCUS_NONE,
            "The moving page is absent or blocks input"): return
    if not folder.is_empty() and DisplayServer.get_name() != "headless":
        RenderingServer.force_draw(false)
        if not expect(root.get_texture().get_image().save_png(folder.path_join("01-turn.png")) == OK, "Could not capture page edge"): return
    if not await press("read-archive"): return
    await process_frame
    await process_frame
    await key(KEY_ESCAPE)
    await process_frame
    if not expect(not edge.visible and not named("accounts-page").visible, "Abandoned page still covers records, edge=%s page=%s focus=%s" % [edge.visible, named("accounts-page").visible, root.gui_get_focus_owner()]): return
    if not await press("nav-culture"): return
    (named("workshop-tabs") as TabContainer).current_tab = 3
    await process_frame
    var printer := root.find_child("PresentationCuePrint", true, false) as AudioStreamPlayer
    if not expect(printer and printer.stream.get_length() > .32 and not printer.playing,
            "Missing printing cue or premature payment sound"): return
    var select := named("fanzine-copies") as OptionButton
    var estimate := named("press-estimate") as Label
    for run in [20, 50, 100]:
        select.select(select.get_item_index(run))
        select.item_selected.emit(select.selected)
        var row := named("press-balance-" + str(run)) as Label
        var unit := "%.2f" % ((run + 10.0) / run)
        if ru: unit = unit.replace(".", ",")
        if not expect(estimate.text.contains(row.text) and row.text.contains(str(990 - run))
                and row.text.contains(unit) and (named("fanzine-print") as Button).disabled,
                "Invalid quote for %d copies before entering the article: %s" % [run, estimate.text]): return
    var heading := named("fanzine-title") as LineEdit
    var article := named("fanzine-text") as TextEdit
    heading.text = local("Behind the goal", "За воротами")
    heading.text_changed.emit(heading.text)
    article.text = local("Our first away day.", "Первый выезд группы.")
    article.text_changed.emit()
    await shot("02-order", named("fanzine-print-order"))
    if not await press("fanzine-print"): return
    if not expect(printer.playing and (named("fanzine-edition-cover") as Button).has_focus(),
            "Print success did not play or return focus to the issue"): return
    await shot("03-copy", named("fanzine-reader"))
    if not await press("fanzine-write"): return
    if not expect(estimate.text.contains("890"), "Printing did not debit the selected run exactly once"): return
    if not await press("campaign-tools") or not await press("presentation-open"): return
    var dialog := current_scene.find_child("presentation-settings", true, false) as ConfirmationDialog
    if not expect(dialog != null, "Display settings unavailable"): return
    (dialog.find_child("presentation-reduced-motion", true, false) as CheckButton).button_pressed = true
    dialog.get_ok_button().pressed.emit()
    await process_frame
    await process_frame
    if not await press("nav-records") or not await press("read-newspaper"): return
    if not expect(not edge.visible and named("accounts-page").visible, "Reduced motion still animated the newspaper"): return
    await shot("04-static", named("accounts-page"))
    print("GODOT PRESS AND PAPER PASS")

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    folder = OS.get_environment("TERRACE_CAPTURE_DIR")
    var dir := "terrace-documents-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    var path := ProjectSettings.globalize_path("user://campaign-save.json")
    if not expect(path.get_base_dir().get_file() == dir and not FileAccess.file_exists(path), "Unsafe document QA slot"):
        quit(1)
        return
    var long := OS.get_cmdline_user_args().has("--long")
    if long:
        var source := OS.get_environment("TERRACE_QA_DENSE_SLOT")
        DirAccess.make_dir_recursive_absolute(path.get_base_dir())
        if not expect(source.is_absolute_path() and DirAccess.copy_absolute(source, path) == OK, "Copy a prepared archive slot first"):
            quit(1)
            return
    var effects := OS.get_cmdline_user_args().has("--press-and-paper")
    change_scene_to_file("res://StartScene.tscn" if long or effects else "res://MainScene.tscn")
    await scene_changed
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
        await process_frame
    if effects:
        await press_and_paper()
    elif long:
        await press("start-continue")
        var deadline := Time.get_ticks_msec() + 60000
        while Time.get_ticks_msec() < deadline:
            var status := named("campaign-status") as Label
            if status and status.text in ["Campaign loaded.", "Кампания загружена."]: break
            await process_frame
        await long_walk()
    elif OS.get_cmdline_user_args().has("--pages"):
        await page_tour()
    elif OS.get_cmdline_user_args().has("--inner"):
        await inner_pages()
    elif OS.get_cmdline_user_args().has("--objects"):
        await exhibits(true)
    else:
        await working_day()
    if OS.get_cmdline_user_args().has("--large-ui"):
        expect(is_equal_approx(root.content_scale_factor, 1.25), "UI scale changed during the route")
    if not failed and (effects or long):
        # The menu installed the audio host. Close through its normal shutdown path.
        print("GODOT DOCUMENT READING PASS ", local("EN","RU"), " long=", long)
        root.close_requested.emit()
        return
    if current_scene != null:
        current_scene.queue_free()
        await process_frame
        await process_frame
    if not failed: print("GODOT DOCUMENT READING PASS ", local("EN","RU"), " long=", long)
    quit(1 if failed else 0)
