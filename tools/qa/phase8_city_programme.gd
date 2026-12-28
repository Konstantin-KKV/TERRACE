extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var city:="Belfast"
    if OS.get_cmdline_user_args().has("--scotland"):city="Glasgow"
    if OS.get_cmdline_user_args().has("--serbia"):city="Beograd"
    if not await click("nav-world",true):return false
    var field:=node("atlas-find") as LineEdit
    field.grab_focus()
    field.text=city
    field.text_changed.emit(city)
    for i in 4:await process_frame
    await step(KEY_ENTER)
    for i in 8:await process_frame
    var layer:=node("world-atlas-layer") as OptionButton
    layer.select(1)
    layer.item_selected.emit(1)
    for i in 6:await process_frame
    var picker:=platform_control("city-programme-clubs") as OptionButton
    if not check(picker!=null and picker.item_count>=(3 if city=="Belfast" else 2),"Missing city teams "+city):return false
    var grounds:Array=[]
    var last:=""
    var away:=""
    for i in picker.item_count:
        picker.select(i)
        picker.item_selected.emit(i)
        for frame in 5:await process_frame
        var info:=platform_control("city-programme")
        var name:String=platform_control("city-programme-ground").text
        if not check(picker.get_item_text(i) in name and not name in grounds and platform_control("city-programme-groups")!=null,
            "Same ground or missing group"):return false
        grounds.append(name)
        var games:=info.find_children("city-programme-date-*","Button",true,false)
        if not check(games.size()==2 and games[0].get_meta("day")<games[1].get_meta("day"),
            "Expected two local home dates"):return false
        for match_link in games:
            var id:String=match_link.get_meta("match")
            if not check(before.Fixtures.any(func(f):return f.Id==id and f.HomeClubId==info.get_meta("team") and f.Date==match_link.get_meta("day")),"Fixture belongs to another team or day"):return false
            if not match_link.get_meta("ours"):
                last=id
                away=str(i)
        if i<3 and not await capture_folio("0"+str(i+1)+"-ground.png",info):return false
    if not check(last!="","Expected a local fixture outside the selected club"):return false
    picker.select(int(away))
    picker.item_selected.emit(int(away))
    for frame in 6:await process_frame
    layer.select(0)
    layer.item_selected.emit(0)
    layer.select(1)
    layer.item_selected.emit(1)
    for frame in 6:await process_frame
    if not check(platform_control("city-programme-clubs").selected==int(away),"Lost club selection"):return false
    if not await click("city-programme-date-"+last.replace("-",""),true):return false
    var shown:=platform_control("calendar-match-title")
    if not check(shown!=null and str(shown.get_meta("fixture_id"))==last,"Calendar opened the wrong match"):return false
    if not await capture_folio("04-match.png",shown):return false
    return check(before==await read_pointer_save(),"City browsing altered the game")
