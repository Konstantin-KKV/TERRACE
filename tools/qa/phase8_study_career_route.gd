extends "career_path_route.gd"

# Native input on an isolated pilot. --join selects the independent candidacy exercise.
var module := "career"

func hint() -> Label:
    if current_scene == null: return null
    return node("study-hint") as Label

func at(expected: int, complete := false) -> bool:
    var deadline := Time.get_ticks_msec() + 12000
    while Time.get_ticks_msec() < deadline:
        var line := hint()
        if line != null and line.is_visible_in_tree() and line.get_meta("step", -1) == expected and line.get_meta("complete", false) == complete:
            for frame in 4: await process_frame
            print("Study ", module, " ", expected, " ", line.text)
            return check(line.text.begins_with(choose("PRACTICE", "ПРАКТИКА")) or complete, "Wrong hint locale")
        await process_frame
    await capture("failed.png")
    return check(false, "Expected step %s, got %s" % [expected, hint().text if hint() else "no practice bar"])

func menu() -> bool:
    var deadline := Time.get_ticks_msec() + 12000
    while (current_scene == null or node("study-open") == null) and Time.get_ticks_msec() < deadline:
        await process_frame
    return check(current_scene != null and node("study-open") != null and not FileAccess.file_exists(save_path), "Practice overwrote the campaign slot or did not return")

func resume(expected: int) -> bool:
    if not await click("study-return", true) or not await menu(): return false
    if not await click("study-open", true) or not await click("study-resume-" + module, true): return false
    return await at(expected)

func exercise_career() -> bool:
    if not await click("read-travel-book", true) or not await at(0): return false
    if not await click("read-day", true) or not await at(1): return false
    if not await click("read-personal-money", true) or not await at(2): return false
    if not await capture("01-account.png"): return false
    if not await click("read-day", true) or not await at(3): return false
    if not await click("act-Study", true) or not await at(4): return false
    if not await click("trip-HomeTicket", true) or not await at(5): return false
    if not check(text_visible("66"), "Unexpected personal account after class and ticket"): return false
    if not await resume(5): return false
    if not await click("campaign-advance-fixture", true) or not await at(6): return false
    if not await click("read-career-path", true) or not await click("career-path-Matches", true): return false
    if not await at(7) or not await capture("02-outcome.png"): return false
    if not await click("career-source-travel-book", true) or not await at(7, true): return false
    return await capture("03-stamp.png")

func exercise_join() -> bool:
    if not await click("read-membership", true) or not await at(1): return false
    if not await click("person-MeetSupporter-30000000-0000-0000-0000-000000000002", true) or not await at(2): return false
    if not await click("role-Apply-", true, true) or not await at(3): return false
    if not await capture("01-candidate.png") or not await resume(3): return false
    if not await click("read-membership", true): return false
    var withdraw := OS.get_cmdline_user_args().has("--withdraw")
    var former := choose("Former member", "Бывший участник")
    if not check(find_button(choose("Withdraw application", "Отозвать заявку")) != null
        and text_visible(choose("You cannot reapply", "После отзыва")), "Missing withdrawal warning"): return false
    if withdraw or OS.get_cmdline_user_args().has("--lapse"):
        if withdraw:
            if not await click("role-Resign-", true, true): return false
        elif not await click("campaign-advance-week", true): return false
        if not await at(5) or not await click("read-membership", true) or not await at(5, true): return false
        var state := choose("Application withdrawn", "Заявка отозвана") if withdraw else choose("Application declined", "Заявка отклонена")
        if not check(text_visible(state) and not text_visible(former) and find_button("role-HelpGroup-", true, true) == null,
            "Unsuccessful bid treated as membership"): return false
        if not check(text_visible(choose("repeat applications", "Повторную заявку")), "Misleading restriction"): return false
        return await capture("02-withdrawn.png" if withdraw else "02-declined.png")
    if not await click("person-SeekSponsor-30000000-0000-0000-0000-000000000002", true) or not await at(4): return false
    if not await click("campaign-advance-decision", true) or not await at(5): return false
    if not await click("read-membership", true) or not await capture("02-accepted.png"): return false
    if not await click("role-HelpGroup-", true, true) or not await at(6): return false
    if not await click("read-career-path", true) or not await click("career-path-Groups", true): return false
    if not await at(6, true) or not await capture("03-shift.png"): return false
    if not await click("read-membership", true) or not await click("role-Resign-", true, true): return false
    return check(text_visible(former) and not text_visible(choose("Application declined", "Заявка отклонена")),
        "A departure after admission was reported as an unsuccessful bid")

func run() -> void:
    var unique := "terrace-study-personal-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", unique)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == unique and not FileAccess.file_exists(save_path), "Unsafe slot"): return
    var args := OS.get_cmdline_user_args()
    russian = args.has("--language=ru")
    if args.has("--join"): module = "join"
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing main menu"): return
    await scene_changed
    await process_frame
    if not await click("study-open", true) or not await click("study-start-" + module, true) or not await at(0): return
    if module == "join":
        if not await exercise_join(): return
    elif not await exercise_career(): return
    if not await click("study-return", true) or not await menu(): return
    var bookmark := "user://practice-v1/" + module + "/bookmark.json"
    if not check(FileAccess.file_exists(bookmark) and JSON.parse_string(FileAccess.get_file_as_string(bookmark)).Complete, "Completion did not persist"): return
    for suffix in [".week-a",".week-b"]:
        if not check(not FileAccess.file_exists(save_path+suffix),"Practice leaked into an automatic campaign copy"):return
    print("GODOT CAREER STUDY PASS ", module, " ", choose("EN", "RU"), " ", root.size, " resume and completion")
    root.close_requested.emit()
