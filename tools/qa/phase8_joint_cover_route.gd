extends "phase8_design_commissions_route.gd"

func attend_as_artist() -> bool:
    if not await use("read-reporting") or not await use("press-next"):return false
    return await use("trip-HomeTicket")

func exercise() -> void:
    await super.exercise()
    if failed:return
    var source := await snapshot()
    var stage: Dictionary = source.Choreographies[0]
    var job: Dictionary = source.PersonalCareer.DesignCommissions[0]
    if not await use("read-reporting"):return
    var copy := named("press-comment") as LineEdit
    if not need(copy!=null and copy.is_visible_in_tree() and copy.editable,"Missing eyewitness editor"):return
    copy.text=local("We held up our first band.","Мы подняли нашу первую полосу.")
    copy.text_changed.emit(copy.text)
    if not await use("press-draft") or not await use("press-publish") or not await use("press-share"):return
    if not await use("campaign-advance-day"):return
    if not named("print-joint") or not named("print-joint").is_visible_in_tree():
        if not await use("read-reporting"):return
    if not need(named("print-joint")!=null,"Missing issued cover"):return
    if not await use("print-joint"):return
    var grid := named("print-cover-preview")
    if not need((named("print-joint") as Button).button_pressed and
            Array(grid.get_meta("pattern"))==stage.Pattern,"Not the approved performance"):return
    if not await shot("08-quote",grid):return
    var byline := named("print-cover-preview-credit") as Label
    if not need(byline!=null and byline.size.x>=120 and byline.get_line_count()<=4,"Clipped cover credit"):return
    if not await use("print-order"):return
    var order := await snapshot()
    var record: Dictionary = order.PersonalCareer.Press.Publication[0]
    if not need(order.FormatVersion==71 and gid(record.Cover.Partner)==gid(job.Terms.Contributor) and
            gid(record.Cover.Performance)==gid(stage.Outcome.HistoryId),"Lost authorship"):return
    if not await use("campaign-load-command"):return
    for i in 600:
        await process_frame
        if named("campaign-loading")==null:break
    for i in 2:
        if not await use("campaign-advance-day"):return
    if not await use("read-reporting"):return
    var settled := await snapshot()
    var sale: Dictionary = settled.PersonalCareer.Press.Publication[-1]
    var payments: Array = settled.Transactions.filter(func(t):return t.Category=="Personal: Joint cover share")
    if not need(sale.Revenue==24 and sale.Till==18 and payments.size()==1 and payments[0].Amount==6 and
        gid(job.Terms.Contributor)==gid(payments[0].Destination),"Wrong author payment"):return
    if not await shot("09-share",named("print-share-total")) or not await use("print-draw"):return
    if not await use("print-book") or not await shot("10-ledger",named("print-cover-book")):return
    var final := await snapshot()
    if not need(final.PersonalCareer.Press.Publication[-1].Transfer==18 and
        final.Transactions.filter(func(t):return t.Category=="Personal: Joint cover share").size()==1,"Duplicate share"):return
    print("GODOT JOINT COVER PASS ",local("EN","RU")," ",root.size," gross=24 partner=6 owner=18")
