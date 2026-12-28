extends "phase8_platform_route.gd"

func depot_page()->bool:
    return await click("nav-world",true) and await click("world-open-economy",true)

func capacity(before:Dictionary)->bool:
    var ready:=OS.get_cmdline_user_args().has("--ready")
    var expected:=3 if ready else 2
    var effort:Dictionary=before.CommunityEvents[0].Outcome
    if not check(effort.Participants.size()==3 and effort.Impact==(14 if ready else 0),"Wrong collection"):return false
    if not await depot_page():return false
    var count:=platform_control("depot-support") as Label
    if not check(count!=null and count.get_meta("support")==expected and str(expected)+"/3" in count.text,
        "An incomplete collection earned an endorsement or a delivery was lost"):return false
    if not check((platform_control("depot-food-receipt")!=null)==ready and
        (platform_control("depot-food-deadline")!=null)!=ready,"Missing evidence or deadline"):return false
    if not await capture_folio("01-support.png",count):return false
    if ready:
        if not await click("depot-food-receipt",true):return false
        var item:=platform_control("archive-open-document")
        if not check(item!=null and item.get_meta("history_id","")==effort.HistoryId.replace("-",""),"Wrong food drive"):return false
        if not await capture_folio("02-receipt.png",item) or not await depot_page():return false
    if not await click("depot-petition",true):return false
    var signed:=await read_pointer_save()
    if not check(signed.EconomicCrises[0].Response!=null and signed.EconomicCrises[0].Hearing==null and
        signed.Transactions==before.Transactions,"Signing charged money or preempted the hearing"):return false
    if not await reload_career() or not await click("campaign-advance-week",true):return false
    var closed:=await read_pointer_save()
    var case_file:Dictionary=closed.EconomicCrises[0]
    var minutes:Dictionary=case_file.Hearing
    if not check(closed.CurrentDate==case_file.HearingOn and minutes.Endorsements==expected and
        minutes.Accepted==ready and case_file.RecoversOn==("2026-07-29" if ready else "2026-08-12"),
        "Incorrect recovery schedule "+str(case_file)):return false
    print("HEARING ",minutes.Endorsements," recovery=",case_file.RecoversOn)
    if not await reload_career() or not check(closed==await read_pointer_save(),"Decision changed on reload"):return false
    if not await depot_page():return false
    var link:=platform_control("depot-hearing-record")
    if not check(link!=null and platform_control("depot-support")==null and platform_control("depot-petition")==null,
        "Missing minutes or petition still active"):return false
    if not await capture_folio("03-ruling.png",link) or not await click("depot-hearing-record",true):return false
    var source:=platform_control("archive-open-document")
    if not check(source!=null and source.get_meta("history_id","")==minutes.RecordId.Value.replace("-",""),"Wrong hearing record"):return false
    var detail:=platform_control("archive-selected-detail") as Label
    if not check(detail!=null and str(expected)+"/3" in detail.text and choose("Support at the hearing","Поддержка на слушаниях") in detail.text,
        "Untranslated ruling or wrong endorsement count"):return false
    return await capture_folio("04-minutes.png",source)
