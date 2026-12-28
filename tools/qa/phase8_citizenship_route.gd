extends "phase73_balance_route.gd"

func contribution(before:Dictionary)->bool:
    var later:=OS.get_cmdline_user_args().has("--later")
    var current:="symbol/serrandia-02" if later else "symbol/serrandia-01"
    if not await click("read-personal-profile",true):return false
    var first:=node("citizenship-official") as TextureRect
    var second:=node("citizenship-official-1") as TextureRect
    var free:=node("citizenship-official-2") as TextureRect
    if not check(first!=null and first.get_meta("plate")==current and second!=null and
        second.get_meta("plate")=="symbol/lorvenne-01" and free!=null and free.get_meta("plate")=="" and
        "Old quay" in (node("citizenship-official-2-caption") as Label).text,
        "An artwork replaced a country or an earlier plate is still shown"):return false
    var free_name:=node("citizenship-official-2-caption") as Label
    var source:=node("citizenship-official-2-info") as Button
    if not check(not free.visible and free.texture==null and free.tooltip_text.is_empty() and source!=null and
        not source.visible and free_name.is_visible_in_tree() and
        ("текстовая запись" if russian else "text only") in free_name.text,
        "An unregistered label must stay readable without a drawing or source"):return false
    if not await capture_folio("01-current.png",first):return false
    if not await click("read-career-path",true) or not await click("biography-toggle",true):return false
    var rows:=node("career-path-events") as ItemList
    rows.grab_focus()
    await step(KEY_HOME)
    for i in mini(12,rows.item_count):
        if node("filed-official")!=null:break
        await step(KEY_DOWN)
    var framed:=node("filed-official") as TextureRect
    var fold:=node("biography-particulars") as FoldableContainer
    if not check(fold!=null and framed!=null and framed.get_meta("plate")=="symbol/serrandia-01","Earlier papers missing"):return false
    fold.folded=false
    for frame in 4:await process_frame
    var journal:=node("biography-official") as TextureRect
    if not check(journal!=null and journal.get_meta("plate")==framed.get_meta("plate") and
        journal.get_meta("asof")==framed.get_meta("asof") and framed.is_visible_in_tree(),"Wrong archived date"):return false
    if not await capture_folio("02-first.png",journal):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    if not await click("read-personal-profile",true) or not await click("campaign-save-command",true):return false
    var after:=read_slot()
    return check(before.PersonalCareer==after.PersonalCareer and after.History==before.History and
        node("citizenship-official").get_meta("plate")==current,
        "Viewing a legal record changed the holder or their notebook")
