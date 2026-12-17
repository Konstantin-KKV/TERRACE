extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var name:="gallery" if OS.get_cmdline_user_args().has("--camera") else ("level" if OS.get_cmdline_user_args().has("--release") else "public")
    var who:String=before.PersonalCareer.CharacterId.Value
    var ticket:Dictionary=before.PersonalCareer.Trips[0]
    var game:String=ticket.FixtureId.Value
    var group:String=before.SelectedOrganizationId
    if not await click("post-"+game,true):return false
    var initial:=platform_control("end-mine-seats")
    if not check(initial!=null and int(initial.get_meta("issued"))==0 and ticket.Cost==22 and
        platform_control("end-mine-level")!=null and platform_control("end-mine-gallery")!=null and
        platform_control("end-mine-public")!=null,"Missing home exchange stock"):return false
    if not await capture_folio("01-stock.png",node("career-fixture-page")):return false
    if not await click("end-mine-"+name,true):return false
    var paid:=await read_pointer_save()
    var record:Array=paid.History.filter(func(h):return h.Type=="HomeEndExchange")
    if not check(paid.FormatVersion==160 and paid.Transactions==before.Transactions and
        paid.PersonalCareer.Trips[0].Place.Number==1 and paid.MatchdayPlans==before.MatchdayPlans and
        record.size()==1 and record[0].RestrictedTo.is_empty(),"Private exchange changed admission or cost"):return false
    if not await reload_career() or not await click("post-"+game,true):return false
    if not await capture_folio("02-exchanged.png",node("career-fixture-page")):return false
    if name=="level":
        if not await click("end-mine-release",true) or platform_control("end-mine-level")!=null:return false
    if not await click("campaign-career-mode",true) or not await click("nav-matchday",true):return false
    var chart:=platform_control("end-group-seats")
    if not check(chart!=null and int(chart.get_meta("issued"))==int(name!="level") and
        platform_control("end-group-level")!=null,"Group exchange unavailable"):return false
    if not await click("end-group-level",true):return false
    var ready:=await read_pointer_save()
    if not check(ready.Transactions==before.Transactions and
        ready.History.filter(func(h):return h.Type=="HomeEndExchange" and h.RestrictedTo==[group]).size()==1,
        "Group release or payment mismatch"):return false
    if not await reload_career() or not await click("nav-matchday",true):return false
    if not await capture_folio("03-both.png",platform_control("end-group-seats")):return false
    if not await click("campaign-advance-week",true):return false
    var end:=await read_pointer_save()
    var stamps:Array=end.PassportStamps.filter(func(t):return t.FixtureId==game and t.CharacterId==who)
    var planned:Array=end.MatchdayPlans.filter(func(p):return p.FixtureId==game and p.OrganizationId==group)
    if not check(end.CurrentDate=="2026-07-12" and stamps.size()==1 and
        (stamps[0].get("PersonalTripId")!=null)==(name!="level") and planned.size()==1
        and planned[0].Outcome.AttendeeIds.size()==(3 if name=="level" else 2),
        "The exchange lost a stamp or retained a separate holder in the crew"):return false
    if not await reload_career() or not await click("nav-matchday",true):return false
    var found:=false
    for b in node("fixture-binding").find_children("*","Button",true,false):
        if b.has_meta("fixture_id") and b.get_meta("fixture_id")==game.replace("-",""):
            found=true
            if not b.button_pressed and not await click_button(b):return false
            break
    chart=platform_control("end-group-seats")
    var detail:=platform_control("stadium-sector-detail") as Label
    if not check(detail!=null and int(detail.get_meta("attended",-1))==planned[0].Outcome.AttendeeIds.size()
        and not choose("Eligible today","Сегодня могут участвовать") in detail.text,
        "Ground survey showed current eligibility in a historical result"):return false
    if not check(found and chart!=null and int(chart.get_meta("entered"))==(1 if name=="level" else 2) and
        int(chart.get_meta("level"))==1 and platform_control("end-group-release")==null,
        "Scanning changed after reload or the exchange is still open"):return false
    if not await capture_folio("04-entries.png",chart):return false
    if not await click("campaign-career-mode",true) or not await click("read-reporting",true):return false
    var develop:=platform_control("photo-develop")
    if not check((develop!=null)==(name=="gallery"),"Gallery day two window lost or inherited by another section"):return false
    if name=="gallery":
        if not await click("photo-develop",true):return false
        var film:=await read_pointer_save()
        if not check(film.PersonalCareer.Press.Film.size()==1 and film.Transactions==end.Transactions and
            film.PersonalCareer.Press.Film[0].Developed==end.CurrentDate,"The private print consumed the wrong day"):return false
        if not await reload_career() or not await click("read-reporting",true):return false
        if not check(platform_control("press-photo-status")!=null and platform_control("photo-develop")==null,
            "The same negative may be developed twice"):return false
    if not await capture("05-press.png") or not await click("press-evidence",true):return false
    if not await capture_folio("06-stamp.png",platform_control("career-passport-stamp-0")):return false
    print("GODOT HOME SECTION PASS ",choose("EN","RU")," ",root.size," sector=",name," photo=",int(name=="gallery"))
    return true
