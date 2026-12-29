extends "phase9_return.gd"

func save_court()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()

func contribution(before:Dictionary)->bool:
    if OS.get_cmdline_user_args().has("--large-ui"):root.content_scale_factor=1.25
    if not await city():return false
    var notice:=platform_control("city-moved-court") as Label
    if not check(notice and choose("Friday","пятницу") in notice.text,"No reason for the new date"):return false
    var dates:=platform_control("city-calendar") as ItemList
    if not check(dates and dates.item_count>=2 and choose("Friday","пятницу") in dates.get_item_text(0)
        and choose("no training","тренировки нет") in dates.get_item_text(1),"Calendar offers a second session"):return false
    var fid:String=notice.get_meta("match")
    var event:Dictionary=before.Fixtures.filter(func(f):return f.Id==fid)[0]
    var today:=platform_control("city-attend") as Button
    if OS.get_cmdline_user_args().has("--closed"):
        var blocked:=platform_control("city-reason") as Label
        var waiting:=OS.get_cmdline_user_args().has("--busy")
        var words:=choose("gathering","назначена встреча") if waiting else choose("No local host","некому провести")
        if not check(today and today.disabled and blocked and words in blocked.text and original_home(before,event)
            and await save_court()==before,"A closed evening offered time or payment"):return false
        if not await capture("01-closed.png") or not await reload_career() or not await city():return false
        return check(find_button("city-attend",true).disabled and await save_court()==before,"Closed date reopened")
    if not check(today and not today.disabled and original_home(before,event) and int(before.FormatVersion)<307 and
        await save_court()==before,"Wrong club or calendar inspection changed the record"):return false
    if not await capture("01-friday.png") or not await click("city-attend",true):return false
    if not await capture("02-training.png"):return false
    if find_button("city-leave",true) and not await click("city-leave",true):return false
    var attended:=await save_court()
    var v:Dictionary=attended.PersonalCareer.CityVisits.back()
    if not check(v.Activity==1 and v.On==before.CurrentDate and v.SaturdayFixture.Value==fid and
        v.Group.Value==before.SelectedOrganizationId and attended.FormatVersion==307 and
        after_paid_once(before,attended,v) and attended.PersonalCareer.Commitments.back().RecordId==v.Meeting and
        attended.PersonalCareer.Commitments.back().Hours==2 and attended.History.any(func(e):
            return e.Id==v.Receipt.Value and e.RelatedEntityIds.back()==fid),"Missing moved practice or extra payment"):return false
    if not await reload_career() or not await city() or not await click("city-meeting",true):return false
    var marker:=platform_control("city-moved-court")
    if not check(marker and marker.get_meta("match")==fid and platform_control("career-path-amount"),
        "Friday source or fee missing from diary"):return false
    if not await capture("03-meeting.png") or not await click("career-source-personal-money",true):return false
    var line:=platform_control("career-cash-highlight")
    if not check(line and line.get_meta("transaction_id")==v.Payment,"Wrong transaction selected"):return false
    if not await capture_folio("04-receipt.png",line) or not await click("career-source-return",true):return false
    if not check(platform_control("career-path-detail").get_meta("history_id")==v.Meeting.Value and
        await save_court()==attended,"Source return changed or lost the visit"):return false
    if not await click("campaign-advance-day",true) or not await city():return false
    var saturday:=find_button("city-attend",true)
    var reason:=platform_control("city-reason") as Label
    var next:=await save_court()
    if not check(next.CurrentDate==event.Date and saturday and saturday.disabled and
        reason and choose("Matchday","День матча") in reason.text and
        fees(next)==fees(attended) and next.PersonalCareer.CityVisits==attended.PersonalCareer.CityVisits,
        "Second Saturday practice or lost fixture"):return false
    if not await capture("05-matchday.png"):return false
    print("GODOT FRIDAY PASS ",before.CurrentDate," -> ",next.CurrentDate," fee ",fees(next).back().Amount)
    return true

func original_home(data:Dictionary,match_info:Dictionary)->bool:
    var owner:Dictionary=data.Organizations.filter(func(o):return o.Id==data.SelectedOrganizationId)[0]
    return owner.ClubId==match_info.HomeClubId

func after_paid_once(before:Dictionary,after:Dictionary,visit:Dictionary)->bool:
    return after.Transactions.size()==before.Transactions.size()+1 and fees(after).size()==1 and \
        fees(after)[0].Id==visit.Payment and fees(after)[0].Amount<0 and fees(after)[0].Source==before.PersonalCareer.CharacterId.Value
