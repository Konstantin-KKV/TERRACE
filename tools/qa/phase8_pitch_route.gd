extends "phase8_design_commissions_route.gd"

# An independent artist proposes checks for a later home date. Browsing the
# board, signing a promise, submitting a study and issuing art are distinct.
func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    if not await use("campaign-career-mode"):return
    var picker := named("career-candidate") as OptionButton
    var row := -1
    for i in picker.item_count:
        if picker.get_item_text(i).begins_with("Yuri Gromov"):row=i
    if not need(row>=0,"Missing nonmember artist"):return
    picker.select(row)
    picker.item_selected.emit(row)
    for i in 5:await process_frame
    if not await activate(button("Begin as Yuri Gromov","Начать за: Yuri Gromov")):return
    var base := await snapshot()
    if not need(not base.PersonalCareer.has("DesignCommissions"),"Unexpected existing contract"):return
    if not await open_studio() or not await pick("size",1,true):return
    var selector := goods("pitch") as OptionButton
    if not need(selector!=null and selector.item_count==7 and selector.selected==0 and
        goods("refuse").is_visible_in_tree() and not (goods("shared") as BaseButton).button_pressed,
        "Missing solo noticeboard or artist choices"):return
    var board := str(goods("sector").get_meta("fixture",""))
    var terms := (goods("brief") as Label).text
    var fee := (goods("quote") as Label).text
    if not await studio_frame("00-board") or not await pick("pitch",3,true):return
    var later := str(goods("sector").get_meta("fixture",""))
    if not need(not later.is_empty() and not board.is_empty() and later!=board and
        not goods("refuse").is_visible_in_tree() and goods("accept").is_visible_in_tree() and
        (goods("brief") as Label).text!=terms and (goods("quote") as Label).text!=fee,
        "An artist proposal must change date, time and budget without a refusal"):return
    if not await studio_frame("01-proposal") or not await pick("pitch",0):return
    if not need(goods("sector").get_meta("fixture")==board and goods("refuse").is_visible_in_tree() and
        (goods("brief") as Label).text==terms and (goods("quote") as Label).text==fee,
        "Returning to the board changed the client's offer"):return
    if not await tap_good("close"):return
    if not need(base==await snapshot(),"Preview changed money, history or available work"):return

    if not await open_studio() or not await pick("size",1) or not await pick("pitch",3):return
    if not await tap_good("accept",true):return
    if not need(not goods("pitch").is_visible_in_tree() and (goods("shape") as OptionButton).selected==2 and
        (goods("width") as OptionButton).selected==1 and goods("sector").get_meta("fixture")==later,
        "A signed offer did not open on the promised checks and home match"):return
    var promised = goods("proof").get_meta("pattern")
    if not await pick("shape",0):return
    var wrong = goods("proof").get_meta("pattern")
    if not need(promised!=wrong,"Wrong cut produced the same proof"):return
    if not await tap_good("review",true) or not await tap_good("commit",true):return
    if not await studio_frame("02-mismatch") or not await tap_good("close"):return
    var work := await snapshot()
    if not need(work.FormatVersion>=174 and work.PersonalCareer.DesignCommissions.size()==1,
        "Proposal was not saved in a pitch-aware format"):return
    var job: Dictionary = work.PersonalCareer.DesignCommissions[0]
    if not need(job.Terms.Pitch==2 and job.Terms.Compact and job.Terms.Contributor==null and
        gid(job.Terms.Fixture)==later and job.Closure==null and job.Studies.size()==1 and
        job.Studies[0].Cut.Shape==0 and job.Studies[0].Verdict==6 and job.Studies[0].Hours==3 and
        work.StandDesigns==base.StandDesigns and work.Transactions.size()==base.Transactions.size()+1 and
        work.Transactions[-1].Category=="Design reserve" and work.Transactions[-1].Id==job.Reserve and
        work.Transactions[-1].Amount==-13,"A mismatched proposal must cost 2+1 h and hold 10+3 only"):return
    var signed: Array = work.History.filter(func(h):return gid(h.Id)==gid(job.Brief) and h.Type=="ArtBriefSigned")
    if not need(signed.size()==1 and signed[0].RestrictedTo==[] and signed[0].RelatedEntityIds.size()==7 and
        gid(signed[0].RelatedEntityIds[3])==later and signed[0].RelatedEntityIds[-1]==job.Reserve,
        "Missing private motif, match or reserve evidence"):return

    if not await load_artist():return
    if not need(goods("proof").get_meta("pattern")==wrong and (goods("review") as Button).disabled,
        "Reload forgot the requested revision or enabled an unchanged resubmission"):return
    if not await pick("shape",2,true) or not await tap_good("review"):return
    if not await studio_frame("03-revision") or not await tap_good("commit",true):return
    (goods("commit") as Button).pressed.emit()
    await process_frame
    if not await tap_good("close"):return
    var paid := await snapshot()
    var contract: Dictionary = paid.PersonalCareer.DesignCommissions[0]
    if not need(contract.Terms==job.Terms and contract.Brief==job.Brief and contract.Reserve==job.Reserve and
        contract.Studies.size()==2 and contract.Studies[0]==job.Studies[0] and contract.Studies[1].Hours==1 and
        contract.Studies[1].Cut.Shape==2 and contract.Studies[1].Verdict==0 and contract.Closure!=null and
        contract.Closure.Result==0 and paid.StandDesigns.size()==1 and paid.Choreographies==base.Choreographies,
        "Correction failed or prematurely ordered production"):return
    var design: Dictionary = paid.StandDesigns[0]
    var receipts: Array = paid.History.filter(func(h):return h.Type=="ArtBriefClosed" and gid(h.Id)==gid(contract.Closure.Receipt))
    if not need(paid.Transactions.size()==work.Transactions.size()+1 and paid.Transactions[-1].Amount==13 and
        paid.Transactions[-1].Category=="Personal: Design fee" and paid.Transactions[-1].Id==contract.Closure.Payment and
        gid(design.Id)==gid(contract.Closure.Drawing) and gid(design.DesignerId)==gid(job.Terms.Artist) and
        gid(design.OwnerId)==gid(job.Terms.Client) and design.Revisions[0].Layers.size()==2 and
        receipts.size()==1 and receipts[0].RestrictedTo==[] and contract.Closure.Payment in receipts[0].RelatedEntityIds and
        gid(receipts[0].RelatedEntityIds[-1])==gid(design.Id),"Incorrect solo fee, receipt or credit"):return
    if not await load_artist() or not await tap_good("portfolio"):return
    if not need(not goods("pitch").is_visible_in_tree() and goods("sector").get_meta("fixture")==later and
        goods("proof").get_meta("pattern")==promised and goods("quote").get_meta("published")==gid(design.Id) and
        goods("quote").get_meta("shown")==0,"The portfolio lost the pitched edition after loading"):return
    if not await studio_frame("04-portfolio") or not await pick("round",0):return
    if not need(goods("proof").get_meta("pattern")==wrong,"Portfolio replaced the rejected study"):return
    if not await tap_good("close"):return
    var reopened := await snapshot()
    if not need(reopened.PersonalCareer.DesignCommissions==paid.PersonalCareer.DesignCommissions and
        reopened.Transactions==paid.Transactions and reopened.History==paid.History,"Reading the portfolio changed the contract"):return
    print("GODOT ART PITCH PASS ",root.size," ",local("EN","RU")," solo checks work=3+1h fee=13 proofs=2")
