extends "career_path_route.gd"

func archive() -> bool:
    if not await click("nav-records",true):return false
    for frame in 5:await process_frame
    if node("archive-search").is_visible_in_tree():return true
    if find_button("cashbook-archive-index",true)!=null:return await click("cashbook-archive-index",true)
    return await click("read-archive",true)

func opened() -> String:
    return str(node("archive-open-document").get_meta("history_id",""))

func pinned() -> bool:
    return bool(node("archive-bookmark").get_meta("marked",false))

func filtered() -> bool:
    return bool(node("archive-bookmarks").get_meta("filter_active",false))

func run() -> void:
    var profile:="terrace-paper-tabs-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private profile missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var menu:="res://StartScene.tscn"
    change_scene_to_file(menu)
    await scene_changed
    await process_frame
    if not await click("start-new",true) or not await click("hq-rent-room",true):return
    var initial:=await read_pointer_save()
    var original:=FileAccess.get_sha256(save_path)
    if not await archive():return
    var field:=node("archive-search") as LineEdit
    var term:=choose("Campaign started","Начало кампании")
    field.text=term
    field.text_changed.emit(term)
    for frame in 5:await process_frame
    var first:=opened()
    if not check(not first.is_empty() and not pinned(),"No localized opening history"):return
    if not await click("archive-bookmark",true) or not await click("archive-bookmarks",true):return
    if not check(filtered() and pinned() and opened()==first,"Search selection did not survive filtering"):return
    if not await capture_folio("01-book.png",node("archive-desk")):return
    if not await click("read-receipts",true) or not await click("ledger-open-record",true):return
    if not check(not filtered() and not pinned() and opened()!=first,"A real receipt did not bypass the bookmark filter"):return
    if not await click("archive-restore-index",true):return
    for frame in 6:await process_frame
    if not check(filtered() and pinned() and opened()==first and field.text==term and node("archive-records").has_focus(),
        "Lost filter, query or exact selection on return"):return
    if not await capture_folio("02-return.png",node("archive-desk")):return
    if not await click("nav-overview",true) or not select_group("Railway Terrace Group") or not await archive():return
    if not check(not filtered() and "· 0" in (node("archive-bookmarks") as Button).text,"Another group saw private bookmarks"):return
    if not await click("archive-bookmarks",true) or not check(opened().is_empty(),"Empty filter offered another group's article"):return
    if not check(FileAccess.get_sha256(save_path)==original,"Bookmarks rewrote the campaign"):return
    change_scene_to_file(menu)
    await scene_changed
    await process_frame
    if not await click("start-continue",true):return
    for i in 20:await process_frame
    if not await archive() or not await click("archive-bookmarks",true):return
    var entries:=node("archive-records") as ItemList
    if not check(filtered() and pinned() and entries.item_count==1 and opened()==first,"Bookmark did not survive restart"):return
    if not await click("archive-bookmark",true):return
    if not check(filtered() and opened().is_empty() and not entries.is_item_selectable(0),"Unpin left a stale selection"):return
    if not await capture_folio("03-empty.png",node("archive-desk")):return
    if not await click("archive-clear-filters",true) or not check(not filtered() and not opened().is_empty(),"Reset did not restore the register"):return
    if not check(initial==await read_pointer_save(),"Playback changed the save"):return
    print("GODOT ARCHIVE BOOKMARK PASS ",choose("EN","RU")," ",root.size," ",first)
    root.close_requested.emit()
