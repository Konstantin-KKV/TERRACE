extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var refuse:=flags.has("--decline")
    var fund:=flags.has("--fund")
    var owner:String=before.SelectedOrganizationId
    var letter:Dictionary=before.TriggeredEvents.filter(func(x):return x.DefinitionId=="museum-collaboration")[0]
    var partner:String=letter.CounterpartOrganizationId
    if flags.has("--large-ui"):
        root.content_scale_factor=1.25
        for i in 4:await process_frame
    if not await click("nav-group",true) or not await click("assembly-open-pending-agenda",true):return false
    var list:=platform_control("assembly-agenda-list") as ItemList
    list.grab_focus()
    await step(KEY_HOME)
    for i in list.item_count:
        if list.get_item_metadata(list.get_selected_items()[0])==letter.Id:break
        await step(KEY_DOWN)
    for i in 6:await process_frame
    var index:=list.get_selected_items()[0]
    var brief:=platform_control("council-request-details") as Label
    if not check(list.get_item_metadata(index)==letter.Id,"Missing museum letter"):return false
    print("EVENING ",list.get_item_text(index),"  ",brief.text.left(300))
    if not await capture("01-letter.png"):return false
    if not check(choose("shared story evening","совместный вечер историй") in list.get_item_text(index)
        and "Runa Strand" in brief.text and "Northport" in brief.text and "35" in brief.text
        and not "Requested by" in brief.text,"No local invitation, contact or terms"):return false
    var pay:=find_button("evening-fund-collaboration",true)
    var grant:=find_button("evening-fund-collaboration-from-fund",true)
    var decline:=find_button("evening-decline-collaboration",true)
    if not check(pay and not pay.disabled and grant and grant.disabled!=fund and decline and not decline.disabled,
        "Wrong source availability"):return false
    var clip:=platform_control("campaign-scroll").get_global_rect()
    for part in [brief,pay,grant,decline]:
        if not check(clip.encloses(part.get_global_rect()),"Off screen "+part.name+" "+str(part.get_global_rect())+" in "+str(clip)):return false
    if refuse and not check(choose("short 5","не хватает 5") in grant.text,"Missing fund shortfall"):return false
    if fund and not check(choose("leaves 10","останется 10") in grant.text,"Wrong fund balance"):return false
    if not check(choose("leaves 810","останется 810") in pay.text,"Wrong cash after payment"):return false
    var initial:=await read_pointer_save()
    if not check(initial.Transactions==before.Transactions and initial.CommunityEvents==before.CommunityEvents and
        initial.History==before.History,"Letter spent, booked or changed history"):return false
    var choice:="decline-collaboration" if refuse else ("fund-collaboration-from-fund" if fund else "fund-collaboration")
    if not await click("evening-"+choice,true):return false
    var status:=platform_control("campaign-status") as Label
    if not check(status and (choose("declined","отклонено") in status.text if refuse else "35" in status.text),
        "No local answer"):return false
    var order:=await read_pointer_save()
    var resolved:Dictionary=order.TriggeredEvents.filter(func(d):return d.Id==letter.Id)[0]
    var before_cash:float=before.Organizations.filter(func(o):return o.Id==owner)[0].Cash
    var cash:float=order.Organizations.filter(func(o):return o.Id==owner)[0].Cash
    if not check(resolved.SelectedChoiceId==choice and resolved.ResolvedOn==order.CurrentDate and
        cash==before_cash-(0 if refuse or fund else 35) and
        order.Organizations.filter(func(o):return o.Id==partner)==before.Organizations.filter(func(o):return o.Id==partner)
        and order.Transactions.size()==before.Transactions.size()+(0 if refuse else 1) and
        order.CommunityEvents.size()==before.CommunityEvents.size()+(0 if refuse else 1),"Incorrect agreement, balance or peer"):return false
    if not await reload_career() or not check(order==await read_pointer_save(),"Decision changed on load"):return false
    if refuse:
        if not check(order.RestrictedFunds==before.RestrictedFunds,"Decline took the collection"):return false
    else:
        var meeting:Dictionary=order.CommunityEvents.back()
        if not check(meeting.EventDate=="2026-08-01" and meeting.Cost==35 and meeting.RequiredParticipants==2
            and meeting.TransactionId==order.Transactions.back().Id and order.Transactions.back().Amount==-35 and
            (meeting.FundId!=null)==fund and meeting.Outcome==null,"Wrong terms or premature delivery"):return false
        if fund and not check(meeting.FundId==before.RestrictedFunds.back().Id and
            order.RestrictedFunds.back().Movements.back().Amount==35,"Restricted payment detached"):return false
    for i in 2:
        if not await click("campaign-advance-day",true):return false
    var end:=await read_pointer_save()
    var shared:Array=end.History.filter(func(h):return h.Type=="MuseumCollaborationHeld")
    if not check(shared.size()==(0 if refuse else 1) and end.Collectibles.size()==before.Collectibles.size()+(0 if refuse else 1),
        "Missing or fabricated shared programme"):return false
    if not refuse:
        var held:Dictionary=end.CommunityEvents.filter(func(e):return e.Id==order.CommunityEvents.back().Id)[0]
        if not check(held.Outcome.Participants.size()>=2 and held.Outcome.CollectibleId==end.Collectibles.back().Id and
            end.Collectibles.back().SourceEventId==held.Id and shared[0].RestrictedTo.has(owner) and shared[0].RestrictedTo.has(partner),
            "Wrong production or audience"):return false
    if not await reload_career() or not check(end==await read_pointer_save(),"Delivery changed on load"):return false
    if not await click("nav-museum",true) or not await click("museum-tab-exhibitions",true):return false
    var notice:=platform_control("museum-exhibition-contact") as Label
    if not check(notice and "Northport" in notice.text and
        (choose("invitation declined","от приглашения отказались") in notice.text if refuse else choose("evening held","вечер состоялся") in notice.text),
        "Museum lost the final answer"):return false
    if not check("Runa Strand" in notice.text and choose("16 July","16 июля") in notice.text and
        (choose("30 July","30 июля") in notice.text if refuse else choose("1 August","1 августа") in notice.text) and
        (platform_control("museum-letter-programme")!=null)!=refuse,"Wrong letter, event date or artifact"):return false
    if not await capture_folio("02-museum.png",notice):return false
    if not refuse:
        if not await click("museum-letter-programme",true):return false
        var accession:=platform_control("museum-souvenir-accession")
        if not check(accession and accession.get_meta("history_id","")==end.Collectibles.back().HistoryId.replace("-",""),
            "Incorrect programme opened"):return false
    if not check(end==await read_pointer_save(),"Reading the answer changed the save"):return false
    print("GODOT EVENING PASS ",choose("EN","RU")," ",choice," cash=",cash," shared=",shared.size())
    return true
