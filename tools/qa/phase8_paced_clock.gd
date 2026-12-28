extends "phase7_decision_route.gd"

func reason() -> String:
    return str(node("campaign-advance-decision").get_meta("stop_reason", ""))

func select_pace(fast: bool) -> bool:
    if not await click("campaign-decision-journal", true):return false
    var menu := (node("campaign-decision-journal") as MenuButton).get_popup()
    var target := choose("Up to four", "До четырёх") if fast else choose("Up to one", "До одного")
    for i in menu.item_count+1:
        var index := menu.get_focused_item()
        if index>=0 and menu.get_item_text(index).begins_with(target):
            await step(KEY_ENTER)
            for frame in 4:await process_frame
            return true
        await step(KEY_UP)
    return check(false,"Cannot start clock "+target)

func wait_at_stop(topic: String) -> bool:
    var end:=Time.get_ticks_msec()+25000
    while reason()=="Running" and Time.get_ticks_msec()<end:await process_frame
    print("CLOCK STOP ",reason()," ",(node("campaign-status") as Label).text)
    return check(reason()==topic,"Expected "+topic+" instead of "+reason())

func run() -> void:
    var dir := "terrace-paced-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Not isolated"):return
    var personal:=OS.get_cmdline_user_args().has("--personal")
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    await process_frame
    if personal:
        if not await career_open("Nikita Lebedev"):return
    elif not await click("start-new",true):return
    var original:=await read_pointer_save()
    var first:=(node("campaign-date-record") as Label).text
    if not await select_pace(false):return
    var end:=Time.get_ticks_msec()+6000
    while (node("campaign-date-record") as Label).text==first and reason()=="Running" and Time.get_ticks_msec()<end:await process_frame
    var clock:=node("campaign-advance-decision") as Button
    if not check(reason()=="Running" and "×1" in clock.text,"Clock did not start "+reason()):return
    if not await capture("01-run.png"):return
    if personal:
        await step(KEY_SPACE)
    else:
        var mouse:=InputEventMouseButton.new()
        mouse.position=clock.get_global_rect().get_center()
        mouse.button_index=MOUSE_BUTTON_LEFT
        mouse.pressed=true
        root.push_input(mouse)
        await process_frame
        mouse.pressed=false
        root.push_input(mouse)
        await process_frame
    if not await wait_at_stop("Paused"):return
    await create_timer(1.2).timeout
    var stopped:=await read_pointer_save()
    if not check(stopped.CurrentDate=="2026-07-02","Pause skipped or repeated a day "+stopped.CurrentDate):return
    if not await reload_career() or not check(stopped==await read_pointer_save(),"Reload changed paused state"):return
    if not await select_pace(true):return
    var topic:="PersonalTicket" if personal else "GroupBooking"
    if not await wait_at_stop(topic):return
    if not check((node("campaign-status") as Label).text.begins_with(choose("Days elapsed: 7 ","Прошло дней: 7 ")),
        "Stop report should cover all seven days of this run"):return
    if not await capture("02-deadline.png"):return
    var due:=await read_pointer_save()
    if not check(due.CurrentDate=="2026-07-09","Wrong ticket day "+due.CurrentDate):return
    if not await select_pace(true) or not await wait_at_stop(topic):return
    if not check(due==await read_pointer_save(),"Running again bypassed deadline or charged money"):return
    if not personal:
        if not await click("matchday-book-on-ticket-home-banner",true):return
        if not await select_pace(true) or not await wait_at_stop("Match"):return
        var resolved:=await read_pointer_save()
        var plans:Array=resolved.MatchdayPlans.filter(func(p):return p.OrganizationId==NORTH)
        if not check(resolved.CurrentDate=="2026-07-10" and plans.size()==1 and plans[0].Outcome!=null and
            team(resolved).Cash==team(due).Cash-80,"Expected one paid, settled banner"):return
        if not await capture("03-result.png"):return
    print("GODOT PACED PASS ",choose("EN","RU")," ",root.size," ",topic," ",original.CurrentDate," / ",stopped.CurrentDate," / ",due.CurrentDate)
    root.close_requested.emit()
