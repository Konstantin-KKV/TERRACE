extends "veteran_career_route.gd"

# Use --career-horizon 50 2026 <dir> defer or --away-story-slot <file> to keep the first lesson available.
var actor: String
var learner: String
var group_id: String
var fixture: String
var skill: int
var original: Dictionary

func by_id(records: Array, id: String) -> Dictionary:
    for row in records:
        if row.Id == id: return row
    return {}

func paid_visit(data: Dictionary, plan: Dictionary) -> bool:
    var debit := by_id(data.Transactions, plan.TransactionId)
    var visit := by_id(data.History, plan.Outcome.HistoryId)
    return check(plan.OrganizationId == group_id and plan.Cost > 0 and debit.get("Source") == group_id
        and debit.Amount == -plan.Cost and debit.Date == plan.ConfirmedOn and visit.get("Date") == plan.Outcome.ResolvedOn
        and plan.Outcome.AttendeeIds.has(actor), "Expected actual group attendance and the original debit")

func inspect_offer(before: Dictionary, action: Button) -> bool:
    actor = before.PersonalCareer.CharacterId.Value
    group_id = before.SelectedOrganizationId
    learner = action.get_meta("learner", "")
    fixture = action.get_meta("fixture", "")
    skill = int(action.get_meta("skill", -1))
    var teacher := by_id(before.Characters, actor)
    var student := by_id(before.Characters, learner)
    var group := by_id(before.Organizations, group_id)
    var today: String = before.CurrentDate
    var old_enough := "%d%s" % [int(today.left(4)) - 5, today.substr(4)]
    var adult := "%d%s" % [int(today.left(4)) - 18, today.substr(4)]
    var visits: Array = before.MatchdayPlans.filter(func(p): return p.OrganizationId == group_id and p.FixtureId == fixture)
    if not check(visits.size() == 1 and visits[0].Outcome != null and not student.is_empty() and skill in [0,1],
        "Story did not identify a real match, student and skill"): return false
    original = visits[0]
    if not paid_visit(before, original): return false
    var day: String = original.Outcome.ResolvedOn
    var known: bool = before.Relationships.any(func(t): return (t.IsKnown and
        ((t.From == actor and t.To == learner) or (t.From == learner and t.To == actor))))
    if not check(before.PersonalCareer.IsRetired and before.PersonalCareer.IsPersonalMode and group.Members[actor] == 5
        and student.BirthDate > teacher.BirthDate and student.BirthDate <= adult and known
        and group.Members[learner] >= 1 and group.Members[learner] <= 4 and not student.Skills.has(float(skill))
        and day <= old_enough and skill == int(original.Venue) and not original.Outcome.AttendeeIds.has(learner),
        "This student, date or missing skill does not qualify as a new lesson"): return false
    var row := node("career-contact-" + learner)
    var stamp := day.right(2) + "." + day.substr(5,2) + "." + day.left(4)
    var lesson := choose("Stand displays","Оформление трибуны") if skill == 0 else choose("Organising an away trip","Организация выезда")
    if not check(row != null and row.is_visible_in_tree(),"Missing first student"): return false
    if not await capture_folio("01-offer.png",node("career-current-leader")): return false
    var ground := node("career-history-ground")
    if not check(ground != null and ground.is_visible_in_tree() and root.get_visible_rect().encloses(ground.get_global_rect())
        and node("career-history-taught") == null and text_visible(choose("Matches we remember","Память трибуны")),
        "Missing original match context or a lesson was already on file"): return false
    for expected in [student.Name,stamp,lesson]:
        if not check(row.find_children("*","Label",true,false).any(
            func(label): return label.is_visible_in_tree() and expected in label.text and label.get_visible_line_count() >= label.get_line_count()),
            "The visible story offer is missing "+str(expected)): return false
    var width := action.get_theme_font("font").get_string_size(action.text,HORIZONTAL_ALIGNMENT_LEFT,
        -1,action.get_theme_font_size("font")).x
    print("VETERAN STORY OFFER ",day," ",student.Name," ",lesson," ",fixture)
    return check(root.get_visible_rect().encloses(action.get_global_rect()) and width <= action.size.x
        and choose("2h","2 ч") in action.text, "The story action or its time cost is clipped")

