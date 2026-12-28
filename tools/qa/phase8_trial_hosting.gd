extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var claims:=OS.get_cmdline_user_args().has("--claims")
    var ready:=OS.get_cmdline_user_args().has("--ready")
    if not await click("nav-group",true) or not await click("read-admissions",true):return false
    var dossier:=platform_control("assembly-candidate-grounds") as Label
    var approve:=platform_control("assembly-admit-member") as Button
    var names:=platform_control("assembly-recruitment-list") as ItemList
    if not check(dossier!=null and names!=null and approve!=null and approve.disabled!=ready and
        choose("Each booked home","Один пробный") in dossier.text and
        (choose("Twice left behind","Дважды не уехали") in dossier.text)==claims,
        "Expected the trial and any repeated claims on the active bid"):return false
    var person:=str(names.get_item_metadata(names.get_selected_items()[0]))
    var wallet:Dictionary=before.Organizations.filter(func(g):return g.Id==owner)[0]
    if not await capture_folio("01-register.png",dossier):return false
    if ready and not await click("assembly-admit-member",true):return false
    var after:=await read_pointer_save()
    if ready:
        var bid:Dictionary=after.MembershipCandidacies.filter(func(b):return b.OrganizationId==owner and b.CharacterId==person)[0]
        var note:Dictionary=after.History.filter(func(h):return h.Id==bid.ResolutionHistoryId)[0]
        var refs:Array=note.RelatedEntityIds
        var home:Dictionary=after.MatchdayPlans.filter(func(p):return p.OrganizationId==owner and p.FixtureId==refs[3])[0]
        if not check(after.FormatVersion==251 and bid.AdmittedBy==1 and note.Type=="CandidateAdmitted" and
            refs.size()==(18 if claims else 6) and home.Venue==0 and home.Outcome.HistoryId==refs[4] and
            after.Transactions==before.Transactions and after.Organizations.filter(func(g):return g.Id==owner)[0].Cash==wallet.Cash,
            "Admission must use one dated home visit and the named returns"):return false
        if not claims:
            var other:=platform_control("assembly-admit-member") as Button
            if not check(other!=null and other.disabled,"Double use of home day"):return false
            if not await capture_folio("02-consumed.png",platform_control("assembly-candidate-grounds")):return false
    elif not check(after==before,"Review changed pending application"):return false
    if not await reload_career() or not check(after==await read_pointer_save(),"Decision changed on reload"):return false
    print("HOSTING ",before.CurrentDate," claims=",claims," ready=",ready)
    return true
