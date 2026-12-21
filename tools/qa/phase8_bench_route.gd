extends "phase8_scarf_route.gd"

func bench_cash(state: Dictionary) -> int:
    for group in state.Organizations:
        if group.Id == state.SelectedOrganizationId: return int(group.Cash)
    return -1

func bench_terms(fast: bool) -> bool:
    var details := goods("details") as Label
    var status := goods("status") as Label
    var finish := goods("finish") as CheckButton
    var daily := "2" if fast else "1"
    var setup := "9" if fast else "6"
    var price := "87" if fast else "84"
    return need(finish != null and finish.is_visible_in_tree() and not finish.disabled and finish.button_pressed == fast
        and details != null and details.is_visible_in_tree() and status != null and status.is_visible_in_tree()
        and "48" in details.text and "30" in details.text and local("setup " + setup, "запуск " + setup) in details.text
        and local(daily + "/day", "За день — " + daily + " шт.") in details.text
        and local("Total " + price, "Итого " + price) in status.text,
        "Missing setup, materials, labour, daily output or total for the " + daily + "/day quote")

func bench_credit(state: Dictionary, paid: Dictionary, delivered: Dictionary) -> bool:
    var job: Dictionary = state.GoodsRuns[0]
    var owner: String = state.SelectedOrganizationId
    var rows: Array = state.Transactions.filter(func(t): return t.Category in ["Workshop goods", "Workshop return"] and (t.Source == owner or t.Destination == owner))
    var notes: Array = state.History.filter(func(h): return h.Type == "GoodsStopped" and job.Id in h.RelatedEntityIds)
    return need(job.Stop != null and job.Stop.On == delivered.CurrentDate and job.Stop.Returned == 52 and
        job.Lots == delivered.GoodsRuns[0].Lots and job.Bench == paid.GoodsRuns[0].Bench and
        job.Rate == paid.GoodsRuns[0].Rate and job.Proof == paid.GoodsRuns[0].Proof and
        rows.size() == 2 and rows[0].Id == job.Debit and rows[0].Amount == -87 and rows[0].Source == owner
        and rows[1].Id == job.Stop.Credit and rows[1].Amount == 52 and rows[1].Destination == owner
        and notes.size() == 1 and gid(notes[0].Id) == gid(job.Stop.Record) and
        job.Debit in notes[0].RelatedEntityIds and job.Stop.Credit in notes[0].RelatedEntityIds and
        gid(job.Lots[0].Record) in notes[0].RelatedEntityIds.map(func(id): return gid(id)),
        "The two completed scarves, setup fee, refund or receipt provenance changed")