func check_receipt(before: Dictionary, after: Dictionary) -> bool:
    var commitments: Array = after.PersonalCareer.Commitments
    var entry: Dictionary = commitments.back()
    var receipt := by_id(after.History, entry.RecordId.Value)
    var learned: Array = by_id(after.Characters,learner).Skills
    var prior: Array = by_id(before.Characters,learner).Skills
    if not check(after.FormatVersion == 37 and commitments.size() == before.PersonalCareer.Commitments.size()+1
        and entry.Kind == 14 and entry.Hours == 2 and receipt.get("RelatedEntityIds") == [actor,group_id,learner,fixture]
        and entry.On == before.CurrentDate and entry.Subject == fixture and entry.Counterpart.Value == learner
        and entry.OrganizationId.Value == group_id and receipt.get("Type") == "CareerCommitment" and receipt.RestrictedTo == []
        and learned.size() == prior.size()+1 and learned.has(float(skill)) and prior.all(func(s): return learned.has(s))
        and before.Organizations == after.Organizations and before.Transactions == after.Transactions,
        "Lesson did not keep its private two-hour receipt, transfer one skill and preserve group authority and money"): return false
    var stories: Array = after.History.filter(func(h): return h.Type == "VeteranStoryShared" and h.RelatedEntityIds.has(fixture))
    if not check(stories.size() == 1 and stories[0].Date == entry.On and stories[0].RestrictedTo == [group_id],
        "Missing unique group-only story"): return false
    var story: Dictionary = stories[0]
    var links: Array = story.RelatedEntityIds
    var later: Array = before.MatchdayPlans.filter(func(p): return p.Id != original.Id and links.has(p.Id))
    if not check(later.size() == 1 and later[0].Outcome != null and later[0].Outcome.ResolvedOn > original.Outcome.ResolvedOn
        and later[0].Outcome.ResolvedOn <= entry.On and later[0].Outcome.AttendeeIds.has(learner), "No later shared visit"): return false
    if not paid_visit(before,later[0]): return false
    for id in [actor,learner,group_id,fixture,original.Id,original.Outcome.HistoryId,later[0].Id,later[0].Outcome.HistoryId]:
        if not check(links.has(id),"Missing story source "+str(id)): return false
    var memories: Array = after.Memories.filter(func(m): return m.HistoricalEventId == story.Id and m.Significance == 4 and m.IsKnown)
    print("VETERAN STORY EVIDENCE ",original.Outcome.ResolvedOn," + ",later[0].Outcome.ResolvedOn,
        " · debit ",original.TransactionId," / ",later[0].TransactionId," · story ",story.Id)
    return check(memories.size() == 2 and memories.any(func(m): return m.CharacterId == actor)
        and memories.any(func(m): return m.CharacterId == learner), "Story did not become a shared memory")

func no_repeat() -> bool:
    for action in current_scene.find_children("career-share-history*","Button",true,false):
        if not check(action.get_meta("fixture","") != fixture and action.get_meta("learner","") != learner,
            "The same student or story can still be selected"): return false
    return true

func saved_lesson(filename: String, message: String) -> bool:
    if not await capture_folio(filename,node("career-history-ground")): return false
    var last := node("career-history-taught")
    return check(last != null and last.is_visible_in_tree() and root.get_visible_rect().encloses(last.get_global_rect())
        and text_visible(message) and text_visible(choose("Last lesson","Последнее занятие")) and no_repeat(),
        "No permanent account of the last lesson")

func journal_link(state: Dictionary) -> bool:
    if not await click("read-career-path",true) or not await click("career-path-Groups",true): return false
    node("career-path-events").grab_focus()
    await step(KEY_HOME)
    var receipt: String = state.PersonalCareer.Commitments.back().RecordId.Value
    var name: String = by_id(state.Characters,learner).Name
    var detail := node("career-path-detail")
    if not check(current_record() == receipt and detail.find_children("*","Label",true,false).any(
        func(label): return (name in label.text and original.Outcome.ResolvedOn.left(4) in label.text
            and label.get_visible_line_count() >= label.get_line_count())), "Journal omitted the person, date or private receipt"): return false
    if not await capture_folio("04-journal.png",detail) or not await click("career-source-membership",true): return false
    var contact := node("career-contact-" + learner)
    if not check(contact != null and contact.is_visible_in_tree() and root.gui_get_focus_owner() == contact,
        "Journal link did not find the student on the correct page"): return false
    await process_frame
    if not await capture("05-student.png"): return false
    if not check(root.get_visible_rect().encloses(contact.get_global_rect()),"Focused student outside the viewport"): return false
    return no_repeat() and await return_to_entry(receipt)

func run() -> void:
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-story-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe senior career slot"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate veteran career"): return
    var before := read_veteran()
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign","Продолжить кампанию")): return
    var deadline := Time.get_ticks_msec()+60000
    while node("read-membership") == null and Time.get_ticks_msec() < deadline: await process_frame
    if not await click("read-membership",true): return
    var action := find_button("career-share-history",true)
    if not check(action != null and not action.disabled,"No veteran story offer"): return
    if not await inspect_offer(before,action) or not await click("career-share-history",true): return
    var message := node("campaign-status") as Label
    if not check(by_id(before.Characters,learner).Name in message.text and original.Outcome.ResolvedOn.left(4) in message.text,
        "Missing lesson status: "+message.text): return
    var summary := message.text
    if not await saved_lesson("02-shared.png",summary) or not await click("campaign-save-command",true): return
    var after := read_veteran()
    if not check_receipt(before,after): return
    before = {}
    if not await reload_career() or not await click("read-membership",true) or not no_repeat(): return
    if not await saved_lesson("03-restored.png",summary) or not await click("campaign-save-command",true): return
    var restored := read_veteran()
    for field in ["FormatVersion","History","Memories","PersonalCareer","Characters","Organizations","MatchdayPlans","Transactions","CurrentDate"]:
        if not check(restored[field] == after[field],"Changed story data on reload: "+field): return
    if not await journal_link(restored): return
    if not check(FileAccess.get_sha256(source) == checksum,"Original veteran checkpoint changed"): return
    print("GODOT VETERAN STORY PASS ",choose("EN","RU"), " · 2h, shared visit, new skill, two memories, reload, no repeat")
    root.close_requested.emit()
