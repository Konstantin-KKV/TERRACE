extends SceneTree
# One supporter performs real scoped member actions without ever entering organization mode.
var scene: Node
var russian: bool
var path: String

func _initialize() -> void:
    run.call_deferred()

func fail(reason: String) -> void:
    push_error(reason)
    quit(1)

func choose(english: String, translated: String) -> String:
    return translated if russian else english

func press(value: String, by_name := false) -> bool:
    for b in scene.find_children("*", "Button", true, false):
        var label := str(b.name) if by_name else str(b.text)
        if b.is_visible_in_tree() and not b.disabled and label == value:
            b.pressed.emit()
            await process_frame
            await process_frame
            return true
    fail("Unreachable personal command: " + value)
    return false

func select_kind(index: int) -> void:
    var node := scene.find_child("career-duty-kind", true, false) as OptionButton
    node.select(index)
    node.item_selected.emit(index)

func capture(label: String, anchor: Control) -> bool:
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if destination.is_empty() or DisplayServer.get_name() == "headless": return true
    if anchor == null or not anchor.is_visible_in_tree(): fail("Missing screenshot action " + label); return false
    await process_frame
    await process_frame
    var parent := anchor.get_parent()
    while parent != null and not parent is ScrollContainer:
        parent = parent.get_parent()
    if parent is ScrollContainer:
        var fold := scene.find_child("career-duties", true, false) as Control
        if fold != null and fold.is_visible_in_tree() and fold.is_ancestor_of(anchor):
            parent.scroll_vertical += roundi(fold.get_global_rect().position.y - parent.get_global_rect().position.y - 95)
        await process_frame
        parent.ensure_control_visible(anchor)
    await process_frame
    await process_frame
    if OS.get_cmdline_user_args().has("--qa-draw"):
        RenderingServer.force_draw(false)
    else:
        await RenderingServer.frame_post_draw
    if not root.get_visible_rect().has_point(anchor.get_global_rect().get_center()):
        fail("Career action remained outside viewport: %s anchor %s root %s scroll %s" % [label, anchor.get_global_rect(), root.get_visible_rect(), parent.get_global_rect()]); return false
    var name := "%s-%s.png" % [label, choose("en", "ru")]
    if root.get_texture().get_image().save_png(destination.path_join(name)) != OK:
        fail("Cannot capture " + name); return false
    return true

