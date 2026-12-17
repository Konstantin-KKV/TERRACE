extends "phase73_balance_route.gd"

func desks()->bool:
    if not await click("nav-world",true) or not await click("world-open-exchange",true):return false
    if node("readings-bond")==null and not await click("readings-open",true):return false
    return check(node("readings-bond")!=null and choose("Friends","Друзья") in node("readings-bond").text,
        "Need two completed readings")

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var rail:=not OS.get_cmdline_user_args().has("--coach")
    var rides:=before.MatchdayPlans.filter(func(p):return p.OrganizationId==owner and p.Venue==1 and p.Outcome!=null) as Array
    if not check(before.TwinEditions.size()==2 and rides.size()==1 and rides[0].Outcome.LeftBehindIds.size()==int(rail),
        "The two completed readings and the visitor list are missing"):return false
    if not await desks():return false
    var text:=choose("One reader missed the trip","Один участник пропустил выезд")
    var views:=node("readings-views") as Label
    var dissent:=node("readings-absent") as Label
    if not check(views!=null and str(int(rail)) in views.text and "4" in views.text and
        node("readings-Shared")!=null and node("readings-Separate")!=null and
        (dissent!=null)==rail and (not rail or text in dissent.text),
        "A missing traveller should have a voice and no personal veto"):return false
    if not await capture_folio("01-voice.png",node("readings-open")):return false
    if not await click("readings-Separate" if rail else "readings-Shared",true):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await desks():return false
    var saved:=read_slot()
    var issue:Dictionary=saved.TwinEditions.back()
    var opinion:Variant=issue.Home.get("Reservation")
    var page:=node("readings-receipt") as Label
    if not check(saved.TwinEditions.size()==3 and before.TwinEditions==saved.TwinEditions.slice(0,2) and
        issue.Result==1 and issue.Credit==int(not rail) and issue.Previous==before.TwinEditions[-1].Receipt and
        issue.Home.SeparateOnly==int(rail) and issue.Guest.get("Reservation")==null and
        ((opinion!=null and opinion.Matchday.Value==rides[0].Outcome.HistoryId and opinion.Readers==1 and
        saved.FormatVersion==138) if rail else opinion==null) and page!=null and (text in page.text)==rail and
        "3" in node("readings-bond").text,"Lost receipt, voters, travel reference or previous friendship"):return false
    if not await capture_folio("02-receipt.png",node("readings-open")):return false
    print("GODOT AWAY CREDIT PASS ",choose("EN","RU")," ",root.size," away=",rides[0].Outcome.AttendeeIds.size(),
        " requests=",int(rail)," exchanges=3")
    return true
