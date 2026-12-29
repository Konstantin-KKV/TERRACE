extends "phase8_platform_route.gd"

func browse_show()->bool:
    if not await click("nav-museum",true) or not await click("museum-tab-exhibitions",true):return false
    for i in 6:await process_frame
    return true

func search_item(term:String, count:int)->bool:
    var input:=platform_control("museum-query") as LineEdit
    if not check(input!=null,"Missing object search"):return false
    input.grab_focus()
    input.select_all()
    for i in term.length():
        var key:=InputEventKey.new()
        key.pressed=true
        key.unicode=term.unicode_at(i)
        root.push_input(key)
        key=key.duplicate()
        key.pressed=false
        root.push_input(key)
    for i in 6:await process_frame
    var items:=node("museum-list") as ItemList
    print("COLLECTION FIND ",input.text," ",items.item_count)
    return check(input.text==term and items.item_count==count,"Wrong matches for "+term)

func choose_show(index:int)->bool:
    var book:=platform_control("museum-exhibition-register") as OptionButton
    if not check(book and book.item_count==4 and book.get_item_text(1)!=book.get_item_text(2),"Two indistinguishable openings"):return false
    book.grab_focus()
    await step(KEY_SPACE)
    var menu:=book.get_popup()
    for i in 6:
        if menu.get_focused_item()==index:break
        await step(KEY_DOWN if menu.get_focused_item()<index else KEY_UP)
    if not check(menu.visible and menu.get_focused_item()==index,"Cannot choose opening"):return false
    await step(KEY_ENTER)
    for i in 6:await process_frame
    return check(book.selected==index,"Wrong exhibition")

func check_file(before:Dictionary)->bool:
    var cloth:Dictionary=before.Banners[0]
    var transfer:Dictionary=before.PersonalCareer.TicketGifts[0]
    var ticket:=str(transfer.Stub.Id).replace("-","")
    var key:=str(cloth.Id).replace("-","")
    var source:=str(cloth.Appearances[0].HistoryId).replace("-","")
    var accession:=str(transfer.Accession.Value).replace("-","")
    if not await click("nav-museum",true) or not await click("museum-tab-register",true):return false
    if not await search_item("Aida Karimova",0) or not await search_item("Mikhail Orlov",1):return false
    if not await capture_folio("01-maker.png",platform_control("museum-query")):return false
    if not await search_item("White Borough Oval",1):return false
    if not await click("museum-tab-exhibitions",true):return false
    for index in [3,1,2]:
        if not await choose_show(index):return false
        var fabric:=platform_control("exhibition-grade-"+key) as Label
        var stub:=platform_control("exhibition-grade-"+ticket) as Label
        var link:=platform_control("exhibition-use-"+key)
        if not check(fabric and stub and "Mikhail Orlov" in fabric.text and
            ("86/100" if index==2 else "100/100") in fabric.text and "82/100" in stub.text and
            choose("Now 78/100","Сейчас 78/100") in stub.text and (index!=2 or choose("Now 100/100","Сейчас 100/100") in fabric.text) and
            "Aida" not in stub.text and "private caption" not in stub.text and (link==null)==(index==3) and
            (link==null or link.get_meta("source")==source) and not platform_control("museum-exhibition-open") and
            not platform_control("museum-exhibition-pick") and not platform_control("museum-exhibition-close"),
            "Object, privacy, grade or historical action mismatch"):return false
        print("EXHIBIT ",index," ",fabric.text," / ",stub.text)
        if not await capture_folio("02-exhibition-"+str(index)+".png",platform_control("museum-exhibition-record")):return false
    var gift:="--gift" in OS.get_cmdline_user_args()
    if not await click("exhibition-origin-"+ticket if gift else "exhibition-use-"+key,true):return false
    var record:=platform_control("archive-open-document")
    if not check(record and record.get_meta("history_id")== (accession if gift else source),"Wrong exhibit source"):return false
    if not await capture_folio("03-receipt.png",record):return false
    return check(before==await read_pointer_save(),"Reading the label changed the campaign")

func workroom()->bool:
    if not await click("nav-culture",true):return false
    var tabs:=node("workshop-tabs") as TabContainer
    if not tabs.is_visible_in_tree() and not await click("read-bench",true):return false
    tabs.current_tab=1
    for frame in 6:await process_frame
    return true

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    if "--past" in flags:return await check_file(before)
    if "--legacy" in flags:
        if not await browse_show() or not await click("campaign-advance-fixture",true):return false
        var played:=await read_pointer_save()
        var b:Dictionary=played.Banners[0]
        if not check(b.Condition==92 and b.Bookings.is_empty() and b.Appearances.size()==1,"Changed legacy booking"):return false
        if not await reload_career() or not await browse_show():return false
        var paper:=platform_control("exhibition-grade-"+str(b.Id).replace("-","")) as Label
        if not check(paper and "100/100" in paper.text,"Legacy opening changed"):return false
        return await capture_folio("01-original.png",paper)
    if "--promised" in flags:
        if not await click("nav-museum",true) or not await click("museum-tab-register",true):return false
        if not await search_item("Rail cloth",1) or not await click("museum-tab-exhibitions",true):return false
        var add:=find_button("museum-exhibition-pick",true)
        if not check(add and add.disabled and choose("matchday","матч") in add.tooltip_text,"Promised cloth could still be hung"):return false
        if not await capture_folio("01-match-duty.png",platform_control("museum-exhibition-record")):return false
        return check(before==await read_pointer_save(),"Reading the booking changed the campaign")
    if not await workroom():return false
    var repair:="--repair" in flags
    var id:="banner-restore" if repair else "banner-book"
    var blocked:=find_button(id,true)
    if not check(blocked and blocked.disabled and choose("exhibition","выставк") in blocked.tooltip_text,"No explanation on workbench"):return false
    if not await capture_folio("01-on-view.png",blocked):return false
    if not await browse_show() or not await click("museum-exhibition-close",true):return false
    if not await workroom() or not await click(id,true):return false
    var paid:=await read_pointer_save()
    var cloth:Dictionary=paid.Banners[0]
    if not check(cloth.Id==before.Banners[0].Id and (cloth.Condition==100 and cloth.Restorations.size()==1 if repair else
        cloth.Bookings.size()==1) and paid.Transactions.size()==before.Transactions.size()+int(repair),
        "Closing the show changed the identity, cost or use"):return false
    if not await reload_career():return false
    return check(paid==await read_pointer_save(),"Changed after reload")