func run() -> void:
    var isolated := "terrace-codex-career-duties-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    path = ProjectSettings.globalize_path("user://campaign-save.json")
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var working := OS.get_cmdline_user_args().has("--working-diary")
    var annual := OS.get_cmdline_user_args().has("--annual-minutes")
    if working or annual:
        var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
        DirAccess.make_dir_recursive_absolute(path.get_base_dir())
        if not source.is_absolute_path() or FileAccess.file_exists(path) or DirAccess.copy_absolute(source, path) != OK:
            fail("Supply a separately prepared career to TERRACE_QA_CAREER_SLOT."); return
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
    await process_frame
    if working or annual:
        root.content_scale_factor = 1.25 if OS.get_cmdline_user_args().has("--large-ui") else 1.0
        await working_diary(annual)
        return
    if not await press(choose("Personal career", "Личная карьера")): return
    var candidates := scene.find_child("career-candidate", true, false) as OptionButton
    var found := false
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with("Elena Sokolova"):
            candidates.select(i)
            candidates.item_selected.emit(i)
            found = true
            break
    if not found: fail("Missing common career supporter."); return
    await process_frame
    if not await press(choose("Begin as Elena Sokolova", "Начать за: Elena Sokolova")): return
    # The pilot starts with seven hours and 100 personal units. Check both the visible fee
    # and the keyboard-accessible projection before any group charges are made.
    var study := scene.find_child("act-Study", true, false) as Button
    if study == null or study.disabled or not study.text.contains(choose("3 h · 12 units", "3 ч · 12 ед.")) \
            or not study.tooltip_text.contains(choose("4 h free and 88 units", "4 ч и 88 ед.")):
        fail("The study action did not project the pilot's remaining time and personal funds."); return
    if OS.get_cmdline_user_args().has("--social-story"):
        # MainScene was opened directly, so use the same factor as the presentation dialog.
        root.content_scale_factor = 1.25 if OS.get_cmdline_user_args().has("--large-ui") else 1.0
        await social_story()
        return
    if OS.get_cmdline_user_args().has("--edition-walk"):
        if not await capture("career-journal", scene.find_child("career-journal-cover", true, false)): return
    var duties := scene.find_child("career-duties", true, false) as FoldableContainer
    duties.folded = false
    duties.folding_changed.emit(false)
    await process_frame
    select_kind(1)
    var title := scene.find_child("career-duty-title", true, false) as LineEdit
    var copy := scene.find_child("career-duty-copy", true, false) as TextEdit
    if title == null or copy == null: fail("Member cannot edit a group fanzine."); return
    title.text = choose("Railway notebook", "Тетрадь у путей")
    title.text_changed.emit(title.text)
    copy.text = choose("Notes from our stand.", "Записки с трибуны.")
    copy.text_changed.emit()
    if not await capture("signed-edition", scene.find_child("career-duty-print", true, false)): return
    if not await press("career-duty-print", true): return
    if OS.get_cmdline_user_args().has("--edition-walk"):
        await edition_walk()
        return
    select_kind(4)
    if not await capture("empty-agenda", scene.find_child("duty-open-agenda", true, false)): return
    if not await press("duty-open-agenda", true): return
    if not await press("career-duty-club-funded-materials", true): return
    for day in 3:
        if not await press("act-Study", true): return
        var balance := str(100 - (day + 1) * 12) + choose(" · units in personal funds", " · ед. личных средств")
        var posted := false
        for line in scene.find_children("*", "Label", true, false):
            if line.is_visible_in_tree() and line.text == balance:
                posted = true
                break
        if not posted: fail("Study charges do not match the quote: " + balance); return
        if not await press(choose("+1 day", "+1 день")): return
    select_kind(0)
    if not await capture("group-travel", scene.find_child("career-duty-away-rail", true, false)): return
    if not await press("career-duty-away-rail", true): return
    if not await press(choose("+7 days", "+7 дней")): return
    select_kind(4)
    if not await capture("council-ballot", scene.find_child("career-duty-vote-For", true, false)): return
    if not await press("career-duty-vote-For", true): return
    var vote_count := 1
    if scene.find_child("career-duty-vote-Against", true, false) != null:
        if not await press(choose("+7 days", "+7 дней")): return
        select_kind(4)
        if not await press("career-duty-vote-Against", true): return
        vote_count += 1
    if not await capture("council-result", scene.find_child("career-ballot-receipt", true, false)): return
    if not await press(choose("Save", "Сохранить")) or not await press(choose("Load", "Загрузить")): return
    var save: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path))
    var career: Dictionary = save.get("PersonalCareer", {})
    var filed: Array = career.get("Duties", [])
    if not career.get("IsPersonalMode", false) or filed.size() != 3 + vote_count or save.get("FormatVersion") != 28:
        fail("The four duty receipts did not survive reloading in personal mode."); return
    if filed[3].get("Ballot", {}).get("For", 0) < 1:
        fail("The supporter's vote is absent from the recorded tally."); return
    if save.get("FanzineIssues", []).size() != 1 or save.get("PolicyDisputes", []).is_empty():
        fail("Expected the real publication and council file."); return
    var own_trip := false
    for plan in save.get("MatchdayPlans", []):
        if str(plan.get("Id")) == str(filed[2].get("Subject")):
            own_trip = true
    if save.get("PolicyDisputes", [])[0].get("SettledOn") == null:
        fail("The native member vote did not settle the real group question."); return
    print("Native career result: %d ballots; final tally %s" % [vote_count, JSON.stringify(filed.back().get("Ballot", {}))])
    if not own_trip: fail("The recorded duty did not point to the paid group booking."); return
    scene.queue_free()
    await process_frame
    await process_frame
    print("GODOT CAREER DUTIES PASS: member published, tabled and voted on a motion and arranged travel in personal mode.")
    quit()

