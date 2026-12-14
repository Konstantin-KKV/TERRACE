extends "career_path_route.gd"

# TERRACE_QA_CAREER_SLOT is the pre-v36 roles/council-25 or council-50 checkpoint.
# Use --language=en|ru with --speak to make a statement, or omit --speak to wait.
var speak: bool
var motion: String
var group: String
var actor: String
var before_votes: int
var before_principles: Array

func snapshot() -> Dictionary:
    var bytes := FileAccess.get_file_as_bytes(save_path)
    if bytes.size() > 2 and bytes[0] == 31 and bytes[1] == 139:
        bytes = bytes.decompress_dynamic(64 * 1024 * 1024, FileAccess.COMPRESSION_GZIP)
    var data: Variant = JSON.parse_string(bytes.get_string_from_utf8())
    return data if data is Dictionary else {}

func lookup(data: Dictionary, collection: String, key: String) -> Dictionary:
    for row in data.get(collection, []):
        if row.get("Id") == key: return row
    return {}

func ballots(data: Dictionary) -> Array:
    return data.PersonalCareer.Duties.filter(func(d): return d.Kind == 4 and d.Subject == motion)

func open_ballot() -> bool:
    if not await click("read-duties", true): return false
    var choice := node("career-duty-kind") as OptionButton
    if not check(choice != null and choice.item_count > 4, "Missing council ballot duty"): return false
    choice.select(4)
    choice.item_selected.emit(4)
    for i in 3: await process_frame
    return check(node("duty-CouncilBallot") != null, "Missing ballot paper")

func paper(file: String) -> bool:
    var panel := node("duty-CouncilBallot")
    if not await capture_folio(file + ".png", node("career-ballot-receipt")): return false
    var view := root.get_visible_rect()
    var scroll := node("campaign-scroll")
    if scroll != null: view = view.intersection(scroll.get_global_rect())
    for child in panel.find_children("*", "Control", true, false):
        if not child.is_visible_in_tree() or not (child is Label or child is Button): continue
        var line: String = child.text
        if line == "": continue
        if not check(view.encloses(child.get_global_rect()), "Ballot text outside the viewport: " + line): return false
        if russian:
            for fragment in ["Ballot", "Final ballot", "Speak publicly", "Speak for", "Decision recorded", "Discussion continues",
                "Motion closed", "No open question", "A decision needs", "Should we accept", "Stay self-funded", "Accept club funding"]:
                if not check(not line.contains(fragment), "Untranslated council text: " + line): return false
        if child is Label:
            if not check(child.get_visible_line_count() >= child.get_line_count(), "Truncated label: " + line): return false
        elif child is Button:
            var width: float = child.get_theme_font("font").get_string_size(line, HORIZONTAL_ALIGNMENT_LEFT,
                -1, child.get_theme_font_size("font")).x
            # Unclipped buttons use Godot's own shaped minimum including margins and fallback glyphs.
            var required: float = width if child.clip_text else child.get_combined_minimum_size().x
            if not check(required <= child.size.x,
                "Clipped council action: %s required %s in %s viewport %s" % [line, required, child.get_global_rect(), view]): return false
    return true

func verify_receipt(data: Dictionary) -> bool:
    var question := lookup(data, "PolicyDisputes", motion)
    var result := ballots(data)
    if not check(result.size() == before_votes + 1 and result.back().Hours == 1, "Expected exactly one new ballot"): return false
    var receipt: Dictionary = result.back().Ballot
    var public_stance: bool = question.DeclaredStances.any(func(s): return s.CharacterId == actor)
    var statements: Array = data.PersonalCareer.Commitments.filter(func(c): return c.Kind == 7 and c.Subject == motion)
    if not check((statements.size() == 1 and statements[0].Hours == 1) if speak else statements.is_empty(),
        "Missing statement receipt or private vote leaked into the public record"): return false
    if not check(receipt.For == 0 and receipt.Against == (4 if speak else 2) and receipt.Abstentions == (0 if speak else 2)
        and question.Status == (1 if speak else 2) and public_stance == speak and question.SettledOn == result.back().Day,
        "Unexpected tally, status or public disclosure"): return false
    var minutes := lookup(data, "History", question.SettledHistoryId)
    if not check(minutes.get("Type") == ("PolicySettled" if speak else "PolicyLapsed")
        and minutes.RestrictedTo == [group], "Missing restricted minutes"): return false
    var principles: Array = lookup(data, "Organizations", group).Principles
    if speak:
        return check(question.SettledPosition == 1 and principles.has(question.AgainstPrinciple), "Majority did not set the principle")
    return check(data.FormatVersion == 36 and question.SettledPosition == null and principles == before_principles,
        "Lapse adopted a principle or lost its format guard")

