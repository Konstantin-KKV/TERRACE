extends "career_path_route.gd"

# Generate TERRACE_QA_CAREER_SLOT with Terrace.SimulationHarness --trainee-slot <new file>.
# Only the two meetings have happened. The active slot is a private copy of that save.
var learner: String
var learner_name: String
var group_id: String
var mentor_id: String

func person_record(data: Dictionary, collection: String, key: String, id: String) -> Dictionary:
    for row in data.get(collection, []):
        if row.get(key) == id: return row
    return {}

func open_people() -> bool:
    if not await click("read-membership", true): return false
    var row := node("career-contact-" + learner)
    return check(row != null and row.is_visible_in_tree() and row.find_children("*", "Label", true, false).any(
        func(label): return label.text == learner_name), "The learner is missing from this group's contacts")

func contact_line(part: String) -> bool:
    var row := node("career-contact-" + learner)
    return row != null and row.find_children("*", "Label", true, false).any(
        func(label): return label.is_visible_in_tree() and label.text.contains(part))

func readable_action(id: String) -> bool:
    var action := find_button(id, true)
    if not check(action != null and not action.disabled and root.get_visible_rect().encloses(action.get_global_rect()),
        "Missing or clipped trainee action " + id): return false
    var width := action.get_theme_font("font").get_string_size(action.text, HORIZONTAL_ALIGNMENT_LEFT,
        -1, action.get_theme_font_size("font")).x
    return check(width <= action.size.x, "Button truncates " + action.text)

func translated() -> bool:
    if not russian: return true
    for english in ["You spent time with", "learned how to plan", "An organizer who", "You vouched",
        "Give the newcomer", " reviewed ", "The group entrusted", "No shared match left", "Review by"]:
        if not check(not text_visible(english), "Untranslated career text: " + english): return false
    return true

func review_match(number: int, opponent: String, date: String) -> bool:
    # The mentor opts in before the group decides whether it can fund this away trip.
    if number == 1:
        if not await click("read-day", true): return false
        var pending := await read_pointer_save()
        if not await click("away-day-WithGroup-" + group_id, true): return false
        var joined := await read_pointer_save()
        if not check(joined.PersonalCareer.AwayDays.size() == 1 and joined.PersonalCareer.AwayDays[0].Day == date
            and joined.PersonalCareer.AwayDays[0].Group.Value == group_id and joined.Transactions == pending.Transactions
            and joined.MatchdayPlans == pending.MatchdayPlans, "Mentor RSVP caused a booking or payment"): return false
    # In personal mode the organization books and pays for its own matches.
    for week in 2:
        if not await click("campaign-advance-week", true): return false
    if not await open_people(): return false
    var review := "person-MatchDebrief-" + learner
    var contact := "career-contact-" + learner
    var active := choose("Active member", "Активный участник")
    if not await capture_folio("%02d-match.png" % (number * 2 + 5), node(contact)): return false
    if not readable_action(review) or not translated(): return false
    if not check(contact_line(opponent) and contact_line(str(number - 1) + "/2 → " + active)
        and contact_line(choose("Review by", "Разобрать до")), "Missing fixture, deadline or next role"): return false
    var before := await read_pointer_save()
    if not await click(review, true): return false
    var after := await read_pointer_save()
    var entry: Dictionary = after.PersonalCareer.Commitments.back()
    var plan := person_record(after, "MatchdayPlans", "Id", entry.Subject)
    if not check(after.FormatVersion == 38 and after.PersonalCareer.AwayDays[0].Result == 0
        and entry.Hours == 2 and entry.Counterpart.Value == learner
        and plan.get("OrganizationId") == group_id and plan.Cost > 0 and plan.Outcome.ResolvedOn == date
        and plan.Outcome.AttendeeIds.has(mentor_id) and plan.Outcome.AttendeeIds.has(learner)
        and after.Transactions == before.Transactions and after.PersonalCareer.Commitments.size() == 4 + number,
        "Review lost the paid joint match, double charged, or used the wrong time"): return false
    if not check(person_record(after, "Organizations", "Id", group_id).Members[learner] == number + 1,
        "Wrong role after match " + str(number)): return false
    if not await reload_career() or not await open_people(): return false
    var role := active if number == 2 else choose("Regular member", "Участник")
    if not check(contact_line(role) and find_button(review, true) == null, "Duplicate review or missing role on reload"): return false
    if not await capture_folio("%02d-role.png" % (number * 2 + 6), node(contact)) or not translated(): return false
    if not await click("read-career-path", true) or not await click("career-path-Groups", true): return false
    var events := node("career-path-events") as ItemList
    events.grab_focus()
    await process_frame
    for row in events.item_count:
        if current_record() == entry.RecordId.Value: break
        await step(KEY_UP)
    if not await capture("08-receipt.png" if number == 1 else "11-promotion.png"): return false
    if not check(current_record() == entry.RecordId.Value, "Review lost its signed diary record"): return false
    if not check(text_visible(opponent), "Review does not name the opponent in the diary"): return false
    if number == 2:
        if not check(text_visible(choose("active duties", "в активе группы")), "Receipt does not explain the promotion"): return false
        if not translated(): return false
    if not await click("career-source-membership", true): return false
    return check(root.gui_get_focus_owner() == node(contact), "Review diary link did not return to the learner")

