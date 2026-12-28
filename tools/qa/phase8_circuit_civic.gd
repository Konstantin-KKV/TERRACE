extends "phase8_linked_season.gd"

func switch_country(de:bool,previous:Dictionary)->bool:
    var country:String=previous.Cities.filter(func(p):return p.Id==previous.CircuitOrigin.City)[0].CountryId
    var names:Array=previous.Countries.map(func(c):return c.Name)
    if not check(previous.CivicLife.size()==previous.Countries.size() and "Germany" in names and "Serbia" in names,
        "An installed country has no opening government"):return false
    if not await weeks(12):return false
    for i in 6:
        if not await click("campaign-advance-day",true):return false
    var reviewed:=await campaign_data()
    if not check(reviewed.CurrentDate=="2026-10-01" and reviewed.CivicLife.size()==previous.CivicLife.size()*2,
        "The autumn review was not issued in both countries"):return false
    var ours:Array=reviewed.CivicLife.filter(func(c):return c.Country.Value==country)
    if not check(ours.size()==2 and ours[1].Previous==ours[0].Record and ours[1].Charter.Pace==1,
        "Wrong charter or review series"):return false
    if not await click("nav-world",true) or not await click("world-open-chronicle",true):return false
    var page:=named_control("civic-publication")
    if not check(page.get_meta("source","")==ours[1].Record.Value,"Opened another country's review"):return false
    if not await capture_folio("07-local.png",page):return false
    var abroad:String="Serbia" if de else "Germany"
    var remote:String=previous.Countries.filter(func(p):return p.Name==abroad)[0].Id
    var papers:Array=reviewed.CivicLife.filter(func(c):return c.Country.Value==remote)
    var ix:int=previous.CivicLife.map(func(p):return p.Country.Value).find(remote)
    var link:="civic-country-"+str(ix)
    var expected:=choose(abroad,"Сербия" if de else "Германия")
    if not check(ix>=0 and expected in named_control(link).text,"Mislabelled foreign country"):return false
    if not await click(link,true):return false
    if not check(named_control("civic-publication").get_meta("source","")==papers[1].Record.Value,
        "No second bulletin"):return false
    if not await capture_folio("08-other.png",named_control("civic-publication")):return false
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var kind:=named_control("community-programme-kind") as OptionButton
    var scale:=named_control("community-programme-scale") as OptionButton
    var days:=named_control("community-programme-days") as SpinBox
    kind.select(0)
    kind.item_selected.emit(0)
    scale.select(1)
    scale.item_selected.emit(1)
    var issue:=named_control("community-reading-bulletin")
    var reserve:=named_control("community-reserve") as Button
    var forecast:=named_control("community-forecast") as Label
    var lead:=7 if ours[1].Change==4 else (6 if ours[1].Consultation<43 else 4)
    days.value=4
    for i in 5:await process_frame
    if not check(issue.is_visible_in_tree() and (choose("open reading ","открытый вечер за ")+str(lead)) in forecast.text and
        (lead==4 or reserve.disabled),"Foreign notice used in the workshop: "+forecast.text):return false
    if not await capture_folio("09-notice.png",issue):return false
    if not await click("community-reading-bulletin",true):return false
    if not check(named_control("civic-publication").get_meta("source","")==ours[1].Record.Value,
        "Wrong source after studying the foreign cabinet"):return false
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var risk:="--risk" in OS.get_cmdline_user_args()
    var public_event:=de or risk
    if not de:
        days.value=lead
        for i in 4:await process_frame
        var offer:=find_button("community-smaller-reading",true)
        if not check(not reserve.disabled and offer!=null and offer.visible and "35" in offer.text and
            "3 / 4" in forecast.text and choose("no stories","не прибавится") in named_control("community-date-note").text,
            "Missing payment risk or local alternative: "+forecast.text):return false
        if not await capture_folio("09b-risk.png",offer):return false
        if not risk:
            if not await click("community-smaller-reading",true):return false
            if not check(days.value==lead and scale.selected==0 and "3 / 2" in forecast.text and
                not offer.visible and reviewed==await campaign_data(),"Local quote changed the date or charged the group"):return false
            if not await capture_folio("09c-choice.png",reserve):return false
    if not check(not reserve.disabled and issue.is_visible_in_tree()==public_event,"No bookable evening: "+forecast.text):return false
    if not await click("community-reserve",true):return false
    var paid:=await campaign_data()
    if not check(paid.Transactions.size()==reviewed.Transactions.size()+1 and paid.CommunityEvents.size()==reviewed.CommunityEvents.size()+1,
        "The local charge is missing or repeated"):return false
    var event:Dictionary=paid.CommunityEvents.back()
    if not check(event.Kind==0 and event.Scale==int(public_event) and event.Cost==(52.5 if public_event else 35.0) and event.OrganizationId==previous.SelectedOrganizationId and
        paid.Transactions.back().Amount==-event.Cost and paid.CivicLife==reviewed.CivicLife,
        "The booking rewrote the current cabinet"):return false
    if not await restore_campaign() or not check(paid==await campaign_data(),"Lost the local election register"):return false
    if not await weeks(2):return false
    var final:=await campaign_data()
    var full:Dictionary=final.CommunityEvents.filter(func(e):return e.Id==event.Id)[0]
    if not check(full.Outcome!=null and full.Outcome.Result==int(not risk) and
        (full.Outcome.Impact==0 if risk else full.Outcome.Impact>0) and final.CivicLife==reviewed.CivicLife,
        "Reading not completed"):return false
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    if not await capture("10-delivered.png"):return false
    print("GODOT LOCAL CABINET PASS ",choose("EN","RU")," countries=",previous.Countries.size()," lead=",lead,
        " paid=",event.Cost," staff=",full.Outcome.Participants.size()," date=",event.EventDate," stories=",full.Outcome.Impact)
    return true
