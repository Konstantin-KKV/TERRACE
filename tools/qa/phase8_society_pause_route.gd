extends "phase8_society_route.gd"

func run()->void:
    var dir:="terrace-pause-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Unsafe new profile"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Mikhail Orlov") or not await sections():return
    if not await click("society-date-20260710",true) or not await click("society-buy",true):return
    var before:=await read_pointer_save()
    if not check(before.FormatVersion==74 and not before.has("SectionsPausedOn"),"Existing save changed"):return
    if not await click("society-mode",true):return
    if not check(node("society-paused")!=null and node("society-paid")!=null and node("society-date-20260718")==null,
        "An unpaid date was offered or the paid one was hidden"):return
    if not await capture("01-held.png"):return
    var paused:=await read_pointer_save()
    if not check(paused.FormatVersion==101 and paused.SectionsPausedOn==paused.CurrentDate and
        paused.Transactions==before.Transactions and paused.History==before.History,"Unexpected pause effects"):return
    if not await reload_career() or not await click("read-reporting",true) or not await click("press-next",true):return
    var other:=node("trip-HomeTicket") as Button
    if not check(other!=null and other.disabled,"Football overbooked the hall ticket"):return
    if not await capture("02-conflict.png") or not await click("campaign-advance-fixture",true):return
    if not await sections():return
    var stub:=node("society-score") as Label
    if not check(node("society-paused")!=null and stub!=null and
        stub.get_meta("match","")==before.PersonalCareer.SectionPasses[0].Match and
        node("society-buy")==null and text_visible(choose("I was there","Посещение подтверждено")),"Lost the archived event"):return
    if not await capture("03-history.png") or not await click("society-mode",true):return
    if not check(node("society-date-20260718")!=null and node("society-paused")==null,"Calendar did not resume"):return
    if not await click("society-date-20260718",true) or not await click("society-buy",true):return
    if not await capture("04-reopen.png"):return
    var active:=await read_pointer_save()
    if not await reload_career():return
    var saved:=await read_pointer_save()
    if not check(not active.has("SectionsPausedOn") and active.PersonalCareer.SectionPasses==saved.PersonalCareer.SectionPasses and
        saved.PersonalCareer.SectionPasses.size()==2 and saved.PersonalCareer.SectionPasses[0].Result.Entry==0 and
        saved.Transactions.filter(func(t):return t.Category=="Personal: Sporting society ticket").size()==2,"Duplicate or lost bookings"):return
    print("GODOT SECTION PAUSE PASS ",choose("EN","RU")," ",root.size," held=1 football=blocked paid=2 history=1 reload=2")
    root.close_requested.emit()