func id_of(value: Variant) -> String:
    if value is Dictionary:
        return str(value.get("Value", "")).to_lower()
    return str(value).to_lower()

func edition_walk() -> void:
    if not await press(choose("Save", "Сохранить")): return
    var snapshot: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path))
    var issues: Array = snapshot.get("FanzineIssues", [])
    var career: Dictionary = snapshot.get("PersonalCareer", {})
    if issues.size() != 1 or id_of(issues[0].EditorId) != id_of(career.CharacterId):
        fail("The published edition must be signed by the active supporter."); return
    var issue: Dictionary = issues[0]
    if not await press(choose("Organization mode", "Режим группы")): return
    var groups := scene.find_child("campaign-group", true, false) as OptionButton
    for i in groups.item_count:
        if id_of(groups.get_item_metadata(i)) == id_of(issue.OrganizationId):
            groups.select(i)
            groups.item_selected.emit(i)
            break
    await process_frame
    if not await press("nav-culture", true): return
    var tabs := scene.find_child("workshop-tabs", true, false) as TabContainer
    tabs.current_tab = 3
    await process_frame
    var printed := scene.find_child("fanzine-edition-archive", true, false) as Button
    if not await capture("printed-copy", printed): return
    if not await press("fanzine-edition-archive", true): return
    var nameplate := scene.find_child("museum-edition-title", true, false) as Label
    var signature := scene.find_child("museum-edition-signature", true, false) as Label
    var list := scene.find_child("museum-edition-list", true, false) as ItemList
    if nameplate == null or nameplate.text != issue.Title or signature == null or "Elena Sokolova" not in signature.text or list == null or list.get_selected_items().is_empty() or id_of(list.get_item_metadata(list.get_selected_items()[0])) != id_of(issue.Id):
        fail("The museum failed to retrieve this person's actual edition."); return
    if not await capture("museum-edition", nameplate): return
    if not await press("museum-edition-record", true): return
    var document := scene.find_child("archive-open-document", true, false) as Control
    if document == null or not document.has_focus() or document.get_meta("history_id", "") != id_of(issue.HistoryId).replace("-", ""):
        fail("The original publication record was not opened."); return
    if not await capture("publication-record", document): return
    if not await press("archive-open-fanzine", true): return
    if not printed.is_visible_in_tree():
        fail("The source document did not return to the printed issue."); return
    print("GODOT EDITION WALK PASS: active author, printed edition, museum signature, exact publication record and return.")
    scene.queue_free()
    await process_frame
    await process_frame
    quit()

