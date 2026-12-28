extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    if not await click("nav-group",true):return false
    var args:=OS.get_cmdline_user_args()
    var pair:=args.has("--partner")
    if pair or args.has("--alone"):
        var book:=platform_control("group-register") as FoldableContainer
        if not check(book!=null,"Missing portrait register"):return false
        book.folded=false
        for frame in 6:await process_frame
        if not await click("group-register-page-1",true):return false
        var members:=platform_control("group-register-members") as ItemList
        var target:="Nikita" if pair else "Vera"
        for i in members.item_count:
            if target not in members.get_item_text(i):continue
            members.select(i)
            members.item_selected.emit(i)
            for frame in 7:await process_frame
            var pressure:=platform_control("member-shifts") as Label
            var word:=choose("partner","напарник") if pair else choose("solo","одиночку")
            if not check(pressure!=null and word in pressure.text,"Wrong volunteer signal"):return false
            if not await capture_folio("01-roster.png",platform_control("group-register-profile")):return false
            if not await click("member-shift-entry",true):return false
            for frame in 12:await process_frame
            var file:=platform_control("archive-selected-detail") as Label
            if not check(file!=null and target in file.text and choose("Photography","Фотосъёмка") in file.text,
                "Member link opened a different job"):return false
            return await capture_folio("02-shift.png",platform_control("archive-desk"))
        return check(false,"Missing returning worker")
    var busy:=args.has("--busy")
    var key:="assembly-sponsor-30000000-0000-0000-0000-000000000001"
    for pass_no in (2 if busy else 1):
        if platform_control("assembly-recruitment-list")==null:
            if not await click("read-admissions",true):return false
        var names:=platform_control("assembly-recruitment-list") as ItemList
        for i in names.item_count:
            if "Nikita" not in names.get_item_text(i):continue
            names.select(i)
            names.item_selected.emit(i)
            break
        for frame in 6:await process_frame
        var btn:=platform_control(key) as Button
        var wait_here:=busy and pass_no==0
        if not check(btn!=null and btn.disabled==wait_here,"Wrong sponsor availability"):return false
        print("SPONSOR ",btn.text," waiting=",wait_here)
        if wait_here:
            if not check(choose("volunteer","смен") in btn.tooltip_text,"No explanation for delay"):return false
            if not await capture_folio("01-duty.png",platform_control("assembly-candidate-grounds")):return false
            if not await click("campaign-advance-week",true):return false
        else:
            if not await click(key,true):return false
            var signed:=await read_pointer_save()
            var bid:Dictionary=signed.MembershipCandidacies[0]
            if not check(bid.Refusals.size()==0 and bid.Recommendation!=null,"Waiting was counted as a refusal"):return false
            if not await capture_folio("02-signed.png",platform_control("assembly-candidate-grounds")):return false
            if not await reload_career():return false
            return check(signed==await read_pointer_save(),"The reference changed on reload")
    return false
