extends "cashbook_decisions_route.gd"

func units_of(value:String)->String:
    return value+local("\u00a0CU","\u00a0ед.")

func ready_day()->void:
    for frame in 12:await process_frame

func day_ok(date:String,money:String)->bool:
    var day:=named("cash-day-"+date) as Button
    var readout:=named("cashbook-day-review") as Label
    if not verify(day and readout and day.is_visible_in_tree() and readout.is_visible_in_tree(),"Missing cash day"):return false
    day.grab_focus()
    await ready_day()
    print("CASH DAY ",date," ",readout.text," ",readout.get_global_rect())
    return verify(day.has_focus() and readout.get_meta("date")==date and readout.text==day.accessibility_description
        and readout.text.ends_with(units_of(money.replace(" → ",units_of("")+" → "))) and readout.get_line_count()==1
        and named("campaign-scroll").get_global_rect().grow(1).encloses(readout.get_global_rect()),"Wrong or clipped daily balance")

func review()->bool:
    if not await go("nav-records"):return false
    if not verify(text_of("cashbook-month-opening").ends_with(units_of("1000")) and text_of("cashbook-owner")==local("Group cash · available","Касса группы · доступно") and not named("cashbook-day-review").is_visible_in_tree(),
        "Opening cash treated as a receipt"):return false
    if not await go("nav-overview") or not await go("hq-rent-room") or not await go("nav-records"):return false
    if not await day_ok("2026-07-01","1000 → 865"):return false
    if not verify("−135" in text_of("cashbook-day-review") and text_of("cashbook-committed-balance").ends_with(units_of(" 850"))
        and text_of("cashbook-estimated-balance").ends_with(units_of(" 700")),"Lost rent, reserve or estimate"):return false
    if not await shot("01-rent",named("cashbook-day-review")):return false
    if not await go("campaign-advance-day") or not await go("read-audit"):return false
    var spend:=button(local("Spend","Оплатить"))
    var amount:=spend.get_parent().get_child(0) as SpinBox
    var reason:=spend.get_parent().get_child(1) as LineEdit
    var precise:=OS.get_cmdline_user_args().has("--precise")
    for invalid in [0,-15,1e32]:
        amount.value=invalid
        if not verify(spend.disabled and text_of("cashbook-spendable")==units_of("865"),"Allowed invalid expense"):return false
    amount.value=866
    if not verify(spend.disabled and "1" in text_of("cashbook-expense-preview") and text_of("cashbook-spendable")==units_of("865"),
        "Overspend silently reduced or allowed"):return false
    amount.value=860
    if not verify(not spend.disabled and local("Short by 10","Не хватает 10") in text_of("cashbook-expense-preview"),
        "Missing warning about next rent"):return false
    amount.value=17.35 if precise else 20.0
    reason.text=local("July paper","Бумага на июль")
    print("EXPENSE QUOTE ",amount.value," step=",amount.step)
    if not verify(is_equal_approx(amount.value,17.35 if precise else 20.0),"Expense was rounded before confirmation"):return false
    var balance:=local("847.65","847,65") if precise else "845"
    var cover:=local("832.65","832,65") if precise else "830"
    if not verify(balance in text_of("cashbook-expense-preview") and cover in text_of("cashbook-expense-preview"),
        "Missing balance after rent"):return false
    spend.grab_focus()
    await ready_day()
    var area:=named("campaign-scroll").get_global_rect().grow(1)
    for control in [amount,reason,spend,named("cashbook-expense-preview")]:
        if not verify(area.encloses(control.get_global_rect()),"Off page spending terms"):return false
    if not await shot("02-plan",spend):return false
    if not await activate(spend) or not await go("accounts-back"):return false
    if not await day_ok("2026-07-02","865 → "+balance) or not await day_ok("2026-07-01","1000 → 865"):return false
    if not await go("cash-day-2026-07-01"):return false
    var lines:=named("cashbook-breakdown")
    if not verify(lines.get_child_count()==2 and lines.get_child(0).has_focus(),"Lost rent or deposit"):return false
    if not await shot("03-rent-list",lines):return false
    if not await activate(lines.get_child(1)) or not verify("880" in text_of("ledger-selected-balance"),"Deposit cash lost"):return false
    if not await go("campaign-save-command") or not await go("campaign-load-command"):return false
    await ready_day()
    if not await go("nav-records") or not await day_ok("2026-07-02","865 → "+balance):return false
    if not await go("cash-day-2026-07-02") or not verify(balance in text_of("ledger-selected-balance"),"Selected old day"):return false
    print("GODOT DAILY CASH PASS ",local("EN","RU")," balance=",balance," scale=",root.content_scale_factor)
    return true

func run()->void:
    ru=OS.get_cmdline_user_args().has("--language=ru")
    var dir:="terrace-daily-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    var path:=ProjectSettings.globalize_path("user://campaign-save.json")
    if not verify(path.get_base_dir().get_file()==dir and not FileAccess.file_exists(path),"Unsafe profile"):
        quit(1)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    game=current_scene
    if OS.get_cmdline_user_args().has("--large-ui"):root.content_scale_factor=1.25
    await ready_day()
    var done:=await review()
    quit(0 if done and not failed else 1)
