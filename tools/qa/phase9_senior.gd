extends "phase8_platform_route.gd"

const PUPIL:="31000000-0000-0000-2027-000000000001"
const SPONSOR:="30000000-0000-0000-0000-000000000007"

func locate(taken:bool,prefix:String)->bool:
    if not await click("read-membership",true):return false
    for frame in 7:await process_frame
    var ledger:=platform_control("career-chair-service") as Label
    var holder:=platform_control("career-current-leader")
    var link:=find_button("career-chair-contact",true)
    if not check(ledger and holder and link and "Margarita Nazarova" in ledger.text and "Dmitri Fedorov" in ledger.text and
        "24.07.2028" in ledger.text and ("07.08.2028" in ledger.text)==taken,"Missing service record"):return false
    var who:=holder.get_child(1) as Label
    if not check(who.text==("Margarita Nazarova" if taken else "Dmitri Fedorov") and
        choose("Match duties","дежурили") in ledger.text,"Wrong current leader or untranslated service"):return false
    if not await capture_folio(prefix+"-duties.png",holder):return false
    var view:=platform_control("campaign-scroll").get_global_rect()
    if not check(view.grow(2).encloses(ledger.get_global_rect()) and view.grow(2).encloses(link.get_global_rect()),"Off page"):return false
    if not await click("career-chair-contact",true):return false
    for frame in 10:await process_frame
    var focus:=root.gui_get_focus_owner()
    if not check(focus and focus==platform_control("career-contact-"+PUPIL) and view.grow(3).encloses(focus.get_global_rect()),
        "No visible trainee after opening the member register"):return false
    if not await capture(prefix+"-person.png"):return false
    return await click("journal-back",true)

func contribution(before:Dictionary)->bool:
    var taken:bool=before.CurrentDate=="2028-08-07"
    if not await locate(taken,"01"):return false
    if not check(before==await read_pointer_save(),"Looking up a member took an action"):return false
    if not taken:
        if not await click("campaign-advance-day",true):return false
        for frame in 6:await process_frame
    var after:=await read_pointer_save()
    var group:Dictionary=after.Organizations.filter(func(t):return t.Id==before.SelectedOrganizationId)[0]
    var handovers:Array=after.History.filter(func(h):return h.Type=="NpcLeaderSteppedBack" and group.Id in h.RelatedEntityIds)
    var duties:Array=after.History.filter(func(h):return h.Type=="NpcSupporterMatchdayDuty" and group.Id in h.RelatedEntityIds)
    if not check(after.CurrentDate=="2028-08-07" and group.LeaderId==PUPIL and group.Members[SPONSOR]==5 and
        group.Members[after.PersonalCareer.CharacterId.Value]==3 and handovers.size()==1 and duties.size()==2 and
        before.PersonalCareer.Commitments==after.PersonalCareer.Commitments,"Handover or consent mismatch"):return false
    if not await reload_career() or not await locate(true,"02"):return false
    if not check(after==await read_pointer_save(),"Office changed after reload"):return false
    print("GODOT SENIOR PASS ",choose("EN","RU")," advanced=",not taken," duties=2 chair=",PUPIL)
    return true
