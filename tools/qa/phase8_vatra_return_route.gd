extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var games:Array=before.Fixtures.filter(func(f):return f.Id.begins_with("8e0c0000-"))
    if not check(before.FormatVersion==143 and before.CircuitOrigin.Key=="terrace-vatra" and games.size()==4 and
        games.filter(func(f):return f.Result==null).size()==2 and
        before.History.filter(func(h):return h.Type=="PromotionPlayoffDraw").size()==1 and
        not before.History.any(func(h):return h.Type=="LeagueDivisionChanges"),"Wrong challenge phase"):return false
    if not await click("nav-world",true):return false
    var line:=node("challenge-status") as Label
    if not check(line!=null and choose("Two legs","Два матча") in line.text and node("challenge-game-2") is Button,
        "Lost the selected supporter group before the return"):return false
    if not await capture_folio("01-before.png",line):return false
    if not await click("challenge-game-2",true) or not await click("match-programme",true):return false
    if not await capture_folio("02-return.png",node("programme-origin")):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await click("nav-world",true):return false
    var after:=read_slot()
    var seasons:Array=after.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-000c"))
    var moved:Array=after.History.filter(func(h):return h.Type=="LeagueDivisionChanges")
    line=node("challenge-status") as Label
    if not check(seasons.size()==4 and seasons.all(func(s):return s.FixtureIds.size()==240) and
        moved.size()==1 and moved[0].Date=="2027-05-31" and after.SelectedOrganizationId==before.SelectedOrganizationId and
        line!=null and choose("next season","следующий сезон") in line.text,"Missing decision after both legs"):return false
    for first in games.filter(func(f):return f.Result!=null):
        var legs:Array=after.Fixtures.filter(func(f):return f.HomeClubId==first.AwayClubId and f.AwayClubId==first.HomeClubId and f.Date=="2027-05-31")
        if not check(legs.size()==1 and legs[0].Result!=null,"Missing return match"):return false
        var last:Dictionary=legs[0].Result
        var margin:=int(first.Result.HomeGoals+last.AwayGoals-first.Result.AwayGoals-last.HomeGoals)
        var winner:String=first.HomeClubId if margin>0 else first.AwayClubId
        var loser:String=first.HomeClubId if margin<0 else first.AwayClubId
        if not check(margin!=0 and seasons[2].ParticipantClubIds.has(winner) and
            seasons[3].ParticipantClubIds.has(loser),"Wrong aggregate winner in the next division"):return false
    if not check("5–0" in node("challenge-pair-1").text and "4–3" in node("challenge-pair-2").text and
        choose("on aggregate","по сумме") in node("challenge-pair-2").text,"Lost the two aggregate scores"):return false
    if not await capture_folio("03-winner.png",line):return false
    print("GODOT VATRA RETURN PASS ",choose("EN","RU")," ",root.size," ties=2 games=4 reload=1")
    return true
