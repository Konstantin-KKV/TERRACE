extends "phase8_welcome_route.gd"

func contribution(before:Dictionary)->bool:
    var separate:=OS.get_cmdline_user_args().has("--separate")
    var career:Dictionary=before.PersonalCareer
    var club:String=career.Trips[-1].FixtureId.Value
    if not await click("post-"+club,true):return false
    var share:=platform_control("interval-share-page") as Button
    if not check(share!=null and share.size.x>=180 and share.size.y<=75 and
        platform_control("interval-invite")!=null,"Missing choice of ordinary or shared meeting"):return false
    if not await capture_folio("01-offer.png",platform_control("interval-terms")) or not await click("interval-share-page",true):return false
    if separate and not await click("end-mine-gallery",true):return false
    var held:=await read_pointer_save()
    var planned:Dictionary=held.PersonalCareer.Trips[-1].Interval
    var page:Dictionary=planned.Programme
    if not check(held.FormatVersion==273 and held.Relationships==before.Relationships and
        held.PassportStamps==before.PassportStamps and held.Transactions==before.Transactions and
        page.Choice==career.National.Note and page.Page==career.Keepsakes[0].HistoryId and
        page.Mine!=page.Theirs and planned.End==null,"Missing source or early reward"):return false
    if not await reload_career() or not await click("post-"+club,true):return false
    var book:=platform_control("interval-page-booked")
    if not check(book!=null and platform_control("interval-share-page")==null,"Repeated or lost invitation"):return false
    if not await capture_folio("02-booked.png",book) or not await click("campaign-advance-day",true):return false
    var end:=await read_pointer_save()
    var reply:Dictionary=end.PersonalCareer.Trips[-1].Interval
    var records:Array=end.History.filter(func(h):return h.Type=="IntervalClosed")
    if not check(reply.End.Result==(1 if separate else 0) and reply.Programme==page and
        records.size()==1 and records[0].RestrictedTo==[] and end.PersonalCareer.National==career.National,
        "Expected settlement at the club game and preserved private choice"):return false
    if not await reload_career() or not await click("read-career-path",true) or not await click("career-path-Matches",true):return false
    if not await welcome_entry(records[0].Id):return false
    if not await capture_folio("03-meeting.png",platform_control("interval-page-outcome")):return false
    if not await click("interval-national-page",true) or not check(current_record()==page.Page.Value,"Wrong match notes"):return false
    if not await capture_folio("04-national.png",platform_control("career-path-detail")):return false
    if not await click("career-path-Matches",true) or not await welcome_entry(records[0].Id):return false
    if not await click("interval-national-side",true) or not check(current_record()==page.Choice.Value,"Wrong national selection"):return false
    return check(end==await read_pointer_save(),"The journal repeated the meeting")