func social_story() -> void:
    if not await capture("01-opening", scene.find_child("career-identity-portrait", true, false)): return
    var folder := scene.find_child("career-duties", true, false) as FoldableContainer
    folder.folded = false
    folder.folding_changed.emit(false)
    await process_frame
    select_kind(2)
    if not await press("career-duty-club-funded-materials", true): return
    if not await press(choose("+7 days", "+7 дней")): return
    select_kind(4)
    if not await press("career-duty-vote-For", true): return
    if scene.find_child("career-duty-vote-Against", true, false) != null:
        if not await press(choose("+7 days", "+7 дней")): return
        select_kind(4)
        if not await press("career-duty-vote-Against", true): return
    if not await capture("02-decision", scene.find_child("career-action-consequence", true, false)): return
    if not await press(choose("+1 day", "+1 день")): return
    select_kind(1)
    var title := scene.find_child("career-duty-title", true, false) as LineEdit
    var copy := scene.find_child("career-duty-copy", true, false) as TextEdit
    title.text = choose("From the railway end", "У железнодорожной трибуны")
    title.text_changed.emit(title.text)
    copy.text = choose("We met again on the stand after the vote. This issue is our own print order.",
        "После голосования мы снова встретились на трибуне. Этот номер группа заказала сама.")
    copy.text_changed.emit()
    if not await press("career-duty-print", true): return
    if not await press(choose("Save", "Сохранить")) or not await press(choose("Load", "Загрузить")): return
    var payment := scene.find_child("career-action-payment", true, false) as Label
    var byline := scene.find_child("career-action-consequence", true, false) as Label
    if payment == null or byline == null or "Elena Sokolova" not in byline.text:
        fail("Career journal does not bind the issue signature and original payer."); return
    folder = scene.find_child("career-duties", true, false) as FoldableContainer
    folder.folded = true
    folder.folding_changed.emit(true)
    if not await capture("03-signed-edition", payment): return
    var snapshot: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path))
    var career: Dictionary = snapshot.PersonalCareer
    var issue: Dictionary = snapshot.FanzineIssues.back()
    var question: Dictionary = snapshot.PolicyDisputes.back()
    if question.get("SettledOn") == null or str(question.SettledOn) >= str(issue.PublishedOn) or id_of(issue.EditorId) != id_of(career.CharacterId):
        fail("Expected the same member's decided question followed by a separately paid printing."); return
    if not await press(choose("Organization mode", "Режим группы")): return
    var groups := scene.find_child("campaign-group", true, false) as OptionButton
    for i in groups.item_count:
        if id_of(groups.get_item_metadata(i)) == id_of(issue.OrganizationId):
            groups.select(i)
            groups.item_selected.emit(i)
            break
    await process_frame
    if not await press("nav-group", true): return
    var signer := scene.find_child("council-proposer-profile", true, false) as Button
    if signer == null or "Elena Sokolova" not in signer.text: fail("Missing actual proposer."); return
    if not await capture("04-assembly-file", signer): return
    if not await press("council-proposer-profile", true): return
    var profile := scene.find_child("assembly-member-profile", true, false) as Label
    if profile == null or not profile.is_visible_in_tree() or "Elena Sokolova" not in profile.text:
        fail("Motion did not open the actual proposing member."); return
    if not await capture("04b-proposer", scene.find_child("assembly-member-signed-motion", true, false)): return
    if not await press("assembly-member-signed-motion", true): return
    var document := scene.find_child("archive-open-document", true, false) as Control
    if document == null or document.get_meta("history_id", "") != id_of(question.SettledHistoryId).replace("-", ""):
        fail("The question did not open its own settlement history."); return
    if not await capture("05-signed-minutes", document): return
    if not await press("nav-group", true) or not await press("council-later-edition", true): return
    var receipt := scene.find_child("fanzine-receipt", true, false) as Button
    if not await capture("06-print-order", receipt): return
    if not await press("fanzine-receipt", true): return
    document = scene.find_child("archive-open-document", true, false) as Control
    if document == null or document.get_meta("history_id", "") != id_of(issue.HistoryId).replace("-", ""):
        fail("Workshop failed to open the edition's own publication record."); return
    var exact_payment := false
    for entry in snapshot.Transactions:
        if id_of(entry.Id) == id_of(issue.TransactionId) and id_of(entry.Source) == id_of(issue.OrganizationId) and absf(float(entry.Amount)) == float(issue.Cost):
            exact_payment = true
    if not exact_payment: fail("The paid edition must debit the publishing organization's account."); return
    if not await capture("07-printing-record", document): return
    print("GODOT SOCIAL STORY PASS: Elena Sokolova, signed settlement ", question.SettledOn, ", separate edition ", issue.PublishedOn,
        ", copies ", issue.Copies, ", paid by group ", issue.Cost, ", scale ", root.content_scale_factor)
    quit()

