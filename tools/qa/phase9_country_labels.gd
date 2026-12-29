extends "phase9_story.gd"

func write_labels(line:LineEdit,value:String)->bool:
    line.grab_focus()
    for i in 4:await process_frame
    if not line.is_editing():await step(KEY_ENTER)
    if not check(line.has_focus() and line.is_editing(),"No input for citizenship"):return false
    line.select_all()
    for ch in value:
        for down in [true,false]:
            var event:=InputEventKey.new()
            event.unicode=ch.unicode_at(0)
            event.keycode=event.unicode
            event.pressed=down
            root.push_input(event,true)
            await process_frame
    return check(line.text==value,"Unexpected spelling "+line.text)

func hide_plates()->bool:
    if not await click("presentation-open",true):return false
    var dialog:=current_scene.find_child("presentation-settings",true,false) as ConfirmationDialog
    if not check(dialog and dialog.visible,"No presentation options"):return false
    var toggle:=dialog.find_child("presentation-neutral-symbols",true,false) as CheckButton
    if not check(toggle and not toggle.button_pressed,"No choice of text"):return false
    for cmd in [toggle,dialog.get_ok_button()]:
        cmd.grab_focus()
        await process_frame
        if not check(dialog.gui_get_focus_owner()==cmd,"Toggle unreachable"):return false
        for down in [true,false]:
            var event:=InputEventKey.new()
            event.keycode=KEY_SPACE
            event.pressed=down
            if is_instance_valid(dialog):dialog.push_input(event)
            await process_frame
        for i in 6:await process_frame
    var cfg:=ConfigFile.new()
    return check(cfg.load("user://presentation.cfg")==OK and cfg.get_value("presentation","neutral_symbols",0)==1,
        "Text preference did not persist")

func contribution(before:Dictionary)->bool:
    if not await click("read-personal-profile",true):return false
    var first:=node("citizenship-official") as TextureRect
    var second:=node("citizenship-official-1") as TextureRect
    var alias:=node("citizenship-official-1-caption") as Label
    var raw:=node("citizenship-official-3-caption") as Label
    var old:="--baseline" in OS.get_cmdline_user_args()
    if not check(first and second and alias and raw and first.get_meta("plate")=="symbol/serrandia-02"
        and "Old quay" in raw.text,"Lost free text or current plate"):return false
    print("CIVIC ALIASES ",first.get_meta("plate")," / ",second.get_meta("plate")," caption=",alias.text)
    if not await capture_folio("01-aliases.png",first):return false
    if old:
        if not check(first.visible and second.visible and first.get_meta("plate")==second.get_meta("plate"),
            "The duplicate was not reproduced"):return false
        if not check(before==await read_pointer_save(),"Looking at the papers edited them"):return false
        print("GODOT DUPLICATE COUNTRY REPRO PASS ",root.size)
        return true
    if not check(not second.visible and second.texture==null and not node("citizenship-official-1-info").visible
        and "Серрандия" in alias.text and "Serrandia" in alias.text,"Two prints or lost a spelling"):return false
    var neutral:="--text-only" in OS.get_cmdline_user_args()
    if neutral:
        if not await hide_plates():return false
        first=node("citizenship-official") as TextureRect
        if not check(first and not first.visible and first.texture==null and node("citizenship-official-info").visible
            and not node("citizenship-official-1-info").visible,"Alias acquired a second source"):return false
        if not await capture_folio("01b-text.png",node("citizenship-official-caption")):return false
        second=node("citizenship-official-1") as TextureRect
        alias=node("citizenship-official-1-caption") as Label
    var names:=node("career-citizenships") as LineEdit
    var updated:="Серрандия; España; Belarus; Old quay"
    if not await write_labels(names,updated):return false
    for i in 6:await process_frame
    var warning:=node("citizenship-official-withdraw") as Label
    if not check(warning and warning.is_visible_in_tree() and "Spain" in warning.text and second.visible!=neutral
        and second.get_meta("plate")=="symbol/es-state-2026" and alias.text.find("Serrandia")==-1,
        "An alias retained prior consent or a stale source"):return false
    if not await capture_folio("02-notice.png",names):return false
    if not check(before==await read_pointer_save(),"Unfiled disclosure"):return false
    if not await click("career-identity-save",true):return false
    var after:=await read_pointer_save()
    if not check(after.PersonalCareer.Identity.Citizenships==Array(updated.split("; ")) and after.PersonalCareer.get("Sharing")==null
        and after.Transactions==before.Transactions and after.History.size()==before.History.size()+1,
        "Holder changed something else or old disclosure stayed active"):return false
    if not await reload_career() or not check(after==await read_pointer_save(),"Amendment lost on reload"):return false
    if not await click("read-personal-profile",true) or not await click("profile-sharing",true):return false
    var card:=node("sharing-current") as Label
    if not check(card and "España" not in card.text and "Spain" not in card.text and "Belarus" not in card.text,
        "Disclosure changed hands"):return false
    if not await click("read-career-path",true):return false
    var rows:=platform_control("career-path-events") as ItemList
    rows.grab_focus()
    await turn_story(KEY_HOME)
    for i in mini(12,rows.item_count):
        if node("filed-prior")!=null:break
        await turn_story(KEY_DOWN)
    var added:=node("filed-added") as Label
    var changed:=node("filed-renamed") as Label
    if not check(added and "Belarus" in added.text and "España" not in added.text and changed
        and "Spain" in changed.text and "España" in changed.text and node("filed-removed")==null
        and current_story()==after.History.back().Id,"Incorrect or missing change ledger"):return false
    if not await capture_folio("03-diary.png",node("filed-citizenships")):return false
    if not await click("filed-prior",true):return false
    for i in 10:await process_frame
    var plate:=node("filed-official") as TextureRect
    if not check(plate and plate.visible!=neutral and node("filed-official-info").visible and plate.get_meta("plate")=="symbol/serrandia-01" and not node("filed-official-1").visible
        and "Spain" in (node("filed-citizenships") as Label).text and node("filed-prior")==null,
        "Earlier citizenship retconned"):return false
    if not await capture_folio("04-earlier.png",node("filed-citizenships")):return false
    if not check(after==await read_pointer_save(),"Reading the past changed today's disclosures"):return false
    print("GODOT COUNTRY ALIASES PASS ",root.size," earlier=",current_story())
    return true
