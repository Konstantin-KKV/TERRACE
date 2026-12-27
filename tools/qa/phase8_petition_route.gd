extends "phase73_balance_route.gd"

func duties(which:int)->bool:
    if not await click("read-duties",true):return false
    var picker:=node("career-duty-kind") as OptionButton
    if not check(picker!=null and picker.item_count>which,"No duty for this member"):return false
    picker.select(which)
    picker.item_selected.emit(which)
    for i in 6:await process_frame
    return true

func contribution(before:Dictionary)->bool:
    var pair:=not OS.get_cmdline_user_args().has("--alone")
    if not await duties(2):return false
    var signers:=node("petition-signers") as Label
    if not check(signers!=null and node("petition-table")!=null,"The minority has no opportunity to speak"):return false
    if not await capture_folio("01-agenda.png",signers):return false
    if not await click("petition-table" if pair else "career-duty-terrace-neutrality",true):return false
    var asked:=await read_pointer_save()
    var q:Dictionary=asked.PolicyDisputes.back()
    if not check(q.has("Petition")==pair and asked.PolicyDisputes.size()==2 and
        asked.PolicyDisputes[0]==before.PolicyDisputes[0] and asked.Transactions==before.Transactions and
        asked.PersonalCareer.Duties.back().Hours==1 and q.SettledPosition==null,"An application settled the motion or took money"):return false
    if not await reload_career() or not check(asked==await read_pointer_save(),"Application failed to round-trip"):return false
    if not await click("campaign-advance-week",true) or not await duties(4):return false
    if not check((node("petition-ballot")!=null)==pair,"Lost attribution"):return false
    if not await capture_folio("02-hearing.png",node("career-duty-kind")):return false
    if not await click("career-duty-vote-Against",true):return false
    var final:=await read_pointer_save()
    var ballot:Dictionary=final.PersonalCareer.Duties.back().Ballot
    var last:Dictionary=final.PolicyDisputes.back()
    if not check(ballot.Against==(3 if pair else 2) and ballot.For==(1 if pair else 2) and
        (last.SettledPosition==1 if pair else last.SettledPosition==null) and
        final.PolicyDisputes[0]==before.PolicyDisputes[0],"Wrong vote or rewritten earlier decision"):return false
    if not await capture_folio("03-ballot.png",node("career-duty-kind")):return false
    if not await click("campaign-career-mode",true) or not await click("nav-group",true) or not await click("read-minutes",true):return false
    var key:=str(last.Id).replace("-","")
    if not check((node("petition-"+key)!=null)==pair,"Missing petition in council book"):return false
    if pair:
        if not await capture_folio("04-book.png",node("petition-"+key)):return false
        if not await click("petition-first-"+key,true):return false
        for frame in 6:await process_frame
        var detail:=node("archive-selected-detail") as Label
        if not check(detail!=null and detail.is_visible_in_tree() and detail.text.length()>0,"Missing earlier vote"):return false
    var result:=await read_pointer_save()
    if not await reload_career() or not check(result==await read_pointer_save(),"Lost the decision"):return false
    print("GODOT PETITION PASS ",root.size," joint=",pair," vote=",ballot.Against,"/",ballot.For)
    return true
