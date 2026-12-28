extends "phase73_balance_route.gd"

func halls()->bool:
    if node("society-filter")==null or not node("society-filter").is_visible_in_tree():
        if not await click("read-sport",true):return false
        if node("society-filter")==null or not node("society-filter").is_visible_in_tree():
            if not await click("society-switch",true):return false
    return check((node("society-filter") as OptionButton).item_count==3 and
        (node("society-name") as Label).text=="Tri mola","Wrong local society")

func ticket(day:String)->bool:
    var menu:=node("society-history") as OptionButton
    if not check(menu!=null,"Missing visit"):return false
    for i in menu.item_count:
        if menu.get_item_text(i).begins_with(day):
            menu.select(i)
            menu.item_selected.emit(i)
            for tick in 5:await process_frame
            return true
    return check(false,"Lost ticket "+day)

func contribution(before:Dictionary)->bool:
    var full:=OS.get_cmdline_user_args().has("--full")
    if not await halls():return false
    if not await click("society-date-20260708",true):return false
    if not check((node("society-buy") as Button).disabled==full and
        (node("society-custom") as Label).text.contains(choose("timetable","Расписание")),
        "Wrong basketball sellout or ritual"):return false
    if not await capture_folio("01-basket.png",node("society-name")):return false
    if not full and not await click("society-buy",true):return false
    if not await click("society-date-20260715",true):return false
    if not check((node("society-custom") as Label).text.contains(choose("ribbons","ленты")),
        "Lost a local tradition"):return false
    if not await click("society-buy",true):return false
    if not await capture_folio("02-net.png",node("society-name")):return false
    if not await click("society-mode",true):return false
    var booked:=await read_pointer_save()
    var orders:Array=booked.PersonalCareer.SectionPasses
    if not check(booked.SectionsPausedOn==booked.CurrentDate and orders.size()==(1 if full else 2) and
        booked.Transactions.size()==before.Transactions.size()+orders.size() and
        booked.Transactions.back().Amount==-5 and (full or booked.Transactions[-2].Amount==-13) and
        booked.Organizations==before.Organizations,"Misdirected hall booking"):return false
    if not await reload_career():return false
    for week in 2:
        if not await click("campaign-advance-week",true):return false
    var after:=await read_pointer_save()
    var settled:Array=after.PersonalCareer.SectionPasses
    if not check(after.CurrentDate=="2026-07-15" and settled.size()==orders.size() and
        settled.back().Result.Entry==0 and settled.back().Result.Gate==(240 if full else 237) and
        (full or settled[0].Result.Entry==0 and settled[0].Result.Gate==1089),"Attendance or gate changed"):return false
    if not await reload_career() or not await halls() or not await ticket("15.07"):return false
    if not await capture_folio("03-receipt.png",node("society-name")):return false
    if not await click("society-mode",true):return false
    var resumed:=await read_pointer_save()
    return check(resumed.PersonalCareer.SectionPasses==settled and node("society-date-20260812")!=null,
        "Resume changed a paid ticket")
