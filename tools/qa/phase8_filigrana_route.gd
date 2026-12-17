extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var games:Array=before.Fixtures.filter(func(f):return f.Id.begins_with("8e0d0000-"))
    if not check(before.FormatVersion==145 and before.CircuitOrigin.Key=="terrace-filigrana" and games.size()==8 and
        games.filter(func(f):return f.Result==null).size()==1 and
        before.History.filter(func(h):return h.Type=="PromotionPlayoffDraw").size()==3 and
        not before.History.any(func(h):return h.Type=="LeagueDivisionChanges"),"Wrong Italian final state"):return false
    if not await click("nav-world",true):return false
    var line:=node("filigrana-status") as Label
    if not check(line!=null and choose("Playoffs","Стыки") in line.text and node("filigrana-game-8") is Button,
        "Lost the selected supporter group before the return"):return false
    if not await capture_folio("01-before.png",line):return false
    if not await click("filigrana-game-8",true) or not await click("match-programme",true):return false
    if not await capture_folio("02-return.png",node("programme-origin")):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await click("nav-world",true):return false
    var after:=read_slot()
    var seasons:Array=after.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-000d"))
    var moved:Array=after.History.filter(func(h):return h.Type=="LeagueDivisionChanges")
    line=node("filigrana-status") as Label
    if not check(seasons.size()==4 and seasons.all(func(s):return s.FixtureIds.size()==380) and
        moved.size()==1 and moved[0].Date=="2027-05-30" and after.SelectedOrganizationId==before.SelectedOrganizationId and
        line!=null and choose("Promoted after the final","Через финал выходит") in line.text,"Missing decision after both legs"):return false
    var last:Dictionary=after.Fixtures.filter(func(f):return f.Id==games[7].Id)[0]
    if not check(last.Result!=null and seasons[2].ParticipantClubIds.has(last.HomeClubId)!=
        seasons[2].ParticipantClubIds.has(last.AwayClubId) and
        seasons[2].ParticipantClubIds.filter(func(c):return seasons[1].ParticipantClubIds.has(c)).size()==3,
        "Unexpected promotion or missing result"):return false
    if not await capture_folio("03-winner.png",line):return false
    print("GODOT FILIGRANA FINAL PASS ",choose("EN","RU")," ",root.size," promoted=3 games=8 reload=1")
    return true
