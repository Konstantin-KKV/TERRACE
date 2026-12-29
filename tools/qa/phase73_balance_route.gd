extends "phase72_office_route.gd"

# --capacity uses a paid full-party booking with a skilled coordinator already serving.
func run() -> void:
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-balance-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe decision slot"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate decision"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign", "Продолжить кампанию")): return
    var limit := Time.get_ticks_msec() + 60000
    var target := "nav-group" if OS.get_cmdline_user_args().has("--capacity") else "read-membership"
    while find_button(target,true) == null and Time.get_ticks_msec() < limit: await process_frame
    if not check(find_button(target,true) != null,"The selected campaign never loaded"): return
    for frame in 4: await process_frame
    var before := read_slot()
    var large_type:=OS.get_cmdline_user_args().has("--large-ui")
    if large_type:
        root.content_scale_factor=1.25
        for frame in 10:await process_frame
        if not check(is_equal_approx(root.content_scale_factor,1.25),"Scale was not applied"):return
    print("REVIEW SCALE ",root.content_scale_factor," · ",root.size)
    if OS.get_cmdline_user_args().has("--capacity"):
        if not await capacity(before): return
    else:
        if not await contribution(before): return
    if large_type and not check(is_equal_approx(root.content_scale_factor,1.25),"Lost 125% scale"):return
    if not check(FileAccess.get_sha256(source) == checksum,"Source slot changed"): return
    print("GODOT BALANCE PASS ",choose("EN","RU"), " ",before.CurrentDate, " ",root.size)
    root.close_requested.emit()

func capacity(before: Dictionary) -> bool:
    var owner: String = before.SelectedOrganizationId
    var original: Dictionary = before.Organizations.filter(func(o): return o.Id == owner)[0]
    var pending: Dictionary = before.MatchdayPlans.filter(func(p): return p.OrganizationId == owner and p.get("Outcome") == null and p.get("Cancellation") == null).back()
    if not await click("nav-group", true): return false
    var register := node("group-register") as FoldableContainer
    if not check(register != null,"Missing register"): return false
    register.folded = false
    for frame in 4: await process_frame
    if not await click("group-register-page-1",true): return false
    for frame in 3: await process_frame
    var preview := node("office-forecast") as Label
    if not check(preview != null and node("office-work") != null and node("office-receipt") != null,
        "Missing crew forecast or paid receipt"): return false
    var confirmed := int(preview.get_meta("confirmed"))
    var held := mini(int(pending.Capacity),int(preview.get_meta("eligible")))
    var council := int(preview.get_meta("council"))
    if not check(council < confirmed and confirmed < held, "Need a real staffed but unresolved trip"): return false
    if not await capture_folio("01-register.png",node("office-composition")): return false
    if not await click("nav-matchday",true): return false
    for frame in 4: await process_frame
    var party := node("travel-party") as Label
    if not check(party != null and party.is_visible_in_tree() and str(confirmed) in party.text, "No passenger preview"): return false
    if not await capture_folio("02-booking.png",party): return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true): return false
    if not await reload_career() or not await click("campaign-save-command",true): return false
    var after := read_slot()
    var group: Dictionary = after.Organizations.filter(func(o): return o.Id == owner)[0]
    var visit: Dictionary = after.MatchdayPlans.filter(func(p): return p.Id == pending.Id)[0].Outcome
    var evidence: Array = after.History.filter(func(h): return visit.HistoryId in h.RelatedEntityIds)
    var miss: Array = evidence.filter(func(h): return h.Type == "RotaUncovered")
    var worked: Array = evidence.filter(func(h): return h.Type == "RotaDelivered")
    if not check(group.Cash == original.Cash and worked.size() == 1 and miss.size() == 1
        and visit.AttendeeIds.size() == confirmed and worked[0].RelatedEntityIds[1] in visit.AttendeeIds
        and miss[0].RelatedEntityIds.size() - 2 == held - confirmed, "Delivered work, shortage or payment mismatch"): return false
    if not await click("nav-records", true) or not await click("cashbook-archive-index", true): return false
    var search := node("archive-search") as LineEdit
    var term := choose("Paid places went unused","Не удалось подтвердить")
    search.text = term
    search.text_changed.emit(term)
    for frame in 5: await process_frame
    var detail := node("archive-selected-detail") as Label
    if not check(detail != null and term in detail.text, "Missing shortage in archive"): return false
    print("CAPACITY ", council," -> ",confirmed," of ",held," cash ",group.Cash," ",detail.text)
    return await capture_folio("03-shortfall.png",node("archive-desk"))

