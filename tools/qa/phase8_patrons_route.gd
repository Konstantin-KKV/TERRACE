extends "phase8_design_commissions_route.gd"

# Yuri is neither a leader nor a member. The funding account pays for art,
# while the beneficiary group only receives an approved drawing.
func patron_notice(publisher: bool) -> String:
    return local("Publisher","Издатель") if publisher else local("Club","Клуб")

func patron_labels() -> String:
    return (goods("client") as Label).text + "\n" + (goods("brief") as Label).text

func patron_unchanged(before: Dictionary, state: Dictionary) -> bool:
    return need(state.CurrentDate==before.CurrentDate and state.Organizations==before.Organizations and
        state.Choreographies==before.Choreographies and state.get("Banners")==before.get("Banners") and
        state.get("GoodsRuns")==before.get("GoodsRuns") and
        state.Transactions.slice(0,before.Transactions.size())==before.Transactions and
        state.History.slice(0,before.History.size())==before.History,
        "An external commission touched group funds, membership, physical stock or prior evidence")

func exercise() -> void:
    var publisher := OS.get_cmdline_user_args().has("--publisher")
    var issuer := 2 if publisher else 1
    var fee := 12 if publisher else 20
    var client_name := patron_notice(publisher)
    if not await activate(button("New campaign","Новая кампания")): return
    if current_scene.find_child("nav-culture",true,false)==null: await scene_changed
    if not await use("campaign-career-mode"): return
    var picker := named("career-candidate") as OptionButton
    var row := -1
    for i in picker.item_count:
        if picker.get_item_text(i).begins_with("Yuri Gromov"): row=i
    if not need(row>=0,"No independent artist"): return
    picker.select(row)
    picker.item_selected.emit(row)
    for i in 5: await process_frame
    if not await activate(button("Begin as Yuri Gromov","Начать за: Yuri Gromov")): return
    var base := await snapshot()
    if not need(not base.PersonalCareer.has("DesignCommissions"),"Unexpected prior work"): return
    if not await open_studio(): return
    # Deliberately enter with the opposite scope and let the commissioning rules select it.
    if not await pick("size",0 if publisher else 1): return
    if not await pick("pitch",6 if publisher else 5): return
    var labels := patron_labels()
    var fixture := str(goods("sector").get_meta("fixture",""))
    if not need(client_name.to_lower() in labels.to_lower() and str(fee) in (goods("quote") as Label).text and
        (goods("size") as OptionButton).selected==(1 if publisher else 0) and
        not (goods("shared") as BaseButton).button_pressed and not fixture.is_empty() and
        goods("accept").is_visible_in_tree(),"Wrong issuer, price or client scope in "+labels): return
    if not await studio_frame("01-terms") or not await tap_good("accept",true): return
    if not need((goods("width") as OptionButton).selected==(1 if publisher else 0) and
        (goods("place") as OptionButton).selected==1 and not goods("pitch").is_visible_in_tree() and
        goods("sector").get_meta("fixture")==fixture,"Incorrect signed format, position or fixture"): return
    if publisher and not need((goods("field") as OptionButton).selected==1 and
        (goods("ink") as OptionButton).selected==2,"A publisher must start in black on white"): return
    var title := goods("title") as LineEdit
    title.text = local("The printed end","Печатная трибуна") if publisher else local("The club rail","Клубная ограда")
    title.text_changed.emit(title.text)
    if not await studio_frame("02-signed"): return
    # Both cuts have the right size and contrast, but break the client's own rule.
    var matching = goods("proof").get_meta("pattern")
    if not await pick("ink" if publisher else "place",0): return
    var wrong = goods("proof").get_meta("pattern")
    if not need(wrong!=matching,"The submitted cut did not change"): return
    if not await tap_good("review") or not await tap_good("commit",true): return
    if not await studio_frame("03-revision") or not await tap_good("close"): return
    var held := await snapshot()
    if not patron_unchanged(base,held) or not need(held.FormatVersion>=175 and
        held.PersonalCareer.DesignCommissions.size()==1 and held.StandDesigns==base.StandDesigns and
        held.Transactions.size()==base.Transactions.size()+1,"Wrong reserve or premature issue"): return
    var job: Dictionary = held.PersonalCareer.DesignCommissions[0]
    var terms: Dictionary = job.Terms
    if not need(terms.Issuer==issuer and terms.Patron!=null and terms.Contributor==null and
        terms.get("Pitch")==null and terms.Compact==publisher and gid(terms.Fixture)==fixture and
        gid(held.PersonalCareer.CharacterId)==gid(terms.Artist) and job.Closure==null and job.Studies.size()==1 and
        job.Studies[0].Hours==(2 if publisher else 3) and job.Studies[0].Verdict==(8 if publisher else 7),
        "The issuer's review was bypassed, mispriced or filed against another artist"): return
    var groups: Array = base.Organizations.filter(func(o): return gid(o.Id)==gid(terms.Client))
    if not need(groups.size()==1 and groups[0].Name in labels and not groups[0].Members.has(terms.Artist.Value),
        "The beneficiary did not match the visible group or artist joined it"): return
    var clubs: Array = base.Clubs.filter(func(c): return c.Id==groups[0].ClubId)
    if not need(clubs.size()==1,"No unique club for this beneficiary"): return
    var venues: Array = base.Venues.filter(func(v): return v.Id==clubs[0].HomeVenueId)
    if not need(venues.size()==1 and terms.Patron==(venues[0].CityId if publisher else clubs[0].Id),
        "Funding identity is not this club or its home city"): return
    var account := "ArtFund/%d/%s/%s" % [issuer,gid(terms.Patron),str(terms.Offered).left(4)]
    var escrow := "Art/"+gid(job.Brief)
    var debit: Dictionary = held.Transactions[-1]
    if not need(debit.Id==job.Reserve and debit.Category=="Design reserve" and debit.Amount==-fee and
        debit.Source==account and debit.Destination==escrow and debit.Date==held.CurrentDate,
        "Wrong issuer account, debit or reserve "+str(debit)): return
    var briefs: Array = held.History.filter(func(h): return h.Type=="ArtBriefSigned")
    var reviews: Array = held.History.filter(func(h): return h.Type=="ArtRevisionReviewed")
    if not need(briefs.size()==1 and reviews.size()==1 and gid(briefs[0].Id)==gid(job.Brief) and
        briefs[0].RestrictedTo==[] and reviews[0].RestrictedTo==[] and gid(reviews[0].Id)==gid(job.Studies[0].Review) and
        gid(reviews[0].RelatedEntityIds[1])==gid(job.Brief),"Missing private signature or study receipt"): return
    var sign_refs: Array = briefs[0].RelatedEntityIds
    if not need(sign_refs.size()==8 and gid(sign_refs[0])==gid(terms.Client) and gid(sign_refs[1])==gid(terms.Artist) and
        gid(sign_refs[2])==gid(terms.Reviewer) and gid(sign_refs[3])==fixture and
        sign_refs[5]==terms.Patron and sign_refs[-1]==job.Reserve,"Unsigned payer, reviewer, group or debit"): return

    if not await load_artist(): return
    if not need(goods("proof").get_meta("pattern")==wrong and (goods("review") as Button).disabled and
        client_name.to_lower() in patron_labels().to_lower(),"Reload lost the requested change or patron"): return
    if publisher:
        if not await pick("ink",2,true): return
        if not need(goods("proof").get_meta("pattern")==matching,"Incorrect corrected edition"): return
        if not await tap_good("review",true): return
    else:
        if not await tap_good("withdraw") or not await tap_good("back"): return
        (goods("commit") as Button).pressed.emit()
        await process_frame
        if not need(goods("withdraw").is_visible_in_tree(),"Dismissed action released the reserve"): return
        if not await tap_good("withdraw",true): return
    if not await studio_frame("04-decision") or not await tap_good("commit"): return
    (goods("commit") as Button).pressed.emit()
    await process_frame
    if not await tap_good("close"): return
    var final := await snapshot()
    if not patron_unchanged(held,final) or not need(final.PersonalCareer.DesignCommissions.size()==1 and
        final.Transactions.size()==held.Transactions.size()+1,"Double settlement or duplicate order"): return
    var contract: Dictionary = final.PersonalCareer.DesignCommissions[0]
    var transfer: Dictionary = final.Transactions[-1]
    if not need(contract.Terms==terms and contract.Brief==job.Brief and contract.Reserve==job.Reserve and
        contract.Studies[0]==job.Studies[0] and contract.Closure.Result==(0 if publisher else 4) and
        contract.Closure.Share==null and contract.Closure.Payment==transfer.Id and transfer.Source==escrow and
        transfer.Date==final.CurrentDate and transfer.Amount==fee and
        transfer.Category==("Personal: Design fee" if publisher else "Design release") and
        transfer.Destination==(terms.Artist.Value if publisher else account),
        "Wrong beneficiary, refund, fee or study identity"): return
    var closure: Array = final.History.filter(func(h): return h.Type=="ArtBriefClosed")
    if not need(closure.size()==1 and closure[0].RestrictedTo==[] and gid(closure[0].Id)==gid(contract.Closure.Receipt),
        "Missing private final receipt"): return
    var refs: Array = closure[0].RelatedEntityIds
    if not need(refs.size()==(11 if publisher else 9) and gid(refs[0])==gid(terms.Artist) and
        gid(refs[1])==gid(job.Brief) and refs[2]==job.Reserve and refs[3]==transfer.Id and
        gid(refs[5])==gid(terms.Client) and refs[6]==terms.Patron and refs[7]==sign_refs[6] and
        refs[8]==reviews[0].Id,"Closure disconnected from patron, approval or original escrow"): return
    if publisher:
        if not need(contract.Studies.size()==2 and contract.Studies[1].Verdict==0 and
            contract.Studies[1].Hours==1 and contract.Studies[1].Cut.Ink==2 and contract.Studies[1].Cut.Ground==1 and
            final.StandDesigns.size()==1 and gid(refs[9])==gid(contract.Studies[1].Review) and
            final.History.any(func(h): return h.Type=="ArtRevisionReviewed" and h.RestrictedTo==[] and h.Id==refs[9]),
            "No signed monochrome correction"): return
        var design: Dictionary = final.StandDesigns[0]
        if not need(gid(design.Id)==gid(contract.Closure.Drawing) and gid(design.Id)==gid(refs[-1]) and
            gid(design.OwnerId)==gid(terms.Client) and gid(design.DesignerId)==gid(terms.Artist) and
            design.Revisions.size()==1 and design.Revisions[0].Layers.size()==2 and
            final.History.any(func(h): return h.Type=="StandDesignCreated" and gid(h.RelatedEntityIds[0])==gid(design.Id) and gid(h.RelatedEntityIds[1])==gid(terms.Client) and gid(h.RelatedEntityIds[2])==gid(terms.Artist)),
            "No public artwork credited to the independent artist and beneficiary"): return
    elif not need(contract.Studies.size()==1 and contract.Closure.Drawing==null and final.StandDesigns==base.StandDesigns and
        final.History.size()==held.History.size()+1,"Withdrawn work produced art or duplicate evidence"): return
    if not await load_artist() or not await tap_good("portfolio"): return
    if not need(client_name.to_lower() in patron_labels().to_lower() and groups[0].Name in patron_labels() and
        (goods("catalog") as OptionButton).item_count==1 and goods("sector").get_meta("fixture")==fixture,
        "Portfolio detached payer, recipient or fixture"): return
    if publisher:
        if not need(goods("proof").get_meta("pattern")==matching and
            goods("quote").get_meta("published","")==gid(contract.Closure.Drawing) and
            goods("quote").get_meta("shown",-1)==0 and goods("quote").get_meta("counter_runs",-1)==0,
            "Approved design was altered, printed or deployed"): return
    elif not need(not goods("quote").has_meta("published") and local("Returned","Возвращено") in
        (goods("quote") as Label).text and str(fee) in (goods("quote") as Label).text,
        "Portfolio misrepresented the refund"): return
    if not await studio_frame("05-portfolio") or not await tap_good("close"): return
    if not need(await snapshot()==final,"Reading the archive changed the ledger or career"): return
    print("GODOT ART PATRON PASS ",root.size," ",local("EN","RU")," ",
        "publisher paid=12 work=3h" if publisher else "club returned=20 work=3h"," group=0 produced=0")
