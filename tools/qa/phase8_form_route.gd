extends "phase8_society_route.gd"

func run()->void:
    var dir:="terrace-form-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Unsafe new profile"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Mikhail Orlov") or not await sections():return
    if not check(node("society-form")==null,"Showed a prior game at career start"):return
    if not await click("society-date-20260710",true) or not await click("society-buy",true):return
    if not await click("campaign-advance-fixture",true) or not await sections():return
    var before:=await read_pointer_save()
    var ticket:Dictionary=before.PersonalCareer.SectionPasses[0]
    if not await click("society-date-20260801",true):return
    var net:=node("society-result-20260704") as Label
    if not check(net!=null and net.text.contains("04.07.26") and node("society-form")!=null and
        node("society-result-20260801")==null and node("society-result-20260710")==null,
        "An unticketed volleyball game disappeared or was treated as my visit"):return
    if not await capture("01-public.png"):return
    if not await click("society-date-20260814",true):return
    var link:=node("society-result-20260710") as Button
    var score:="%d–%d"%[ticket.Result.Home,ticket.Result.Away]
    if not check(link!=null and link.text.contains(score) and link.text.contains(str(int(ticket.Result.Gate))) and
        node("society-result-20260704")==null and node("society-result-20260814")==null,
        "Wrong public score, attendance or sport"):return
    if not await capture("02-mine.png") or not await click("society-result-20260710",true):return
    var stub:=node("society-score") as Label
    if not check(stub!=null and stub.get_meta("match","")==ticket.Match and stub.text.contains(score),
        "The result did not return to its ticket"):return
    if not await capture("03-stub.png") or not await reload_career() or not await sections():return
    if not await click("society-date-20260801",true):return
    if not check(node("society-result-20260704") is Label,"Missing public result on reload"):return
    var after:=await read_pointer_save()
    if not check(after.Transactions==before.Transactions and after.History==before.History and
        after.PersonalCareer.SectionPasses==[ticket],"The results table changed personal history"):return
    if not await click("society-mode",true):return
    if not check(node("society-form")==null and node("society-score")!=null,"Pause leaked form or hid an owned ticket"):return
    print("GODOT SECTION FORM PASS ",choose("EN","RU")," ",root.size," public=1 paid=1 linked=1 reload=1")
    root.close_requested.emit()
