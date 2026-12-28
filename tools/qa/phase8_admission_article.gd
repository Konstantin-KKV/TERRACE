extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var initial:Dictionary=before.MembershipCandidacies.filter(func(b):return b.OrganizationId==owner)[0]
    var word:=OS.get_cmdline_user_args().has("--word")
    var ready:=OS.get_cmdline_user_args().has("--ready")
    if not await click("nav-group",true) or not await click("read-admissions",true):return false
    var names:=platform_control("assembly-recruitment-list") as ItemList
    if not check(names!=null,"Missing roll"):return false
    var sel:=names.get_selected_items()
    var slot:=-1
    for i in names.item_count:
        if str(names.get_item_metadata(i))==initial.CharacterId:slot=i
    if not check(slot>=0,"Missing actual candidate"):return false
    if not check(sel.size()==1 and sel[0]==slot,"Loading a slot hid its only unresolved bid"):return false
    for frame in 6:await process_frame
    var dossier:=platform_control("assembly-candidate-grounds") as Label
    var approve:=platform_control("assembly-admit-member") as Button
    if not check(dossier!=null and approve!=null and approve.disabled!=ready and
        "Пробный матч · Пробный матч" not in dossier.text and
        (choose("A match cannot","Матч не заменяет") in dossier.text)==word and
        (choose("A match stood with","Пробный матч") in dossier.text)!=word,
        "Expected nomination terms and eligibility on the council sheet"):return false
    if not await capture_folio("01-register.png",dossier):return false
    if ready and not await click("assembly-admit-member",true):return false
    var after:=await read_pointer_save()
    if ready:
        var bid:Dictionary=after.MembershipCandidacies.filter(func(b):return b.Id==initial.Id)[0]
        var note:Dictionary=after.History.filter(func(h):return h.Id==bid.ResolutionHistoryId)[0]
        var refs:Array=note.RelatedEntityIds
        if not check(bid.AdmittedBy==1 and note.Type=="CandidateAdmitted" and
            bid.get("Article")==initial.get("Article") and after.Transactions==before.Transactions and
            (refs.size()==3 if not initial.has("Article") else refs.size()==4 and
            refs[3]==before.MatchdayPlans.filter(func(p):return p.OrganizationId==owner)[0].FixtureId),
            "Wrong trial proof or extra charge"):return false
    elif not check(after==before,"Review changed pending application"):return false
    if not await reload_career() or not check(after==await read_pointer_save(),"Decision changed on reload"):return false
    print("ADMISSION ",before.CurrentDate," word=",word," ready=",ready)
    return true

func contribution(before:Dictionary)->bool:
    var word:=OS.get_cmdline_user_args().has("--word")
    var ready:=OS.get_cmdline_user_args().has("--ready")
    var who:String=before.PersonalCareer.CharacterId.Value
    if not await click("read-membership",true):return false
    var line:=platform_control("career-admission-terms")
    if not check(line!=null and (choose("Attendance alone","Одного посещения") in line.get_child(1).text)==word,
        "Missing membership terms before last day"):return false
    if not await capture_folio("01-deadline.png",line):return false
    if not await click("campaign-advance-day",true) or not await click("read-membership",true):return false
    var after:=await read_pointer_save()
    var bid:Dictionary=after.MembershipCandidacies.filter(func(b):return b.CharacterId==who)[0]
    if not check(after.FormatVersion==266 and bid.ResolvedOn==after.CurrentDate and
        bid.Status==(1 if ready else 2) and (bid.AdmittedBy==1 if ready else bid.AdmittedBy==null),
        "The signed application did not settle on the seventh day"):return false
    if not await capture_folio("02-outcome.png",platform_control("career-group")):return false
    if not await reload_career() or not check(after==await read_pointer_save(),"Application changed on reload"):return false
    print("PRIVATE ADMISSION ",after.CurrentDate," word=",word," ready=",ready)
    return true
