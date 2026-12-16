extends "phase8_lease_route.gd"

func host_for(group:String)->Button:
    for button in current_scene.find_children("*","Button",true,false):
        if button.is_visible_in_tree() and str(button.get_meta("program_kind",""))=="HostExchange" and str(button.get_meta("partner_id",""))==group:
            return button
    return null

func supporter_before(_booked:Dictionary)->bool:
    return true

func supporter_after(_loaded:Dictionary)->bool:
    return true

func after_ruling(prior:Dictionary)->bool:
    var printers:=OS.get_cmdline_user_args().has("--printers")
    var first:="printers" if printers else "dockers"
    var other:="dockers" if printers else "printers"
    if not await desk() or not await capture_folio("07-claims.png",node("port-claims")):return false
    if not await click("sponsor-"+first,true):return false
    if not check(node("sponsor-"+first)==null and node("charter-"+first)!=null,"Repeat filing possible"):return false
    if not await click("sponsor-"+other,true):return false
    var both:=await read_pointer_save()
    var filings:Array=both.PortRegistrations
    var charges:Array=both.Transactions.filter(func(t):return t.Category=="New club registration")
    if not check(both.FormatVersion==112 and filings.size()==2 and charges.size()==2 and
        charges[0].Amount+charges[1].Amount==-100 and filings[0].Group!=filings[1].Group and filings[0].Club!=filings[1].Club and
        both.Fixtures==prior.Fixtures and prior.NorthportLease==both.NorthportLease and both.Organizations.size()==prior.Organizations.size()+2,
        "Expected two independent registrations without past matches"):return false
    if not await reload_career() or not await desk():return false
    if not await capture_folio("08-filings.png",node("port-claims")):return false
    if not await click("charter-"+first,true):return false
    if not check(str(node("archive-open-document").get_meta("history_id","")).replace("-","")==str(filings[0].Record.Value).replace("-",""),"Missing public registration"):return false
    if not await capture_folio("09-register.png",node("archive-open-document")):return false
    if not await desk():return false
    var host:=host_for(filings[0].Group.Value)
    if not check(offer("HostExchange")==null and host!=null and not host.disabled and host_for(filings[1].Group.Value)!=null,"Wrong host options"):return false
    if not await capture_folio("10-offers.png",node("port-offers")) or not await click_button(host):return false
    var booked:=await read_pointer_save()
    if not check(booked.InternationalPrograms.size()==2 and booked.InternationalPrograms[1].PartnerId==filings[0].Group.Value and
        booked.InternationalPrograms[0]==prior.InternationalPrograms[0] and booked.InternationalPrograms[1].Cost==40,
        "Wrong exchange or changed predecessor receipt"):return false
    if not printers:
        if not await click("exchange-lead-matchday",true) or not await click("matchday-book-on-ticket-home-banner",true):return false
    if not await supporter_before(booked):return false
    for i in 2:
        if not await click("campaign-advance-week",true):return false
    var played:=await read_pointer_save()
    if not await reload_career() or not await desk():return false
    var restored:=await read_pointer_save()
    var new_game:Array=restored.Fixtures.filter(func(f):return f.Id==booked.InternationalPrograms[1].FixtureId)
    if not check(new_game.size()==1 and new_game[0].AwayClubId==filings[0].Club.Value and new_game[0].Result!=null and
        restored.InternationalPrograms==played.InternationalPrograms and restored.PortRegistrations==filings and
        restored.InternationalPrograms[1].Outcome!=null and
        restored.InternationalPrograms[1].Outcome.Participants.size()==(0 if printers else 2) and restored.NorthportLease==prior.NorthportLease and offer("HostExchange")==null,
        "Fixture did not settle on the new club after reload"):return false
    if not await capture_folio("11-result.png",node("exchange-national")):return false
    print("GODOT PORT CLUBS PASS ",root.size," ",choose("EN","RU")," first=",first," clubs=2 cost=100 host=40 result=1 reload=2 visitors=",restored.InternationalPrograms[1].Outcome.Participants.size())
    return await supporter_after(restored)
