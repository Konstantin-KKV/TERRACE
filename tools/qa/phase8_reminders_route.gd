extends "phase7_decision_route.gd"

var menu:PopupMenu

func open_list()->bool:
    if not await click("campaign-decision-journal",true):return false
    menu=(node("campaign-decision-journal") as MenuButton).get_popup()
    for frame in 4:await process_frame
    return check(menu.visible,"Journal did not open")

func find_line(book:PopupMenu, label:String)->int:
    for i in book.item_count:
        if label in book.get_item_text(i):return i
    return -1

func target(book:PopupMenu,label:String,key:=KEY_ENTER)->bool:
    var id:=find_line(book,label)
    if not check(id>=0,"Missing item "+label):return false
    for i in book.item_count+2:
        if book.get_focused_item()==id:break
        await step(KEY_UP)
    if not check(book.get_focused_item()==id,"Could not focus "+label):return false
    await step(key)
    await create_timer(0.35).timeout
    return true

func run() -> void:
    var dir := "terrace-reminders-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Not isolated"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    await process_frame
    if not await click("start-new",true) or not await click("hq-rent-room",true):return
    var pay:=choose("Group payments","Платежи группы")
    var booking:=choose("Group booking","Бронь группы")
    var dismiss:=choose("Hide a reminder","Скрыть напоминание")
    var restore:=choose("Restore reminders","Вернуть напоминания")
    var quiet:=choose("Deadlines and results only","Только сроки и итоги")
    var bundle:=choose("Reminders ·","Напоминания ·")
    var paid:=await read_pointer_save()
    if not check(paid.HeadquartersCharges.size()==2,"No real rent postings"):return
    if not await open_list():return
    if not check(find_line(menu,booking)>=0,"Missing travel deadline"):return
    if not await target(menu,dismiss,KEY_RIGHT):return
    var sub:=menu.get_node_or_null("journal-dismiss") as PopupMenu
    if not check(sub!=null and sub.visible and find_line(sub,pay)>=0 and find_line(sub,booking)<0,"A deadline could be dismissed"):return
    if not await target(sub,pay):return
    if not await open_list():return
    if not check(find_line(menu,restore)>=0 and find_line(menu,pay)<0 and find_line(menu,booking)>=0,"Dismissal affected deadline"):return
    if not await capture("01-hidden.png") or not await target(menu,restore):return
    if not await open_list() or not await target(menu,booking):return
    if not await click("matchday-book-on-ticket-home-banner",true):return
    var booked:=await read_pointer_save()
    if not check(team(booked).Cash==team(paid).Cash-80,"Journal did not open the correct match payment"):return
    if not await open_list() or not await target(menu,bundle,KEY_RIGHT):return
    sub=menu.get_node_or_null("journal-scheduled") as PopupMenu
    if not check(sub!=null and sub.visible and sub.item_count>=2 and find_line(sub,pay)>=0 and find_line(sub,booking)<0,"No summary of planned costs and dates"):return
    if not await capture("02-plans.png") or not await target(sub,pay):return
    if not check(node("cashbook-spendable")!=null and node("cashbook-spendable").is_visible_in_tree(),"Rent link did not open the cashbook"):return
    if not await open_list() or not await target(menu,quiet):return
    if not check(booked==await read_pointer_save(),"Changing reminders edited the campaign"):return
    if not await reload_career() or not await open_list():return
    var item:=find_line(menu,quiet)
    if not check(item>=0 and menu.is_item_checked(item) and find_line(menu,bundle)<0 and find_line(menu,booking)>=0,"Quiet filter lost or masked a deadline"):return
    if not await capture("03-quiet.png"):return
    await step(KEY_ESCAPE)
    await create_timer(0.35).timeout
    if not await click("campaign-advance-decision",true):return
    var after:=await read_pointer_save()
    if not check(after.CurrentDate=="2026-07-10" and after.HeadquartersCharges.size()==3 and team(after).Cash==team(booked).Cash-15,
        "Quiet filter suppressed payment or match"):return
    if not await open_list():return
    if not check(find_line(menu,choose("Result","Итог"))>=0,"Quiet filter hid the match result"):return
    if not await target(menu,quiet):return
    print("GODOT REMINDERS PASS ",choose("EN","RU")," ",root.size," rent=15 show=80 posted=",after.HeadquartersCharges.size())
    root.close_requested.emit()
