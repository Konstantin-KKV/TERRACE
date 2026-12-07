extends "hq_priorities_route.gd"
# Make the group rent its room once, file genuine expenses, and restore the exact same saved bytes for each decision.

func prepare_common_start() -> PackedByteArray:
    var supplied := OS.get_environment("TERRACE_HOME_BASELINE")
    if not supplied.is_empty():
        if not supplied.is_absolute_path() or not FileAccess.file_exists(supplied):
            fail("Missing common baseline"); return PackedByteArray()
        return FileAccess.get_file_as_bytes(supplied)
    if not await action("hq-priority-rent") or not await action("hq-confirm-rent"): return PackedByteArray()
    var start := await read_saved()
    if not await action(caption("Ledger & archive","Касса и архив")): return PackedByteArray()
    var purpose: LineEdit
    for line in game.find_children("*","LineEdit",true,false):
        if line.is_visible_in_tree() and line.placeholder_text == caption("Spending purpose","Назначение расхода"):
            purpose = line
            break
    if not purpose: fail("Expense journal unavailable"); return PackedByteArray()
    var amount := purpose.get_parent().find_children("*","SpinBox",false,false)[0] as SpinBox
    amount.value = float(selected_group(start).Cash) - 150
    purpose.text = "Paper and ink bought before the meeting"
    if not await action(caption("Spend","Оплатить")): return PackedByteArray()
    var cash := int(selected_group(await read_saved()).Cash)
    if cash < 150 or cash > 159: fail("Unexpected native expense step"); return PackedByteArray()
    for i in cash - 150:
        amount.value = 1
        purpose.text = "Loose sheet " + str(i+1)
        if not await action(caption("Spend","Оплатить")): return PackedByteArray()
    var ready := await read_saved()
    if int(selected_group(ready).Cash)!=150 or ready.HeadquartersDecisions.size()!=1:
        fail("Unexpected starting treasury or tenancy"); return PackedByteArray()
    return FileAccess.get_file_as_bytes(slot)

func load_baseline(bytes: PackedByteArray) -> bool:
    var out := FileAccess.open(slot,FileAccess.WRITE)
    if not out: return fail("Cannot prepare the isolated save slot")
    out.store_buffer(bytes)
    out.close()
    if not await action(caption("Load","Загрузить")): return false
    var status := named("campaign-status") as Label
    var deadline := Time.get_ticks_msec()+20000
    while status.text != caption("Campaign loaded.","Кампания загружена.") and Time.get_ticks_msec()<deadline:
        await process_frame
    return status.text == caption("Campaign loaded.","Кампания загружена.") or fail("Common save failed to load")

func enter_order_book() -> bool:
    var title := caption("Bookings, partners and designs for any fixture","Бронь, партнёры и эскизы по матчам")
    for link in game.find_children("*","Button",true,false):
        if link.is_visible_in_tree() and link.text.begins_with(title):
            link.grab_focus()
            for pressed in [true,false]:
                var event:=InputEventKey.new()
                event.keycode=KEY_SPACE
                event.pressed=pressed
                root.push_input(event)
                await process_frame
            await process_frame
            return true
    return fail("Cannot open the fixture's order book")

func probe_opening_terms() -> bool:
    if not await action("hq-priority-home") or not await action("room-open-fixture-plan") or not await enter_order_book(): return false
    var partner := named("matchday-display-partner-picker") as OptionButton
    var rent := named("home-order-rent") as Label
    if not partner or partner.item_count<2 or caption("No rent scheduled","Аренда не назначена") not in rent.text:
        return fail("Informal group or available joint terms not shown")
    partner.select(1)
    partner.item_selected.emit(1)
    await process_frame
    var price:=named("home-order-price") as Label
    if "40" not in price.text or "20" not in price.text or caption("accepts","согласится") not in price.text:
        return fail("Joint proposal lost its two conditional shares: "+price.text)
    if not await capture("joint-no-lease",named("home-order-sheet")) or not await action("home-order-defer"): return false
    var state:=await read_saved()
    if state.Choreographies.size()!=0 or state.ChoreographyProposals.size()!=0:
        return fail("Reviewing a joint quote created an order")
    return await action(caption("Group Room","Штаб"))

