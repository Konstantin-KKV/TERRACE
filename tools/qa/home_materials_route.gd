extends "travel_capacity_route.gd"

# Same isolated supporter roster as the native travel and council checks.
# Never change the group's starting cash, cost, memberships in a user's slot or ledger entries.
func home_quote(baseline: String, total: int, expected: int) -> bool:
    var fixture := roster_fixture(baseline, total)
    if fixture.is_empty(): return false
    var file := FileAccess.open(SAVE, FileAccess.WRITE)
    file.store_string(fixture)
    file.close()
    if not await reload_trip() or not await select_railway() or not await activate("nav-matchday"): return false
    var button := named("matchday-book-on-ticket-home-banner") as Button
    var before := await read_state()
    var funds := balance(before)
    if not check(button != null and button.is_visible_in_tree() and str(expected) in button.text
        and button.disabled == (expected > funds), "Wrong home order quote or funding status for %d supporters" % total): return false
    var scroll := named("campaign-scroll") as ScrollContainer
    scroll.ensure_control_visible(button)
    await process_frame
    await process_frame
    if not check(root.get_visible_rect().encloses(button.get_global_rect()), "Clipped order amount"): return false
    await shot("home-quote-%03d" % total)
    if button.disabled:
        return check(expected > funds and str(expected) in button.tooltip_text and before.Transactions.is_empty(),
            "Missing reason for unaffordable supplies, or unexpected payment")
    if not check(str(funds - expected) in button.tooltip_text, "Missing projected balance"): return false
    if not await pointer(str(button.name)): return false
    var paid := await read_state()
    if not check(paid.MatchdayPlans.size() == 1 and paid.Transactions.size() == 1
        and balance(paid) == funds - expected and paid.MatchdayPlans[0].Cost == expected
        and paid.MatchdayPlans[0].TransactionId == paid.Transactions[0].Id and paid.Transactions[0].Amount == -expected
        and paid.Transactions[0].Category == "Matchday preparation",
        "Home order or ledger differs from quoted balance"): return false
    if not await reload_trip(): return false
    var restored := await read_state()
    return check(restored.MatchdayPlans == paid.MatchdayPlans and restored.Transactions == paid.Transactions
        and balance(restored) == balance(paid), "Reload changed paid terms")

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    var folder := "terrace-materials-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", folder)
    if not check(ProjectSettings.globalize_path(SAVE).get_base_dir().get_file() == folder and not FileAccess.file_exists(SAVE),
        "Unsafe home quote test path"):
        quit(1)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    await set_scale()
    if not await select_railway() or not await press_text("Save", "Сохранить"):
        quit(1)
        return
    var baseline := FileAccess.get_file_as_string(SAVE)
    var quotes := {8: 80, 9: 90, 48: 480, 200: 2000}
    for total in quotes:
        if not await home_quote(baseline, total, quotes[total]):
            quit(1)
            return
    if not failed: print("GODOT HOME MATERIALS PASS ", "RU" if ru else "EN", " 8, 9, 48 and 200 · price, payment, reload and shortfall")
    quit(1 if failed else 0)
