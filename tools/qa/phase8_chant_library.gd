extends "phase8_platform_route.gd"

func filter_shelf(text:String,count:int)->bool:
    var query:=platform_control("chant-search") as LineEdit
    var items:=platform_control("chant-records") as ItemList
    query.text=text
    query.text_changed.emit(text)
    for frame in 4:await process_frame
    return check(items.get_meta("matches",-1)==count and items.item_count==max(1,count),
        "Wrong shelf for "+text+" got "+str(items.get_meta("matches",-1)))

func capacity(before:Dictionary)->bool:
    var next:Array=before.MatchdayPlans.filter(func(p):return p.OrganizationId==before.SelectedOrganizationId and p.get("Outcome")==null)
    if not check(next.size()==1,"Expected one paid match"):return false
    var id:String=next[0].FixtureId.replace("-","")
    if not await click("nav-matchday",true):return false
    for b in node("fixture-binding").find_children("*","Button",true,false):
        if b.get_meta("fixture_id","")==id:
            if not b.button_pressed and not await click_button(b):return false
            break
    if not await click("matchday-open-rehearsal",true):return false
    var motif:=platform_control("chant-motif") as OptionButton
    var credit:=platform_control("chant-credit") as Label
    var player:=current_scene.find_child("ChantAtmospherePlayback",true,false) as AudioStreamPlayer
    var preview:=platform_control("chant-sample") as Button
    var replay:=platform_control("chant-replay") as Button
    var mute:=platform_control("chant-mute") as CheckButton
    if not check(credit!=null and player!=null and preview!=null and mute!=null and motif!=null and replay!=null,
        "Missing library controls"):return false
    if mute.button_pressed and not await click_button(mute):return false
    for i in 2:
        motif.select(i)
        motif.item_selected.emit(i)
        for frame in 4:await process_frame
        if not check("TERRACE" in credit.text and "zxx" in credit.text and "v1" in credit.text and
            choose("Internal use","внутренних") in credit.text and
            credit.get_meta("source")==["north-bank-pulse","two-ends-echo"][i],
            "Source or permissions missing"):return false
        if not await click("chant-sample",true):return false
        if not check(player.playing and player.stream!=null and player.stream.get_length()>0,
            "No preview stream"):return false
        if not await capture_folio("0"+str(i+1)+"-sample.png",credit):return false
        if not await click_button(mute):return false
        if not check(not player.playing and preview.disabled and replay.disabled,"Mute mismatch"):return false
        if not await click_button(mute):return false
    if not await filter_shelf("TERRACE zxx",2) or not await filter_shelf("2026-07-24 echo Oval",1):return false
    var detail:=platform_control("chant-feedback") as Label
    if not check(choose("Two Ends echo","Перекличка двух") in detail.text and "White Borough Oval" in detail.text,
        "Missing actual away record "+detail.text):return false
    if not await click("chant-replay",true) or not check(player.playing,"No performance replay"):return false
    if not await capture_folio("03-away.png",detail):return false
    if not await filter_shelf("not-a-match",0):return false
    if not check(not player.playing and replay.disabled,"Empty result replayed stale audio"):return false
    if not await filter_shelf("2026-07-10 pulse Ground",1) or not check(not replay.disabled,"Cleared search lost the first performance"):return false
    if not await capture_folio("04-home.png",detail):return false
    if not await filter_shelf("",2):return false
    var saved:=await read_pointer_save()
    return check(saved.Transactions==before.Transactions and saved.History==before.History and saved.ChantPlans==before.ChantPlans and
        saved.FormatVersion==before.FormatVersion and before.CurrentDate==saved.CurrentDate,"Sampling changed the campaign")
