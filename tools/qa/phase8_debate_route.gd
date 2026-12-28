extends "career_path_route.gd"

func dossier() -> bool:
    if node("relationship-meeting")!=null and node("relationship-meeting").is_visible_in_tree():return true
    if not await click("nav-relationships",true):return false
    if node("relationship-meeting").is_visible_in_tree():return true
    return await click("read-dossier",true)

func run() -> void:
    var dir := "terrace-reports-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Unsafe meeting slot"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var route:="Sport"
    for flag in ["Mediate","Accept","Postpone","Decline","Discuss","Drive"]:
        if OS.get_cmdline_user_args().has("--"+flag.to_lower()):route=flag
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")) or not await dossier():return
    if not check(node("programme-Invite")==null,"Question without a meeting"):return
    if not await click("relationship-meeting",true):return
    var met:=await read_pointer_save()
    var purchase:Dictionary=met.Transactions.back()
    if not check(purchase.Amount==-50 and purchase.Category=="Relations" and not met.has("StandDebates"),
        "Expected a meeting and no automatic rivalry"):return
    var overdue:=OS.get_cmdline_user_args().has("--overdue")
    if russian and not check("Просьба об авансе" in node("relationship-request").text,"Untranslated request"):return
    if overdue:
        if not await click("relationship-request",true):return
        var pay:=node("advance-choice-advance-funds")
        if not check(pay!=null and (not russian or "Дать" in pay.text),"Missing payment option"):return
        if not await capture_folio("00-request.png",node("council-request-details")) or not await click("advance-choice-advance-funds",true):return
        var paid:=await read_pointer_save()
        var transfer:Array=paid.Transactions.filter(func(t):return t.Category=="Advance")
        if not check(transfer.size()==2 and transfer[0].Amount==-150 and transfer[1].Amount==150,
            "Advance should debit one side and credit the other"):return
        if not await reload_career():return
        for week in 5:
            if not await click("campaign-advance-week",true):return
        var late:=await read_pointer_save()
        if not check(late.History.any(func(h):return h.Type=="ObligationMissed"),"The advance was settled"):return
        if not await dossier() or not await click("relationship-meeting",true):return
    if not await capture_folio("01-invite.png",node("programme-title")) or not await click("programme-Invite",true):return
    var invited:=await read_pointer_save()
    for option in (["Sport","Decline"] if overdue else ["Accept","Discuss","Mediate","Sport","Postpone","Decline"]):
        if not check(node("programme-"+option)!=null,"Missing choice "+option):return
    if route=="Drive":
        var summary:=node("programme-shift") as Label
        if not check(summary!=null and choose("debts","долги") in summary.text and node("programme-Drive")!=null,
            "Missing debt terms or volunteers"):return
    if not await capture_folio("02-choice.png",node("programme-title")) or not await click("programme-"+route,true):return
    var offered:=await read_pointer_save()
    if not check(offered.FormatVersion>=96 and offered.StandDebates.size()==1 and offered.StandDebates[0].Entries.size()==2,
        "Expected one dated choice"):return
    var last:Dictionary=offered.StandDebates[0].Entries.back()
    if not await capture_folio("03-reply.png",node("programme-title")):return
    if not await reload_career() or not await dossier():return
    if not check(node("programme-Sport")==null and await read_pointer_save()==offered,"Choice lost or charged twice"):return
    if route=="Drive":
        var food:Dictionary=offered.CommunityEvents.filter(func(e):return e.Id==last.Cup.Value)[0]
        if not check(offered.FormatVersion==137 and food.Cost==60 and food.RequiredParticipants==3 and
            food.Outcome==null and last.People.size()==4 and food.FundId==null and
            offered.Transactions.back().Id==food.TransactionId and offered.Transactions.back().Amount==-60,
            "Wrong depot fee, crew or required hands"):return
    elif overdue:
        if not check(last.Cup==null and offered.Transactions==invited.Transactions,"A refused cup was charged"):return
    elif route=="Sport":
        var cup:Dictionary=offered.CommunityEvents.filter(func(e):return e.Id==last.Cup.Value)[0]
        if not check(cup.Cost==65 and cup.RequiredParticipants==4 and cup.Outcome==null and
            offered.Transactions.back().Id==cup.TransactionId and offered.Transactions.back().Amount==-65,
            "Tournament fee or reservation missing"):return
    elif route=="Accept":
        if not await click("programme-fixture",true) or not await click("matchday-book-on-ticket-home-banner",true):return
    elif route=="Postpone":
        if not check(node("programme-Withdraw")!=null,"Missing withdrawal"):return
        if not await click("programme-Withdraw",true):return
    for i in (2 if route=="Accept" else 1):
        if not await click("campaign-advance-week",true):return
    var after:=await read_pointer_save()
    var entry:Dictionary=after.StandDebates[0].Entries.back()
    var result:Dictionary=after.History.filter(func(h):return h.Id==entry.Record.Value)[0]
    var expected:String={"Sport":"Played","Drive":"Distributed","Accept":"JointReport","Postpone":"Withdraw","Mediate":"Reconciled",
        "Decline":"Decline","Discuss":"Discuss"}[route]
    if overdue and route!="Drive":expected="Refused"
    print("Record ",result.Description," witnesses=",entry.People.size())
    if not check(result.Type==("JointDepotShift" if route=="Drive" else "StandProgrammeDebate") and expected in result.Description and
        result.RestrictedTo.size()==2 and entry.Due==null,"Wrong outcome or audience"):return
    if route=="Drive":
        var food:Dictionary=after.CommunityEvents.filter(func(e):return e.Id==last.Cup.Value)[0]
        var debts:Array=invited.RelationshipFacts.filter(func(f):return f.Amount==150 and f.DefaultedOn!=null and f.ResolvedOn==null)
        var remaining:Array=after.RelationshipFacts.filter(func(f):return f.Amount==150 and f.DefaultedOn!=null and f.ResolvedOn==null)
        if not check(debts.size()==(1 if overdue else 0) and remaining==debts and
            food.Outcome.Impact==20 and entry.People.size()==4 and food.Outcome.Participants==entry.People.map(func(c):return c.Value) and
            after.Transactions.filter(func(t):return t.Id==food.TransactionId).size()==1,
            "Drive altered debt or lost the paid attendance record"):return
    if route=="Sport" and not overdue:
        var cup:Dictionary=after.CommunityEvents.filter(func(e):return e.Id==last.Cup.Value)[0]
        if not check(entry.People.size()==4 and entry.People.map(func(c):return c.Value)==cup.Outcome.Participants and
            after.Transactions.filter(func(t):return t.Id==cup.TransactionId).size()==1,"Cup roster or receipt changed"):return
    if route=="Accept":
        var attendees:Array=[]
        for plan in after.MatchdayPlans:
            if plan.FixtureId==last.Match.Value and plan.Outcome!=null:attendees.append_array(plan.Outcome.AttendeeIds)
        if not check(attendees.size()==entry.People.size() and entry.People.all(func(c):return c.Value in attendees),
            "A reporter was not at the match"):return
    if not await reload_career() or not await dossier() or not await capture_folio("04-result.png",node("programme-title")):return
    if route=="Drive" and not check("20" in node("programme-outcome").text and
        choose("Debts","долгам") in node("programme-outcome").text,"Missing depot outcome after restore"):return
    if not await click("programme-paper",true):return
    for frame in 7:await process_frame
    var paper:=node("archive-open-document")
    if not check(paper!=null and paper.get_meta("history_id","")==result.Id.replace("-",""),"Wrong byline record"):return
    if route=="Drive" and not check(node("archive-paper-title").text==choose("Joint depot shift","Общая смена у депо"),
        "Wrong title for the depot shift"):return
    if not await capture_folio("05-minutes.png",paper) or not check(await read_pointer_save()==after,"Changed on load"):return
    print("GODOT DEBATE PASS ",choose("EN","RU")," ",root.size," reply=",route," result=",expected)
    root.close_requested.emit()
