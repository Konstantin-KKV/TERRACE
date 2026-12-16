extends "career_path_route.gd"

func show_sheet(anchor: Control, file: String) -> bool:
    for frame in 7: await process_frame
    var viewport := anchor.get_parent()
    while viewport != null and not viewport is ScrollContainer:
        viewport = viewport.get_parent()
    if viewport is ScrollContainer:
        viewport.scroll_vertical += roundi(anchor.global_position.y - viewport.global_position.y) - 10
        await process_frame
    return await capture(file + ".png")

func signed_id() -> String:
    var file := node("archive-open-document")
    return str(file.get_meta("history_id","")) if file != null and file.is_visible_in_tree() else ""

func run() -> void:
    var isolated := "terrace-press-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path),"Private profile missing."): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Start scene unavailable."): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")): return
    if not await click("nav-matchday",true) or not await click("matchday-book-on-ticket-home-banner",true): return
    if not await click(choose("Bookings, partners and designs for any fixture","Бронь, партнёры и эскизы по матчам"),false,true): return
    var partner := node("matchday-display-partner-picker") as OptionButton
    partner.select(0)
    partner.item_selected.emit(0)
    var picker := node("matchday-layout-picker") as OptionButton
    for i in picker.item_count:
        if str(picker.get_item_metadata(i)) == "card-stripes":
            picker.select(i)
            picker.item_selected.emit(i)
            break
    await process_frame
    if not await click("matchday-choreography-commit",true): return
    if not await click("nav-culture",true): return
    var tabs := node("workshop-tabs") as TabContainer
    var prepare := node("chant-prepare") as Button
    tabs.current_tab = tabs.get_tab_idx_from_control(prepare.get_parent() as Control)
    if not await click("chant-prepare",true): return
    if not await click(choose("To next fixture","К матчу")): return
    if not await click("nav-records",true) or not await click("read-newspaper",true): return
    var proposal := find_button("official-cite-",true,true)
    if not check(proposal != null and "?" in (node("official-prompt") as Label).text,"Missing a question or a verifiable citation."): return
    var event := str(proposal.name).trim_prefix("official-cite-")
    if not await show_sheet(node("official-account"),"01-offer"): return
    if not await click("official-next",true): return
    if not check(find_button("official-cite-",true,true) == null, "A failed display is not an achievement."): return
    if not await click("official-next",true) or not await click("official-cite-"+event,true): return
    for frame in 6: await process_frame
    var receipt := signed_id()
    if not check(not receipt.is_empty() and receipt != event and find_button("official-source-"+event,true) != null,"The reply did not open its own archive record."): return
    var reference := find_button("official-proof-",true,true)
    var copy := (node("archive-selected-detail") as Label).text
    if not check(reference != null and choose("We fell short.","Мы не справились.") in copy and "90" in copy,"Missing archived copy or proof."): return
    var proof := str(reference.name).trim_prefix("official-proof-")
    if not await show_sheet(node("archive-open-document"),"02-reply"): return
    if not await click("official-proof-"+proof,true) or not check(signed_id() == proof,"Wrong completed work."): return
    if not await click("campaign-save-command",true) or not await reload_career(): return
    if not await click("nav-records",true) or not await click("read-newspaper",true): return
    if not check(find_button("official-answer-",true,true) == null and find_button("news-record-"+receipt,true) != null,"A reloaded edition lost the response or allowed an immediate duplicate."): return
    if not await show_sheet(node("official-account"),"03-reloaded"): return
    if not await click("news-record-"+receipt,true) or not check(signed_id() == receipt,"Wrong reply on reload."): return
    if not await click("official-source-"+event,true) or not check(signed_id() == event,"Rewritten subject."): return
    if not await click("archive-open-news-desk",true): return
    if not check(find_button("news-record-"+event,true) != null and find_button("news-record-"+receipt,true) == null and node("official-account") == null, "Old clipping gained a later response or live audience."): return
    if not check(find_button("news-directory",true)==null,"An old clipping opened today's profiles"):return
    if not await click("news-return-to-current",true) or not await click("news-directory",true):return
    if not await click("profile-Group",true) or not await show_sheet(node("profile-title"),"04-owner"):return
    if not await click("profile-source-"+receipt,true) or not check(signed_id()==receipt,"Wrong official owner"):return
    print("GODOT PHASE8 OFFICIAL PRESS PASS ",choose("EN","RU"), " ",DisplayServer.window_get_size()," source=",event," proof=",proof," reply=",receipt)
    root.close_requested.emit()
