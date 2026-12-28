extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var owner:String=before.SelectedOrganizationId
    var live:=flags.has("--live")
    var held:=flags.has("--held")
    var loser:=flags.has("--other")
    var home:=flags.has("--home")
    var state:=before
    if live:
        if not await click("campaign-advance-day",true):return false
        state=await read_pointer_save()
    var letters:Array=state.History.filter(func(h):return h.Type.begins_with("ClubInvitation"))
    if not check(letters.size()==1 and state.FormatVersion==252,"Missing shared answer"):return false
    var letter:Dictionary=letters.front()
    var person:String=letter.RelatedEntityIds.front()
    var bids:Array=state.MembershipCandidacies.filter(func(b):return b.CharacterId==person)
    if not check((bids.is_empty() if held else bids.size()==1) and letter.RestrictedTo.size()==2 and
        (owner not in letter.RestrictedTo if live else owner in letter.RestrictedTo),"Invitation audience or bid duplicated"):return false
    if live:
        if not check(bids[0].ResolvedOn==null and bids[0].NominatedByNpc,"Missing interim nomination"):return false
        if not await reload_career() or not await click("campaign-advance-day",true):return false
        state=await read_pointer_save()
        bids=state.MembershipCandidacies.filter(func(b):return b.CharacterId==person)
        if not check(bids.size()==1 and bids[0].AdmittedBy==0 and bids[0].ResolvedOn==state.CurrentDate and
            state.History.filter(func(h):return h.Type.begins_with("ClubInvitation"))==letters,"Lost admission across opening day"):return false
    if not await click("nav-group",true) or not await click("read-admissions",true):return false
    var summary:=platform_control("assembly-invitation-answer") as Label
    if live:
        if not check(summary==null,"Uninvolved branch learned rival offers"):return false
        if not await capture("01-branch.png"):return false
    else:
        if not check(summary!=null and "Nikita" in summary.text and "North Stand" in summary.text and
            "Railway" in summary.text and ("Trust" not in summary.text) and
            (choose("deferred","отложен") in summary.text)==held and
            (platform_control("assembly-invitation-outcome")!=null)==(not held and not loser) and
            (platform_control("assembly-invitation-home")!=null)==home,"Bad invitation summary"):return false
        if not await capture_folio("01-answer.png",summary):return false
        var control:="letter"
        var source:String=letter.Id
        if home:
            control="home"
            source=letter.RelatedEntityIds.back()
        elif flags.has("--admitted"):
            control="outcome"
            source=bids[0].ResolutionHistoryId
        if not await click("assembly-invitation-"+control,true):return false
        var page:=platform_control("archive-open-document")
        if not check(page!=null and str(page.get_meta("history_id",""))==source.replace("-",""),"Wrong historical link"):return false
        if not await capture_folio("02-file.png",page):return false
    if not check(state==await read_pointer_save(),"Reading the invitations changed the file"):return false
    if not await reload_career() or not check(state==await read_pointer_save(),"Changed after reload"):return false
    var choice:="deferred"
    if not held:
        var team:Dictionary=state.Organizations.filter(func(g):return g.Id==bids[0].OrganizationId)[0]
        choice=team.Name
    print("INVITATIONS ",letter.Type," live=",live," other=",loser," choice=",choice)
    return true
