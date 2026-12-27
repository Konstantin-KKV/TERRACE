extends "phase8_timeline.gd"

func show_year(value:String)->bool:
    if not await click("nav-records",true) or not await click("read-honours",true):return false
    var picker:=node("honours-year") as OptionButton
    for i in picker.item_count:
        if picker.get_item_text(i)==value:
            picker.select(i)
            picker.item_selected.emit(i)
            for frame in 6:await process_frame
            return true
    return check(false,"Lost prior year "+value)

func unfold(key:String)->bool:
    var fold:=node(key) as FoldableContainer
    if not check(fold!=null,"Missing "+key):return false
    fold.grab_focus()
    await process_frame
    await programme_key(KEY_SPACE)
    for frame in 6:await process_frame
    return check(not fold.folded,"Failed to unfold "+key)

func contribution(before:Dictionary)->bool:
    if not await click("read-annual",true) or not await unfold("annual-film"):return false
    var photo:=node("annual-personal")
    var shot:Dictionary=before.PersonalCareer.Press.Film[0]
    if not check(photo!=null and photo.get_meta("moment","")==shot.Print.Moment.Source.Value.replace("-","") and
        node("annual-personal-credit").text.contains(shot.Print.Byline) and node("season-album")==null,"Wrong author, wrong view"):return false
    if not await capture_folio("01-photo.png",node("annual-film")):return false
    if not await click("campaign-career-mode",true) or not await show_year("2026") or not await unfold("season-album"):return false
    if not check(node("annual-film")==null and node("annual-personal")==null and node("season-bind")==null,"A personal album or a binding leaked"):return false
    var entries:=node("season-index") as OptionButton
    for i in entries.item_count:
        if entries.get_item_text(i).contains(choose("Display","Перформанс")):
            entries.select(i)
            entries.item_selected.emit(i)
            break
    for frame in 5:await process_frame
    if not check(node("season-pattern")!=null and node("season-pattern").get_child_count()>0 and
        node("season-leaf").get_meta("source","")==shot.Print.Moment.Source.Value.replace("-",""),"Missing public layout or wrong performance"):return false
    if not await capture_folio("02-group.png",node("season-album")):return false
    print("GODOT PRIVATE YEARBOOK PASS ",shot.Print.Byline)
    return true

func capacity(before:Dictionary)->bool:
    var birthday:=OS.get_cmdline_user_args().has("--jubilee")
    var key:="jubilee" if birthday else "season"
    if not await show_year("2027") or not await unfold(key+"-album"):return false
    var options:=node(key+"-index") as OptionButton
    var term:=choose("Printed issue","Выпуск фанзина") if birthday else choose("Accession","Пополнение музея")
    if not check(options!=null and options.item_count>=(4 if birthday else 3),"Not enough evidence"):return false
    for i in options.item_count:
        if options.get_item_text(i).contains(term):
            options.select(i)
            options.item_selected.emit(i)
            break
    for frame in 6:await process_frame
    var page:=node(key+"-leaf") as Control
    var cover:String=page.get_meta("source","")
    if not check(cover!="" and node(key+("-issue" if birthday else "-object"))!=null,"Cover mismatch"):return false
    if not await capture_folio("01-book.png",node(key+"-album")) or not await click(key+"-bind",true):return false
    for frame in 12:await process_frame
    var stored:=node("bound-leaf") as Control
    if not check(stored!=null and stored.is_visible_in_tree() and stored.get_meta("source","")==cover,"Missing private archive cover"):return false
    if not await capture_folio("02-bound.png",node("archive-desk")):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    if not await show_year("2027") or not await unfold(key+"-album"):return false
    if not check(node(key+"-bind")==null and node(key+"-leaf").get_meta("source","")==cover,"Cover changed or charged twice"):return false
    if not await click(key+"-bound",true) or not await click("bound-origin",true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==cover,"Lost original record"):return false
    if not await capture_folio("03-source.png",node("archive-desk")):return false
    print("GODOT ANNUAL ALBUM PASS ",key," ",cover)
    return true
