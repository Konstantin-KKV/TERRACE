extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var city:="Belfast"
    if OS.get_cmdline_user_args().has("--single"):city="Moscow"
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
    if OS.get_cmdline_user_args().has("--move"):
        if not check(picker!=null and picker.item_count==1 and "Wharf Park" in platform_control("city-programme-ground").text,
            "Club still shows the old home"):return false
        if not await capture_folio("01-move.png",picker) or not await click("city-club-record",true):return false
        if not check("Wharf Park" in platform_control("city-programme-ground").text and platform_control("club-record")!=null and
            before.PassportStamps.any(func(s):return s.Ground=="North Bank Ground"),"Lost historic venue"):return false
        if not await capture_folio("02-move.png",picker):return false
        return check(before==await read_pointer_save(),"Ground check altered the campaign")
    if OS.get_cmdline_user_args().has("--register"):return await register(before,picker,city=="Moscow")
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

func register(before:Dictionary,picker:OptionButton,single:bool)->bool:
    if not check(picker!=null and picker.item_count==(1 if single else 3),"Club switch missing"):return false
    if not await click("city-club-record",true):return false
    var foreign:=-1
    for i in picker.item_count:
        picker.select(i)
        picker.item_selected.emit(i)
        for frame in 5:await process_frame
        var info:=platform_control("city-programme")
        var club:String=info.get_meta("team")
        var record:=platform_control("club-record")
        var dates:Array=before.Fixtures.filter(func(f):return f.Result!=null and f.get("Kind",0)==0 and (f.HomeClubId==club or f.AwayClubId==club))
        var people:={}
        for g in before.Organizations:
            if g.ClubId!=club:continue
            for who in g.Members:
                if g.Members[who]>=1 and g.Members[who]<=5:people[who]=true
        if not check(record!=null and record.get_meta("played")==dates.size() and dates.size()>0 and
            platform_control("club-community").get_meta("people")==people.size() and
            platform_control("club-binding").size.x>200 and platform_control("club-edition")!=null,"Wrong community or results"):return false
        var org:String=platform_control("club-open-chapter").get_meta("chapter")
        if org!=before.SelectedOrganizationId:foreign=i
        var opposition:=platform_control("club-opponents") as OptionButton
        for j in mini(3,opposition.item_count):
            opposition.select(j)
            opposition.item_selected.emit(j)
            for frame in 4:await process_frame
            var series:=platform_control("club-series")
            var rival:String=series.get_meta("opponent")
            var played:=dates.filter(func(f):return f.HomeClubId==rival or f.AwayClubId==rival)
            if not check(played.size()==series.get_meta("games"),"Stale head-to-head"):return false
            if played.size()>0:
                played.sort_custom(func(a,b):return a.Date>b.Date)
                var last:=platform_control("club-last-result")
                if not check(last!=null and before.History.any(func(h):return h.Id.replace("-","")==last.get_meta("record") and h.Type=="FixtureResult" and h.RelatedEntityIds[0]==played[0].Id),"Wrong result link"):return false
            if j==0 and not await capture_folio("0"+str(i+1)+"-book.png",picker):return false
    if not await click("city-club-record",true) or not check(platform_control("city-programme-year")!=null,"Cannot return to home dates"):return false
    if not await click("city-club-record",true):return false
    if OS.get_cmdline_user_args().has("--group-link"):
        if not check(foreign>=0,"No second chapter"):return false
        picker.select(foreign)
        picker.item_selected.emit(foreign)
        for frame in 5:await process_frame
        var expected:String=platform_control("club-open-chapter").get_meta("chapter")
        if not await click("club-open-chapter",true):return false
        var subject:=platform_control("relationship-subject") as OptionButton
        if not check(subject!=null and subject.get_item_metadata(subject.selected)==expected,"Wrong relationship"):return false
        if not await capture_folio("04-group.png",subject):return false
    else:
        var key:="club-edition" if single else "club-last-result"
        var source:String=platform_control(key).get_meta("record")
        if not await click(key,true):return false
        for frame in 8:await process_frame
        var paper:=platform_control("archive-open-document")
        if not check(paper!=null and paper.get_meta("history_id")==source,"Wrong club record"):return false
        if not await capture_folio("04-result.png",paper):return false
    return check(before==await read_pointer_save(),"Club lookup altered the campaign")
