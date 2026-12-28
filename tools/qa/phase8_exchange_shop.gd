extends "phase73_balance_route.gd"

var stall_window:Window

func item(key:String)->Control:
    return stall_window.find_child("goods-"+key,true,false) as Control

func press_good(key:String)->bool:
    var button:=item(key) as Button
    if not check(button!=null and button.is_visible_in_tree() and not button.disabled,"Missing goods button "+key):return false
    button.grab_focus()
    await process_frame
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=KEY_SPACE
        event.pressed=down
        stall_window.push_input(event)
        await process_frame
    for frame in 6:await process_frame
    return true

func open_shelf()->bool:
    if not await click("nav-culture",true):return false
    var tabs:=node("workshop-tabs") as TabContainer
    if not tabs.is_visible_in_tree() and not await click("read-bench",true):return false
    for i in tabs.get_tab_count():
        tabs.current_tab=i
        for frame in 4:await process_frame
        if node("goods-open").is_visible_in_tree():break
    if not await click("goods-open",true):return false
    stall_window=current_scene.find_child("goods-desk",true,false) as Window
    return await press_good("orders") and await press_good("stall")

func inspect_shelf(file:String)->bool:
    if not await capture(file+".png"):return false
    var box:=Rect2(Vector2.ZERO,stall_window.size)
    for c in stall_window.find_children("goods-stall-*","Control",true,false):
        if c.is_visible_in_tree() and not check(box.grow(1).encloses(c.get_global_rect()),"Shop overflow "+str(c.name)):return false
    return true

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var permit:bool="--permit" in flags
    var empty:bool="--empty" in flags
    if not await open_shelf():return false
    if not check((item("stall-listing")==null)==permit,"Listing offered under the wrong terms"):return false
    if permit:
        if not await inspect_shelf("01-local") or not check(before==read_slot(),"Ordinary shelf changed"):return false
        print("GODOT LOCAL SHELF PASS ",choose("EN","RU"))
        return true
    var forecast:=item("stall-forecast")
    var rent:float=forecast.get_meta("rent")
    if not await press_good("stall-listing"):return false
    if not check(forecast.get_meta("listing") and is_equal_approx(forecast.get_meta("rent"),rent+2.0),
        "No exchange promotion or fee"):return false
    if not await inspect_shelf("01-listing") or not await press_good("stall-sign"):return false
    if not await press_good("close"):return false
    var filed:=await read_pointer_save()
    if not check(filed.FormatVersion==231 and filed.GoodsRuns[0].Stall.Listing.Terms==filed.CoastAgreements.back().Record,
        "Terms or format missing from consignment"):return false
    if not await reload_career() or not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await open_shelf():return false
    var final:=read_slot()
    var paid:Dictionary=final.GoodsRuns[0].Returned
    var extra:String=choose("Listing +","Афиша +")+("0" if empty else "2")
    if not check(extra in item("stall-paid").text and paid.Sold<12 and
        is_equal_approx(paid.Net+paid.Commission+paid.Royalty,paid.Gross) and
        final.GoodsRuns[0].Lots==before.GoodsRuns[0].Lots,"Stock, margin or footfall mismatch"):return false
    if not await inspect_shelf("02-receipt"):return false
    var link:=item("stall-agreement") as Button
    if not check(link!=null and link.text.count("→")==1,"Duplicate receipt arrow"):return false
    if not await press_good("stall-agreement"):return false
    var source:String=filed.CoastAgreements.back().Record.Value
    if not check(node("archive-open-document").get_meta("history_id","")==source.replace("-",""),"Wrong rules behind listing"):return false
    print("GODOT EXCHANGE SHELF PASS ",choose("EN","RU")," empty=",empty," sold=",paid.Sold)
    return true
