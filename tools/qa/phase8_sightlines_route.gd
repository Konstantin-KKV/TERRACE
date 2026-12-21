extends "phase8_away_run_route.gd"

func read_letters(key: String) -> Array:
    var totals: Array = [0,0,0,0,0]
    for i in 8:await process_frame
    if not await shot(key):return []
    for i in [2,3]:
        var line := named("run-layer-"+str(i)) as Label
        var row: Array = []
        for field in ["printed","cut_off","folded","too_small","unsupported"]:
            var amount := int(line.get_meta(field,-1))
            if not need(amount>=0,"Missing "+field+" for "+line.text):return []
            totals[row.size()]+=amount
            row.append(amount)
        var original := local("ONE CITY","ОДИН ГОРОД") if i==2 else local("ONE STAND","ОДНА ТРИБУНА")
        var count: int = row.reduce(func(a,b):return a+b,0)
        if not need(count==original.replace(" ","").length() and original in line.text and
            (str(row[0])+"/"+str(count)) in line.text, "Different text or omitted marks "+line.text+" "+str(row)):return []
    print("SIGHT ",key," ",totals)
    if not need(named("run-sight").get_meta("letters",-1)==totals[0],"Different aggregate and layer counts"):return []
    return totals

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    if not await use("nav-culture") or not await use("design-club-print"):return
    var initial := await snapshot()
    var draft := impression()
    if not await use("design-away-study") or not await read_sheet():return
    var wide := await read_letters("01-both")
    if wide.is_empty() or not need(wide[0]>0 and wide[1]==0,"Wide view lost letters"):return
    var lens := named("run-stage-lens") as OptionButton
    lens.select(3)
    lens.item_selected.emit(3)
    var detail := await read_letters("02-right")
    if detail.is_empty() or not need(detail[0]<wide[0] and detail[1]>0 and detail[2]==wide[2],
        "Reframing changed material or left cropped words counted"):return
    if not need(local("wide view","общий план") in named("run-sight").text,"Wrong guidance "+named("run-sight").text):return
    if not await tap("stage-wide"):return
    if not need(await read_letters("03-restored")==wide,"Wide view failed to restore the visible text"):return
    if not await change("sparse"):return
    var absent := await read_letters("04-sparse")
    if absent.is_empty() or not need(absent[2]>wide[2] and absent[0]<wide[0] and absent[1]==0,
        "An absent holder is not a camera crop"):return
    if not need(local("crew","состав") in named("run-sight").text,"Wrong guidance "+named("run-sight").text):return
    if not await change("sparse") or not need(await read_letters("05-crew")==wide,"Crew change not reversible"):return
    if not await tap("close") or not need(impression()==draft and initial==await snapshot(),"Forecast modified draft or save"):return
    print("GODOT SIGHTLINES PASS ",root.size," ",local("EN","RU")," captions=2 angles=2 crew=2/1/2")
