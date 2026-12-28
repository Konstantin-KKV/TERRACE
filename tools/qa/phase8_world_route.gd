extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var career:Dictionary=before.PersonalCareer
    var friendly:Dictionary=career.National
    var ticket:Dictionary=career.Trips[0]
    var stamps:Array=before.PassportStamps.filter(func(p):return p.CharacterId==career.CharacterId.Value)
    var places:=stamps.map(func(s):return s.Ground)
    var pilot:=OS.get_cmdline_user_args().has("--wharf")
    var expected:=93.75 if OS.get_cmdline_user_args().has("--cobre") else 75.0
    if not check(before.CurrentDate=="2030-12-30" and ticket.FixtureId==friendly.Fixture and
        "Common Field" in places and (("Wharf Park" in places and "North Bank Ground" in places) if pilot
        else is_equal_approx(float(ticket.Cost),expected)),"No international trip, old ground or actual fare"):return false
    if not await click("read-personal-profile",true):return false
    if not await capture_folio("01-side.png",node("profile-side")) or not await click("profile-side-source",true):return false
    if not check(current_record()==friendly.Note.Value,"Wrong international game"):return false
    if not await click("national-fare",true) or not check(current_record()==ticket.BookedId.Value,
        "Expected the original personal charge"):return false
    if not await capture_folio("02-ticket.png",node("career-path-detail")):return false
    if not await click("read-travel-book",true):return false
    if not await capture_folio("03-book.png",node("career-passport-stamp-0")):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var after:=read_slot()
    if not check(after.PersonalCareer==career and before.PassportStamps==after.PassportStamps and
        before.Transactions==after.Transactions and before.Fixtures==after.Fixtures,
        "Reload rewrote a visit, charge, score or career"):return false
    if not await click("campaign-advance-day",true) or not await click("campaign-save-command",true):return false
    var next:=read_slot()
    return check(next.CurrentDate=="2030-12-31" and next.PersonalCareer.National==friendly and
        next.PersonalCareer.Trips[0]==ticket and next.PassportStamps.slice(0,before.PassportStamps.size())==before.PassportStamps,
        "Advancing a day altered earlier admissions")
