extends "phase8_shirt_route.gd"

# Turnstile, two actual admissions. Never issue a command or edit the save directly.
func supply_rack(second: bool) -> bool:
    if not await click("read-shirt-counter",true): return false
    if second:
        var picker := node("shirt-match") as OptionButton
        if not check(picker != null and picker.item_count == 2,"Missing away admission"): return false
        if picker.selected != 0:
            picker.select(0)
            picker.item_selected.emit(0)
            for i in 4: await process_frame
    return await click("shirt-choice-Replica",true)

func supply_acquire(second: bool) -> bool:
    if not await supply_rack(second): return false
    for action in ["shirt-Purchase","shirt-Trace"]:
        if not await click(action,true) or not await click("shirt-confirm",true): return false
    var state := await read_pointer_save()
    var slips: Array = state.PersonalCareer.get("ShirtSlips",[])
    return check(slips.size() == (4 if second else 2) and slips[-2].Action == 1 and slips[-1].Action == 0
        and slips[-1].Piece == slips[-2].Piece and slips[-1].Piece.Claim == 0
        and slips[-1].Piece.Match == ("2026-07-24" if second else "2026-07-10")
        and slips[-1].Piece.Fixture == state.PersonalCareer.Trips[1 if second else 0].FixtureId
        and node("shirt-owner") != null,"Wrong purchase, evidence or admission")

func supply_sell() -> bool:
    if not await click("shirt-sell",true): return false
    if not check(root.gui_get_focus_owner() == node("shirt-keep"),"Offer focused an irreversible sale"): return false
    var state := await read_pointer_save()
    var slips: Array = state.PersonalCareer.ShirtSlips
    var line := node("shirt-net") as Control
    if not check(line!=null and line.is_visible_in_tree() and line.get_meta("net",1)<0,
        "Purchase and search costs missing from review"):return false
    var net: int=line.get_meta("net")
    if not await click("shirt-sell-confirm",true):return false
    var paid := await read_pointer_save()
    var fees: Array=paid.Transactions.filter(func(t):return t.Id==slips[-2].Debit or t.Id==slips[-1].Debit)
    return check(fees.size()==2 and net==fees[0].Amount+fees[1].Amount+paid.PersonalCareer.ShirtTransfers[-1].Paid,
        "Net proceeds do not reconcile to the paid debits")

func run() -> void:
    var dir := "terrace-supply-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path),"Unsafe resale slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Missing main menu"): return
    await scene_changed
    await process_frame
    if not await career_open("Nikita Lebedev") or not await click("trip-HomeTicket",true): return
    for week in 2:
        if not await click("campaign-advance-week",true): return
    if not await click("trip-AwayRail",true) or not await click("campaign-advance-day",true): return
    if not await supply_acquire(false): return
    for i in 2:
        if not await click("campaign-advance-day",true): return
    if not await supply_rack(false) or not await supply_sell(): return
    var sold := await read_pointer_save()
    var previous: Array = sold.PersonalCareer.get("ShirtTransfers",[])
    if not check(sold.CurrentDate == "2026-07-18" and sold.FormatVersion == 84 and previous.size() == 1
        and previous[0].get("Comparison") == null and previous[0].Paid > 0
        and previous[0].Purchase == sold.PersonalCareer.ShirtSlips[0].Record
        and sold.Transactions[-1].Id == previous[0].Credit,"First sale should use the original terms"): return
    if not await click("campaign-advance-week",true) or not await supply_acquire(true): return
    for i in 4:
        if not await click("campaign-advance-day",true): return
    if not await supply_rack(true): return
    var before := await read_pointer_save()
    var supply := node("shirt-supply") as Label
    if not check(before.CurrentDate == "2026-07-29" and before.PersonalCareer.ShirtTransfers == previous
        and supply != null and supply.is_visible_in_tree() and not supply.text.is_empty()
        and supply.get_meta("recent",0) == 1,"Missing dated comparable at the counter"): return
    var normal := int(supply.get_meta("normal",0))
    var price := maxi(1,floori(normal*0.75))
    if not check(normal > price,"Fixture did not exercise a real price reduction"): return
    if not await capture("01-supply.png") or not await click("shirt-sell",true): return
    if not await click("shirt-keep",true) or not check(before == await read_pointer_save(),"Review changed supply or wallet"): return
    if not await supply_sell(): return
    var after := await read_pointer_save()
    var sales: Array = after.PersonalCareer.get("ShirtTransfers",[])
    if not check(after.FormatVersion == 184 and sales.size() == 2 and sales[0] == previous[0]
        and sales[1].get("Comparison",{}).get("Value") == previous[0].Receipt.Value
        and sales[1].Paid == price and sales[1].On == after.CurrentDate and sales[1].Serial != sales[0].Serial
        and sales[1].Purchase == before.PersonalCareer.ShirtSlips[2].Record
        and sales[1].Search == before.PersonalCareer.ShirtSlips[3].Record
        and after.Transactions.size() == before.Transactions.size()+1 and after.Transactions[-1].Amount == price
        and after.Transactions[-1].Id == sales[1].Credit,"Price, credit or comparison chain changed"): return
    if not await reload_career() or not await supply_rack(true): return
    var restored := await read_pointer_save()
    var comparable := node("shirt-comparable") as Label
    if not check(restored.PersonalCareer.ShirtTransfers == sales and restored.PersonalCareer.ShirtSlips == before.PersonalCareer.ShirtSlips
        and restored.Transactions == after.Transactions and comparable != null and comparable.is_visible_in_tree()
        and not comparable.text.is_empty() and node("shirt-sell") == null and node("shirt-dealer-title") != null,
        "Comparison, receipt or ownership failed after reload"): return
    if not await capture("02-comparable.png") or not await click("shirt-sale-source",true): return
    if not await source_payment(sales[1].Receipt.Value,sales[1].Credit,"03-credit"): return
    print("GODOT SHOP SUPPLY PASS ",choose("EN","RU")," ",root.size," visits=2 sales=2 usual=",normal," paid=",price)
    root.close_requested.emit()
