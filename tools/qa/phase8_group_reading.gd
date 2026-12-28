extends "phase8_event_team.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var which:=int(Array(OS.get_cmdline_user_args()).filter(func(a):return a.begins_with("--topic="))[0].get_slice("=",1))
    var absent:=which==5
    var night:Dictionary=before.CommunityEvents.filter(func(m):return m.OrganizationId==owner and m.Outcome==null and m.Team!=null)[0]
    if not await team_desk():return false
    var archive:=platform_control("community-event-archive") as ItemList
    if which==4 and not check(archive!=null and choose("Cups · 2","Турниры · 2") in archive.get_item_text(0),"Missing sport record"):return false
    if not absent:
        var choice:=platform_control("reading-choice") as OptionButton
        var title:String=[choose("Food drives","Сборы помощи"),choose("Oral history","Память трибуны"),
            choose("Artwork and photos","Оформление и фото"),choose("Keeping commitments","Обязательства группы"),
            choose("Supporters’ cups","Турниры болельщиков")][which]
        if not check(choice!=null and choice.size.x>200,"Reading list missing or too narrow"):return false
        var found:=-1
        for i in choice.item_count:
            if title in choice.get_item_text(i):found=i
        if not check(found>=0,"No qualifying witness for "+title):return false
        choice.select(found)
        choice.item_selected.emit(found)
        if not await capture_folio("01-table.png",choice) or not await click("reading-vote",true):return false
        var paid:=await read_pointer_save()
        var vote:Dictionary=paid.CommunityEvents.filter(func(m):return m.Id==night.Id)[0].Team.Recording
        if not check(paid.FormatVersion==284 and not vote.Both and vote.Reading.Subject==which and
            paid.Transactions.size()==before.Transactions.size()+1 and paid.Transactions.back().Amount==-11,"Wrong source or debit"):return false
        if not await reload_career():return false
    if not await click("campaign-advance-week",true):return false
    var state:=await read_pointer_save()
    var done:Dictionary=state.CommunityEvents.filter(func(m):return m.Id==night.Id)[0]
    var reading:Dictionary=done.Team.Recording.Reading
    if not check(done.Outcome.Result==1 and (reading.Witness.Value in done.Outcome.Participants)!=absent,"Wrong witness attendance"):return false
    if not await reload_career() or not await team_desk():return false
    var report:=platform_control("recording-outcome") as Label
    var expected:=choose("Reading did not take place","Чтение не состоялось") if absent else choose("Reading archived +1","Чтение в архиве +1")
    if not check(report!=null and expected in report.text and choose("Recorded 1/1","Записано 1/1") in report.text,"Wrong reading or interview count"):return false
    if not await capture_folio("02-outcome.png",report):return false
    var first:=which%2==0
    var original:Dictionary=reading.Earlier if first else reading.Later
    if not await click("reading-first" if first else "reading-last",true):return false
    var page:=platform_control("archive-open-document")
    if not check(page!=null and str(page.get_meta("history_id",""))==str(original.Value).replace("-",""),"Wrong prior event"):return false
    print("READING subject=",which," present=",not absent," result=",done.Outcome.Impact)
    return await capture_folio("03-record.png",page)