# --Journey is the specialist slot. --Archive accepts a veteran request from a
# prior acquaintance. --Edition volunteers to help with a first publication.
func contribution(before: Dictionary) -> bool:
    var topic := ""
    for name in ["Journey","Archive","Edition"]:
        if OS.get_cmdline_user_args().has("--" + name): topic = name
    if not check(not topic.is_empty(),"Name a contribution topic"): return false
    if not await click("read-membership",true): return false
    for frame in 5: await process_frame
    var button := node("contribution-" + topic) as Button
    if not check(button != null and not button.disabled and button.is_visible_in_tree(),"No contribution " + topic): return false
    var guest := str(button.get_meta("guest"))
    var source := str(button.get_meta("source"))
    var asked := bool(button.get_meta("requested"))
    # Godot parses all JSON numbers as float. Array.has compares exact variants.
    var skill := float(button.get_meta("skill"))
    var old: Dictionary = before.Characters.filter(func(c): return c.Id == guest)[0]
    if not check(asked == (topic == "Archive") and not skill in old.Skills,"Wrong request or existing skill"): return false
    var photo := node("contribution-photo")
    if not check(photo != null and photo.size.y > 50 and photo.size.y < 500,"Unreadable project"): return false
    if not await capture_folio("01-project.png",node("contribution-desk")): return false
    if not await click("contribution-" + topic,true): return false
    if not await click("campaign-save-command",true) or not await reload_career(): return false
    if not await click("campaign-save-command",true) or not await click("read-membership",true): return false
    var after := read_slot()
    var c: Dictionary = after.PersonalCareer
    var pupil: Dictionary = after.Characters.filter(func(p): return p.Id == guest)[0]
    var expected := "PersonalRequestAnswered" if asked else "PersonalProjectOffered"
    var proof: Array = after.History.filter(func(h): return h.Type == expected and guest in h.RelatedEntityIds)
    if not check(proof.size() == 1 and proof[0].RestrictedTo == [] and source in proof[0].RelatedEntityIds,
        "Expected one private project receipt"): return false
    var pair: Array = after.Memories.filter(func(m): return m.HistoricalEventId == proof[0].Id)
    var entry: Dictionary = c.Commitments[-1]
    for frame in 3: await process_frame
    print("SAVED LESSON pair=",pair.size()," skill=",skill," in ",pupil.Skills," hours=",entry.Hours," evidence=",entry.Subject == source,
        " guest=",entry.Counterpart.Value == guest," delta=",c.Commitments.size() - before.PersonalCareer.Commitments.size(),
        " offices=",after.Organizations == before.Organizations," money=",after.Transactions == before.Transactions,
        " repeated=",node("contribution-" + topic) != null)
    if not check(pair.size() == 2 and skill in pupil.Skills and entry.Hours == 2 and entry.Subject == source
        and entry.Counterpart.Value == guest and c.Commitments.size() == before.PersonalCareer.Commitments.size() + 1
        and after.Organizations == before.Organizations and after.Transactions == before.Transactions
        and node("contribution-" + topic) == null, "Skill, papers, office or money changed unexpectedly"): return false
    var receipt := node("contribution-receipt") as Label
    if not check(receipt != null and pupil.Name in receipt.text, "Project vanished after reload"): return false
    if not await capture_folio("02-reopened.png",receipt): return false
    if not await click("read-career-path",true) or not await click("career-path-Groups",true): return false
    if not check(current_record() == entry.RecordId.Value, "Diary did not reopen the latest lesson"): return false
    print("CONTRIBUTION ",topic," ",pupil.Name," hours ", entry.Hours," request ",asked," proof ",source)
    if not await capture_folio("03-diary.png",node("career-path-detail")): return false
    if not await click("contribution-source",true): return false
    return check(current_record() == source, "Lesson did not lead to its original dated evidence")
