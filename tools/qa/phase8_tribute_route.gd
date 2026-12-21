extends "phase8_workshop_goods_route.gd"

func tribute_label(game: Dictionary, title: String) -> bool:
    var notes := desk.find_children("goods-tribute-note","Label",true,false).filter(
        func(n): return n.is_visible_in_tree() and n.get_viewport()==desk)
    if not need(notes.size()==1,"No unique visible tribute label on this desk"): return false
    var note := notes[0] as Label
    var score := "%d–%d" % [game.Result.HomeGoals,game.Result.AwayGoals]
    return need(note.get_meta("fixture","")==gid(game.Id) and note.get_meta("revision",-1)==1 and
        title in note.text and "r1" in note.text and score in note.text and
        local("10 July 2026","10 июля 2026") in note.text,
        "Wrong displayed edition, date or result in "+note.text)

func tribute_entry(state: Dictionary, record: Dictionary, kind: String, refs: Array) -> bool:
    var rows: Array = state.History.filter(func(h):return gid(h.Id)==gid(record))
    return need(rows.size()==1 and rows[0].Type==kind and rows[0].RestrictedTo==[state.GoodsRuns[0].Owner.Value] and
        refs.all(func(key):return key in rows[0].RelatedEntityIds),"Missing production links on "+kind)

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")): return
    if current_scene.find_child("nav-culture",true,false)==null: await scene_changed
    if not await use("nav-culture"): return
    var title := local("Our first end","Наша первая трибуна")
    var field := named("design-name-input") as LineEdit
    field.text=title
    field.text_changed.emit(title)
    if not await use("design-cut-cards") or not await use("design-save"): return
    if not await use("workshop-review-saved-design") or not await use("matchday-choreography-commit"): return
    var booked := await snapshot()
    if not need(booked.Choreographies.size()==1 and booked.Choreographies[0].Outcome==null and
        booked.Transactions.any(func(t):return t.Id==booked.Choreographies[0].TransactionId and t.Amount<0),
        "No original paid display"): return
    if not await use("campaign-advance-fixture") or not await use("nav-culture"): return
    (named("workshop-tabs") as TabContainer).current_tab=0
    for i in 5: await process_frame
    if not await use("design-align-right") or not await use("design-save"): return
    var before := await snapshot()
    var order: Dictionary = before.Choreographies[0]
    var design: Dictionary = before.StandDesigns[0]
    var game: Dictionary = before.Fixtures.filter(func(f):return f.Id==order.FixtureId)[0]
    var scores: Array = before.History.filter(func(h):return h.Type=="FixtureResult" and game.Id in h.RelatedEntityIds)
    if not need(order.Id==booked.Choreographies[0].Id and order.Outcome.Result==2 and game.Date=="2026-07-10" and
        game.Result!=null and scores.size()==1 and order.Design.DesignId==design.Id and order.Design.Revision==1 and
        design.Revisions.size()==2 and design.Revisions[0].Layers!=design.Revisions[1].Layers and
        not before.has("GoodsRuns"),"No complete home performance and untouched historical r1"): return

    if not await open_goods() or not await pick("fixture",1,true) or not await pick("qty",0): return
    var unavailable := goods("tribute") as BaseButton
    if not need(goods("sample").get_meta("revision")==2 and
        (unavailable==null or not unavailable.is_visible_in_tree() or unavailable.disabled),
        "An unperformed r2 was offered for the past match"): return
    if not await pick("art",1) or not await tap_good("tribute"): return
    if not tribute_label(game,title) or not await sheet_frame("01-reprint"): return
    if not await tap_good("private") or not await tap_good("review"): return
    if not need("5" in (goods("commit") as Button).text,"Unexpected card price"): return
    if not await sheet_frame("02-review") or not await tap_good("commit",true): return
    if not await tap_good("close"): return
    var paid := await snapshot()
    if not need(paid.FormatVersion>=177 and paid.GoodsRuns.size()==1 and paid.Transactions.size()==before.Transactions.size()+1,
        "Missing or double-charged reprint"): return
    var job: Dictionary = paid.GoodsRuns[0]
    if not need(job.get("Tribute")!=null and job.Proof.Kind==0 and job.Proof.Revision==1 and
        gid(job.Proof.Design)==gid(design.Id) and gid(job.Proof.Fixture)==gid(game.Id) and job.Quantity==1 and
        job.Lots.is_empty() and paid.Transactions.back().Id==job.Debit and paid.Transactions.back().Amount==-5,
        "Card charged before approval, issued early or rebound to r2"): return
    var tribute: Dictionary = job.Tribute
    if not need(tribute.Game.Value==game.Id and tribute.On==game.Date and tribute.Result.Value==scores[0].Id and
        tribute.Display.Value==order.Outcome.HistoryId and tribute.Edition.Value==design.Revisions[0].HistoryId and
        tribute.HomeGoals==game.Result.HomeGoals and tribute.AwayGoals==game.Result.AwayGoals and
        paid.StandDesigns==before.StandDesigns and paid.Choreographies==before.Choreographies,
        "Changed the historical report or fabricated a different result"): return
    var links := [game.Id,scores[0].Id,order.Outcome.HistoryId,design.Revisions[0].HistoryId,tribute.Seal]
    if not tribute_entry(paid,job.Receipt,"GoodsOrdered",links+[job.Id,job.Debit]): return
    if not await use("campaign-advance-day"): return
    var delivered := await snapshot()
    var stocked: Dictionary = delivered.GoodsRuns[0]
    if not need(stocked.Tribute==tribute and stocked.Lots.size()==1 and stocked.Lots[0].Items.size()==1 and stocked.Sale==null,
        "The one delivered serial lost its source"): return
    var serial: String = stocked.Lots[0].Items[0]
    if not tribute_entry(delivered,stocked.Lots[0].Record,"GoodsReceived",links+[serial,job.Id]): return
    if not await restore() or not await open_goods() or not await tap_good("orders"): return
    if not tribute_label(game,title) or not await sheet_frame("03-shelf"): return
    if not await tap_good("origin") or not need(named("matchday-fixture-date").get_meta("fixture_date")==game.Date,
        "The reprint opened another fixture"): return
    if not await shot("04-source",named("matchday-fixture-date")) or not need(await snapshot()==delivered,
        "Inspecting the historical source changed the shelf or played campaign"): return

    if not await switch_member(): return
    for i in 6: await process_frame
    if not await open_goods(true) or not await tap_good("review") or not await tap_good("commit",true): return
    if not await sheet_frame("05-member") or not await tap_good("close"): return
    var collected := await snapshot()
    var owned: Dictionary = collected.GoodsRuns[0]
    var sale: Dictionary = owned.Sale
    if not need(owned.Tribute==tribute and owned.Lots==stocked.Lots and sale.Item==serial and sale.Price==2 and
        collected.Transactions.filter(func(t):return t.Id==sale.PersonalDebit and t.Amount==-2).size()==1 and
        collected.Transactions.filter(func(t):return t.Id==sale.GroupCredit and t.Amount==2).size()==1 and
        collected.Choreographies==before.Choreographies and collected.StandDesigns==before.StandDesigns,
        "Sale changed the original or lost one leg of the transfer"): return
    if not tribute_entry(collected,sale.Record,"GoodsCollected",links+[serial,job.Id]): return
    if not await activate(button("Load","Загрузить")): return
    for i in 600:
        await process_frame
        if named("campaign-loading")==null: break
    if not await open_goods(true) or not need(not goods("review").visible and
        gid(serial).left(8) in (goods("items") as Label).text.to_lower(),"Lost serial or duplicate sale enabled"): return
    if not await sheet_frame("06-owned") or not await tap_good("close"): return
    if not need(await snapshot()==collected,"Ownership changed across reload"): return
    print("GODOT TRIBUTE PASS ",root.size," ",local("EN","RU")," shown=r1 later=r2 cards=1 print=5 sale=2")
