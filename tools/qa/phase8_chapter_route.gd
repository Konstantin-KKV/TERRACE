extends "career_path_route.gd"

# Two paths through a new career. All proof comes from ordinary visits and museum records.
func run() -> void:
    var dir := "terrace-album-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe album slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing main menu"): return
    await scene_changed
    await process_frame
    if not await career_open("Aida Karimova") or not await click("read-career-path",true): return
    if not await click("chapter-open",true) or not await capture_folio("01-opening.png",node("chapter-personal")): return
    if not await click("chapter-pause",true) or not await click("chapter-resume",true): return
    var miss := OS.get_cmdline_user_args().has("--miss")
    if not await click("chapter-fixture",true): return
    if not miss and not await click("trip-HomeTicket",true): return
    if not await click("campaign-career-mode",true): return
    for week in 2:
        if not await click("campaign-advance-week",true): return
    if not await click("campaign-career-mode",true) or not await click("read-career-path",true): return
    if not await capture_folio("02-choice.png",node("chapter-personal")): return
    var before := await read_pointer_save()
    if miss:
        if not check(node("chapter-step").get_meta("step","") == "Missed" and node("chapter-file") == null,
            "An absent career earned a record"): return
        if not await click("chapter-leave",true) or not await click("chapter-pass",true): return
        var left := await read_pointer_save()
        if not await reload_career() or not await click("read-career-path",true): return
        if not check(left.Transactions == before.Transactions and left.PassportStamps == before.PassportStamps and
            left.History.any(func(h): return h.Type == "ArchiveProjectLeft") and
            left.History.any(func(h): return h.Type == "ArchiveProposalPassed") and
            not left.History.any(func(h): return h.Type == "ArchiveProjectFiled") and node("chapter-step") == null,
            "Unfinished page, dismissal or consequent evidence drifted"): return
        if not await capture("03-skipped.png"): return
        print("GODOT CHAPTER PASS ",choose("EN","RU")," ",root.size," missed, left and declined")
        root.close_requested.emit()
        return
    if not check(before.FormatVersion >= 77 and before.PersonalCareer.Trips[0].Result == 0 and
        node("chapter-step").get_meta("step","") == "Write" and node("chapter-file") == null,
        "Expected personal visit and unfinished decision"): return
    var museum := OS.get_cmdline_user_args().has("--museum")
    if museum:
        if not await click("chapter-gift",true) or not await click("stub-gift-",true,true): return
        if not await click("stub-donate",true) or not await click("read-career-path",true): return
        if not check(node("chapter-step").get_meta("step","") == "Given","Gift did not reach my album"): return
        if not await click("chapter-file",true): return
        if not check(node("album-gift-proof") != null and node("album-gift-proof").is_visible_in_tree(),
            "Filed album lost the donor's personal receipt"): return
        if not await capture_folio("02-receipt.png",node("album-gift-proof")): return
        if not await click("campaign-career-mode",true): return
        if not await click("nav-museum",true) or not await click("group-chapter-open",true): return
        if not await capture_folio("03-museum.png",node("group-chapter")): return
        if not await click("group-chapter-show",true): return
        if not await capture_folio("04-show.png",node("group-chapter")): return
        if not await click("group-chapter-file",true): return
    else:
        var line := node("chapter-caption") as LineEdit
        var caption := choose("The last song","Последняя песня")
        line.text = caption
        line.text_changed.emit(caption)
        if not await click("chapter-write",true) or not await click("chapter-pause",true): return
    var saved := await read_pointer_save()
    if not check(saved.PassportStamps == before.PassportStamps and saved.Transactions == before.Transactions,
        "Unexpected duplicate admission or money in archive path"): return
    if not await reload_career(): return
    if museum:
        var records: Array = saved.History.filter(func(h): return h.Type == "ArchiveProjectFiled")
        var show: Array = saved.History.filter(func(h): return h.Type == "MuseumExhibitionOpened")
        var gift: Dictionary = saved.PersonalCareer.TicketGifts[0]
        if not check(records.size() == 2 and show.size() == 1 and records[0].RestrictedTo == [] and
            records[0].RelatedEntityIds[4] == gift.Receipt.Value and records[1].RestrictedTo.size() == 1 and
            records[1].RelatedEntityIds[3] == gift.Accession.Value and records[1].RelatedEntityIds[4] == show[0].Id and
            show[0].RelatedEntityIds[1] == gift.Stub.Id,"Mixed private and museum evidence"): return
        if not await click("nav-museum",true): return
        if not check(node("group-chapter-file") == null and node("group-chapter-show") == null,"Repeated filing after reload"): return
        if not await capture_folio("05-restored.png",node("group-chapter")): return
        if not await click("group-chapter-proof",true) or not await click("archive-return-to-source",true): return
        if not check(node("museum-record").get_meta("object_id","") == str(gift.Stub.Id).replace("-",""),
            "The exhibition record did not return to the same piece"): return
    else:
        if not await click("read-career-path",true) or not await click("chapter-resume",true): return
        if not check(saved.PersonalCareer.Keepsakes.size() == 1 and node("chapter-step").get_meta("step","") == "Return" and
            node("chapter-write") == null and node("chapter-file") == null,"A single page completed a two-season album"): return
        if not await capture_folio("03-waiting.png",node("chapter-personal")): return
    print("GODOT CHAPTER PASS ",choose("EN","RU")," ",root.size," museum=",museum)
    root.close_requested.emit()
