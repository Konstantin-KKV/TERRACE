extends "phase8_workshop_goods_route.gd"

# Native proof, one delivered article, one transfer and one witnessed wear.
# The counter and both payment legs must outlive the private match record.
func scarf_reload() -> bool:
    if not await use("campaign-load-command"): return false
    for i in 900:
        await process_frame
        if named("campaign-loading") == null: break
    return need((named("campaign-status") as Label).text == local("Campaign loaded.", "Кампания загружена."),
        "Career did not load")

func scarf_ticket_record(ticket: Dictionary) -> bool:
    if not await use("read-career-path") or not await use("career-path-Matches"): return false
    var list := named("career-path-events") as ItemList
    if not need(list != null and list.item_count > 0, "Empty private match journal"): return false
    list.grab_focus()
    for direction in [KEY_UP, KEY_DOWN]:
        for i in list.item_count:
            if gid(named("career-path-detail").get_meta("history_id", "")) == gid(ticket.OutcomeId): return true
            var selected := list.get_selected_items()
            if not selected.is_empty() and selected[0] == (0 if direction == KEY_UP else list.item_count - 1): break
            await desk_key(direction, root)
    return need(false, "Missing trip outcome in Matches")

func scarf_ledger(state: Dictionary, original: Dictionary) -> bool:
    var order: Dictionary = original.GoodsRuns[0]
    var sale: Dictionary = order.Sale
    var buyer: String = original.PersonalCareer.CharacterId.Value
    var group: String = original.SelectedOrganizationId
    var categories := ["Workshop goods", "Members counter", "Personal: Memento purchase"]
    var receipts: Array = state.Transactions.filter(func(t):
        return t.Category in categories and (t.Source in [buyer,group] or t.Destination in [buyer,group]))
    var tickets: Array = state.Transactions.filter(func(t): return t.Category == "Personal: Home ticket" and t.Source == buyer)
    var transfers: Array = state.History.filter(func(h): return h.Type == "GoodsCollected" and order.Id in h.RelatedEntityIds)
    return need(state.GoodsRuns == original.GoodsRuns and state.StandDesigns == original.StandDesigns and
        receipts.size() == 3 and receipts.any(func(t): return t.Id == order.Debit and t.Amount == -19 and t.Source == group)
        and receipts.any(func(t): return t.Id == sale.PersonalDebit and t.Amount == -13 and t.Source == buyer)
        and receipts.any(func(t): return t.Id == sale.GroupCredit and t.Amount == 13 and t.Destination == group)
        and tickets.size() == 1 and tickets[0].Amount == -22 and tickets[0].Id == original.PersonalCareer.Trips[0].TransactionId
        and transfers.size() == 1 and gid(transfers[0].Id) == gid(sale.Record) and sale.Item in transfers[0].RelatedEntityIds,
        "Showed a different print, resold the scarf, changed stock or rebilled a transfer")

