extends "phase8_platform_route.gd"

func gate_desk()->bool:
    if platform_control("port-accounts")!=null:return true
    if not await click("nav-world",true):return false
    return await click("world-open-exchange",true)

func port_offer(group:String)->Button:
    for button in current_scene.find_children("*","Button",true,false):
        if button.is_visible_in_tree() and str(button.get_meta("program_kind",""))=="HostExchange" and str(button.get_meta("partner_id",""))==group:
            return button
    return null

func has_proposals(group:String)->bool:
    for button in current_scene.find_children("*","Button",true,false):
        if button.is_visible_in_tree() and str(button.get_meta("partner_id",""))==group and button.has_meta("program_kind"):return true
    return false

func capacity(before:Dictionary)->bool:
    var support:=OS.get_cmdline_user_args().has("--fund")
    var both:bool=not before.InternationalPrograms[1].Outcome.Participants.is_empty()
    var charge:=20 if both else 40
    var a:String=before.PortRegistrations[0].Group.Value
    var b:String=before.PortRegistrations[1].Group.Value
    if not await gate_desk():return false
    if not check(platform_control("port-file")!=null and
        str(charge) in (platform_control("port-terms") as Label).text,"Licence accounts missing"):return false
    if not await capture("01-terms.png"):return false
    if not await click("port-short",true):return false
    var target:=platform_control("archive-open-document")
    if not check(target!=null and str(target.get_meta("history_id","")).replace("-","")==str(before.InternationalPrograms[1].Outcome.HistoryId).replace("-",""),"Wrong prior receipt"):return false
    if not await gate_desk() or not await click("port-file",true):return false
    if not check(not has_proposals(a) and not has_proposals(b) and not platform_control("port-offers"),"Agreement open during hearing"):return false
    if not await capture_folio("02-hearing.png",platform_control("port-support")):return false
    if support and not await click("port-support",true):return false
    var pending:=await read_pointer_save()
    if not check(pending.FormatVersion==292 and pending.NorthportLease.Review.Ruling==null and
        pending.Transactions.size()==before.Transactions.size()+int(support) and
        (not support or pending.Transactions[-1].Amount==-charge),"Wrong grant or instant verdict"):return false
    if not await reload_career() or not await gate_desk():return false
    if not check((platform_control("port-support")==null)==support and platform_control("port-file")==null,"Hearing replayed on load"):return false
    if not await click("campaign-advance-week",true):return false
    var settled:=await read_pointer_save()
    var result:Dictionary=settled.NorthportLease.Review.Ruling
    var expected:="PortLicenceRestructured" if support else ("PortClubsAmalgamated" if both else "PortClubInsolvent")
    if not check(settled.History.filter(func(h):return h.Type==expected).size()==1 and
        settled.PortRegistrations==before.PortRegistrations and settled.InternationalPrograms==before.InternationalPrograms,
        "Wrong ruling or overwritten history"):return false
    if not await reload_career() or not await gate_desk():return false
    var item:=platform_control("port-verdict")
    if not check(item!=null and item.get_meta("state","")==expected and has_proposals(a)==support and
        (not support or (port_offer(a)!=null and not port_offer(a).disabled)) and port_offer(b)!=null and not port_offer(b).disabled,"Incorrect continuation after reload"):return false
    if not await capture("03-decision.png") or not await click("port-register",true):return false
    target=platform_control("archive-open-document")
    if not check(target!=null and str(target.get_meta("history_id","")).replace("-","")==str(result.Id.Value).replace("-",""),"Wrong ruling link"):return false
    if not await capture_folio("04-archive.png",target) or not await gate_desk():return false
    var chosen:=a if support else b
    if not await click_button(port_offer(chosen)):return false
    var next:=await read_pointer_save()
    if not check(next.InternationalPrograms.size()==settled.InternationalPrograms.size()+1 and
        next.InternationalPrograms[-1].PartnerId==chosen and next.NorthportLease==settled.NorthportLease,"No lawful follow-up"):return false
    print("GODOT PORT REVIEW PASS ",choose("EN","RU")," ",expected," next=",chosen)
    return true
