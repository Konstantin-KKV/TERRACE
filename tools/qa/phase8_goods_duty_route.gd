extends "phase8_deposit_route.gd"

# A six-metre rail needs both home arrivals. The maker must actually lift it.
func shop_tab(index: int) -> bool:
    if not await use("nav-culture"): return false
    var tabs := named("workshop-tabs") as TabContainer
    if not tabs.is_visible_in_tree() and not await use("read-bench"): return false
    tabs.current_tab = index
    for frame in 6: await process_frame
    return need(tabs.is_visible_in_tree() and tabs.current_tab == index, "Workshop did not open")

func arrange_rail() -> bool:
    if not await shop_tab(1): return false
    var title := named("banner-name-input") as LineEdit
    title.text = local("Wharf gate", "Причал")
    title.text_changed.emit(title.text)
    var letters := named("banner-lettering-input") as LineEdit
    letters.text = local("WHARF", "ПРИЧАЛ")
    letters.text_changed.emit(letters.text)
    (named("banner-width-metres") as SpinBox).value = 6
    if not await use("banner-make") or not await use("banner-open-booking"): return false
    if not await use("matchday-book-on-ticket-home-banner") or not await shop_tab(1): return false
    return await use("banner-book") and await shot("01-rail", named("banner-book"))

func check_duty(state: Dictionary) -> bool:
    var job: Dictionary = state.GoodsRuns[0]
    var events := deposit_events(state, job.Id, "GoodsDeferred")
    if not need(state.FormatVersion == 172 and state.CurrentDate == "2026-07-10" and
        job.Lots.size() == 2 and job.get("Delay") != null and job.Delay.On == state.CurrentDate and
        state.Banners[0].Appearances.size() == 1 and events.size() == 1, "Expected one real duty after lot two"): return false
    var lift: Dictionary = state.Banners[0].Appearances[0]
    var entry: Dictionary = events[0]
    var owner: String = state.SelectedOrganizationId
    return need(lift.Date == state.CurrentDate and lift.Assigned.size() == 2 and
        gid(job.Proof.Maker) in lift.Assigned.map(func(id): return gid(id)) and
        gid(lift.HistoryId) == gid(job.Delay.Duty) and gid(entry.Id) == gid(job.Delay.Record) and
        entry.Date == state.CurrentDate and entry.RestrictedTo == [owner] and
        entry.RelatedEntityIds.map(func(id): return gid(id)) == [gid(job.Id), gid(owner),
            gid(job.Receipt), gid(job.Proof.Maker), gid(job.Lots[1].Record), gid(lift.HistoryId)],
        "The private pause is not tied to the paid job, actual carrier, lift and morning lot")

func delivery_check(state: Dictionary, dates: Array) -> bool:
    var job: Dictionary = state.GoodsRuns[0]
    var notes := deposit_events(state, job.Id, "GoodsReceived")
    var serials := []
    if not need(job.Lots.size() == dates.size() and notes.size() == dates.size(),
        "Extra or missing handover on " + state.CurrentDate): return false
    for i in dates.size():
        var lot: Dictionary = job.Lots[i]
        var rows := notes.filter(func(h): return gid(h.Id) == gid(lot.Record))
        if not need(lot.On == dates[i] and rows.size() == 1 and rows[0].Date == dates[i] and
            lot.Items.size() == 1 and not lot.Items[0] in serials and lot.Items[0] in rows[0].RelatedEntityIds,
            "Wrong date, serial or record for lot " + str(i + 1)): return false
        serials.append(lot.Items[0])
        if job.get("Delay") != null and not need(
            (gid(job.Delay.Record) in rows[0].RelatedEntityIds.map(func(id): return gid(id))) == (i >= 2),
            "Only resumed deliveries must cite the pause"): return false
    return true

