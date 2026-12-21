extends "phase8_workshop_goods_route.gd"

func goods(key: String) -> Control:
    return named(key) if key.begins_with("project-") or key.begins_with("goods-") else named("art-"+key)

func open_studio() -> bool:
    if not await use("art-open"):return false
    desk = current_scene.find_child("art-desk",true,false) as Window
    return need(desk!=null and desk.visible,"No personal design desk")

func load_artist() -> bool:
    if not await activate(button("Load","Загрузить")):return false
    for i in 600:
        await process_frame
        if named("campaign-loading")==null:break
    return await open_studio()

func studio_frame(key: String) -> bool:
    if not await shot(key):return false
    var bounds := Rect2(Vector2.ZERO,desk.size)
    for child in desk.find_children("art-*","Control",true,false):
        var c := child as Control
        if c.is_visible_in_tree() and not need(bounds.encloses(c.get_global_rect()),"Clipped "+str(c.name)):return false
    return true

func attend_as_artist() -> bool:
    return true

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
    if not await studio_frame("00-compact") or not await pick("size",0):return
    if not await tap_good("shared",true) or not await studio_frame("01-brief"):return
    if OS.get_cmdline_user_args().has("--decline"):
        if not await tap_good("refuse") or not await tap_good("back"):return
        # Inject a queued callback once the approval has been dismissed.
        (goods("commit") as Button).pressed.emit()
        await process_frame
        if not need(goods("accept").is_visible_in_tree(),"Dismissed confirmation declined an offer"):return
        if not await tap_good("refuse") or not await tap_good("commit",true):return
        (goods("commit") as Button).pressed.emit()
        await process_frame
        if not need((goods("catalog") as OptionButton).item_count==1 and
            (goods("comment") as Label).text==local("Declined","Отказ от заказа"),"Duplicate decline reached a second brief"):return
        if not await studio_frame("02-pass") or not await tap_good("close"):return
        var declined := await snapshot()
        if not need(declined.Transactions==base.Transactions and declined.PersonalCareer.DesignCommissions[0].Reserve==null,
            "Passing on a brief charged a client"):return
        if not await load_artist() or not await tap_good("portfolio"):return
        if not need(local("Declined","Отказ") in (goods("catalog") as OptionButton).text,"Refusal lost"):return
        print("GODOT ART DECLINE PASS ",root.size," ",local("EN","RU")," paid=0")
        return
    if not await tap_good("accept",true):return
    if OS.get_cmdline_user_args().has("--late"):
        if not await tap_good("close"):return
        for day in 6:
            if not await use("campaign-advance-day"):return
        var lapsed := await snapshot()
        if not need(lapsed.PersonalCareer.DesignCommissions[0].Closure.Result==2 and
            lapsed.Transactions.filter(func(t):return t.Category=="Design release" and t.Amount==16).size()==1,
            "Missing late settlement"):return
        if not await load_artist() or not await tap_good("portfolio") or not await studio_frame("02-late"):return
        print("GODOT ART LATE PASS ",root.size," ",local("EN","RU")," release=16")
        return
    var sketch := goods("title") as LineEdit
    var name := local("White band","Белая полоса")
    sketch.text=name
    sketch.text_changed.emit(name)
    if not await pick("shape",2,true) or not await tap_good("keep",true):return
    if not await studio_frame("02-saved") or not await tap_good("close"):return
    var draft := await snapshot()
    if not need(draft.PersonalCareer.DesignCommissions[0].Draft.Shape==2 and draft.StandDesigns==base.StandDesigns,
        "Private draft published or lost"):return
    if not await load_artist() or not need((goods("title") as LineEdit).text==name and
        (goods("shape") as OptionButton).selected==2,"Saved draft did not reopen"):return
    if not await pick("shape",1) or not await pick("ink",3,true) or not await studio_frame("02-dark"):return
    if not await tap_good("review") or not await tap_good("commit",true):return
    var requested := (goods("comment") as Label).text
    (goods("commit") as Button).pressed.emit()
    await process_frame
    if not need((goods("review") as Button).disabled and requested==(goods("comment") as Label).text,
        "Double submission changed the first review"):return
    if not await studio_frame("03-revision") or not await tap_good("close"):return
    var work := await snapshot()
    var job: Dictionary = work.PersonalCareer.DesignCommissions[0]
    if not need(job.Studies[0].Verdict==2 and job.Studies[0].Hours==2 and job.Closure==null and
        work.StandDesigns==base.StandDesigns and work.Transactions[-1].Amount==-16,"Bad review or reserve"):return
    if not await load_artist() or not await pick("ink",1):return
    if not await tap_good("review",true) or not await studio_frame("04-submit") or not await tap_good("commit"):return
    var approval := (goods("comment") as Label).text
    (goods("commit") as Button).pressed.emit()
    await process_frame
    if not need(approval==(goods("comment") as Label).text,"Duplicate approval reached a different order"):return
    var accepted = goods("proof").get_meta("pattern")
    if not await studio_frame("05-portfolio") or not await pick("round",0):return
    if not need(accepted!=goods("proof").get_meta("pattern"),"Historical proof was overwritten"):return
    if not await tap_good("close"):return
    var signed := await snapshot()
    var contract: Dictionary = signed.PersonalCareer.DesignCommissions[0]
    var design: Dictionary = signed.StandDesigns[0]
    if not need(contract.Studies.size()==2 and contract.Studies[1].Hours==1 and contract.Closure.Result==0 and
        gid(contract.Closure.Drawing)==gid(design.Id) and gid(contract.Terms.Artist)==gid(design.DesignerId) and
        gid(contract.Terms.Client)==gid(design.OwnerId) and design.Revisions[0].Layers.size()==3 and
        signed.Transactions[-2].Amount==12 and signed.Transactions[-1].Amount==4 and
        signed.Choreographies==base.Choreographies,"Invalid paid, credited work or premature production"):return
    if not await load_artist() or not await tap_good("portfolio"):return
    if not need(accepted==goods("proof").get_meta("pattern") and goods("quote").get_meta("published")==gid(design.Id),
        "Lost accepted artwork on reload"):return
    if not await tap_good("close") or not await attend_as_artist() or not await use("campaign-career-mode"):return
    if not await use("nav-culture") or not await select_revision(name):return
    if not await shot("06-workshop",named("design-name-input")) or not await use("design-projects"):return
    desk = current_scene.find_child("project-register",true,false) as Window
    var names := (named("project-credit") as Label).text
    if not need(names.contains("Yuri Gromov") and names.contains("Aida Karimova") and names.contains("Mikhail Orlov"),
        "Client project has lost the named contributors"):return
    var totals := named("project-uses")
    if not need(totals.get_meta("shown",-1)==0 and totals.get_meta("received",-1)==0 and
        totals.get_meta("runs",-1)==0,"Approval counted as delivery or display"):return
    if not await shot("06-credit") or not await tap_good("project-back",true):return
    if not await open_goods():return
    var partners: Array = signed.Characters.filter(func(c): return gid(c.Id)==gid(contract.Terms.Contributor))
    var byline := (named("goods-source") as Label).text.get_slice("\n",0)
    if not need(partners.size()==1 and "Yuri Gromov" in byline and partners[0].Name in byline and
        named("goods-sample").get_meta("source")==gid(design.Id),"Lost joint credit on the first print proof"):return
    if not await sheet_frame("06-byline") or not await tap_good("goods-close"):return
    if not await use("workshop-review-saved-design"):return
    if not await use("matchday-choreography-commit") or not await use("campaign-advance-fixture"):return
    if not await use("campaign-career-mode") or not await open_studio() or not await tap_good("portfolio"):return
    if not await studio_frame("07-played") or not need(goods("quote").get_meta("shown")==1 and
        goods("quote").get_meta("counter_runs",-1)==0,"Wrong display or counter history on artist record"):return
    if not await tap_good("close"):return
    var played := await snapshot()
    if not need(played.PersonalCareer.DesignCommissions==signed.PersonalCareer.DesignCommissions and
        played.Transactions.filter(func(t):return t.Category=="Personal: Design fee").size()==1,"Credit or fee changed after match"):return
    print("GODOT ART CAREER PASS ",root.size," ",local("EN","RU")," work=3h artist=12 contributor=4 displays=1")
