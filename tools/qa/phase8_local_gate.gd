extends "phase8_sandbox_budget.gd"

func run()->void:
    var profile:="terrace-gate-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private profile missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var big:=OS.get_cmdline_user_args().has("--expanded")
    var menu:="res://StartScene.tscn"
    change_scene_to_file(menu)
    await scene_changed
    await process_frame
    if not await click("sandbox-open",true):return
    var seats:=named_control("sandbox-allocation") as OptionButton
    if not check(seats!=null and seats.is_visible_in_tree() and seats.selected==0,"Legacy allocation changed"):return
    for side in [1,2,3,0]:
        await set_choice("allocation",2 if big else 1)
        await set_choice("end",side)
    if not check(seats.selected==(2 if big else 1),"Seat terms lost on changing clubs"):return
    if not await click("sandbox-check",true):return
    var notice:=(named_control("sandbox-note") as Label).text
    if not check(("5/2/2" if big else "2/1/1") in notice,"No home inventory "+notice):return
    if not await capture("01-allocation.png") or not await click("sandbox-play",true):return
    for i in 12:await process_frame
    if not await click("nav-matchday",true) or not await click("matchday-book-on-ticket-home-banner",true):return
    if not await click("end-group-level",true):return
    var paid:=await read_pointer_save()
    var home:=named_control("end-group-seats")
    if not check(home!=null and int(home.get_meta("level"))==1 and cash(paid)==570 and
        int(paid.FormatVersion)==291 and paid.History.filter(func(h):return h.Type=="LocalTicketAllocation").size()==4,
        "Home exchange changed the debit or register"):return
    if not await capture_folio("02-held.png",home):return
    if not await click(choose("24 Jul","24 июля"),false,true):return
    if not await click(choose("Bookings, partners and designs for any fixture  →","Бронь, партнёры и эскизы по матчам  →")):return
    if not await click("matchday-book-in-details-away-rail",true):return
    var before:=await read_pointer_save()
    if not check(cash(before)==480 and before.has("GuestSectors"),"Missing visiting pool"):return
    var queue:Dictionary=before.GuestSectors[0]
    if not check(queue.Capacity==(8 if big else 2) and queue.Release==("2026-07-19" if big else "2026-07-22") and
        queue.Orders[0].Guaranteed==(2 if big else 1) and queue.Orders[0].Requested==2,"Wrong pool "+str(queue)):return
    if not await click("guest-platform-exchange",true):return
    if not await capture_folio("03-guests.png",named_control("guest-platform")):return
    var final:=await read_pointer_save()
    if not check(cash(final)==480 and final.GuestSectors[0].Orders[0].has("Platform"),"Missing exchange"):return
    change_scene_to_file(menu)
    await scene_changed
    await process_frame
    if not await click("start-continue",true):return
    for frame in 20:await process_frame
    if not check(final==await read_pointer_save(),"Ticket terms did not survive load"):return
    for i in 4:
        if not await click("campaign-advance-week",true):return
    var later:=await read_pointer_save()
    var plans:Array=later.MatchdayPlans.filter(func(p):return p.OrganizationId==later.SelectedOrganizationId)
    if not check(plans.size()==2 and plans.all(func(p):return p.Outcome.AttendeeIds.size()==2),
        "Released seat or entry lost"):return
    print("GODOT LOCAL GATES PASS ",choose("EN","RU")," ",root.size," expanded=",big," free swaps=2 booked=170 scans=4")
    root.close_requested.emit()
