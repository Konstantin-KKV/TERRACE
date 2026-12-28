extends "phase8_exchange_shop.gd"

func art_part(key:String)->Control:
    return stall_window.find_child(key,true,false) as Control

func art_press(key:String)->bool:
    var act:=art_part(key) as Button
    if not check(act!=null and act.is_visible_in_tree() and not act.disabled,"Missing project key "+key):return false
    act.grab_focus()
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=KEY_SPACE
        event.pressed=down
        stall_window.push_input(event)
        await process_frame
    for i in 12:await process_frame
    return true

func on_rail(title:String)->bool:
    var list:=art_part("project-index") as OptionButton
    for i in list.item_count:
        if list.get_item_text(i).begins_with(title):
            list.select(i)
            list.item_selected.emit(i)
            for frame in 6:await process_frame
            return true
    return check(false,"Missing version "+title)

func check_showing(name:String,report:String)->bool:
    if not await art_press("project-history"):return false
    var bounds:=Rect2(Vector2.ZERO,stall_window.size)
    for c in stall_window.find_children("art-*","Control",true,false):
        if c.is_visible_in_tree() and not check(bounds.grow(1).encloses(c.get_global_rect()),
            "Clipped control "+str([c.name,c.get_global_rect(),bounds])):return false
    var diagram:=OS.get_cmdline_user_args().has("--without-local-kit")
    if not check(art_part("art-deployed").get_meta("report","")==report.replace("-","") and
        art_part("art-deployed").get_meta("diagram",not diagram)==diagram and
        art_part("art-deployed").get_meta("preview_venue","?")==("" if diagram else "compact-english") and
        (choose("diagram","схема") in (art_part("art-address") as Label).text)==diagram and
        art_part("art-deployed").get_meta("revision",0)==1 and
        art_part("art-deployed").get_meta("coverage",0.0)==1.0 and
        "North Bank Ground" in (art_part("art-address") as Label).text and
        "Red Stars" in (art_part("art-occasion") as Label).text and
        (art_part("art-crew") as Label).text.length()>5,"Wrong report or place"):return false
    return await capture(name+".png")

func capacity(before:Dictionary)->bool:
    if not await click("nav-culture",true):return false
    var tabs:=node("workshop-tabs") as TabContainer
    if not tabs.is_visible_in_tree() and not await click("read-bench",true):return false
    if not await click("design-projects",true):return false
    stall_window=current_scene.find_child("project-register",true,false) as Window
    if not check(stall_window!=null,"Missing edition library"):return false
    var paid:Dictionary=before.Choreographies[0]
    var rail:Dictionary=paid.SecondSector
    if not await on_rail("Columns   /   r2"):return false
    if not check(not art_part("project-history").is_visible_in_tree(),"New revision borrowed a showing"):return false
    if not await on_rail("North   /   r1") or not await check_showing("01-primary",paid.Outcome.HistoryId):return false
    var crew:String=art_part("art-crew").text
    if not await art_press("project-history") or not await on_rail("Columns   /   r1"):return false
    var source:String=rail.Deployment.HistoryId.Value
    if not await check_showing("02-side",source):return false
    var stock:String=art_part("art-copies").text
    if not check("Aida Karimova" in art_part("art-crew").text and "Mikhail Orlov" in crew and rail.ItemIds[0].left(8).to_upper() in stock and
        rail.ItemIds[1].left(8).to_upper() in stock and "Mikhail Orlov" in art_part("project-credit").text,
        "Copied primary crew or lost serial "+stock):return false
    if not await art_press("art-report"):return false
    var archive:=node("archive-open-document")
    if not check(archive!=null and archive.get_meta("history_id","")==source.replace("-",""),"Wrong report link"):return false
    if not await capture_folio("03-report.png",archive):return false
    return check(before==await read_pointer_save(),"Inspecting the rail altered the campaign")
