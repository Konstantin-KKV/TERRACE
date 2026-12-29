extends "phase8_access_chain.gd"

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var waiting:=flags.has("--open")
    var pending:=flags.has("--notice")
    var earlier:=flags.has("--previous")
    var original:=flags.has("--old")
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    if not await click("nav-world",true) or not await click("world-open-rules",true):return false
    var series:Array=before.ClubTransitions[0].AccessReviews
    if not check(series.size()==4 and series[1].Decision.Ruling==6 and series[2].Decision.Ruling==0,"Missing term or confirmation"):return false
    var fold:=node("access-register") as FoldableContainer
    fold.folded=false
    for i in 6:await process_frame
    var selector:=node("gate-hearing") as OptionButton
    selector.select(2)
    selector.item_selected.emit(2)
    for i in 8:await process_frame
    var terms:=node("gate-terms") as Label
    var previous:=find_button("gate-previous-change",true)
    var later:=find_button("gate-next-change",true)
    if not await capture_folio("01-register.png",terms):return false
    if not check(previous and "2026" in previous.text and choose("Repeal","Отмена") in previous.text and
        find_button("gate-earlier-source",true) and terms.get_meta("record")==series[1].Decision.Record.Value.replace("-",""),
        "Confused the earlier legal basis with the repeal"):return false
    if waiting:
        if not check(later==null and choose("Still applies","Без изменений") in terms.text,"Future ruling leaked"):return false
        selector.select(0)
        selector.item_selected.emit(0)
        for i in 6:await process_frame
        if not check(not terms.has_meta("record") and not terms.get_meta("effective") and not previous.visible and
            not find_button("gate-live-source",true) and choose("Decision due","Срок решения") in terms.text,"Stale ruling on an open hearing"):return false
        if not await capture_folio("02-open.png",terms):return false
    else:
        var status:=choose("Will change on","Изменится с") if pending else choose("Changed on","Изменено с")
        if not check(later and "2031" in later.text and choose("Repeal","Отмена") in later.text and
            status in terms.text and ("25 November 2031" if not russian else "25 ноября 2031") in terms.text and
            (choose("Fan ID requirement repealed","Требование Fan ID отменено") in terms.text.split("\n")[-1])!=pending,
            "Same-scope hearing shortened the term or altered the effective date"):return false
        var item:Dictionary=series[0 if earlier else (1 if original else 3)].Decision
        var action:="gate-previous-change" if earlier else ("gate-live-source" if original else "gate-next-change")
        var expected:String=(item.Implemented if item.get("Implemented")!=null else item.Record).Value.replace("-","")
        if not await click(action,true):return false
        for i in 10:await process_frame
        var doc:=node("archive-open-document") as Control
        var text:String=node("archive-selected-detail").text
        if not check(doc and doc.get_meta("history_id","")==expected,"Wrong linked decision or implementation"):return false
        if original and not check(status in text and "2031" in text and choose("Today","Сегодня") in text,
            "Old terms still presented as current"):return false
        if not await capture_folio("02-source.png",doc):return false
    if not check(before==await read_pointer_save() and await reload_career() and before==await read_pointer_save(),"Changed the campaign"):return false
    print("GODOT SCOPE PASS ",before.CurrentDate," open=",waiting," pending=",pending," earlier=",earlier," original=",original)
    return true
