extends "career_path_route.gd"

func sections() -> bool:
    if not await click("read-sport",true):return false
    if node("society-filter")==null or not node("society-filter").is_visible_in_tree():
        if not await click("society-switch",true):return false
    return check(node("society-filter")!=null,"Missing society calendar")

func run() -> void:
    var dir := "terrace-section-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Unsafe section profile"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing main menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Mikhail Orlov") or not await sections():return
    var before := await read_pointer_save()
    if not check(not before.PersonalCareer.has("SectionPasses"),"A calendar view changed the career"):return
    if not await click("society-date-20260710",true):return
    if not check(node("society-conflict")!=null and node("society-conflict").is_visible_in_tree(),"Unannounced fixture conflict"):return
    if not await capture("01-football-or-hockey.png") or not await click("society-buy",true):return
    if not check(node("society-paid")!=null,"Ticket was not issued"):return
    var bought := await read_pointer_save()
    if not check(bought.FormatVersion==74 and bought.PersonalCareer.SectionPasses.size()==1 and
        bought.Transactions[-1].Amount==-14 and bought.Transactions[-1].Id==bought.PersonalCareer.SectionPasses[0].Payment,
        "Bad personal debit"):return
    if not await reload_career() or not await click("read-reporting",true) or not await click("press-next",true):return
    var other := node("trip-HomeTicket") as Button
    if not check(other!=null and other.disabled,"Second sport sold an overlapping ticket"):return
    if not await capture("02-football-locked.png") or not await click("campaign-advance-fixture",true):return
    if not await sections():return
    var menu := node("society-history") as OptionButton
    if not check(menu!=null and menu.item_count==2,"Lost first visit"):return
    menu.select(1)
    menu.item_selected.emit(1)
    for i in 6:await process_frame
    var score := node("society-score") as Label
    if not check(score!=null and score.get_meta("match","")==bought.PersonalCareer.SectionPasses[0].Match and
        text_visible(choose("I was there","Посещение подтверждено")),"No dated section score"):return
    if not await capture("03-gate.png"):return
    var second := node("society-filter") as OptionButton
    second.select(2)
    second.item_selected.emit(2)
    for i in 6:await process_frame
    if not check(node("society-date-20260718")!=null and node("society-date-20260728")==null,"Section filter failed"):return
    if not await click("society-buy",true) or not await capture("04-basketball.png"):return
    for i in 2:
        if not await click("campaign-advance-week",true):return
    var settled := await read_pointer_save()
    if not await reload_career():return
    var final := await read_pointer_save()
    var passes: Array=final.PersonalCareer.SectionPasses
    if not check(passes==settled.PersonalCareer.SectionPasses and passes.size()==2 and passes[0].Result.Entry==0
        and passes[1].Result.Entry==0 and passes[1].Cost==11 and passes[0].Section!=passes[1].Section and
        final.Transactions.filter(func(t):return t.Category=="Personal: Sporting society ticket").size()==2,"Bad attendance or payment"):return
    print("GODOT SOCIETY PASS ",choose("EN","RU")," ",root.size," hockey, football excluded, basketball, two receipts and reload")
    root.close_requested.emit()
