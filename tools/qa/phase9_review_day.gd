extends "phase8_platform_route.gd"

func open_letters()->bool:
    if platform_control("programme-title")!=null:return true
    if not await click("nav-relationships",true):return false
    if platform_control("programme-title")==null and not await click("read-dossier",true):return false
    return check(platform_control("programme-title")!=null,"Missing meeting record")

func reserve(week:int)->Dictionary:
    if not await click("nav-culture",true) or not await click("read-programme",true):return {}
    var event:=platform_control("community-programme-kind") as OptionButton
    var offset:=platform_control("community-programme-days") as SpinBox
    var quote:=platform_control("community-forecast") as Label
    if not check(event and offset and quote,"No programme counter"):return {}
    event.select(0)
    event.item_selected.emit(0)
    for days in [6,7]:
        offset.value=days
        for frame in 6:await process_frame
        if not check((choose("Byline review","Сверка подписи") in quote.text)==(days==7),"Wrong diary warning "+quote.text):return {}
    if not await capture_folio("00-forecast.png",quote):return {}
    if not await click("community-reserve",true):return {}
    var after:=await read_pointer_save()
    if not check(after.CommunityEvents.size()==week and after.Transactions.back().Amount==-35 and
        after.CommunityEvents.back().EventDate==after.StandDebates[0].Entries.back().Due,
        "Expected an explicit event booking on the review date"):return {}
    return after

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var keep:=flags.has("--keep")
    var drop:=flags.has("--withdraw")
    var move:=not keep and not drop
    var second:=flags.has("--second")
    if flags.has("--book") or second:
        before=await reserve(2 if second else 1)
        if before.is_empty():return false
    if not await open_letters():return false
    var notice:=platform_control("programme-review-clash") as Label
    var change:=platform_control("programme-MoveReview") as Button
    var offer:Dictionary=before.StandDebates[0].Entries.back()
    if second:
        if not check(notice and choose("already moved","уже переносили") in notice.text and change==null
            and platform_control("programme-Withdraw")!=null,"Missing final warning or extra extension"):return false
        if not await capture_folio("01-repeat.png",notice) or not await reload_career():return false
        return check(before==await read_pointer_save(),"The booking or moved appointment changed on reload")
    if not check(notice and "35" in notice.text and change and "15 " in change.text
        and choose("extra money","без доплаты") in notice.text and platform_control("programme-Withdraw")!=null,
        "Expected the actual booking, cost and new review date"):return false
    if not await capture_folio("01-clash.png",platform_control("programme-title")):return false
    if not keep and not await click("programme-Withdraw" if drop else "programme-MoveReview",true):return false
    var agreed:=await read_pointer_save()
    var meeting:Dictionary=agreed.StandDebates[0].Entries.back()
    if not check(agreed.CurrentDate==before.CurrentDate and agreed.Transactions==before.Transactions and
        agreed.CommunityEvents==before.CommunityEvents and agreed.OrganizationRelationships==before.OrganizationRelationships,
        "Reply shifted a booking, charged money or created agreement early"):return false
    if move:
        if not check(agreed.FormatVersion==316 and meeting.People==offer.People and meeting.Due=="2026-07-15"
            and platform_control("programme-MoveReview")==null and platform_control("programme-Withdraw")!=null,
            "Repeated rebooking or a new delegate"):return false
    elif keep and not check(agreed==before,"Inspection changed the decision"):return false
    elif drop and not check(meeting.Due==null,"Withdrawal kept the review alive"):return false
    if not await reload_career() or not await open_letters() or not check(agreed==await read_pointer_save(),"Decision changed on reload"):return false
    if not await capture_folio("02-confirm.png",platform_control("programme-title")):return false
    if not await click("campaign-advance-week",true):return false
    var first:=await read_pointer_save()
    if not check(first.CurrentDate=="2026-07-08" and first.CommunityEvents[0].Outcome!=null and
        (first.StandDebates[0].Entries.back().Due!=null)==move,"The first date or paid programme was lost"):return false
    for i in 9:
        if read_slot().CurrentDate>="2026-07-15":break
        if not await click("campaign-advance-day",true) or not await click("campaign-save-command",true):return false
    var after:=read_slot()
    var file:Dictionary=after.StandDebates[0]
    var last:Dictionary=file.Entries.back()
    var record:Dictionary=after.History.filter(func(r):return r.Id==last.Record.Value)[0]
    var outcome:="Reconciled" if move else ("Withdraw" if drop else "NoMandate")
    if not check(after.CurrentDate=="2026-07-15" and outcome in record.Description and record.RestrictedTo.size()==2
        and after.Transactions.filter(func(t):return t.Id==before.CommunityEvents[0].TransactionId).size()==1,
        "Wrong terminal outcome or duplicated payment "+record.Description):return false
    for edge in before.OrganizationRelationships:
        var now:Dictionary=after.OrganizationRelationships.filter(func(e):return e.From==edge.From and e.To==edge.To)[0]
        if not check(now.Trust==edge.Trust+((2 if now.From==file.Owner.Value else 3) if move else 0)
            and now.Affinity==edge.Affinity+int(move) and (now.LastHistoryId==record.Id)==move,"Wrong directed trust"):return false
    if not await reload_career() or not await open_letters() or not check(after==await read_pointer_save(),"Repeated review on load"):return false
    if not await capture_folio("03-result.png",platform_control("programme-title")):return false
    print("P9 MEDIATION ",outcome," ",last.People.size()," delegates on ",last.On," booking ",before.CommunityEvents[0].Cost)
    return true
