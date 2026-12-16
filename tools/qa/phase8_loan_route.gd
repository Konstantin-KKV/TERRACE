extends "phase73_balance_route.gd"

func library()->bool:
    if node("loan-title")!=null and node("loan-title").is_visible_in_tree():return true
    if not await click("nav-world",true):return false
    return await click("world-open-exchange",true)

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var how:="make-facsimile" if OS.get_cmdline_user_args().has("--copy") else "keep-filed" if OS.get_cmdline_user_args().has("--leave") else "oral-apprenticeship"
    if not check(before.CurrentDate=="2051-08-14" and before.MillhavenLetters.size()==2 and
        not before.has("ArchiveRequest"),"Not the 25th anniversary"):return false
    if not await library() or not await capture_folio("01-invitation.png",node("loan-title")):return false
    if not await click("loan-invite",true) or not await capture_folio("02-admission.png",node("loan-title")):return false
    var nominated:=await read_pointer_save()
    var pupil:Dictionary=nominated.Characters.filter(func(c):return c.Name=="Liv Halm")[0]
    var witness:Dictionary=nominated.Characters.filter(func(c):return c.Name=="Erik Vale")[0]
    var before_group:Dictionary=before.Organizations.filter(func(g):return g.Id==owner)[0]
    if not check(nominated.FormatVersion==118 and nominated.ArchiveRequest.Branch.Value==owner and
        nominated.MembershipCandidacies.any(func(c):return c.OrganizationId==owner and c.CharacterId==pupil.Id)
        and node("loan-evening")==null,"Admission bypassed"):return false
    if not await reload_career() or not await library() or not await click("loan-admit",true):return false
    if not await click("loan-evening",true):return false
    var booked:=await read_pointer_save()
    var house:Dictionary=booked.Organizations.filter(func(g):return g.Id==owner)[0]
    if not check(house.Cash==before_group.Cash-35 and house.LeadershipConfidence==max(0,before_group.LeadershipConfidence-10) and
        house.Members.has(pupil.Id),"Admission cost or meeting price does not agree"):return false
    if not await click("campaign-advance-week",true) or not await library():return false
    if not check(node("loan-terms")!=null,"Missing archive decision") or not await capture_folio("03-choice.png",node("loan-title")):return false
    var meeting:=await read_pointer_save()
    var proof:Array=meeting.History.filter(func(h):return h.Type=="ArchiveWitnessFound" and h.RestrictedTo==[owner])
    if not check(proof.size()==1 and proof[0].RelatedEntityIds.slice(3)==[witness.Id,pupil.Id] and
        before.Collectibles.any(func(c):return c.Id==proof[0].RelatedEntityIds[1] and c.OwnerId!=owner and c.SourceEventId==before.MillhavenLetters[0].Evening.Value),"Wrong programme, owner or witness"):return false
    if not await click("loan-"+how,true):return false
    var signed:=await read_pointer_save()
    var expense:Array=signed.Transactions.filter(func(t):return t.Category=="Programme facsimile" and t.Source==owner and t.Amount==-35)
    if not check(expense.size()==int(how=="make-facsimile") and
        signed.Characters.filter(func(c):return c.Id==pupil.Id)[0].Skills==pupil.Skills,"Wrong fee or early skill"):return false
    if not await reload_career() or not await library() or not check(node("loan-wait")!=null,"Missing decision record"):return false
    if not await capture_folio("04-diary.png",node("loan-title")):return false
    for week in 3:
        if not await click("campaign-advance-week",true):return false
    var settled:=await read_pointer_save()
    if not await reload_career() or not await library():return false
    var final:=await read_pointer_save()
    var skills:Array=final.Characters.filter(func(c):return c.Id==pupil.Id)[0].Skills.map(func(value):return int(value))
    var lesson:Array=final.History.filter(func(h):return h.Type=="ArchiveSkillPassed" and h.RelatedEntityIds.has(pupil.Id))
    if not check(final.ArchiveRequest==nominated.ArchiveRequest and final.History==settled.History and
        final.Collectibles.has(before.Collectibles.filter(func(c):return c.Id==proof[0].RelatedEntityIds[1])[0]) and
        lesson.size()==int(how!="keep-filed") and skills.has(0)==(how=="make-facsimile") and skills.has(5)==(how=="oral-apprenticeship"),
        "Incorrect skill, history or original owner"):return false
    if not await capture_folio("05-result.png",node("loan-title")):return false
    var record:String=lesson[0].Id if lesson.size() else final.ArchiveRequest.Record.Value
    if not await click("loan-outcome" if lesson.size() else "loan-request",true):return false
    var doc:=node("archive-open-document")
    if not check(doc!=null and str(doc.get_meta("history_id",""))==record.replace("-",""),"Wrong historical source"):return false
    if not await capture_folio("06-record.png",doc):return false
    print("GODOT ARCHIVE LOAN PASS ",root.size," ",choose("EN","RU")," route=",how," learned=",lesson.size()," cost=",35+expense.size()*35," owner=1 reload=3")
    return true
