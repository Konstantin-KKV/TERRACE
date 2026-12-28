extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var replies:Array=before.History.filter(func(h):return h.Type.begins_with("ClubInvitation") and owner in h.RestrictedTo)
    if not check(not replies.is_empty(),"No organic applications"):return false
    var answer:Dictionary=replies.back()
    var person:String=answer.RelatedEntityIds.front()
    var visits:Array=before.History.filter(func(h):return h.Type=="NpcNewcomerIntroduced" and h.RestrictedTo==[owner] and h.RelatedEntityIds[2]==person and h.Date<answer.Date)
    if not check(visits.size()==2 and visits[0].Date!=visits[1].Date,"Missing actual meetings"):return false
    if not await click("nav-group",true) or not await click("read-admissions",true):return false
    var caption:=platform_control("assembly-invitation-answer") as Label
    if not check(caption!=null and platform_control("assembly-invitation-meeting-0")!=null and
        platform_control("assembly-invitation-meeting-1")!=null,"Missing meeting or letter"):return false
    if not await capture_folio("01-choice.png",caption):return false
    if OS.get_cmdline_user_args().has("--follow-up"):
        var won:=not OS.get_cmdline_user_args().has("--other")
        var link:=platform_control("assembly-invitation-meeting-1") as Button
        var cue:=choose("Deciding meeting","Решающая встреча")
        if not check(answer.Type=="ClubInvitationFollowUp" and before.FormatVersion==253 and
            (answer.RelatedEntityIds[1]==owner)==won and link!=null and (cue in link.text)==won and
            (answer.RelatedEntityIds.back()==visits[1].Id)==won and
            (platform_control("assembly-invitation-outcome")!=null)==won and
            platform_control("assembly-invitation-home")==null and
            choose("most recent meeting","последняя личная встреча") in caption.text,
            "Wrong personal decision or another group's private meeting"):return false
    var slot:=1 if OS.get_cmdline_user_args().has("--later") else 0
    if not await click("assembly-invitation-meeting-"+str(slot),true):return false
    var paper:=platform_control("archive-open-document")
    if not check(paper!=null and str(paper.get_meta("history_id",""))==visits[slot].Id.replace("-",""),
        "Opened another group's meeting"):return false
    if not await capture_folio("02-meeting.png",paper):return false
    var search:=platform_control("archive-search") as LineEdit
    var rows:=platform_control("archive-records") as ItemList
    if not check(search!=null and rows!=null,"Missing archive search"):return false
    for role in [false,true]:
        var kind:="NpcSupporterRoleEarned" if role else "NpcSupporterMatchdayDuty"
        var heading:=("Новая роль в группе" if russian else "New responsibility") if role else ("Дежурство на матче" if russian else "Matchday duty")
        var own:Array=before.History.filter(func(h):return h.Type==kind and owner in h.RestrictedTo)
        search.text=heading
        search.text_changed.emit(search.text)
        await process_frame
        if not check(not own.is_empty() and rows.item_count==mini(own.size(),80),"Wrong number of visible duties or roles"):return false
        for row in rows.item_count:
            if not check(heading in rows.get_item_text(row) and ("Наставник · " if russian else "Mentor · ") in rows.get_item_tooltip(row),
                "Untranslated duty or role"):return false
        rows.select(0)
        rows.item_selected.emit(0)
        if not check(paper.get_meta("history_id","")==own.back().Id.replace("-",""),"Foreign duty or stale role"):return false
        if not await capture_folio("04-role.png" if role else "03-duty.png",paper):return false
    if not check(before==await read_host_slot(),"Inspecting a letter changed the campaign"):return false
    if not await reload_career() or not check(before==await read_host_slot(),"Lost introduction"):return false
    print("SHARED HOST ",answer.Date," ",answer.Type," replies=",replies.size()," visit=",visits[slot].Date)
    return true

# Explicit saves may compress longer campaigns. Read both formats with the shared loader.
func read_host_slot()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()
