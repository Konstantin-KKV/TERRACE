extends "phase8_rival_column.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var guest:String=before.StandDebates[0].Other.Value
    var flags:=OS.get_cmdline_user_args()
    var shift:=0 if "--silent" in flags else (-2 if "--short" in flags else (1 if "--repair" in flags else 2))
    if not await open_letters(guest):return false
    var quote:=platform_control("relationship-meeting-effect") as Label
    var expected:=choose("Reliability in their eyes","Наша надёжность в их глазах")
    if not check(quote!=null and (expected in quote.text)==(shift!=0) and
        (shift==0 or ("%+d"%shift) in quote.text),"Missing meeting context"):return false
    if not await capture_folio("01-guests.png",quote):return false
    if not await click("relationship-meeting",true):return false
    var after:=await read_pointer_save()
    var held:Dictionary=after.History.filter(func(h):return h.Type=="OpenMeetingHeld").back()
    if not check(after.Transactions.size()==before.Transactions.size()+1 and after.Transactions.back().Amount==-50 and
        held.has("Response")==bool(shift) and after.StandDebates==before.StandDebates and after.Opening==before.Opening and
        after.FormatVersion==(288 if shift else 287),"Incorrect charge, evidence or version"):return false
    if shift!=0:
        if not check(held.Response.First.Value==before.CommunityEvents[0].Outcome.HistoryId and
            (held.Response.get("Repair")!=null)==(shift==1) and not "Mikhail" in held.Description,
            "Private information or wrong outcome"):return false
    if not check(rating(after,guest,owner)==rating(before,guest,owner)+shift and
        rating(after,owner,guest)==rating(before,owner,guest),"Rating in the wrong direction"):return false
    if not await reload_career() or not await open_letters(guest):return false
    var control:=platform_control("relationship-meeting") as Button
    if not check(control!=null and control.disabled,"Duplicate meeting available immediately"):return false
    if not await capture_folio("02-held.png",control):return false
    var saved:=await read_pointer_save()
    return check(saved.History==after.History and saved.OrganizationRelationships==after.OrganizationRelationships,"Changed after reload")

func rating(state:Dictionary,source:String,target:String)->int:
    return int(state.OrganizationRelationships.filter(func(r):return r.From==source and r.To==target)[0].Reliability)