func exercise() -> void:
    if not await activate(button("New campaign", "Новая кампания")): return
    if current_scene.find_child("nav-culture", true, false) == null: await scene_changed
    if not await arrange_rail() or not await use("campaign-advance-week") or not await shop_tab(0): return
    var title := named("design-name-input") as LineEdit
    title.text = local("Rail duty", "Дежурство")
    title.text_changed.emit(title.text)
    if not await use("design-cut-cards"): return
    await move_cut(2)
    if not await use("design-save"): return
    var base := await snapshot()
    if not need(base.CurrentDate == "2026-07-08" and base.get("GoodsRuns", []) == [] and
        base.Banners[0].Bookings.size() == 1, "Expected a fresh paid home reservation"): return
    if not await open_goods() or not await pick("kind", 2) or not await pick("size", 1) or not await pick("qty", 2): return
    if not await tap_good("private") or not await tap_good("review") or not await sheet_frame("02-paid-proof"): return
    if not need(local("11 July","11 июля") in (goods("details") as Label).text,
        "Expected risk from the booked crew before payment"): return
    if not await tap_good("commit") or not await tap_good("close"): return
    var paid := await snapshot()
    var order: Dictionary = paid.GoodsRuns[0]
    if not need(order.Quantity == 6 and order.Rate.DailyCapacity == 1 and order.get("Deposit") == null and
        order.get("Delay") == null and order.Lots == [] and order.Proof.Revision == 1 and
        gid(order.Proof.Design) == gid(base.StandDesigns[0].Id) and deposit_cash(paid) == deposit_cash(base) - 84
        and paid.Transactions[-1].Id == order.Debit, "Expected six prepaid scarves from the signed design"): return
    var dates := ["2026-07-09", "2026-07-10", "2026-07-12", "2026-07-13", "2026-07-14", "2026-07-15"]
    if not await use("campaign-advance-day"): return
    var first := await snapshot()
    if not delivery_check(first, dates.slice(0, 1)) or not need(first.GoodsRuns[0].get("Delay") == null,
        "A booking alone triggered a missed handover"): return
    if not await use("campaign-advance-day"): return
    var played := await snapshot()
    if not check_duty(played) or not delivery_check(played, dates.slice(0, 2)): return
    if not await restore() or not need(await snapshot() == played, "Reload changed the scheduled pause"): return
    if not await open_goods(): return
    var details := goods("details") as Label
    if not need(details.is_visible_in_tree() and details.get_meta("delay_date", "") == "2026-07-11" and
        local("11 July", "11 июля") in details.text and goods("delay").is_visible_in_tree(),
        "Missing dated interruption or route to the private record"): return
    if not await sheet_frame("03-duty") or not await tap_good("delay"): return
    var archive := named("archive-open-document")
    if not need(archive != null and archive.get_meta("history_id", "") == gid(played.GoodsRuns[0].Delay.Record)
        and archive.get_meta("paper_kind", "") == "workshop-goods", "Wrong archive document for the pause"): return
    if not await shot("04-record", named("archive-desk")): return
    if not await use("archive-payment-"+gid(order.Debit)) or not await use("ledger-open-record"): return
    var promise := named("archive-open-document")
    var old_date := false
    for line in promise.find_children("*","Label",true,false):
        if line.is_visible_in_tree() and local("14 Jul","14 июля") in line.text: old_date=true
    if not need(promise.get_meta("history_id","")==gid(order.Receipt) and old_date,
        "Postponement rewrote the original payment date or due date"): return
    if not await shot("04-promised",named("archive-desk")) or not await use("campaign-advance-day"): return
    var paused := await snapshot()
    if not need(paused.CurrentDate == "2026-07-11" and paused.GoodsRuns == played.GoodsRuns,
        "The skipped day changed stock") or not delivery_check(paused, dates.slice(0, 2)): return
    if not await restore() or not need(await snapshot() == paused, "Reload consumed or repeated the pause"): return
    var finished := paused
    for count in range(3, 7):
        if not await use("campaign-advance-day"): return
        finished = await snapshot()
        if not delivery_check(finished, dates.slice(0, count)): return
    var job: Dictionary = finished.GoodsRuns[0]
    var debits: Array = finished.Transactions.filter(func(t): return t.Category == "Workshop goods" and t.Source == finished.SelectedOrganizationId)
    if not need(finished.CurrentDate == dates[-1] and job.Proof == order.Proof and job.Id == order.Id and
        job.Delay == played.GoodsRuns[0].Delay and deposit_events(finished, job.Id, "GoodsDeferred").size() == 1 and
        debits.size() == 1 and debits[0].Id == order.Debit and debits[0].Amount == -84,
        "Resumption replaced the proof, repeated duty or billed the order again"): return
    if not await verify_edition(finished, 6, 0, "05-edition") or not await switch_member(): return
    for frame in 6: await process_frame
    if not await open_goods(true): return
    if not need(not goods("delay").is_visible_in_tree() and not goods("receipt").is_visible_in_tree(),
        "The personal counter exposes management records"): return
    if not await sheet_frame("06-counter") or not await tap_good("close"): return
    print("GODOT GOODS DUTY PASS ", local("EN", "RU"), " ", root.size, " paid=84 delivered=6 skipped=11 resumed=12 complete=15 reload=2")
