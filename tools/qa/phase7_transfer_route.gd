extends "career_path_route.gd"

# Generate a fresh TERRACE_QA_CAREER_SLOT using --transfer-slot. The source
# contains an application, a shift and one meeting. Only the player asks Vera.
var applicant: String
var sponsor: String
var parent_id: String
var branch_id: String

func hold_transfer(key: String) -> bool:
    if not await capture_folio(key + ".png", node("career-group")): return false
    print("TRANSFER CUE ", Engine.get_process_frames(), " ", key)
    if OS.get_cmdline_user_args().has("--film"):
        for i in 60: await process_frame
    return true

func organization(data: Dictionary, id: String) -> Dictionary:
    for group in data.Organizations:
        if group.Id == id: return group
    return {}

func application(data: Dictionary) -> Dictionary:
    for bid in data.MembershipCandidacies:
        if bid.CharacterId == applicant and bid.OrganizationId == branch_id: return bid
    return {}

func show_group(title: String) -> bool:
    var picker := node("career-group") as OptionButton
    if not check(picker != null and picker.is_visible_in_tree(), "Missing membership selector"): return false
    if picker.text == title: return true
    for index in picker.item_count:
        if picker.get_item_text(index) != title: continue
        # This selector changes only the displayed register. As in the
        # other pointer routes, all commands go through the visible buttons.
        picker.select(index)
        picker.item_selected.emit(index)
        for i in 5: await process_frame
        var selected := node("career-group") as OptionButton
        return check(selected != null and selected.text == title, "Unable to switch to " + title)
    return check(false, "Missing section " + title)

func transferred(data: Dictionary) -> bool:
    var old := organization(data, parent_id)
    var new_group := organization(data, branch_id)
    var bid := application(data)
    return check(old.Members[applicant] == 7 and old.LeaderId != applicant and new_group.Members[applicant] == 2
        and bid.Status == 1 and bid.AdmittedBy == 0 and bid.Recommendation.CharacterId == sponsor
        and data.PersonalCareer.Commitments.filter(func(c): return c.Kind == 5).size() == 1
        and data.PersonalCareer.IsPersonalMode and data.PersonalCareer.CharacterId.Value == applicant,
        "Transfer lost the resignation, the recommendation, or the new regular membership")

func run() -> void:
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-transfer-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe transfer slot"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate transfer save"): return
    var start: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(save_path))
    var record: Array = start.PersonalCareer.Commitments
    if not check(record.map(func(entry): return int(entry.Kind)) == [3,5,0,1], "Expected service, resignation, meeting, application"): return
    applicant = start.PersonalCareer.CharacterId.Value
    parent_id = record[1].OrganizationId.Value
    branch_id = record[3].OrganizationId.Value
    sponsor = record[2].Counterpart.Value
    var branch: String = organization(start, branch_id).Name
    var previous: String = organization(start, parent_id).Name
    if not check(organization(start, parent_id).Members[applicant] == 7 and organization(start, branch_id).Members[applicant] == 0
        and application(start).Recommendation == null, "Expected former membership and an open unsponsored bid"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign", "Продолжить кампанию")): return
    var until := Time.get_ticks_msec() + 20000
    while node("read-membership") == null and Time.get_ticks_msec() < until: await process_frame
    if not await click("read-membership",true) or not await show_group(branch): return
    if not check(text_visible(choose("Recent workshop service", "Знакомые участники учтут смену")),
        "The old group's service reference is missing"): return
    if not await hold_transfer("01-application"): return
    if not await click("person-SeekSponsor-" + sponsor,true): return
    if not check(node("person-SeekSponsor-" + sponsor) == null
        and not text_visible(choose("Recent workshop service", "Знакомые участники учтут смену")),
        "Closed application still solicits recommendations"): return
    if russian and not check(text_visible("Рекомендация от") and not text_visible(" has already recommended ")
        and not text_visible("Submitted an application") and not text_visible(" vouched for you."),
        "Untranslated membership decision"): return
    if not await hold_transfer("02-recommendation"): return
    var supported := await read_pointer_save()
    var bid := application(supported)
    if not check(bid.Recommendation != null and bid.Recommendation.CharacterId == sponsor and bid.Status == 0
        and supported.Transactions == start.Transactions, "Vera did not endorse the pending application exactly as requested"): return
    if not await click("campaign-advance-week",true) or not await click("campaign-advance-day",true): return
    var joined := await read_pointer_save()
    if not transferred(joined): return
    if not await click("read-membership",true) or not await show_group(branch): return
    if not await hold_transfer("03-admitted") or not await reload_career(): return
    if not await click("read-membership",true) or not await show_group(previous): return
    if not await hold_transfer("04-former") or not await show_group(branch): return
    if not await hold_transfer("05-reopened"): return
    var final := await read_pointer_save()
    if not transferred(final) or not check(final.PersonalCareer == joined.PersonalCareer
        and application(final) == application(joined) and final.Transactions == joined.Transactions
        and FileAccess.get_sha256(source) == checksum, "Transfer replay diverged or touched the source"): return
    print("GODOT TRANSFER PASS ", choose("EN", "RU"), " ", final.CurrentDate, " former → regular in ", branch,
        " · sponsor ", sponsor, " · unchanged after reload")
    root.close_requested.emit()
