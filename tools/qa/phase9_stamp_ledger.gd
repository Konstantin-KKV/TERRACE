extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var actor:String=before.PersonalCareer.CharacterId.Value
    var seats:Array=before.PassportStamps.filter(func(s):return s.CharacterId==actor)
    if not check(not seats.is_empty(),"Missing actual stamps") or not await click("read-travel-book",true):return false
    var last:Dictionary=seats[-1]
    var f:String=last.FixtureId
    var end:="stamp-read-"+f.replace("-","")
    if "--prior" in flags:
        return await capture_folio("01-before.png",platform_control("career-passport-stamp-0"))
    if not await click(end,true):return false
    var route:=platform_control("stamp-route")
    if not check(route and route.get_meta("source")==last.HistoryId and route.get_meta("fixture")==f and
        not platform_control("stamp-missing"),"Missing route source"):return false
    var two:="--pair" in flags
    var extra:="--extra" in flags
    var season:="--season" in flags or "--shuttle" in flags
    var combined:="--both" in flags
    var group:="--party" in flags
    var shuttle:="--shuttle" in flags
    var other:=find_button("stamp-journey-other",true)
    print("JOURNEY ",route.text," receipts=",route.get_meta("debits"))
    if not check((other!=null)==two and (not two or
        route.get_meta("matches")==2 and route.get_meta("journeys")==1 and route.get_meta("debits")==2+int(extra)) and
        (not season or platform_control("stamp-prepaid") and (shuttle or route.get_meta("debits")==1)) and
        (not (combined or group) or platform_control("stamp-party")),"Wrong pair, season book, or party"):return false
    if not await capture_folio("01-index.png",route):return false
    if two:
        if not await click("stamp-journey-other",true):return false
        var adjacent:=platform_control("career-passport-stamp-1")
        if not check(adjacent and adjacent.has_focus() and adjacent.get_meta("fixture_id")==seats[-2].FixtureId and
            not platform_control("stamp-route"),"Not positioned on the other visit"):return false
        if not await capture_folio("02-related.png",adjacent) or not await click(end,true):return false
    else:
        if not await click("stamp-return",true):return false
        var latest:=platform_control("career-passport-stamp-0")
        if not check(latest and latest.has_focus() and latest.get_meta("fixture_id")==f and not platform_control("stamp-route"),
            "Back to stamp failed"):return false
        if not await click(end,true):return false
    if group:
        if not check(not platform_control("stamp-debit-*") and platform_control("stamp-route").get_meta("debits")==0,
            "Group charge attributed to one visitor"):return false
    else:
        var trips:Array=before.PersonalCareer.Trips.filter(func(t):return t.FixtureId.Value==f)
        if not check(trips.size()==1,"No personal booking"):return false
        var key:="ExtraNight" if extra else "Shuttle" if shuttle else "SeasonBook" if season else "Ticket"
        var ticket:Dictionary=trips[0]
        var id:String=ticket.Morning.Payment if extra else ticket.Crossing.Payment if shuttle else ticket.TransactionId
        var button:=find_button("stamp-debit-"+key,true)
        if not check(button and button.get_meta("transaction_id")==id,"Wrong original debit"):return false
        print("DEBIT ",button.text)
        if not await click("stamp-debit-"+key,true):return false
        var posted:=platform_control("career-cash-highlight")
        if not check(posted and posted.get_meta("transaction_id")==id and posted.has_focus(),"Lost personal cash position"):return false
        if not await capture_folio("03-cash.png",posted):return false
    if not check(before==await read_pointer_save(),"Reading spent or created something"):return false
    return await reload_career() and before==await read_pointer_save()
