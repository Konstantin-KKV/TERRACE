extends "phase8_timeline.gd"

func old_ground()->bool:
    if node("end-filed")!=null and node("end-filed").is_visible_in_tree():return true
    if not await click("nav-world",true) or not await click("world-open-rules",true):return false
    return check(node("end-filed")!=null,"Missing ground")

func capacity(before:Dictionary)->bool:
    var rush:=OS.get_cmdline_user_args().has("--express")
    var method:="Express" if rush else "Regular"
    var fee:=29 if rush else 26
    if not await old_ground():return false
    if not await capture_folio("01-order.png",node("end-ground")) or not await click("gate-"+method,true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var started:=read_slot()
    if not check(started.OldEnd.Refit.get("Reopened")==null and started.Transactions.filter(func(t):return t.Id==started.OldEnd.Refit.Payment and t.Amount==-fee).size()==1,"Bad contract or payment"):return false
    if not await click("campaign-advance-week",true) or not await old_ground():return false
    var issue:=node("end-anniversary") as Button
    if not check(issue!=null and issue.text.contains("4" if rush else "8") and (node("gate-album")!=null)==rush,"Anniversary price, reopening"):return false
    if not await capture_folio("02-birthday.png",node("end-ground")) or not await click("end-anniversary",true):return false
    if not rush:
        if not await click("campaign-advance-week",true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var done:=read_slot()
    var edition:Dictionary=done.OldEnd.Editions.back()
    if not check(done.OldEnd.First==before.OldEnd.First and done.OldEnd.Settlement==before.OldEnd.Settlement and
        done.Transactions.filter(func(t):return t.Id==edition.Debit and t.Amount==(-4 if rush else -8)).size()==1,"Annual charge or original evidence changed"):return false
    if not await old_ground() or not await click("gate-album",true):return false
    for frame in 7:await process_frame
    var revisions:Array=done.StandDesigns.filter(func(d):return d.Name=="North")[0].Revisions
    for n in 2:
        var key:String=["gate-original","gate-final"][n]
        var stamp:=node(key) as GridContainer
        if not check(stamp!=null and stamp.is_visible_in_tree() and stamp.get_child_count()>0 and
            stamp.get_meta("edition","")==revisions[n].HistoryId.replace("-",""),"Wrong historical design "+key):return false
    if not await capture_folio("03-prints.png",node("archive-desk")) or not await click("gate-invoice",true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==done.OldEnd.Refit.Order.Value.replace("-",""),"Wrong invoice"):return false
    print("GODOT OLD GATE PASS ",method," ",fee," ",done.CurrentDate)
    return true
