extends "career_path_route.gd"

# Give TERRACE_QA_CAREER_SLOT the ten-year, seed 2026 challenge checkpoint
# from --organization-contrast. Only an isolated copy enters the client.
const NORTH := "North Stand Collective"
const RAILWAY := "Railway Terrace Group"

func read_slot() -> Dictionary:
    var data := FileAccess.get_file_as_bytes(save_path)
    if data.size() >= 2 and data[0] == 31 and data[1] == 139:
        data = data.decompress_dynamic(128 * 1024 * 1024, FileAccess.COMPRESSION_GZIP)
    return JSON.parse_string(data.get_string_from_utf8())

func search_receipt(term: String, entry: Dictionary, result: String, image: String) -> bool:
    var field := node("archive-search") as LineEdit
    if not check(field != null and field.is_visible_in_tree(), "Missing archive search"): return false
    field.grab_focus()
    field.text = term
    field.text_changed.emit(term)
    for frame in 3: await process_frame
    var file := node("archive-open-document")
    var rows := node("archive-records") as ItemList
    if entry.is_empty():
        return check(rows.item_count == 1 and not rows.is_item_selectable(0) and not file.is_visible_in_tree()
            and str(file.get_meta("history_id","")).is_empty(), "A private mandate leaked into Railway's archive")
    var date := node("archive-selected-date") as Label
    var detail := node("archive-selected-detail") as Label
    if not check(file.is_visible_in_tree() and str(file.get_meta("history_id","")) == str(entry.Id).replace("-","")
        and rows.item_count == 1 and rows.is_selected(0) and date.text == entry.Date
        and detail.is_visible_in_tree() and term in detail.text and result in detail.text and ("Roman Davydov" if entry.Type == "NpcCommunityHostTrained" else "Mikhail Orlov") in detail.text,
        "Expected %s with %s on %s, found %s · %s" % [term,result,entry.Date,date.text,detail.text]): return false
    if entry.Type == "NpcRenewalBallot":
        if not check(choose("after a tie", "при равенстве голосов") in detail.text
            and choose("new invitations", "новые приглашения") in detail.text,
            "The tied vote is shown as a victory or has no effect on recruitment"): return false
    elif entry.Type == "NpcTravelPledgeKept" and not check("24.07.2028" in detail.text, "Wrong travel date"): return false
    if not await capture_folio(image, node("archive-desk")): return false
    print("MANDATE ", date.text, " ", detail.text, " · ", entry.Id)
    return true

func run() -> void:
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-mandate-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe mandate slot"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate challenge"): return
    var state := read_slot()
    var votes: Array = state.History.filter(func(h): return h.Type == "NpcRenewalBallot" and h.Date == "2027-09-18")
    var kept: Array = state.History.filter(func(h): return h.Type == "NpcTravelPledgeKept" and h.Date == "2028-09-18")
    if not check(state.PersonalCareer.IsPersonalMode and votes.size() == 1 and kept.size() == 1
        and votes[0].Id == kept[0].RelatedEntityIds[1] and votes[0].RelatedEntityIds[4] == kept[0].RelatedEntityIds[2],
        "Expected a linked ballot and completed travel promise"): return
    var review: Array = state.LeadershipDecisions.filter(func(d): return d.Id == votes[0].RelatedEntityIds[2])
    if not check(review.size() == 1 and review[0].IncumbentAtOpening == review[0].Outcome.LeaderId
        and review[0].Outcome.LeaderId == kept[0].RelatedEntityIds[2], "Wrong chair in the vote"): return
    var choices: Dictionary = {}
    for ballot in review[0].Outcome.Ballots: choices[ballot.ChoiceId] = true
    if not check(choices.size() == 3 and review[0].Outcome.Ballots.size() == 3, "Expected three different votes"): return
    var trip: Array = state.MatchdayPlans.filter(func(p): return p.get("Outcome") != null and p.Outcome.HistoryId == kept[0].RelatedEntityIds[4])
    if not check(trip.size() == 1 and trip[0].Outcome.ResolvedOn == "2028-07-24" and trip[0].Outcome.AttendeeIds.size() == 3
        and trip[0].Outcome.LeftBehindIds.is_empty() and trip[0].OrganizationId == kept[0].RelatedEntityIds[0],
        "Missing full trip"): return
    var payment: Array = state.Transactions.filter(func(t): return t.Id == trip[0].TransactionId)
    if not check(payment.size() == 1 and payment[0].Source == trip[0].OrganizationId
        and payment[0].Amount == -trip[0].Cost and trip[0].Cost > 0, "Missing group payment"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign", "Продолжить кампанию")): return
    var until := Time.get_ticks_msec() + 45000
    while node("read-membership") == null and Time.get_ticks_msec() < until: await process_frame
    if not check(node("read-membership") != null, "Missing personal diary"): return
    if not await click("campaign-career-mode", true): return
    var picker := node("campaign-group") as OptionButton
    if not check(picker != null and picker.get_item_text(picker.selected) == RAILWAY, "Wrong opening organization"): return
    var reason := choose("After a confidence crisis", "После кризиса доверия")
    var trip_title := choose("Away together", "Вместе на выезд")
    if not await click("nav-records", true) or not await click("cashbook-archive-index", true): return
    var lessons: Array = state.History.filter(func(h): return h.Type == "NpcCommunityHostTrained")
    if not check(lessons.size() == 1 and lessons[0].Date == "2035-09-21", "Missing new host"): return
    var host_title := choose("can lead the event", "может провести её самостоятельно")
    for term in [reason, trip_title, host_title]:
        if not await search_receipt(term, {}, "", ""): return
    if not await click("nav-overview", true) or not select_group(NORTH): return
    await process_frame
    if not check(picker.get_item_text(picker.selected) == NORTH, "Group switch failed"): return
    if not await click("nav-records", true) or not await click("cashbook-archive-index", true): return
    if not await search_receipt(reason, votes[0], choose("1/3", "1 из 3"), "01-ballot.png"): return
    if not await search_receipt(trip_title, kept[0], choose("All 3", "Участников — 3"), "02-away.png"): return
    if not await search_receipt(host_title, lessons[0], "Aida Karimova", "03-host.png"): return
    if not await click("campaign-save-command", true): return
    var saved := read_slot()
    if not check(saved.SelectedOrganizationId == trip[0].OrganizationId and not saved.PersonalCareer.IsPersonalMode
        and saved.CurrentDate == state.CurrentDate and saved.History == state.History
        and saved.Transactions == state.Transactions and FileAccess.get_sha256(source) == checksum,
        "Archive lookup changed the source, history or ledger"): return
    print("GODOT MANDATE PASS ", choose("EN", "RU"), " 2027 ballot, 2028 paid trip, 2035 trained host, observer privacy, unchanged ledger")
    root.close_requested.emit()