func run() -> void:
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-council-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe ballot slot"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate council save"): return
    var initial := snapshot()
    if not check(initial.get("FormatVersion") == 35, "Expected frozen pre-lapse council checkpoint"): return
    group = initial.SelectedOrganizationId
    actor = initial.PersonalCareer.CharacterId.Value
    before_principles = lookup(initial, "Organizations", group).Principles
    motion = initial.PersonalCareer.Duties.back().Subject
    var question := lookup(initial, "PolicyDisputes", motion)
    before_votes = ballots(initial).size()
    if not check(before_votes > 3 and question.Status == 0 and question.PolicyId == "club-funded-materials",
        "Expected the unresolved materials vote"): return
    var when: String = initial.CurrentDate
    initial = {}
    russian = OS.get_cmdline_user_args().has("--language=ru")
    speak = OS.get_cmdline_user_args().has("--speak")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign", "Продолжить кампанию")): return
    var deadline := Time.get_ticks_msec() + 45000
    while node("read-duties") == null and Time.get_ticks_msec() < deadline: await process_frame
    # The 2051 checkpoint precedes the normal seven-day discussion period; 2076 starts at its end.
    if when == "2051-07-01" and not await click("campaign-advance-week", true): return
    if not await open_ballot() or not await paper("01-deadlock"): return
    var button := find_button("career-duty-vote-Against", true)
    if not check(button != null and button.disabled and text_visible(choose("Final ballot", "Последнее голосование"))
        and text_visible(choose("Speak publicly", "Можно убедить")), "No explanation or early repeat vote"): return
    for action in ["career-duty-speak-For", "career-duty-speak-Against"]:
        var link := find_button(action, true)
        if not check(link != null and not link.disabled and link.text.contains(choose("1h", "1 ч")),
            "Missing timed public option " + action): return
    if speak:
        if not await click("career-duty-speak-Against", true): return
    else:
        for i in 2:
            if not await click("campaign-advance-week", true): return
        if not await open_ballot(): return
    if not await paper("02-ballot"): return
    if not check(find_button("career-duty-speak-Against", true) == null, "Duplicate public statement"): return
    if not await click("career-duty-vote-Against", true) or not await paper("03-result"): return
    if not await click("campaign-save-command", true) or not verify_receipt(snapshot()): return
    if not await reload_career() or not await open_ballot() or not await paper("04-reload"): return
    var expected := choose("Decision recorded", "Решение принято") if speak else choose("Motion closed", "Вопрос снят")
    if not check(text_visible(expected) and find_button("career-duty-vote-Against", true) == null,
        "Reload lost the closure or offered a duplicate vote"): return
    if not await click("duty-open-agenda", true): return
    if not await click("career-duty-open-terrace-admission", true) or not await click("campaign-save-command", true): return
    var saved := snapshot()
    if not verify_receipt(saved): return
    var latest: Dictionary = saved.PersonalCareer.Duties.back()
    if not check(latest.Kind == 2 and latest.Subject != motion
        and lookup(saved, "PolicyDisputes", latest.Subject).get("PolicyId") == "open-terrace-admission"
        and FileAccess.get_sha256(source) == checksum, "Agenda did not advance or source changed"): return
    print("GODOT BALLOT RETURN PASS ", choose("EN", "RU"), " ", when, " ", before_votes, " prior ballots, ",
        "public statement and majority" if speak else "private wait and lapse", ", reload and new motion")
    root.close_requested.emit()
