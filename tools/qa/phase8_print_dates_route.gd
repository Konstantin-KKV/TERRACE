extends "phase8_templates_route.gd"

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var late := OS.get_cmdline_user_args().has("--late")
    if late:
        for i in 4:
            if not await use("campaign-advance-day"):return
    if not await use("nav-culture"):return
    var initial := await snapshot()
    if not await use("design-template-station") or not await type_cut("design-name-input",local("Platform 2","Путь 2")):return
    var dates := named("design-print-match") as OptionButton
    var deadline := named("design-print-deadline") as Label
    if not need(dates.item_count>1 and dates.selected==0 and deadline.get_meta("missing")==1 and
        deadline.get_meta("slack")==(-1 if late else 3),"Initial timing "+deadline.text+" "+str(dates.item_count)):return
    if late and not need(local("later game","позже") in deadline.text,"A late print looked safe"):return
    var first: String = dates.get_item_metadata(0)
    var later: String = dates.get_item_metadata(1)
    var estimate := impression()
    (named("campaign-scroll") as ScrollContainer).scroll_vertical=0
    for i in 5:await process_frame
    var visible := (named("campaign-scroll") as ScrollContainer).get_global_rect()
    for key in ["design-canvas","design-print-deadline","design-print-match","design-run-study","design-away-study"]:
        var node := named(key)
        if not need(node.is_visible_in_tree() and visible.encloses(node.get_global_rect()),
            key+" outside view "+str(node.get_global_rect())+" in "+str(visible)):return
    if not await shot("01-first") or not await pick("design-print-match",1):return
    if not need(first!=later and deadline.get_meta("slack")>3 and local("Start by","Начать до") in deadline.text
        and impression()==estimate and await snapshot()==initial,"Switching dates changed work, cash or time"):return
    if not await shot("02-later") or not await use("design-save"):return
    var saved := await snapshot()
    if not need(dates.selected==1 and saved.Transactions==initial.Transactions and
        saved.Choreographies==initial.Choreographies,"Drawing booked the wrong game"):return
    if not await use("workshop-review-saved-design") or not await use("matchday-choreography-commit"):return
    var paid := await snapshot()
    if not need(paid.Choreographies.size()==1 and gid(paid.Choreographies[0].FixtureId)==later and
        paid.Choreographies[0].Design.Revision==1 and paid.Choreographies[0].MinimumParticipants==3,
        "The later match was not charged for the selected edition"):return
    if not await shot("03-paid") or not await restore() or not await select_revision(local("Platform 2","Путь 2")):return
    if not await pick("design-print-match",1):return
    if not need((named("design-run-study") as Button).disabled and not named("workshop-review-saved-design").visible and
        local("already booked","уже заказана") in (named("design-print-deadline") as Label).text and
        await snapshot()==paid,"Second payment offered or save changed"):return
    var pair:=named("design-pair")
    if not need(pair.is_visible_in_tree() and pair.get_meta("fixture_id","")==later,"Missing paid date for second sector"):return
    if not await pick("design-print-match",0) or not need(not pair.is_visible_in_tree(),"Unrelated match offered in second sector"):return
    if not await pick("design-print-match",1) or not need(pair.is_visible_in_tree() and pair.get_meta("fixture_id","")==later and
        await snapshot()==paid,"Selected match did not recover its own pair terms"):return
    if not await shot("04-reopened"):return
    print("GODOT PRINT DATES PASS ",root.size," ",local("EN","RU")," late=",int(late)," selected=2 booked=1")
