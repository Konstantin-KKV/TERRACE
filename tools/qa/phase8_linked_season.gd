extends "phase8_circuit_route.gd"

# Extend the ordinary two-country start. Exercise actual fare and weekly
# buttons, including a change of observer while the private ticket is live.
func campaign_data()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    var bytes:=FileAccess.get_file_as_bytes(save_path)
    if bytes.size()>2 and bytes[0]==31 and bytes[1]==139:
        bytes=bytes.decompress_dynamic(134217728,FileAccess.COMPRESSION_GZIP)
    return JSON.parse_string(bytes.get_string_from_utf8())

func restore_campaign()->bool:
    if not await click("campaign-load-command",true):return false
    for frame in 1800:
        if named_control("campaign-loading")==null:
            for i in 6:await process_frame
            return true
        await process_frame
    return check(false,"Still loading the linked seasons")

func weeks(count:int)->bool:
    for week in count:
        if not await click("campaign-advance-week",true):return false
        for frame in 5:await process_frame
    return true

func switch_country(de:bool,previous:Dictionary)->bool:
    if not await super.switch_country(de,previous):return false
    var person:="Milan Auerbach" if de else "Teodor Jović"
    if not await click("campaign-career-mode",true):return false
    var picker:=named_control("career-candidate") as OptionButton
    if not check(picker!=null and picker.get_item_text(picker.selected).begins_with(person),
        "Career opened in the wrong city after a change of country"):return false
    if not await click(choose("Begin as ","Начать за: ")+person):return false
    var first:=await campaign_data()
    var who:String=first.PersonalCareer.CharacterId.Value
    if not check(first.CurrentDate=="2026-07-10" and first.CircuitOrigin==previous.CircuitOrigin,
        "Founding register changed"):return false
    var method:=""
    for what in ["HomeTicket","AwayRail","AwayBus","AwayExpress"]:
        var option:=find_button("trip-"+what,true)
        if option!=null and not option.disabled:
            method=what
            break
    if not check(not method.is_empty(),"No affordable fare on the first date"):return false
    if not await click("trip-"+method,true):return false
    var booked:=await campaign_data()
    if not check(booked.PersonalCareer.Trips.size()==1 and booked.PersonalCareer.Trips[0].Cost>0 and
        first.Organizations==booked.Organizations,"The private ticket affected a treasury"):return false
    var order:Dictionary=booked.PersonalCareer.Trips[0]
    var match_id:String=order.FixtureId.Value
    if not await capture("10-ticket.png"):return false
    # Both local groups can run training on the free Saturday before kick-off.
    # Niš has no second printer to host an individual on Wednesday.
    if not await click("campaign-advance-day",true):return false
    if not await click("read-city-life",true):return false
    var before_visit:=await campaign_data()
    if not await capture("10b-calendar.png") or not await click("city-attend",true):return false
    var attended:=await campaign_data()
    if not check(attended.PersonalCareer.CityVisits.size()==1 and attended.PersonalCareer.Trips==before_visit.PersonalCareer.Trips,
        "No local visit alongside the independently paid ticket"):return false
    if not await capture("11-city.png"):return false
    if not await click("campaign-career-mode",true):return false
    var other:="Rani voz" if de else "Der Papierkahn"
    if not await change_stand(other):return false
    var foreign:=await campaign_data()
    if not check(foreign.SelectedOrganizationId!=previous.SelectedOrganizationId and
        foreign.PersonalCareer.Trips==before_visit.PersonalCareer.Trips,"Observer change lost the private booking"):return false
    if not await weeks(7):return false
    var played:=await campaign_data()
    var scans:Array=played.PassportStamps.filter(func(t):return t.FixtureId==match_id and t.CharacterId==who)
    print("GATE ",played.CurrentDate," entries=",scans.size()," outcome=",played.PersonalCareer.Trips[0].get("Result")," personal=",scans.size()==1 and scans[0].get("PersonalTripId")!=null)
    if not check(scans.size()==1 and scans[0].get("PersonalTripId")==null and
        scans[0].get("OrganizationId")==previous.SelectedOrganizationId and scans[0].get("PlanId")!=null and
        played.PersonalCareer.Trips[0].get("Result")==1 and played.PersonalCareer.Trips[0].get("OutcomeId")!=null,"Missing or duplicate entry while observing another country"):return false
    var game:Dictionary=played.Fixtures.filter(func(f):return f.Id==match_id)[0]
    if not await restore_campaign() or not check(played==await campaign_data(),"Midseason reload changed the entry"):return false
    if not await weeks(46):return false
    var future:=await campaign_data()
    var changes:Array=future.History.filter(func(h):return h.Type=="LeagueDivisionChanges")
    print("CROSS ",future.CurrentDate," changes=",changes.size()," scans=",future.PassportStamps.has(scans[0]),
        " fixture=",future.Fixtures.has(game)," orders=",future.PersonalCareer.Trips==played.PersonalCareer.Trips,
        " results=",future.Fixtures.filter(func(f):return f.get("Result")!=null).size(),
        " payments=",future.Transactions.filter(func(t):return t.Id==order.TransactionId).size())
    if not check(future.CurrentDate=="2027-07-17" and changes.size()==2 and
        future.PersonalCareer.CharacterId.Value==who and future.SelectedOrganizationId==foreign.SelectedOrganizationId and
        future.CircuitOrigin==previous.CircuitOrigin and future.LinkedCircuit==previous.LinkedCircuit and
        future.PersonalCareer.CityVisits==attended.PersonalCareer.CityVisits and future.PassportStamps.has(scans[0]) and
        future.Fixtures.has(game) and future.PersonalCareer.Trips==played.PersonalCareer.Trips and
        future.Fixtures.filter(func(f):return f.get("Result")!=null).size()>800 and
        future.Transactions.filter(func(t):return t.Id==order.TransactionId).size()==1,
        "First year lost a country, a historical source or a private payment on "+str(future.CurrentDate)):return false
    if not await restore_campaign() or not check(future==await campaign_data(),"Next-year continuation diverged"):return false
    if not await click("nav-world",true) or not await capture("12-abroad.png"):return false
    if not await change_stand("Der Papierkahn" if de else "Rani voz"):return false
    if not await click("campaign-career-mode",true) or not await click("read-career-path",true):return false
    if not await click("career-path-Matches",true):return false
    var rows:=named_control("career-path-events") as ItemList
    var proof:String=played.PersonalCareer.Trips[0].OutcomeId.Value
    var found:=false
    for i in rows.item_count:
        if rows.get_item_metadata(i)==proof:
            rows.select(i)
            rows.item_selected.emit(i)
            found=true
            break
    if not check(found,"The original match is missing from the personal journal"):return false
    if not await capture_folio("13-visit.png",rows):return false
    print("GODOT LINKED SEASON PASS ",choose("EN","RU")," ",person," ",method," cost=",order.Cost,
        " results=",future.Fixtures.filter(func(f):return f.get("Result")!=null).size()," years=1 moves=2 reloads=2")
    return true
