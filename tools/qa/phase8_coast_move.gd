extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var args:=OS.get_cmdline_user_args()
    var back:=args.has("--back")
    var past:=args.has("--past")
    var blank:=args.has("--blank")
    if args.has("--desk"):
        if not await click("read-city-life",true):return false
        if not await capture_folio("01-table.png",node("city-attend")):return false
        if not await click("city-attend",true):return false
        var worked:=await read_pointer_save()
        var visit:Dictionary=worked.PersonalCareer.CityVisits.back()
        if not check(visit.City=="Northport" and visit.Activity==0 and
            worked.Transactions.back().Id==visit.Payment and worked.Transactions.back().Amount<0,
            "The local print table needs one private visit"):return false
        if not await reload_career():return false
        print("GODOT PRINT GUEST PASS ",visit.City," ",visit.Host," ",worked.Transactions.back().Amount)
        return true
    if not await click("read-day",true):return false
    if args.has("--stay"):
        if not check(node("move-terms")==null,"Should not be able to move"):return false
        if not await capture("01-wait.png"):return false
        return check(before==await read_pointer_save(),"The unclaimed room changed the save")
    var saved:=before
    if not past:
        var fold:=platform_control("move-terms") as FoldableContainer
        if not check(fold!=null,"Missing moving terms"):return false
        fold.folded=false
        for frame in 5:await process_frame
        if not await capture_folio("01-room.png",fold) or not await click("move-today",true):return false
        saved=await read_pointer_save()
        var who:String=before.PersonalCareer.CharacterId.Value
        var actor:Dictionary=saved.Characters.filter(func(c):return c.Id==who)[0]
        if not check(saved.FormatVersion==295 and actor.Locality==("Moscow" if back else "Northport")
            and saved.PersonalCareer.get("Identity")==before.PersonalCareer.get("Identity")
            and before.PassportStamps==saved.PassportStamps and saved.Transactions.size()==before.Transactions.size()+1
            and saved.Transactions.back().Amount==-46 and saved.Transactions.back().Id==saved.PersonalCareer.Moves.back().Payment,
            "An address changed the identity, ticket or wrong account"):return false
        if not await reload_career() or not await click("read-day",true):return false
    if not await click("move-source",true):return false
    var moves:Array=saved.PersonalCareer.Moves
    if not check(current_record()==moves.back().Record.Value,"Missing move on timeline"):return false
    if not await capture_folio("02-receipt.png",node("career-path-detail")):return false
    if moves.size()>1 and not await click("move-previous",true):return false
    if not check(current_record()==moves[0].Record.Value,"First address missing"):return false
    if not node("biography-moment").is_visible_in_tree() and not await click("biography-toggle",true):return false
    if not check(node("biography-residence").get_meta("address")=="Northport","The return rewrote the outbound move"):return false
    var leaf:=node("biography-particulars") as FoldableContainer
    if not blank:
        if not check(leaf!=null,"No historical profile"):return false
        leaf.folded=false
        for frame in 5:await process_frame
        var papers:=node("biography-papers") as Label
        if not check(papers!=null and "Serrandia, Лорвенн" in papers.text,"Lost explicit citizenships"):return false
        if args.has("--mixed"):
            var birth:=node("biography-birth") as Label
            var heritage:=node("biography-roots") as Label
            var identity:Dictionary=saved.PersonalCareer.Identity
            if not check(birth!=null and "Mostar" in birth.text and heritage!=null and
                "Old port, Old town" in heritage.text and identity.Languages==["English","Русский"] and
                identity.Citizenships==(["Лорвенн"] if back or past else ["Serrandia","Лорвенн"]),
                "Birthplace, ancestry, languages or edited citizenship changed with residence"):return false
            print("GODOT MIXED PROFILE PASS ",choose("EN","RU")," moves=",moves.size())
    elif not check(node("biography-papers")==null,"Inferred a passport"):return false
    if not await capture_folio("03-address.png",node("biography-moment")):return false
    if not await click("move-ticket",true):return false
    print("GODOT NORTHPORT MOVE ",moves.size()," ",current_record()," ",saved.PersonalCareer.Trips[0].BookedId.Value)
    return check(current_record()==saved.PersonalCareer.Trips[0].BookedId.Value,"The original paid ticket was lost")