func run() -> void:
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-trainee-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe trainee slot"): return
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate trainee slot"): return
    var checksum := FileAccess.get_sha256(source)
    var start: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(save_path))
    var meetings: Array = start.PersonalCareer.Commitments
    if not check(meetings.size() == 2 and meetings[0].Counterpart == meetings[1].Counterpart
        and meetings[0].Kind == 0 and meetings[1].Kind == 0, "Expected two completed introductions"): return
    learner = meetings[0].Counterpart.Value
    group_id = meetings[0].OrganizationId.Value
    mentor_id = start.PersonalCareer.CharacterId.Value
    learner_name = person_record(start, "Characters", "Id", learner).Name
    var teach := "person-Mentor-" + learner
    var vouch := "person-VouchForTrainee-" + learner
    var contact := "career-contact-" + learner
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign", "Продолжить кампанию")): return
    var deadline := Time.get_ticks_msec() + 20000
    while node("read-membership") == null and Time.get_ticks_msec() < deadline: await process_frame
    if not await open_people(): return
    if not check(find_button(teach, true) != null and find_button(vouch, true) == null, "Unexpected pre-lesson status"): return
    if not await capture_folio("01-lesson.png", node(contact)) or not translated() or not readable_action(teach): return
    if not await click(teach, true): return
    var held := find_button(vouch, true)
    if not check(held != null and held.disabled, "A same-day sponsorship should be unavailable"): return
    if not await capture_folio("02-wait.png", node(contact)) or not translated(): return
    var taught := await read_pointer_save()
    if not check(taught.PersonalCareer.Commitments.size() == 3 and taught.PersonalCareer.Commitments[2].Hours == 2
        and person_record(taught, "Characters", "Id", learner).Skills.has(1.0)
        and person_record(taught, "MembershipCandidacies", "CharacterId", learner).is_empty(),
        "Expected logistics learned without a membership bid"): return
    if not await reload_career() or not await click("campaign-advance-day", true) or not await open_people(): return
    if not await capture_folio("03-sponsor.png", node(contact)) or not translated() or not readable_action(vouch): return
    var before := await read_pointer_save()
    if not await click(vouch, true): return
    var proposed := await read_pointer_save()
    var bid := person_record(proposed, "MembershipCandidacies", "CharacterId", learner)
    var group := person_record(proposed, "Organizations", "Id", group_id)
    var pledge: Dictionary = proposed.PersonalCareer.Commitments.back()
    if not check(proposed.FormatVersion == 34 and bid.get("Status") == 0 and bid.OrganizationId == group_id
        and bid.Recommendation.CharacterId == mentor_id and group.Members[learner] == 0
        and pledge.Subject == bid.Id and pledge.Hours == 1 and pledge.Counterpart.Value == learner
        and group.Cash == person_record(before, "Organizations", "Id", group_id).Cash
        and proposed.Transactions == before.Transactions, "Invalid recommendation, time or cash"): return
    if not await reload_career() or not await open_people(): return
    if not check(contact_line(choose("You vouched", "Вы поручились")) and find_button(vouch, true) == null,
        "The pending recommendation disappeared or can be repeated after reload"): return
    if not await capture_folio("04-review.png", node(contact)) or not translated(): return
    if not await click("campaign-advance-day", true): return
    var waiting := await read_pointer_save()
    if not check(person_record(waiting, "MembershipCandidacies", "Id", bid.Id).Status == 0,
        "The group decided before its two-day review"): return
    if not await click("campaign-advance-day", true): return
    var decision := await read_pointer_save()
    var result := person_record(decision, "MembershipCandidacies", "Id", bid.Id)
    if not check(result.Status == 1 and result.ResolvedOn == decision.CurrentDate
        and person_record(decision, "Organizations", "Id", group_id).Members[learner] == 2,
        "Expected group admission on review day"): return
    if not await reload_career() or not await open_people(): return
    if not check(contact_line(choose("Regular member", "Участник")) and not contact_line(choose("You vouched", "Вы поручились")),
        "Membership card did not replace pending notice on reload"): return
    if not await capture_folio("05-member.png", node(contact)) or not translated(): return
    if not await click("read-career-path", true) or not await click("career-path-Groups", true): return
    if not check(current_record() == pledge.RecordId.Value, "The sponsor's story lost the signed recommendation"): return
    if not await capture("06-history.png") or not translated() or not await click("career-source-membership", true): return
    if not check(root.gui_get_focus_owner() == node(contact) and FileAccess.get_sha256(source) == checksum,
        "The diary link lost the learner or changed the source slot"): return
    print("GODOT TRAINEE PASS ", choose("EN", "RU"), " ", learner_name, " lesson, pledge, review, admission, diary, reload")
    if OS.get_cmdline_user_args().has("--debrief"):
        if not await review_match(1, "Ural Foundry", "2027-09-04"): return
        if not await review_match(2, "White Borough", "2027-09-18"): return
        print("GODOT DEBRIEF PASS ", choose("EN", "RU"), " paid away and home, two reviews, active member, reload")
    root.close_requested.emit()