func exercise() -> void:
    if not await activate(button("New campaign", "Новая кампания")): return
    if current_scene.find_child("nav-culture", true, false) == null: await scene_changed
    if not await use("nav-culture"): return
    (named("workshop-tabs") as TabContainer).current_tab = 0
    for i in 4: await process_frame
    var design := named("design-name-input") as LineEdit
    design.text = local("Railway end", "У железной дороги")
    design.text_changed.emit(design.text)
    if not await use("design-cut-cards"): return
    await move_cut(2)
    if not await use("design-save"): return
    var base := await snapshot()
    if not await open_goods() or not await pick("kind", 2) or not await pick("size", 1) or not await pick("qty", 0): return
    var caption := local("Last train home", "Последняя электричка")
    var title := goods("title") as LineEdit
    title.text = caption
    title.text_changed.emit(caption)
    if not need(goods("sample").get_meta("mm") == Vector2i(1550, 190) and
        goods("sample").get_meta("kind") == "Scarf" and (goods("review") as Button).disabled,
        "Wrong dimensions or proof already signed"): return
    if not await tap_good("private") or not await tap_good("review"): return
    if not await sheet_frame("01-proof") or not await tap_good("commit") or not await tap_good("close"): return
    var ordered := await snapshot()
    var job: Dictionary = ordered.GoodsRuns[0]
    if not need(ordered.GoodsRuns.size() == 1 and job.PrivateUse and job.Quantity == 1 and job.Lots == [] and
        job.Proof.Kind == 2 and job.Proof.Large and job.Proof.Caption == caption and job.Proof.Revision == 1 and
        gid(job.Proof.Design) == gid(base.StandDesigns[0].Id) and ordered.Transactions.size() == base.Transactions.size() + 1 and
        ordered.Transactions[-1].Id == job.Debit and ordered.Transactions[-1].Amount == -19, "Unexpected print or cost"): return
    if not await use("campaign-advance-day"): return
    var arrived := await snapshot()
    var lots: Array = arrived.GoodsRuns[0].Lots
    if not need(arrived.CurrentDate == "2026-07-02" and lots.size() == 1 and lots[0].On == arrived.CurrentDate and
        lots[0].Items.size() == 1 and arrived.GoodsRuns[0].get("Sale") == null, "Missing first delivery"): return
    var serial := gid(lots[0].Items[0]).left(8)
    if not await switch_member(): return
    for i in 6: await process_frame
    if not await open_goods(true): return
    if not need(serial in (goods("items") as Label).text.to_lower(), "Missing offered item number"): return
    if not await sheet_frame("02-delivery") or not await tap_good("review") or not await tap_good("commit", true): return
    if not need(not goods("review").visible and serial in (goods("items") as Label).text.to_lower(),
        "Lost serial or offered another copy"): return
    if not await sheet_frame("03-owner") or not await tap_good("close"): return
    if not await use("trip-HomeTicket"): return
    var paid := await snapshot()
    var ticket: Dictionary = paid.PersonalCareer.Trips[0]
    var sale: Dictionary = paid.GoodsRuns[0].Sale
    if not need(sale.Buyer == paid.PersonalCareer.CharacterId and sale.Item == lots[0].Items[0] and
        sale.On == arrived.CurrentDate and sale.Price == 13 and paid.GoodsRuns[0].Lots == lots and
        paid.GoodsRuns[0].Proof == job.Proof and ticket.Cost == 22 and ticket.Result == null and ticket.get("Scarf") == null,
        "Missing sale, wrong member or automatic packing"): return
    if not scarf_ledger(paid, paid) or not await shot("04-paid", named("scarf-pack"), 0.62): return
    if not await use("scarf-pack"): return
    var packed := await snapshot()
    var scarf: Dictionary = packed.PersonalCareer.Trips[0].Scarf
    if not need(packed.FormatVersion == 165 and scarf.Run == job.Id and scarf.Item == sale.Item and
        scarf.Sale == sale.Record and scarf.Receipt == job.Receipt and scarf.Delivery == lots[0].Record and
        scarf.Design == job.Proof.Design and scarf.Revision == job.Proof.Revision and scarf.Packed == paid.CurrentDate and
        scarf.MatchDay == "2026-07-10" and scarf.Before == 100 and scarf.get("End") == null and
        packed.Transactions == paid.Transactions and packed.PassportStamps == paid.PassportStamps,
        "Packing lost its proof, charged again or implied attendance"): return
    if not scarf_ledger(packed, paid) or not await scarf_reload(): return
    if not await use("post-" + ticket.FixtureId.Value): return
    if not need(named("scarf-packed") != null and named("scarf-pack") == null, "Packed serial lost on reload"): return
    if not await shot("05-packed", named("scarf-packed"), 0.47) or not await use("campaign-advance-fixture"): return
    var played := await snapshot()
    var actual: Dictionary = played.PersonalCareer.Trips[0]
    var wear: Dictionary = actual.Scarf.End
    var stamps: Array = played.PassportStamps.filter(func(s):
        return s.CharacterId == sale.Buyer.Value and s.FixtureId == ticket.FixtureId.Value)
    print("SCARF ENTRY ",played.CurrentDate," / ",scarf.MatchDay," ticket=",actual.Result," count=",stamps.size(),
        " closed=",wear.Result," remaining=",wear.After," source=",wear.Source==actual.OutcomeId,
        " stamped=",stamps.size()==1 and gid(wear.Stamp)==gid(stamps[0].HistoryId))
    if not need(played.CurrentDate == scarf.MatchDay and actual.Id == ticket.Id and (actual.Result == 0 or actual.Result == 1) and
        actual.Scarf.Item == sale.Item and wear.Day == scarf.MatchDay and wear.Result == 0 and (wear.After == 85 or wear.After == 90) and
        wear.Source == actual.OutcomeId and stamps.size() == 1 and gid(wear.Stamp) == gid(stamps[0].HistoryId),
        "Scarf wear was not witnessed by the holder's own stamp"): return
    if not scarf_ledger(played, paid) or not await scarf_reload() or not await scarf_ticket_record(actual): return
    var proof := named("scarf-proof")
    if not need(proof != null and gid(proof.get_meta("serial")) == gid(sale.Item) and
        proof.get_meta("revision") == int(job.Proof.Revision), "Wrong serial or artwork revision in the journal"): return
    var worn := named("scarf-worn") as Label
    if not need(worn != null and worn.is_visible_in_tree() and str(int(wear.After)) in worn.text,
        "The match journal lost the scarf condition"): return
    if not await shot("06-worn", worn, 0.52) or not await use("career-source-travel-book"): return
    var stamp := named("career-passport-stamp-0")
    if not need(stamp != null and stamp.is_visible_in_tree(), "Missing holder's passport stamp"): return
    if not await shot("07-passport", stamp) or not await use("journal-back"): return
    for i in 4: await process_frame
    if not await open_goods(true): return
    if not need(not goods("review").visible and serial in (goods("items") as Label).text.to_lower(),
        "The worn scarf can be sold again or returned as a new item"): return
    if not need((str(int(wear.After)) + "/100") in (goods("details") as Label).text,
        "The counter failed to disclose actual wear"): return
    if not await sheet_frame("08-counter") or not await tap_good("close"): return
    if not need(await snapshot() == played, "Reading the outcome repeated wear or changed the career"): return
    print("GODOT SCARF PASS ", local("EN", "RU"), " ", root.size, " made=19 sale=13 ticket=22 stock=0 worn=1 reload=2")
