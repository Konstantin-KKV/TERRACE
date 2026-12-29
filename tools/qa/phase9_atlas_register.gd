extends "phase8_platform_route.gd"

func layer(n:int)->bool:
    var picker:=platform_control("world-atlas-layer") as OptionButton
    if not check(picker!=null,"Missing map layers"):return false
    picker.grab_focus()
    await step(KEY_SPACE)
    var menu:=picker.get_popup()
    for i in 12:
        if menu.get_focused_item()==n:break
        await step(KEY_DOWN if menu.get_focused_item()<n else KEY_UP)
    if not check(menu.visible and menu.get_focused_item()==n,"Layer unavailable at keyboard"):return false
    await step(KEY_ENTER)
    for i in 6:await process_frame
    return check(picker.selected==n,"Did not change layer")

func pass_through(picker:OptionButton,index:int)->bool:
    if picker.selected==index:return true
    picker.grab_focus()
    await step(KEY_SPACE)
    var menu:=picker.get_popup()
    for i in picker.item_count+2:
        if menu.get_focused_item()==index:break
        await step(KEY_DOWN if menu.get_focused_item()<index else KEY_UP)
    if not check(menu.visible and menu.get_focused_item()==index,"Cannot choose visit"):return false
    await step(KEY_ENTER)
    for i in 3:await process_frame
    return check(picker.selected==index,"Wrong selection")

func no_collision()->bool:
    var plot:=platform_control("world-atlas-map")
    var points:Array=[]
    if not check(plot!=null,"Missing map"):return false
    for city in ["Moscow","Saint Petersburg","Kazan","Yekaterinburg"]:
        var marker:=find_button("world-atlas-city-"+city,true)
        if not check(marker!=null,"Invisible city "+city):return false
        var rect:=marker.get_global_rect()
        if not check(plot.get_global_rect().grow(1).encloses(rect),"Map overflow "+city):return false
        for other in points:
            if not check(not rect.intersects(other),"City overlap "+city):return false
        points.append(rect)
    return true

func inspect_city(before:Dictionary,here:Dictionary,city:String)->bool:
    var years:=platform_control("atlas-inspect-year") as OptionButton
    var picker:=platform_control("atlas-inspect-game") as OptionButton
    var visited:={}
    var marker:=find_button("world-atlas-city-"+city,true)
    if not check(years and picker and marker and marker.get_meta("printed_tag")==str(here.size()),
        "No year/date index or wrong map tag in "+city):return false
    for i in years.item_count:
        if not await pass_through(years,i):return false
        for j in picker.item_count:
            if not await pass_through(picker,j):return false
            var book:=platform_control("atlas-inspect-sheet")
            var key:String=picker.get_item_metadata(j)
            if not check(here.has(key) and not visited.has(key) and book and book.get_meta("fixture")==key,
                "Empty, duplicated or shifted source"):return false
            var mark:Dictionary=here[key]
            var plan:Dictionary=before.MatchdayPlans.filter(func(p):return p.Id==mark.PlanId)[0]
            var party:int=before.PassportStamps.filter(func(s):return s.PlanId==mark.PlanId).size()
            var report:=platform_control("atlas-inspect-report")
            var bill:=platform_control("atlas-inspect-payment")
            var ground:=platform_control("atlas-inspect-ground") as Label
            if not check(mark.Ground in ground.text and mark.Date.left(4)==str(years.get_selected_id()) and
                mark.Date.left(4) in picker.get_item_text(j) and int(book.get_meta("people"))==party and
                report.get_meta("history_id")==mark.HistoryId.replace("-","") and
                bill and bill.get_meta("transaction_id")==plan.TransactionId.replace("-",""),
                "Stale party, year or personal payment on city sheet"):return false
            visited[key]=true
    print("CHECKED VISITS ",city," ",visited.size()," dates in ",years.item_count," years")
    return check(visited.size()==here.size(),"Incomplete city register")

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var prior:="--prior" in flags
    var cities:={}
    for s in before.PassportStamps:
        if s.OrganizationId!=before.SelectedOrganizationId:continue
        if not cities.has(s.City):cities[s.City]={}
        cities[s.City][s.FixtureId]=s
    if not await click("nav-world",true) or not await layer(5):return false
    if not prior:
        if not check(platform_control("atlas-key-Home") and platform_control("atlas-key-Visited") and
            platform_control("atlas-key-Played") and not platform_control("atlas-key-Booked"),
            "Missing legend or stale booking key"):return false
        if not await capture_folio("00-key.png",platform_control("atlas-key")):return false
    var plotted:=0
    var actual:=0
    var facts:=platform_control("atlas-layer-records")
    for city in ["Moscow","Saint Petersburg","Kazan","Yekaterinburg"]:
        if not await click("world-atlas-city-"+city,true):return false
        for i in 6:await process_frame
        var here:Dictionary=cities.get(city,{})
        var printed:=facts.get_child_count()-1 if prior else int(facts.get_meta("visits"))
        print("ATLAS ",city," stamped=",here.size()," indexed=",printed)
        actual+=here.size()
        plotted+=printed
        if not prior and not no_collision():return false
        if not prior and not await inspect_city(before,here,city):return false
        if city=="Moscow":
            if not await capture_folio("01-moscow.png",platform_control("world-atlas-city-title")):return false
    print("VISIT TOTAL ",actual," indexed ",plotted)
    if prior:return check(actual==57 and plotted<actual,"Missing regression control")
    if not check(actual==57 and actual==plotted,"Visit counts differ"):return false
    if not await capture_folio("02-oldest.png",platform_control("atlas-inspect-ground")):return false
    var pay:="--bill" in flags
    var key:="atlas-inspect-payment" if pay else "atlas-inspect-report"
    var field:="transaction_id" if pay else "history_id"
    var target:String=platform_control(key).get_meta(field)
    if not await click(key,true):return false
    for i in 12:await process_frame
    var shown:=platform_control("cashbook-receipt" if pay else "archive-open-document")
    if not check(shown and shown.get_meta(field)==target,"Opening source failed"):return false
    if not await capture_folio("03-source.png",shown):return false
    if not await click("campaign-save-command",true):return false
    var after:=read_slot()
    if not check(after.PassportStamps==before.PassportStamps and after.Transactions==before.Transactions and
        after.CurrentDate==before.CurrentDate and after.History==before.History,"Inspecting visits changed the campaign"):return false
    return await reload_career()