func choice(branch: String, reference: PackedByteArray) -> Dictionary:
    if not await load_baseline(reference): return {}
    var original := FileAccess.get_sha256(slot)
    var base := read_slot()
    var group_id := identity(base.SelectedOrganizationId)
    var lease: Dictionary = base.HeadquartersDecisions[0]
    var expected_price := 140 if branch=="demanding" else 60
    var needed := 4 if branch=="demanding" else 2
    var layout := "card-stripes" if branch=="demanding" else "coordinated-flags"
    if not await action(caption("Group Room","Штаб")) or not await action("hq-priority-home") or not await action("room-open-fixture-plan"): return {}
    if not await enter_order_book(): return {}
    var partner := named("matchday-display-partner-picker") as OptionButton
    partner.select(0)
    partner.item_selected.emit(0)
    var picker := named("matchday-layout-picker") as OptionButton
    var index := -1
    for i in picker.item_count:
        if str(picker.get_item_metadata(i))==layout: index=i
    if index<0: fail("Missing display "+layout); return {}
    picker.select(index)
    picker.item_selected.emit(index)
    await process_frame
    var sheet := named("home-order-sheet")
    var price := named("home-order-price") as Label
    var balance := named("home-order-balance") as Label
    var rent := named("home-order-rent") as Label
    var roster := named("home-order-roster") as Label
    var debit := 0 if branch=="defer" else expected_price
    if not sheet or not sheet.is_visible_in_tree() or not price or not balance or not rent or not roster:
        fail("Missing visible native order"); return {}
    var reserve := 150 - expected_price - 15
    if str(expected_price) not in price.text or str(150-expected_price) not in balance.text or "15" not in rent.text or caption("July","июл") not in rent.text or str(abs(reserve)) not in rent.text or str(needed) not in roster.text or "2" not in roster.text:
        fail("Incorrect live terms: "+price.text+" / "+balance.text+" / "+rent.text+" / "+roster.text); return {}
    if not await capture(branch+"-01-order",sheet): return {}
    if not await action("home-order-defer" if branch=="defer" else "matchday-choreography-commit"): return {}
    var paid := await read_saved()
    var orders: Array = paid.Choreographies.filter(func(c):return identity(c.OrganizationId)==group_id)
    var has_order := branch!="defer"
    if orders.size()!=(1 if has_order else 0) or int(selected_group(paid).Cash)!=150-debit:
        fail("Payment differs from the offered action"); return {}
    var fixture: Dictionary = base.Fixtures.filter(func(f):return str(f.Date)=="2026-07-10" and f.HomeClubId==selected_group(base).ClubId)[0]
    var fixture_id := identity(fixture.Id)
    var quoted_cost := int(orders[0].Cost) if has_order else 0
    var use := {"baseline_sha":original,"branch":branch,"org_id":group_id,"fixture_id":fixture_id,"match_date":fixture.Date,
        "display_id":identity(orders[0].Id) if has_order else null,"transaction_id":identity(orders[0].TransactionId) if has_order else null,
        "confirmation_history_id":identity(orders[0].ConfirmationHistoryId) if has_order else null,"price":debit,"after_order":int(selected_group(paid).Cash),
        "rent_due":"2026-07-08","rent":int(lease.WeeklyRent),"tenancy_id":identity(lease.TenancyId),"required":needed if has_order else null}
    if has_order and (orders[0].LayoutId!=layout or int(orders[0].MinimumParticipants)!=needed or int(orders[0].Cost)!=debit or identity(orders[0].FixtureId)!=fixture_id):
        fail("Stored choreography does not match the slip"); return {}
    var posts: Array = paid.Transactions.filter(func(t):return str(t.Source)==group_id and t.Category=="Choreography")
    if posts.size()!=(1 if has_order else 0) or (has_order and (identity(posts[0].Id)!=use.transaction_id or int(posts[0].Amount)!=-quoted_cost)):
        fail("Choreography ledger posting differs from the order"); return {}
    if not await action(caption("To next fixture","К матчу")): return {}
    var end := await read_saved()
    if str(end.CurrentDate)!=str(fixture.Date): fail("Branches did not reach the same fixture date"); return {}
    var loss: Array = end.HeadquartersDecisions.filter(func(d):return identity(d.OrganizationId)==group_id and d.Kind==2)
    var rents: Array = end.HeadquartersCharges.filter(func(c):return identity(c.OrganizationId)==group_id and c.Kind==1 and str(c.DueOn)=="2026-07-08")
    var is_lost := not loss.is_empty()
    if is_lost!=(branch=="demanding") or rents.size()!=(0 if is_lost else 1):
        fail("Actual tenancy differs from the affordability comparison"); return {}
    if not is_lost and (int(rents[0].Amount)!=15 or identity(rents[0].TenancyId)!=use.tenancy_id):
        fail("Rental charge has wrong amount or tenancy"); return {}
    use.end_cash = int(selected_group(end).Cash)
    use.tenancy_lost = is_lost
    use.rent_paid = int(rents[0].Amount) if not is_lost else 0
    use.deposit_lost = int(lease.Deposit) if is_lost else 0
    use.rent_event_date = str(loss[0].EffectiveOn) if is_lost else str(rents[0].PaidOn)
    if use.rent_event_date!=use.rent_due or use.deposit_lost!=(120 if is_lost else 0): fail("Wrong dated lease settlement"); return {}
    use.rent_transaction_id = null if is_lost else identity(rents[0].TransactionId)
    use.tenancy_event_id = identity(loss[0].HistoryId) if is_lost else identity(rents[0].HistoryId)
    use.participants = null
    use.outcome_history_id = null
    var score: Array = end.History.filter(func(h):return h.Type=="FixtureResult" and h.RelatedEntityIds.has(fixture_id))
    if use.end_cash!=150-debit-(0 if is_lost else 15) or score.size()!=1: fail("Unexplained cash or fixture result"); return {}
    use.fixture_result_id=identity(score[0].Id)
    var ended: Array = end.Choreographies.filter(func(c):return identity(c.OrganizationId)==group_id and identity(c.FixtureId)==fixture_id)
    if has_order:
        if ended.size()!=1 or ended[0].get("Outcome")==null: fail("No matchday display outcome"); return {}
        var outcome: Dictionary = ended[0].Outcome
        use.participants=outcome.OrganizerParticipantIds
        use.outcome_history_id=identity(outcome.HistoryId)
        if use.participants.size()!=2 or int(outcome.Result)!=(1 if branch=="demanding" else 2) or str(outcome.ResolvedOn)!=str(fixture.Date):
            fail("Unexpected actual matchday headcount or result"); return {}
        if not await action(caption("Group Room","Штаб")) or not await action("hq-evidence-"+str(use.outcome_history_id).replace("-","")): return {}
        var paper := named("archive-open-document")
        if str(paper.get_meta("history_id",""))!=str(use.outcome_history_id).replace("-",""): fail("Wrong outcome record"); return {}
        if not await capture(branch+"-02-outcome",paper): return {}
    else:
        if not ended.is_empty(): fail("Deferring created a display"); return {}
        if not await action(caption("Group Room","Штаб")) or not await action("hq-evidence-"+str(use.tenancy_event_id).replace("-","")): return {}
        var receipt:=named("archive-open-document")
        if str(receipt.get_meta("history_id",""))!=str(use.tenancy_event_id).replace("-",""): fail("Wrong no-order rent receipt"); return {}
        if not await capture("defer-02-rent-paid",receipt): return {}
    print("HOME ORDER BRANCH ",JSON.stringify(use))
    return use

