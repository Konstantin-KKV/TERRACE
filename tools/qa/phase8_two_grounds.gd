extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    if not await click("read-city-life",true):return false
    var names:=platform_control("two-grounds-pair") as Label
    if not check(names!=null and "Kod šestog luka" in names.text and "Okretnica" in names.text,
        "Expected two actual grounds"):return false
    if not await capture_folio("01-sunday.png",names) or not await click("two-grounds-meet",true):return false
    if not check(platform_control("two-grounds-meet")==null and platform_control("two-grounds-link")!=null,
        "Same matchday could be exchanged twice"):return false
    var after:=await read_pointer_save()
    var c:Dictionary=after.PersonalCareer
    var record:Dictionary=c.CityExchanges[0]
    var first:Dictionary=c.SectionFriends[0]
    if not check(c.CityExchanges.size()==1 and int(after.FormatVersion)==272 and
        c.Commitments.size()==before.PersonalCareer.Commitments.size()+1 and c.Commitments[-1].Hours==2 and
        record.Friend==first.Contact and record.Introduction==first.Receipt and
        record.Mine!=record.Theirs and before.PassportStamps==after.PassportStamps and before.Transactions==after.Transactions,
        "Incorrect participants, hours, costs or earned visits"):return false
    if not await reload_career() or not await click("read-city-life",true) or not await click("two-grounds-link",true):return false
    var page:=platform_control("career-path-detail")
    if not check(page!=null and page.get_meta("history_id","")==record.Receipt.Value,
        "Wrong paired entry"):return false
    if not await capture_folio("02-diaries.png",page) or not await click("two-grounds-first",true):return false
    var start:=platform_control("career-path-detail")
    if not check(start!=null and start.get_meta("history_id","")==first.Receipt.Value,
        "Lost the first contact"):return false
    if not await capture_folio("03-first.png",start):return false
    if not await click("read-city-life",true) or not await click("two-grounds-link",true) or not await click("two-grounds-own",true):return false
    var journal:=platform_control("career-path-events") as ItemList
    var meetings:=0
    for i in journal.item_count:
        if journal.get_item_metadata(i) in [record.Action.Value,first.Action.Value]:
            meetings+=1
            var line:=journal.get_item_text(i)
            if not check("Встреча" in line or "Meeting" in line,"Journal lists a lesson instead of a meeting"):return false
    if not check(meetings==2,"Both meeting entries must be visible"):return false
    var trip:Dictionary=c.Trips[0]
    var stamps:Array=after.PassportStamps.filter(func(s):return s.HistoryId==record.Mine.Value and s.CharacterId==c.CharacterId.Value)
    if not check(stamps.size()==1 and trip.FixtureId.Value==stamps[0].FixtureId and
        platform_control("career-path-detail").get_meta("history_id","")==trip.OutcomeId.Value,
        "Expected the personal outcome for the same visit"):return false
    if not await capture_folio("04-own.png",platform_control("career-path-detail")):return false
    return check(after==await read_pointer_save(),"Read-only links changed the campaign")
