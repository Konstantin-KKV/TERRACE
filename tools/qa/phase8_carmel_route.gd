extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var prior:Array=before.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-000e"))
    if not check(before.FormatVersion==147 and before.CircuitOrigin.Key=="terrace-carmel" and
        prior.size()==2 and prior[0].FixtureIds.size()==240 and prior[1].FixtureIds.size()==240 and
        before.History.filter(func(h):return h.Type=="LeaguePoolDraw").size()==1,
        "Expected the upper cut only"):return false
    if not await click("nav-world",true):return false
    var line:=node("season-movement-rule") as Label
    if not check(line!=null and "30" in line.text,"Missing second tier split rules"):return false
    if not await capture_folio("01-before.png",line):return false
    if not await click("campaign-advance-day",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await click("nav-world",true):return false
    var after:=read_slot()
    var seasons:Array=after.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-000e"))
    var draws:Array=after.History.filter(func(h):return h.Type=="LeaguePoolDraw")
    line=node("season-movement-rule") as Label
    if not check(seasons.size()==2 and seasons[0].FixtureIds==prior[0].FixtureIds and
        seasons[1].FixtureIds.size()==296 and seasons[1].FixtureIds.slice(0,240)==prior[1].FixtureIds and
        draws.size()==2 and draws[1].Date=="2027-04-02" and after.SelectedOrganizationId==before.SelectedOrganizationId and
        line!=null and choose("points count","очки сохранены") in line.text,"Incorrect second division after the draw"):return false
    var added:Array=seasons[1].FixtureIds.slice(240)
    var dates:Array=after.Fixtures.filter(func(f):return f.Id in added and after.CircuitOrigin.Club in [f.HomeClubId,f.AwayClubId])
    if not check(dates.size()==7 and dates.all(func(f):return f.Result==null),"Invalid additional games"):return false
    if not await capture_folio("02-after.png",line):return false
    if not await click("season-open-next",true) or not await click("match-programme",true):return false
    if not await capture_folio("03-ticket.png",node("programme-origin")):return false
    print("GODOT CARMEL SPLIT PASS ",choose("EN","RU")," ",root.size," draws=2 added=56 club=7 reload=1")
    return true