func working_diary(annual: bool) -> void:
    if not await press(choose("Load", "Загрузить")): return
    var deadline := Time.get_ticks_msec() + 45000
    var status := scene.find_child("campaign-status", true, false) as Label
    while Time.get_ticks_msec() < deadline and status.text not in ["Campaign loaded.", "Кампания загружена."]:
        await process_frame
    var snapshot: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path))
    if annual:
        await read_annual_minutes(snapshot)
        return
    var career: Dictionary = snapshot.PersonalCareer
    var duties: Array = career.Duties
    var picker := scene.find_child("career-action-picker", true, false) as OptionButton
    if picker == null or not picker.is_visible_in_tree() or picker.item_count < 12:
        fail("The three-season working diary lost its recorded assignments."); return
    if picker.item_count != duties.size(): fail("Expected all duties in this member's current group."); return
    for i in [0, picker.item_count - 1]:
        picker.select(i)
        picker.item_selected.emit(i)
        await process_frame
        var issue_id := id_of(duties[duties.size()-1-i].Subject)
        var page := scene.find_child("career-action-title", true, false) as Label
        var payment := scene.find_child("career-action-payment", true, false) as Label
        var found := false
        for issue in snapshot.FanzineIssues:
            if id_of(issue.Id) == issue_id:
                found = page != null and page.text == issue.Title and payment != null and id_of(issue.EditorId) == id_of(career.CharacterId)
                if str(issue.PublishedOn).left(4) not in picker.get_item_text(i):
                    fail("Diary omits year %s in %s" % [str(issue.PublishedOn), picker.get_item_text(i)]); return
                break
        if not found: fail("The signed edition and its receipt must survive three seasons."); return
        if not await capture("10-latest-working-diary" if i == 0 else "11-first-working-diary", page): return
    print("GODOT WORKING DIARY PASS: ", picker.item_count, " assignments, earliest and latest signed editions and group receipts; current date ", snapshot.CurrentDate)
    quit()

# Annual reconsideration can produce multiple documents on the same policy.
func read_annual_minutes(snapshot: Dictionary) -> void:
    if not await press(choose("Organization mode", "Режим группы")): return
    var filings: Array = []
    for question in snapshot.PolicyDisputes:
        if question.PolicyId == "club-funded-materials" and question.SettledHistoryId != null:
            filings.append(question)
    if filings.size() < 2: fail("Expected two settled reviews of the same question."); return
    var group_id := id_of(filings.back().OrganizationId)
    var groups := scene.find_child("campaign-group", true, false) as OptionButton
    for i in groups.item_count:
        if id_of(groups.get_item_metadata(i)) == group_id:
            groups.select(i)
            groups.item_selected.emit(i)
            break
    for offset in [2, 1]:
        var question: Dictionary = filings[filings.size() - offset]
        var dispute := id_of(question.Id).replace("-", "")
        var event := id_of(question.SettledHistoryId).replace("-", "")
        if not await press("nav-group", true): return
        var link: Button
        for button in scene.find_children("assembly-relations-*","Button",true,false):
            if button.get_meta("dispute_id","") == dispute:
                link = button
                break
        if link == null: fail("Missing filed decision " + dispute); return
        var parent := link.get_parent()
        while parent != null:
            if parent is FoldableContainer: parent.folded = false
            parent = parent.get_parent()
        await process_frame
        if not link.is_visible_in_tree(): fail("Filed decision is not reachable"); return
        link.grab_focus()
        await enter_key()
        var minutes := root.gui_get_focus_owner() as Button
        if minutes == null or minutes.get_meta("history_id","") != event:
            fail("Assembly opened a different year's relationship record: " + dispute); return
        await enter_key()
        var paper := scene.find_child("archive-open-document", true, false) as Control
        var date := scene.find_child("archive-selected-date", true, false) as Label
        if paper == null or not paper.is_visible_in_tree() or paper.get_meta("history_id","") != event or date.text != question.SettledOn:
            fail("Annual minutes do not match the selected meeting: " + event); return
        if not await capture("annual-" + str(question.SettledOn), paper): return
        print("Annual review ", question.SettledOn, " · ", event)
    print("GODOT ANNUAL MINUTES PASS")
    scene.queue_free()
    await process_frame
    await process_frame
    quit()

func enter_key() -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_ENTER
        event.pressed = down
        root.push_input(event, true)
        await process_frame
    await process_frame
    await process_frame
