extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var trip:Dictionary=before.InternationalPrograms[0]
    var rail:bool=trip.Kind==0
    var read_only:=OS.get_cmdline_user_args().has("--table")
    if not await click("nav-matchday",true):return false
    var qualifier:=platform_control("shield-place") as Button
    var action:=platform_control("shield-enter") as Button
    var title:String=before.Seasons[0].CompletionHistoryId.replace("-","")
    if not check(qualifier!=null and action!=null and not action.disabled and qualifier.get_meta("source")==title and
        action.size.x>260 and action.size.y<75 and action.get_global_rect().end.x<=root.size.x and
        "12" in action.text and choose("Invitation Shield","суперкубок") in action.text and platform_control("shield-winner")==null,
        "Expected an earned place, amount, and no advance title"):return false
    if not await capture_folio("01-champion.png",action):return false
    if read_only:
        if not await click("shield-place",true):return false
        var record:=platform_control("archive-open-document")
        if not check(record!=null and record.get_meta("history_id")==title,"Wrong qualifying competition"):return false
        if not await capture_folio("02-source.png",record):return false
        return check(before==await read_pointer_save(),"Reading the title changed a friendly")
    if not await click("shield-enter",true):return false
    var signed:=platform_control("shield-entry")
    if not check(signed!=null and platform_control("shield-enter")==null and platform_control("shield-winner")==null,
        "Double entry or premature result"):return false
    var initial:=platform_control("matchday-net-paid") as Label
    if not check(initial!=null and int(initial.text)==(72 if rail else 52),"Entry missing from match cost"):return false
    var filed:=await read_pointer_save()
    var receipt:Dictionary=filed.InternationalPrograms[0].Shield
    if not check(filed.FormatVersion==277 and filed.Fixtures==before.Fixtures and
        filed.Transactions.size()==before.Transactions.size()+1 and filed.Transactions.back().Amount==-12 and
        filed.Transactions.back().Id==receipt.Payment and receipt.Table.Value.replace("-","")==title and
        filed.MatchdayPlans==before.MatchdayPlans and filed.Seasons.back().FixtureIds==[trip.FixtureId] and
        signed.get_meta("source")==receipt.Entry.Value.replace("-",""),"Incorrect fee, qualifier, match or seats"):return false
    if not await capture_folio("02-entered.png",signed) or not await reload_career():return false
    if not check(filed==await read_pointer_save(),"Entry reload changed the agreement"):return false
    if not await click("nav-matchday",true):return false
    if rail:
        if not await click("travel-preview-international-rail",true) or not await click("travel-focus-fare",true):return false
        if not await click("matchday-book-in-details-international-rail",true):return false
    if not await click("campaign-advance-week",true):return false
    for i in (3 if rail else 1):
        if not await click("campaign-advance-day",true):return false
    var played:=await read_pointer_save()
    var participants:Array=played.InternationalPrograms[0].Outcome.Participants
    var board:Dictionary=played.Seasons.filter(func(s):return s.Id==receipt.Edition.Value)[0]
    if not check(board.CompletedOn==played.CurrentDate and (participants.size()>0)==rail,"No completion or phantom turnout"):return false
    if platform_control("shield-winner")==null:
        if not await click("nav-matchday",true):return false
        var binding:=platform_control("fixture-binding")
        var matches:=binding.find_children("*","Button",true,false).filter(func(b):return b.get_meta("fixture_id","")==trip.FixtureId.replace("-",""))
        if matches.size()!=1 or not await click_button(matches[0]):return false
    var total:=platform_control("matchday-net-paid") as Label
    if not check(total!=null and int(total.text)==(272 if rail else 52),"Final match statement excludes the shield or fare"):return false
    var win:=platform_control("shield-winner") as Button
    var source:String=board.CompletionHistoryId.replace("-","")
    if not check(win!=null and win.get_meta("source")==source and source!=title,"Wrong final result"):return false
    if not await capture_folio("03-winner.png",win) or not await click("shield-winner",true):return false
    var paper:=platform_control("archive-open-document")
    if not check(paper!=null and paper.get_meta("history_id")==source,"Wrong cup on archive shelf"):return false
    if not await capture_folio("04-table.png",paper) or not await reload_career():return false
    print("SHIELD ",played.CurrentDate," from group=",participants.size())
    return check(played==await read_pointer_save(),"Settlement changed on reload")
