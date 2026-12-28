extends "phase8_sandbox_route.gd"

func cash(data:Dictionary)->float:
    for org in data.Organizations:
        if org.Id==data.SelectedOrganizationId:return float(org.Cash)
    return -1

func run() -> void:
    var profile:="terrace-price-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private profile missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var tight:=OS.get_cmdline_user_args().has("--tight")
    var menu:="res://StartScene.tscn"
    change_scene_to_file(menu)
    await scene_changed
    await process_frame
    if not await click("sandbox-open",true):return
    field("cash").text="180"
    await set_choice("difficulty",4 if tight else 1)
    if not await click("sandbox-check",true):return
    var notice:=(named_control("sandbox-note") as Label).text
    if not check((choose("Short by 75","Не хватает 75") if tight else choose("Left 52.5","Останется 52,5")) in notice,"Bad opening "+notice):return
    if not await capture("01-opening.png") or not await click("sandbox-play",true):return
    for i in 12:await process_frame
    if not await click("nav-matchday",true) or not await click("matchday-book-on-ticket-home-banner",true):return
    var paid:=await read_pointer_save()
    if not check(cash(paid)==(60.0 if tight else 120.0),"Home price changed "+str(cash(paid))):return
    if not await click(choose("24 Jul","24 июля"),false,true):return
    if not await click(choose("Bookings, partners and designs for any fixture  →","Бронь, партнёры и эскизы по матчам  →")):return
    var rail:=find_button("matchday-book-in-details-away-rail",true)
    if not check(rail!=null and rail.disabled==tight,"Unexpected rail option"):return
    if tight:
        var reason:=choose("Short by 75","Не хватает 75")
        if not check(reason in rail.tooltip_text and "135" in rail.tooltip_text and "60" in rail.tooltip_text and
            rail.tooltip_text==rail.accessibility_description,"Missing cost or reason "+rail.tooltip_text):return
        if not await capture_folio("02-quote.png",rail) or not await click("matchday-review-shortfall",true):return
        var item:=named_control("cashbook-block-trip") as Label
        if not check(item!=null and item.is_visible_in_tree() and reason in item.text and "cannot afford" not in item.text,"Cashbook lost the actual shortfall"):return
        if not await capture_folio("03-budget.png",item) or not await click("cashbook-open-trip",true):return
        if not check(paid==await read_pointer_save(),"Examining the shortfall changed the game"):return
    else:
        if not await click("matchday-book-in-details-away-rail",true):return
        if not await capture("02-paid.png"):return
    var final:=await read_pointer_save()
    var plans:Array=final.MatchdayPlans.filter(func(p):return p.OrganizationId==final.SelectedOrganizationId)
    if not check(cash(final)==(60.0 if tight else 52.5) and plans.size()==(1 if tight else 2),"Wrong payment ledger"):return
    change_scene_to_file(menu)
    await scene_changed
    await process_frame
    if not await click("start-continue",true):return
    for frame in 20:await process_frame
    if not check(final==await read_pointer_save(),"Price preset did not survive load"):return
    print("GODOT QUOTE PASS ",choose("EN","RU")," ",root.size," tight=",tight," plans=",plans.size()," cash=",cash(final))
    root.close_requested.emit()