func exercise() -> void:
    if not await activate(button("New campaign", "Новая кампания")): return
    if current_scene.find_child("nav-overview", true, false) == null: await scene_changed
    if not await use("nav-overview") or not await use("hq-rent-room") or not await use("nav-culture"): return
    (named("workshop-tabs") as TabContainer).current_tab = 0
    for i in 4: await process_frame
    var title := named("design-name-input") as LineEdit
    title.text = local("Saturday shift", "Субботняя смена")
    title.text_changed.emit(title.text)
    if not await use("design-cut-cards"): return
    await move_cut(2)
    if not await use("design-save"): return
    var base := await snapshot()
    if not need(base.CurrentDate == "2026-07-01" and base.HeadquartersDecisions.size() == 1 and
        base.get("GoodsRuns", []) == [] and bench_cash(base) >= 87, "Expected a new rented room and empty counter"): return
    if not await open_goods() or not await pick("kind", 2) or not await pick("size", 1) or not await pick("qty", 2): return
    if not bench_terms(false) or not await sheet_frame("01-standard"): return
    if not await tap_good("finish") or not bench_terms(true) or not await sheet_frame("02-finish"): return
    if not await tap_good("private") or not await tap_good("review"): return
    if not need("87" in (goods("commit") as Button).text and goods("sample").get_meta("mm") == Vector2i(1550, 190),
        "Review lost the accelerated quote or scarf dimensions"): return
    if not await sheet_frame("03-approved") or not await tap_good("commit") or not await tap_good("close"): return
    var paid := await snapshot()
    var job: Dictionary = paid.GoodsRuns[0]
    if not need(paid.FormatVersion == 168 and paid.GoodsRuns.size() == 1 and job.get("Bench") != null
        and job.Quantity == 6 and job.Proof.Kind == 2 and job.Proof.Large and job.Proof.Revision == 1
        and gid(job.Proof.Design) == gid(base.StandDesigns[0].Id) and job.PrivateUse and job.Lots == []
        and job.Rate.Setup == 9 and job.Rate.Material == 8 and job.Rate.Labour == 5 and job.Rate.DailyCapacity == 2
        and paid.Transactions.size() == base.Transactions.size() + 1 and paid.Transactions[-1].Id == job.Debit
        and paid.Transactions[-1].Amount == -87 and bench_cash(paid) == bench_cash(base) - 87,
        "Wrong booked rate, artwork, initial stock or debit"): return
    if not await use("campaign-advance-day"): return
    var delivered := await snapshot()
    var lots: Array = delivered.GoodsRuns[0].Lots
    if not need(delivered.CurrentDate == "2026-07-02" and lots.size() == 1 and lots[0].On == delivered.CurrentDate
        and lots[0].Items.size() == 2 and lots[0].Items[0] != lots[0].Items[1]
        and delivered.GoodsRuns[0].get("Stop") == null and delivered.GoodsRuns[0].get("Sale") == null
        and delivered.Transactions == paid.Transactions, "First delivery did not produce two distinct prepaid scarves"): return
    if not await restore() or not await open_goods(): return
    var stock := goods("items") as Label
    if not need(stock != null and stock.is_visible_in_tree() and "2/6" in stock.text and
        lots[0].Items.all(func(id): return gid(id).left(8) in stock.text.to_lower()) and
        "52" in (goods("status") as Label).text, "Missing delivery numbers or refund for four unfinished items"): return
    if not await sheet_frame("04-delivery") or not await tap_good("review"): return
    if not need("52" in (goods("commit") as Button).text, "The setup or finished items were included in the refund"): return
    if not await sheet_frame("05-stop") or not await tap_good("commit") or not await tap_good("close"): return
    var stopped := await snapshot()
    if not bench_credit(stopped, paid, delivered) or not need(bench_cash(stopped) == bench_cash(base) - 35
        and stopped.Transactions.size() == paid.Transactions.size() + 1, "Expected net charge of 9 + 2 × 13"): return
    if not await restore() or not need(await snapshot() == stopped, "Loading repeated the refund or changed stock"): return
    if not await open_goods() or not await tap_good("orders"): return
    if not need(not goods("review").visible and not goods("commit").visible and goods("refund").is_visible_in_tree()
        and "2/6" in (goods("items") as Label).text, "A stopped batch may be refunded twice or lost its stock"): return
    if not await sheet_frame("06-reloaded") or not await tap_good("refund"): return
    var archive := named("archive-open-document")
    if not need(archive != null and archive.get_meta("history_id", "") == gid(stopped.GoodsRuns[0].Stop.Record)
        and archive.get_meta("paper_kind", "") == "workshop-goods", "Wrong stopped batch receipt"): return
    if not await shot("07-credit", named("archive-desk")) or not await use("campaign-advance-day"): return
    var final := await snapshot()
    if not need(final.CurrentDate == "2026-07-03" and final.GoodsRuns == stopped.GoodsRuns,
        "A stopped batch continued printing the next day") or not bench_credit(final, paid, delivered): return
    print("GODOT BENCH PASS ", local("EN", "RU"), " ", root.size,
        " rate=2 paid=87 delivered=2 returned=52 kept=35 reload=2")
