extends "phase8_independent_role_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var choice:Dictionary=before.History.filter(func(h):return h.Type=="ApprenticeInterest" and h.RestrictedTo==[owner])[0]
    var learner:String=choice.RelatedEntityIds[1]
    var who:Dictionary=before.Characters.filter(func(c):return c.Id==learner)[0]
    var lead:=OS.get_cmdline_user_args().has("--lead")
    var both:=not OS.get_cmdline_user_args().has("--missed")
    var expected:="LearnerLeads" if lead else ("Compare" if both else "Independent")
    if not await click("nav-group",true):return false
    var folder:=node("group-register") as FoldableContainer
    folder.folded=false
    for i in 4:await process_frame
    if not await click("group-register-page-1",true):return false
    var people:=node("group-register-members") as ItemList
    for i in people.item_count:
        if who.Name in people.get_item_text(i):
            people.select(i)
            people.item_selected.emit(i)
            break
    for i in 5:await process_frame
    var offer:=node("practice-advice-offer") as Label
    if not check(offer!=null and offer.is_visible_in_tree() and offer.get_meta("both")==both and
        "1 / 2" in (node("member-practice") as Label).text,"Missing first shift or incorrect mentor attendance"):return false
    if not await capture_folio("01-offer.png",offer):return false
    if not await click("practice-advice-lead" if lead else "practice-advice-compare",true):return false
    for i in 6:await process_frame
    var reply:=node("practice-advice-answer") as Label
    if not check(reply!=null and reply.get_meta("reply")==expected and who.Name in reply.text and
        (choose("Trip cost","Выезд обошёлся") in reply.text)==(choice.Description=="Logistics" and expected!="Independent") and
        (choose("Materials cost","На материалы") in reply.text)==(choice.Description=="CulturalWork" and expected!="Independent") and
        node("practice-advice-offer")==null,"Missing reply or duplicate invitation"):return false
    if not await capture_folio("02-reply.png",reply) or not await click("campaign-save-command",true):return false
    var after:=read_slot()
    var proof:Array=after.History.filter(func(h):return h.Type=="ApprenticeDebrief")
    if not check(after.FormatVersion==202 and proof.size()==1 and proof[0].Description==expected and
        proof[0].RestrictedTo==[owner] and proof[0].RelatedEntityIds[4]==choice.Id and after.Transactions==before.Transactions and
        after.Characters.filter(func(c):return c.Id==learner)[0].Skills==who.Skills and
        (after.Relationships==before.Relationships)==(expected=="Independent"),"Wrong consequences, privacy, lesson or format"):return false
    if not await click("practice-advice-source",true):return false
    for i in 6:await process_frame
    var paper:=node("archive-open-document")
    if not check(paper!=null and paper.get_meta("history_id")==proof[0].Id.replace("-",""),"Archive lost the reply"):return false
    if not await capture_folio("03-proof.png",node("archive-desk")) or not await reload_career():return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    var settled:=read_slot()
    if not check(settled.History.filter(func(h):return h.Type=="ApprenticeDebrief")==proof and
        settled.History.filter(func(h):return h.Type=="ApprenticePractice" and learner in h.RelatedEntityIds).size()==1,
        "Second paid appearance did not survive the conversation"):return false
    print("GODOT APPRENTICE ADVICE PASS ",choose("EN","RU")," ",expected," two paid shifts")
    return true