func run() -> void:
    var args:=OS.get_cmdline_user_args()
    var isolated:="terrace-home-order-"+str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",isolated)
    slot=ProjectSettings.globalize_path("user://campaign-save.json")
    if slot.get_base_dir().get_file()!=isolated or FileAccess.file_exists(slot): fail("Unsafe QA save directory");return
    DirAccess.make_dir_recursive_absolute(slot.get_base_dir())
    ru=args.has("--language=ru")
    capture_dir=OS.get_environment("TERRACE_CAPTURE_DIR")
    game=(load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(game)
    await process_frame
    root.content_scale_factor=1.25 if args.has("--large-ui") else 1.0
    if not await probe_opening_terms(): return
    var reference:=await prepare_common_start()
    if reference.is_empty(): return
    var baseline_out:=OS.get_environment("TERRACE_HOME_BASE_OUT")
    if not baseline_out.is_empty():
        if not baseline_out.is_absolute_path() or FileAccess.file_exists(baseline_out): fail("Unsafe baseline export");return
        var f:=FileAccess.open(baseline_out,FileAccess.WRITE)
        f.store_buffer(reference)
        f.close()
    var results: Array[Dictionary]=[]
    for branch in ["modest","demanding","defer"]:
        var result:= await choice(branch,reference)
        if result.is_empty(): return
        results.append(result)
    if results[0].baseline_sha!=results[1].baseline_sha or results[1].baseline_sha!=results[2].baseline_sha:
        fail("Inputs differed between branches");return
    print("GODOT HOME ORDER TRADEOFF PASS ", "RU" if ru else "EN"," · ",root.size," · scale ",root.content_scale_factor," · ",results[0].baseline_sha)
    quit()
