extends "matchday_pointer_route.gd"

func run() -> void:
    var isolated := "terrace-culture-year-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path),"Private profile missing."): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Start scene unavailable."): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")): return
    if not await click("nav-records",true) or not await click("read-honours",true): return
    if not check(find_button("honours-record",true) == null,"Invented a first-day award."): return
    if not await capture("01-quiet.png"): return
    if not await click("nav-matchday",true) or not await click("matchday-book-on-ticket-home-banner",true): return
    if not await click("nav-culture",true): return
    var tabs := current_scene.find_child("workshop-tabs",true,false) as TabContainer
    var prepare := current_scene.find_child("chant-prepare",true,false) as Button
    tabs.current_tab = tabs.get_tab_idx_from_control(prepare.get_parent() as Control)
    if not await click("chant-prepare",true): return
    if not await click(choose("Personal career","Личная карьера")): return
    var candidates := current_scene.find_child("career-candidate",true,false) as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with(choose("Aida Karimova","Аида Каримова")):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    if not await click(choose("Begin as Aida Karimova","Начать за: Аида Каримова")): return
    if not await click(choose("To next fixture","К матчу")): return
    if not await click("read-annual",true) or not await capture("02-personal.png"): return
    if not check(find_button("honours-Members",true) == null,"Private group register leaked into career."): return
    if not await click("honours-story",true) or not await capture("02-story.png"): return
    if not await click(choose("Organization mode","Режим группы")) or not await click("nav-records",true): return
    if not await click("read-honours",true): return
    var source := find_button("honours-record",true)
    if not check(source != null,"No citation after the coordinated chant."): return
    var key := str(source.get_meta("source"))
    var save := await read_pointer_save()
    if not check(save.ChantPlans[0].Outcome.HistoryId == key,"Yearbook source is not the coordinated chant."): return
    if not await capture("03-local.png") or not await click("honours-National",true): return
    if not await click("honours-International",true) or not await capture("04-world.png"): return
    if not await click("honours-Members",true) or not await capture("05-credits.png"): return
    var list := current_scene.find_child("honours-index",true,false) as ItemList
    if not check(list != null and list.item_count == 2,"Both actual voices need a credit."): return
    if not await click(choose("Load","Загрузить")) or not await click("nav-records",true): return
    if not await click("read-honours",true): return
    if not check(str(find_button("honours-record",true).get_meta("source")) == key,"Source changed on load."): return
    if not await click("honours-record",true) or not await capture("06-linked.png"): return
    if OS.get_cmdline_user_args().has("--roll-year"):
        if not await click(choose("Personal career","Личная карьера")): return
        for week in 26:
            if not await click(choose("+7 days","+7 дней")): return
        if not await click("read-annual",true): return
        var years := current_scene.find_child("honours-year",true,false) as OptionButton
        if not check(years != null and years.item_count == 2,"Year selector did not roll over."): return
        years.select(1)
        years.item_selected.emit(1)
        await process_frame
        await process_frame
        var closed := current_scene.find_child("honours-index",true,false) as ItemList
        if not check(closed != null and closed.get_item_text(0).begins_with(choose("Winner","Лауреат")),
            "Prior year nomination failed to close."): return
        if not await capture("07-closed.png"): return
    print("GODOT PHASE8 YEARBOOK PASS ",choose("EN","RU"), " ",DisplayServer.window_get_size()," source=",key)
    root.close_requested.emit()
