extends "phase8_exchange_shop.gd"

func select_plate(key:String,index:int)->bool:
    var field:=item(key) as OptionButton
    if not check(field!=null and index<field.item_count,"Missing field "+key):return false
    field.select(index)
    field.item_selected.emit(index)
    for frame in 4:await process_frame
    return true

func press_frame(file:String)->bool:
    if not await capture(file+".png"):return false
    var bounds:=Rect2(Vector2.ZERO,stall_window.size)
    for c in stall_window.find_children("goods-sign-*","Control",true,false):
        if c.is_visible_in_tree() and not check(bounds.grow(1).encloses(c.get_global_rect()),
            "Mark control clipped "+str([c.name,c.get_global_rect(),bounds])):return false
    return true

func set_caption(text:String)->void:
    var title:=item("sign-name") as LineEdit
    title.text=text
    title.text_changed.emit(text)
    for frame in 4:await process_frame

func capacity(before:Dictionary)->bool:
    if not await click("nav-culture",true):return false
    var tabs:=node("workshop-tabs") as TabContainer
    if not tabs.is_visible_in_tree() and not await click("read-bench",true):return false
    for i in tabs.get_tab_count():
        tabs.current_tab=i
        for frame in 4:await process_frame
        if node("goods-open").is_visible_in_tree():break
    if not await click("goods-open",true):return false
    stall_window=current_scene.find_child("goods-desk",true,false) as Window
    if not check(stall_window!=null,"Missing goods desk"):return false
    if not await select_plate("kind",2) or not await select_plate("qty",1):return false
    if not await press_good("identity"):return false
    var result:=item("sign-outcome") as Label
    if not check(result!=null and result.get_meta("version",0)==1 and "Steps" in result.text,
        "Expected the existing group impression"):return false
    if not await press_good("sign-club"):return false
    await set_caption("Bridge Gate")
    if not check((item("sign-vote") as Button).disabled and (item("sign-rights") as Button).disabled,
        "Could reuse the group drawing"):return false
    if not await select_plate("sign-source",1) or not await press_frame("01-edition"):return false
    if not await press_good("sign-rights") or not await press_good("sign-vote"):return false
    if not check(result.get_meta("accepted",false) and "Bridge Gate" in result.text and ("Красные звёзды" if russian else "Red Stars") in result.text,
        "Wrong club crest or approval "+result.text):return false
    if not await press_frame("02-approved"):return false
    if not await press_good("sign-club"):return false
    if not check("Steps" in result.text and "Bridge Gate" not in result.text,"Group mark replaced"):return false
    if not await press_good("sign-club") or not await press_good("sign-apply"):return false
    if not check((item("title") as LineEdit).text=="Bridge Gate","Missing proof imprint"):return false
    if not await press_good("private") or not await press_good("review"):return false
    if not await capture("03-proof.png") or not await press_good("commit") or not await press_good("close"):return false
    var booked:=await read_pointer_save()
    if not check(booked.FormatVersion==290 and booked.GroupMarks.size()==2 and booked.GroupMarks[0]==before.GroupMarks[0] and
        booked.GroupMarks[1].ClubPrint.Attendance.Value==before.MatchdayPlans[0].Outcome.HistoryId and
        booked.GoodsRuns[0].Proof.get("Imprint")!=null and booked.GoodsRuns[0].Proof.Caption=="Bridge Gate" and
        booked.GoodsRuns[0].Quantity==3 and booked.Clubs==before.Clubs,
        "Wrong owner, mark or quantity"):return false
    if not await reload_career() or not await click("campaign-advance-week",true):return false
    var after:=await read_pointer_save()
    var job:Dictionary=after.GoodsRuns[0]
    if not check(job.Proof==booked.GoodsRuns[0].Proof and job.Lots.size()>0 and after.GroupMarks==booked.GroupMarks,
        "Wrong edition after delivery"):return false
    if not await click("nav-overview",true):return false
    var strip:=node("hq-knit")
    if not check(strip!=null and strip.get_meta("club_print","")==job.Proof.Imprint.Value.replace("-","") and
        strip.has_meta("group_print") and strip.get_meta("group_print")!=strip.get_meta("club_print"),
        "Missing one of the two marks in the headquarters"):return false
    var front:=node("hq-front")
    var label:=node("front-workshop") as Button
    if not check(front and label and front.get_meta("club_print","")==strip.get_meta("club_print")
        and front.get_meta("group_print","")==strip.get_meta("group_print")
        and "Steps" in label.tooltip_text and "Bridge Gate" in label.tooltip_text,
        "Room and private record disagree"):return false
    var plate:=current_scene.find_children("hq-visit-*","Button",true,false)
    if not check(plate.size()>0 and plate[0].get_meta("illustration","")=="compact-english",
        "Unexpected home address "+str(plate.map(func(b):return b.get_meta("illustration","")))):return false
    if not await capture_folio("04-room.png",front):return false
    return await capture_folio("04-cloth.png",strip)
