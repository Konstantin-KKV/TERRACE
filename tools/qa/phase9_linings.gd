extends "phase9_hangings.gd"

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var cloth:Dictionary=before.Banners[1]
    var key:=str(cloth.Id).replace("-","")
    var other:=str(before.Banners[0].Id).replace("-","")
    if not await click("read-city-life",true):return false
    var offered:=find_button("city-line-"+key,true)
    if "--second" in flags or "--busy" in flags:
        var open:=find_button("city-stay",true)
        var busy:="--busy" in flags
        var first:Array=before.History.filter(func(h):return h.Type=="ExhibitionLiningCut")
        if not check(first.size()==1 and first[0].RelatedEntityIds[1]==before.Banners[0].Id and
            open and open.disabled==busy and not find_button("city-line-"+other,true) and (offered!=null)!=busy and
            not find_button("city-line-"+str(before.Banners[2].Id).replace("-",""),true),
            "Wrong shift conditions or duplicate lining"):return false
        print("SECOND SUNDAY support ",before.PersonalCareer.FamilySupport," ",open.tooltip_text)
        if not await capture_folio("01-next-sunday.png",open):return false
        if busy:return check(before==await read_pointer_save(),"Inspecting a blocked shift changed the slot")
        if not await click("city-line-"+key,true):return false
        var done:=await read_pointer_save()
        var two:Array=done.History.filter(func(h):return h.Type=="ExhibitionLiningCut")
        return check(two.size()==2 and two[0].RelatedEntityIds[1]!=two[1].RelatedEntityIds[1] and
            done.Transactions==before.Transactions and await reload_career() and done==await read_pointer_save(),
            "Duplicated cloth, lost work or wrong bill")
    if not check(offered and "South rail" in offered.text and "92/100" in offered.text and
        "→" in offered.text and find_button("city-line-"+other,true) and
        not find_button("city-line-"+str(before.Banners[2].Id).replace("-",""),true),"Wrong offers"):return false
    print("OFFER ",offered.text," ",offered.tooltip_text)
    if not await capture_folio("01-offers.png",offered):return false
    var task:="city-leave" if "--leave" in flags else "city-stay" if "--mounts" in flags else "city-line-"+key
    if not await click(task,true):return false
    var cut:=task.begins_with("city-line")
    var reply:=platform_control("city-answer") as Label
    if not check(reply and ("South rail" in reply.text)==cut and not platform_control("city-line-"+other),
        "Wrong answer or second help offered"):return false
    if not await capture_folio("02-reply.png",reply):return false
    var saved:=await read_pointer_save()
    var people:Dictionary=saved.PersonalCareer
    var count:=int(task!="city-leave")
    var entries:Array=saved.History.filter(func(h):return h.Type=="ExhibitionLiningCut")
    if not check(entries.size()==int(cut) and saved.Transactions==before.Transactions and
        people.Commitments.size()==before.PersonalCareer.Commitments.size()+count and
        (saved.FormatVersion==317)==cut,"Visitor incurred an extra charge or skipped the work"):return false
    print("WORK ",task," ",before.PersonalCareer.Health," → ",people.Health," ",people.Commitments.size())
    if not await reload_career() or not await click("read-city-life",true):return false
    reply=platform_control("city-answer") as Label
    if not check(reply and ("South rail" in reply.text)==cut and not platform_control("city-line-"+key),
        "Reply lost after reload"):return false
    if not await click("campaign-career-mode",true) or not await browse_show():return false
    var slip:=platform_control("exhibition-bench-"+key) as Label
    if not check((slip!=null)==cut and not platform_control("exhibition-bench-"+other),"Benefit transferred"):return false
    if cut:
        if not check("→" in slip.text and entries[0].RelatedEntityIds[1]==cloth.Id and
            people.CharacterId.Value not in entries[0].RelatedEntityIds,"Bad custody or owner leak"):return false
        if not await capture_folio("03-lining.png",slip):return false
        if "--archive" in flags:
            if not await click("exhibition-lining-"+key,true):return false
            var link:=platform_control("archive-open-document")
            if not check(link and link.get_meta("history_id")==str(entries[0].Id).replace("-",""),"Missing receipt"):return false
            return await capture_folio("04-work.png",link)
    if not await click("museum-exhibition-close",true) or not await workroom():return false
    var picker:=platform_control("banner-picker") as OptionButton
    if not check(picker!=null,"Missing original picker"):return false
    picker.grab_focus()
    await step(KEY_SPACE)
    var menu:=picker.get_popup()
    for i in 5:
        if menu.get_focused_item()==1:break
        await step(KEY_DOWN if menu.get_focused_item()<1 else KEY_UP)
    if not check(menu.visible and menu.get_focused_item()==1,"Cannot choose South"):return false
    await step(KEY_ENTER)
    for i in 6:await process_frame
    var repair:=find_button("banner-restore",true)
    var book:=platform_control("banner-original") as Label
    if not check(repair and not repair.disabled and book and "South rail" in book.text and
        (choose("Exhibition lining","Подкладка с выставки") in book.text)==cut,"Bench displays wrong quote"):return false
    print("BENCH ",repair.text," ",book.text.left(125))
    if not await capture_folio("04-quote.png",repair) or not await click("banner-restore",true):return false
    var paid:=await read_pointer_save()
    var bill:Dictionary=paid.Banners[1].Restorations[0]
    if not check(paid.Transactions.size()==saved.Transactions.size()+1 and bill.Cost==(1 if cut else 3) and
        (bill.has("Lining")==cut) and (not cut or bill.Lining.Value==entries[0].Id) and
        paid.Banners[0].Condition==92 and paid.Banners[1].Condition==100 and
        paid.PersonalCareer.Commitments==people.Commitments,"Wrong charge, object or work"):return false
    print("CHARGE ",bill.Cost)
    if not await reload_career() or not check(paid==await read_pointer_save(),"Changed after reload"):return false
    return true
