extends "phase8_joint_scope_route.gd"

func capacity(before:Dictionary)->bool:
    var contract:Dictionary=before.PersonalCareer.DesignCommissions[0]
    var display:Dictionary=before.Choreographies[0]
    var source:String=display.Outcome.HistoryId.replace("-","")
    var person:=func(key:Dictionary)->String:
        for actor in before.Characters:
            var id:Variant=actor.Id
            if (id.Value if id is Dictionary else id)==key.Value:return actor.Name
        return ""
    if not check(contract.Studies.size()==2 and before.StandDesigns[0].Revisions.size()==2 and
        display.Design.Revision==1,"Expected a revised, accepted joint design, played at r1"):return false
    var names:=["Yuri Gromov",person.call(contract.Terms.Contributor)]
    if not check(names[1].length()>0,"Unknown stripe author"):return false
    if not await click("nav-records",true) or not await click("read-newspaper",true):return false
    var papers:=node("wire-scope") as OptionButton
    if not check(papers!=null and papers.item_count==5,"Pilot press missing"):return false
    papers.select(4)
    papers.item_selected.emit(4)
    for i in 12:await process_frame
    var credit:=node("wire-art-credit") as Label
    if not check(credit!=null and credit.is_visible_in_tree() and credit.get_meta("source","")==source and
        "White band" in credit.text and names[0] in credit.text and names[1] in credit.text and
        not person.call(contract.Terms.Reviewer) in credit.text,"Wrong public artists"):return false
    var context:=node("wire-context") as Button
    if not check(context!=null and choose("carried out","Участвовали") in context.text,"Unlocalized press context"):return false
    if not await capture_folio("01-paper.png",node("wire-report")) or not await click("wire-context",true):return false
    for i in 10:await process_frame
    var archive:=node("archive-open-document")
    var facts:=node("archive-paper-facts") as Label
    if not check(archive!=null and archive.get_meta("history_id","")==source and facts!=null and
        names[0] in facts.text and names[1] in facts.text and "White band" in facts.text and
        not person.call(contract.Terms.Reviewer) in facts.text,"Lost byline in the public archive"):return false
    var detail:=node("archive-selected-detail") as Label
    if not check(detail!=null and choose("carried out","Участвовали") in detail.text,"Unlocalized report"):return false
    if not await capture_folio("02-archive.png",node("archive-desk")):return false
    return check(before==await read_pointer_save(),"Publication inspection changed a contract")
