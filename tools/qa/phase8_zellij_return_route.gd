extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var mode:="away" if OS.get_cmdline_user_args().has("--away-goals") else "kicks" if OS.get_cmdline_user_args().has("--kicks") else "total"
    var expected:={"total":"2027-05-25","away":"2029-05-29","kicks":"2028-05-30"}
    var decision:String=expected[mode]
    var games:Array=before.Fixtures.filter(func(f):return f.Id.begins_with("8e100000-") and f.Date.left(4)==decision.left(4))
    if not check(before.FormatVersion==151 and before.CircuitOrigin.Key=="terrace-zellij" and games.size()==4 and
        games.filter(func(f):return f.Result==null and f.Date==decision).size()==2,"Missing challenge pair"):return false
    var previous:Array=before.Seasons.filter(func(item):return item.CompetitionId.begins_with("77000000-0000-0008-0010"))
    var upper:Array=previous[-2].ParticipantClubIds
    var lower:Array=previous[-1].ParticipantClubIds
    for leg in games.filter(func(f):return f.Result!=null):
        if not check(lower.has(leg.HomeClubId) and upper.has(leg.AwayClubId),"Wrong first leg host"):return false
    if not await click("nav-world",true):return false
    var line:=node("challenge-status") as Label
    if not check(line!=null and choose("away goals","голы в гостях") in line.text and node("challenge-game-2") is Button,
        "Lost the selected supporter group before the return"):return false
    if not await capture_folio("01-before.png",line):return false
    if not await click("challenge-game-2",true) or not await click("match-programme",true):return false
    if not await capture_folio("02-return.png",node("programme-origin")):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await click("nav-world",true):return false
    var after:=read_slot()
    var seasons:Array=after.Seasons.filter(func(item):return item.CompetitionId.begins_with("77000000-0000-0008-0010"))
    var moved:Array=after.History.filter(func(h):return h.Type=="LeagueDivisionChanges" and h.Date==decision)
    line=node("challenge-status") as Label
    if not check(seasons.size()==previous.size()+2 and seasons.all(func(t):return t.FixtureIds.size()==240) and
        moved.size()==1 and after.SelectedOrganizationId==before.SelectedOrganizationId and
        line!=null and choose("next season","следующий сезон") in line.text,"Missing decision after both legs"):return false
    var observed:="total"
    for first in games.filter(func(f):return f.Result!=null):
        var legs:Array=after.Fixtures.filter(func(f):return f.HomeClubId==first.AwayClubId and f.AwayClubId==first.HomeClubId and f.Date==decision)
        if not check(legs.size()==1 and legs[0].Result!=null,"Missing return match"):return false
        var last:Dictionary=legs[0].Result
        var margin:=int(first.Result.HomeGoals+last.AwayGoals-first.Result.AwayGoals-last.HomeGoals)
        var row:=node("challenge-pair-1" if first.Id.ends_with("0001") else "challenge-pair-2") as Label
        if margin==0:
            margin=int(last.AwayGoals-first.Result.AwayGoals)
            if margin==0:
                observed="kicks"
                var win:="10000000-0000-0008-0010-00000000000a"
                if not check((first.HomeClubId==win or first.AwayClubId==win) and choose("pens.","пен.") in row.text,
                    "Unexpected penalty pairing or missing result"):return false
                margin=1 if first.HomeClubId==win else -1
            else:
                observed="away"
                if not check(choose("away goals","голы в гостях") in row.text and choose("pens.","пен.") not in row.text,
                    "Away-goal tie marked as penalties"):return false
        var winner:String=first.HomeClubId if margin>0 else first.AwayClubId
        var loser:String=first.HomeClubId if margin<0 else first.AwayClubId
        if not check(seasons[-2].ParticipantClubIds.has(winner) and seasons[-1].ParticipantClubIds.has(loser),
            "Wrong winner in next division"):return false
    if not check(observed==mode,"The target finish did not occur"):return false
    if not await capture_folio("03-winner.png",line):return false
    print("GODOT ZELLIJ RETURN PASS ",choose("EN","RU")," ",root.size," ties=2 games=4 rule=",observed," reload=1")
    return true
