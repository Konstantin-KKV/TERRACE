extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    if not await click("nav-matchday",true):return false
    var quote:=platform_control("nations-dates") as Label
    if not check(quote!=null and quote.size.x>250 and quote.size.y<60 and "Northport" in quote.text and
        "Breakwater" in quote.text,"Missing two additional dates"):return false
    if not await capture_folio("01-offer.png",quote) or not await click("nations-enter",true):return false
    var first:=await read_pointer_save()
    var cup:Dictionary=first.Nations
    var table:=platform_control("nations-table") as Label
    if not check(first.FormatVersion==278 and first.Transactions.size()==before.Transactions.size()+1 and
        first.Transactions.back().Amount==-35 and first.Fixtures.size()==before.Fixtures.size()+2 and
        first.MatchdayPlans==before.MatchdayPlans and first.Seasons.back().FixtureIds.size()==3 and
        first.Seasons.back().FixtureIds[0]==before.InternationalPrograms[0].FixtureId and
        table!=null and table.size.x>360 and table.size.y<50 and table.get_global_rect().end.x<=root.size.x and
        "Veyland" in table.text and platform_control("nations-result")==null and platform_control("nations-enter")==null,
        "Expected three sides, unchanged opener and a single payment"):return false
    if not await capture_folio("02-field.png",table):return false
    if OS.get_cmdline_user_args().has("--dates"):
        if not await click("nations-calendar",true):return false
        var doc:=platform_control("archive-open-document")
        var detail:=platform_control("archive-selected-detail") as Label
        if not check(doc!=null and doc.get_meta("history_id")==cup.Record.Value.replace("-","") and
            detail!=null and detail.text.count("Veyland")==2 and detail.text.count("Norhaven")==2 and
            detail.text.count("Domestic")==2,"Incorrect round robin calendar"):return false
        if not await capture_folio("03-draw.png",doc):return false
        return check(first==await read_pointer_save(),"Looking at the draw changed it")
    if not await click("matchday-book-on-ticket-national-stand",true):return false
    if not check(int((platform_control("matchday-net-paid") as Label).text)==115,"Incorrect total for opener"):return false
    if not await click("nations-next",true):return false
    if not await click("travel-preview-international-rail",true) or not await click("travel-focus-fare",true):return false
    if not await click("matchday-book-in-details-international-rail",true):return false
    var paid:=await read_pointer_save()
    if not check(paid.MatchdayPlans.size()==before.MatchdayPlans.size()+2 and paid.MatchdayPlans.back().Cost==200,
        "Foreign trip missing"):return false
    if not await reload_career() or not check(paid==await read_pointer_save(),"Trip changed after reload"):return false
    for i in 3:
        if not await click("campaign-advance-week",true):return false
        var stage:=await read_pointer_save()
        var season:Dictionary=stage.Seasons.filter(func(s):return s.Id==first.Seasons.back().Id)[0]
        if not check((season.CompletionHistoryId!=null)==(i==2),"Early or late cup ruling"):return false
    var end:=await read_pointer_save()
    if not await click("nav-matchday",true):return false
    if platform_control("nations-result")==null:
        var binding:=platform_control("fixture-binding")
        var selected:=binding.find_children("*","Button",true,false).filter(func(b):return b.get_meta("fixture_id","")==first.Seasons.back().FixtureIds[2].replace("-",""))
        if selected.size()!=1 or not await click_button(selected[0]):return false
    var result:=platform_control("nations-result")
    if not check(result!=null and result.get_meta("source")==end.Seasons.filter(func(s):return s.Id==first.Seasons.back().Id)[0].CompletionHistoryId.replace("-",""),
        "Missing cup result"):return false
    if not await capture_folio("03-table.png",result) or not await click("nations-result",true):return false
    if not await capture_folio("04-final.png",platform_control("archive-open-document")):return false
    if not await reload_career():return false
    return check(end==await read_pointer_save(),"Rewriting a completed tournament")

func contribution(before:Dictionary)->bool:
    var player:String=before.PersonalCareer.CharacterId.Value
    var opener:String=before.Nations.Opening.Value
    var series:Dictionary=before.Seasons.back()
    var second:String=series.FixtureIds[1]
    if platform_control("fixture-side")==null and not await click("post-"+opener,true):return false
    var side:="home" if OS.get_cmdline_user_args().has("--domestic") else "veyland"
    var pick:=platform_control("fixture-side-"+side) as Button
    if not check(pick!=null and not pick.disabled and platform_control("fixture-side-table")!=null,
        "No independent third side"):return false
    if not await capture_folio("01-choice.png",pick) or not await click("fixture-side-"+side,true):return false
    var picked:=await read_pointer_save()
    var choice:Dictionary=picked.PersonalCareer.National
    if not check(choice.Team.Value==series.ParticipantClubIds[0 if side=="home" else 2] and
        picked.History.any(func(h):return h.Id==choice.Note.Value and h.RestrictedTo==[]) and
        picked.Transactions==before.Transactions,"Incorrect side or public disclosure"):return false
    if side=="veyland":
        if not await click("post-"+second,true):return false
        if not await capture_folio("02-trip.png",platform_control("trip-AwayExpress")) or not await click("trip-AwayExpress",true):return false
    var booked:=await read_pointer_save()
    if not check(booked.MatchdayPlans==before.MatchdayPlans and booked.Organizations==before.Organizations and
        (booked.Transactions==before.Transactions if side=="home" else booked.Transactions.back().Amount==-75),
        "Private following spent group funds"):return false
    if not await reload_career() or not check(booked==await read_pointer_save(),"Private choice changed"):return false
    for i in 3:
        if not await click("campaign-advance-week",true):return false
    var done:=await read_pointer_save()
    var stamps:Array=done.PassportStamps.filter(func(s):return s.CharacterId==player and s.FixtureId in series.FixtureIds)
    if not check(done.PersonalCareer.National==choice and done.PersonalCareer.CharacterId.Value==player and
        stamps.size()==(2 if side=="home" else 1) and (side=="home" or stamps[0].FixtureId==second and stamps[0].PersonalTripId!=null) and
        "red stars" in (platform_control("campaign-allegiance") as Label).text.to_lower(),"Unexpected admission or club switch"):return false
    if not await click("read-personal-profile",true):return false
    if not await capture_folio("03-diary.png",platform_control("profile-side-table")):return false
    var chosen:String=stamps.back().FixtureId
    if not await click("nations-stamp-"+chosen.replace("-",""),true):return false
    for i in 5:await process_frame
    var active:=root.gui_get_focus_owner()
    if not check(active!=null and active.get_meta("fixture_id","")==chosen,"Did not focus the real visit"):return false
    if not await capture_folio("04-stamp.png",active):return false
    print("CUP PERSONAL ",side," ",stamps.size())
    return true
