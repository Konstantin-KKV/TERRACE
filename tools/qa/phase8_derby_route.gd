extends "phase73_balance_route.gd"

func find_page(match_id:String,bench:bool=false)->bool:
    if find_button("read-city-life",true)==null and not await click("campaign-career-mode",true):return false
    if not await click("read-city-life",true):return false
    var go:=find_button("oral-derby",true)
    if not check(go!=null and go.get_meta("fixture_id","")==match_id,"Desk link points to another fixture"):return false
    if not await click_button(go) or not await click("match-programme",true):return false
    return check(node("programme-bench" if bench else "programme-signatures")!=null,"Missing signature box")

func meeting(before:Dictionary)->bool:
    var expected:=OS.get_cmdline_user_args().has("--met")
    var page:Dictionary=before.PersonalCareer.OralHistory[0]
    var fixture:String=page.Derby.Value
    if not check(before.FormatVersion==150 and page.Edition==9 and page.Group.Value==before.SelectedOrganizationId and
        before.History.all(func(h):return h.Type!="LocalPrintProof"),"Unexpected early meeting"):return false
    if not await find_page(fixture,true):return false
    if not check(choose("planned","назначена") in node("programme-bench").text and
        node("derby-first")==null and node("derby-second")==null,"Ticket alone announced a meeting"):return false
    if not await capture_folio("01-before.png",node("programme-bench")):return false
    if not await click("campaign-advance-day",true) or not await click("campaign-save-command",true):return false
    if not await reload_career():return false
    var after:=read_slot()
    var plans:Array=after.MatchdayPlans.filter(func(p):return p.FixtureId==fixture and p.Outcome!=null)
    var receipts:Array=after.History.filter(func(h):return h.Type=="LocalPrintProof")
    if not check(after.PersonalCareer.OralHistory[0]==page and receipts.size()==1 and receipts[0].Description=="BenchInvitation" and
        receipts[0].RestrictedTo.is_empty() and (not expected or plans.size()==2),
        "Lost a receipt, booking or private invitation"):return false
    if not await find_page(fixture,true):return false
    var heading:=node("programme-bench") as Label
    var words:=choose("both arrived","встретились") if expected else choose("missed meeting","не состоялась")
    if not check(heading!=null and words in heading.text and node("derby-first")==null and node("derby-second")==null and
        node("programme-signatures")==null and node("programme-bench-note")!=null,"Missing meeting or private print escaped"):return false
    if not await capture_folio("02-after.png",heading):return false
    print("GODOT BENCH PASS ",choose("EN","RU")," ",root.size," together=",int(expected)," reload=1")
    return true

func capacity(before:Dictionary)->bool:
    if OS.get_cmdline_user_args().has("--bench"):return await meeting(before)
    var missing:=OS.get_cmdline_user_args().has("--blank")
    var other:=OS.get_cmdline_user_args().has("--visitor")
    var single:=OS.get_cmdline_user_args().has("--single")
    var page:Dictionary=before.PersonalCareer.OralHistory[0]
    var fixture:String=page.Derby.Value
    if not check(before.FormatVersion==141 and page.Edition==7 and page.Group.Value==before.SelectedOrganizationId and
        before.History.all(func(h):return h.Type!="LocalPrintProof"),"Unexpected early print"):return false
    if not await find_page(fixture):return false
    if not check(node("derby-first")==null and node("derby-second")==null,"Booking made private captions public"):return false
    if not await capture_folio("01-before.png",node("programme-signatures")):return false
    if not await click("campaign-advance-day",true) or not await click("campaign-save-command",true):return false
    if not await reload_career():return false
    var after:=read_slot()
    var plans:Array=after.MatchdayPlans.filter(func(p):return p.OrganizationId==before.SelectedOrganizationId and p.FixtureId==fixture)
    if not check(after.PersonalCareer.OralHistory[0]==page and after.History.filter(func(h):return h.Type=="LocalPrintProof").size()==1 and
        (plans.is_empty() if missing else (plans.size()==1 and plans[0].Outcome.AttendeeIds.has(page.Host.Value) and
        (plans[0].Outcome.AttendeeIds.has(page.Partner.Value)!=single) and plans[0].Venue==int(other))),"Match attendance or receipt lost"):return false
    if not await find_page(fixture):return false
    var headline:=node("programme-signatures") as Label
    var a:=node("derby-first") as Label
    var b:=node("derby-second") as Label
    if missing:
        if not check(a==null and b==null and choose("No signatures","Без подписей") in headline.text,"Unattended print exposed private text"):return false
    elif single:
        if not check(a!=null and b==null and "1 / 2" in headline.text and "Kemal Ozkan" in a.text,
            "The absent writer appeared in print"):return false
    else:
        if not check(a!=null and b!=null and "2 / 2" in headline.text and
            ("Kemal Ozkan" if other else "Elli Kyriakou") in a.text and ("Irini Demetriou" if other else "Deniz Aksoy") in b.text,
            "Lost the actual authors or mixed derby sides"):return false
    if not await capture_folio("02-after.png",headline):return false
    print("GODOT DERBY PASS ",choose("EN","RU")," ",root.size," away=",int(other)," signed=",0 if missing else 1 if single else 2," reload=1")
    return true
