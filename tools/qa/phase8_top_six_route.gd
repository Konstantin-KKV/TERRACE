extends "phase73_balance_route.gd"

# Cross the last regular round in an isolated copy. The inherited runner
# checks the original file digest after the native save and reload.
func capacity(before:Dictionary)->bool:
    var lough:=OS.get_cmdline_user_args().has("--lough")
    var lana:=OS.get_cmdline_user_args().has("--lana")
    var title:=OS.get_cmdline_user_args().has("--upper")
    var regular:=135 if lana else 198
    var extra_count:=48 if lana else 30
    var games:=10 if lana and title else 9 if lana else 5
    var teams:=10 if lana else 12
    var origin:="terrace-lana" if lana else "terrace-lough" if lough else "terrace-firth"
    var initial:=1 if lough else 0
    var current:=func(s):return s.Seasons.filter(func(row):return row.ParticipantClubIds.size()==teams).back()
    var upper:Dictionary=current.call(before)
    var draws:=func(s):return s.History.filter(func(e):return e.Type=="LeaguePoolDraw")
    if not check(before.CircuitOrigin.Key==origin and upper.FixtureIds.size()==regular and
        draws.call(before).size()==initial and before.Fixtures.filter(func(f):return f.Id in upper.FixtureIds and f.Result==null).size()==(5 if lana else 6),
        "Expected one regular round left"):return false
    if not await click("nav-world",true):return false
    var rule:=node("season-movement-rule") as Label
    var race:=node("season-top-six") as Label
    if not check(rule!=null and ("27" if lana else "33") in rule.text and race!=null and race.is_visible_in_tree() and
        choose("Top six","За шестёрку") in race.text,"No active race for sixth on the season desk"):return false
    if not await capture_folio("01-race.png",race):return false
    if not await click("campaign-advance-day",true) or not await click("campaign-save-command",true):return false
    var after:=read_slot()
    var drawn:Dictionary=current.call(after)
    var extra:Array=drawn.FixtureIds.slice(regular)
    var final:Array=after.Fixtures.filter(func(f):return f.Id in extra)
    var us:String=after.Organizations.filter(func(o):return o.Id==after.SelectedOrganizationId)[0].ClubId
    var ours:Array=final.filter(func(f):return f.HomeClubId==us or f.AwayClubId==us)
    var records:Array=draws.call(after)
    if not check(after.SelectedOrganizationId==before.SelectedOrganizationId and drawn.FixtureIds.slice(0,regular)==upper.FixtureIds and
        extra.size()==extra_count and final.size()==extra_count and ours.size()==games and final.all(func(f):return f.Result==null and f.Date>after.CurrentDate) and
        records.size()==initial+1 and records.back().RelatedEntityIds.slice(1)==extra and
        records.back().Date==after.CurrentDate,"Incomplete split, fixture IDs or evidence"):return false
    if not await reload_career() or not await click("nav-world",true):return false
    var rebound:=node("season-movement-rule") as Label
    if not check(rebound!=null and node("season-top-six")==null and
        (choose("Title pool","За титул") in rebound.text or choose("Survival pool","За выживание") in rebound.text),
        "League section lost on reload"):return false
    if lana:
        var section:=choose("Title pool","За титул") if title else choose("Survival pool","За выживание")
        if not check(section in rebound.text and choose("rounded up","округлением вверх") in rebound.text and
            final.filter(func(f):return f.Id.begins_with("8d000000-0003")).size()==30 and
            final.filter(func(f):return f.Id.begins_with("8d000000-0004")).size()==18,
            "Wrong Lana pool label, carry or number of games"):return false
    var plot:=node("country-route-plot") as Control
    var ticket:=node("season-trip-ticket") as Control
    var action:=node("season-away-action") as Button
    var left:=node("regional-journeys") as Control
    var right:=node("world-match-column") as Control
    if not check(plot!=null and ticket!=null and left!=null and right!=null and action!=null and
        ticket.get_parent()==left and ticket.is_ancestor_of(action) and ticket.is_visible_in_tree() and
        plot.get_global_rect().end.y<=ticket.global_position.y and ticket.get_global_rect().end.x<=right.global_position.x+1 and
        ticket.get_global_rect().end.y>=right.get_global_rect().end.y-4 and
        final.any(func(g):return g.Id==action.get_meta("fixture_id","") and g.AwayClubId==us),"Stale or displaced regional away ticket"):return false
    print("REGIONAL TICKET ",root.size," map=",plot.size," left=",left.size," right=",right.size)
    if not await capture_folio("02-section.png",rebound) or not await click("campaign-save-command",true):return false
    var saved:=read_slot()
    if not check(after.Seasons==saved.Seasons and after.Fixtures==saved.Fixtures and draws.call(saved)==records,
        "Changed draw on second save"):return false
    print("GODOT SECTION PASS ",choose("EN","RU")," ",root.size," ",origin," pools=",records.size()," games=",extra_count," club=",games," reload=1")
    return true
