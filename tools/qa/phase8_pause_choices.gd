extends "phase8_meeting_response.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var guest:String=before.StandDebates[0].Other.Value
    var args:=OS.get_cmdline_user_args()
    var choice:="Sport" if "--sport" in args else ("Drive" if "--food" in args else ("Decline" if "--refuse" in args else ""))
    var paid:bool=choice in ["Sport","Drive"]
    if not await open_letters(guest):return false
    if not await capture_folio("01-terms.png",node("programme-title")):return false
    if choice!="" and not await click("programme-"+choice,true):return false
    if not await click("campaign-advance-week",true) or not await open_letters(guest):return false
    var decision:=platform_control("pause-return")
    if not check((decision!=null)==paid,"Wrong eligibility after a week"):return false
    var note:=platform_control("pause-terms") as Label
    if choice=="" and not check(note!=null and choose("ended without","закрыт без") in note.text and
        platform_control("pause-plan")==null,"Expired letter still requests a response"):return false
    if choice=="Decline" and not check(note!=null and choose("Reply on record","Ответ записан") in note.text and
        platform_control("pause-plan")!=null,"Missing route after separate letters"):return false
    if paid and not await click("pause-return",true):return false
    if not await capture_folio("02-week.png",node("pause-terms")):return false
    var first_week:=await read_pointer_save()
    if not check(first_week.get("CurrentDate")=="2026-07-08" and first_week.StandDebates[0].has("ReturnDesk")==paid,
        "Expected an explicit save after seven days"):return false
    if not await reload_career() or not await click("campaign-advance-week",true) or not await open_letters(guest):return false
    if not await click("relationship-meeting",true):return false
    var filed:=await read_pointer_save()
    var expected:int={"Drive":4,"Sport":3,"Decline":0,"":-1}[choice]
    if not check(rating(filed,guest,owner)==expected and filed.StandDebates[0].has("ReturnDesk")==paid,
        "Incorrect assessment or signature"):return false
    if not await reload_career():return false
    for week in 2:
        if not await click("campaign-advance-week",true):return false
    if not await open_letters(guest):return false
    var after:=await read_pointer_save()
    var trip:String=before.MatchdayPlans.filter(func(p):return p.OrganizationId==owner)[0].FixtureId
    var travelled:Array=after.MatchdayPlans.filter(func(p):return p.OrganizationId==owner and p.FixtureId==trip)[0].Outcome.AttendeeIds
    var cash:float=before.Organizations.filter(func(o):return o.Id==owner)[0].Cash
    var end:float=after.Organizations.filter(func(o):return o.Id==owner)[0].Cash
    var cost:float=0
    if paid:
        var event:Dictionary=after.CommunityEvents.filter(func(e):return e.OrganizationId==owner)[0]
        if not check(event.Outcome.Impact>0 and event.Outcome.Participants.size()==4,
            "Missing joint programme"):return false
        cost=event.Cost
    if not check(end==cash-50-cost and travelled.size()==(2 if paid else 1) and
        after.StandDebates==filed.StandDebates,"Wrong expenses, turnout or rewritten answer"):return false
    print("PAUSE-CHOICE ",choice," attendance=",travelled.size()," cash=",end," reliability=",expected)
    return await capture_folio("03-return.png",node("pause-terms"))
