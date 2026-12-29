extends "phase8_personal_stand_route.gd"

func read_return()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()

func at_stamp(id:String)->bool:
    for i in 12:await process_frame
    var focus:=root.gui_get_focus_owner()
    return check(focus and focus.get_meta("fixture_id","")==id,"Wrong stamp focus "+str(focus))

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var actor:String=before.PersonalCareer.CharacterId.Value
    var seats:Array=before.PassportStamps.filter(func(s):return s.CharacterId==actor and s.Ground=="White Borough Oval")
    var single:="--first" in flags
    if not check(seats.size()==(1 if single else 2),"Need a real stamped return"):return false
    var latest:Dictionary=seats.back()
    var older:Dictionary=seats.front()
    var link:String="stamp-read-"+latest.FixtureId.replace("-","")
    if not await click("read-travel-book",true) or not await click(link,true):return false
    var first:=platform_control("stamp-prior")
    var note:=platform_control("stamp-recall")
    if single:
        if not check(first==null and note==null,"Someone else's ticket was counted as our own"):return false
        if not await capture_folio("01-first.png",platform_control("stamp-route")):return false
        return check(before==await read_return(),"First visit spent money")
    if not check(note and first and first.get_meta("source")==older.HistoryId and "2026" in first.text,
        "Missing older arrival"):return false
    if not await capture("01-return.png"):return false
    if not await click("stamp-prior",true) or not await at_stamp(older.FixtureId):return false
    if "--replay" in flags:
        var receipt:String=before.PersonalCareer.AwayDays[-1].Outcome.Value if "--party" in flags else before.PersonalCareer.Trips[-1].OutcomeId.Value
        if not await click("read-career-path",true) or not await click("career-path-Matches",true):return false
        if not await welcome_entry(receipt) or not await click("career-stand-review",true):return false
        for i in 5:await process_frame
        var review:=current_scene.find_child("stand-review",true,false) as Window
        if not check(review and review.visible,"No replay for the stamped return"):return false
        if review.get_meta("playing",false):await review_key(review,KEY_SPACE)
        for i in 16:
            if review.get_meta("moment","")=="Arrival":break
            if not await review_action(review,"review-next"):return false
        var cue:=review.find_child("review-personal",true,false) as Label
        if not check(cue and "2026" in cue.text and "2027" in cue.text and "White Borough Oval" in cue.text,"Missing the two arrival dates"):return false
        if not await capture("01b-gate.png") or not await review_action(review,"review-memory"):return false
    elif not await click(link,true) or not await click("stamp-recall",true):return false
    for i in 10:await process_frame
    var menu:=platform_control("passport-moment") as OptionButton
    var caption:=platform_control("passport-scrapbook-caption") as LineEdit
    if not check(menu and menu.selected>0 and menu.get_item_metadata(menu.selected)=="ReturnVisit" and
        caption and caption.has_focus(),"The old ticket is not attached to the draft"):return false
    var text:=choose("Back at the same gate.","У тех же ворот.")
    for ch in text:
        for down in [true,false]:
            var event:=InputEventKey.new()
            event.unicode=ch.unicode_at(0)
            event.keycode=event.unicode
            event.pressed=down
            root.push_input(event,true)
            await process_frame
    if not check(caption.text==text,"Incomplete caption"):return false
    if not await capture("02-writing.png") or not await click("passport-scrapbook-file",true):return false
    var saved:=await read_return()
    if not check(saved.FormatVersion==322 and saved.PersonalCareer.Keepsakes.size()==1 and
        before.Transactions==saved.Transactions and before.PassportStamps==saved.PassportStamps and
        saved.History.size()==before.History.size()+2 and saved.History[-1].RestrictedTo==[] and
        saved.History[-2].RestrictedTo==[],"Missing page, public note or another payment"):return false
    var item:Dictionary=saved.PersonalCareer.Keepsakes[0]
    if not check(item.FixtureId.Value==latest.FixtureId and item.Caption==text and
        item.Source.Stamp.Value==latest.HistoryId and item.Source.Record.Value==older.HistoryId,"Unrelated proof"):return false
    if not await reload_career() or not check(saved==await read_return(),"Detached after reload"):return false
    for side in ["previous","current"]:
        if not await click("read-travel-book",true) or not await click(link,true):return false
        if not check(not platform_control("stamp-recall"),"Repeated filing offered") or not await click("stamp-read-note",true):return false
        for i in 9:await process_frame
        var fact:=platform_control("story-memory-fact")
        if not check(fact and fact.get_meta("source")==older.HistoryId and fact.get_meta("stamp")==latest.HistoryId,
            "The diary lost the paired visits"):return false
        if side=="previous" and not await capture("03-diary.png"):return false
        if not await click("story-memory-"+side,true) or not await at_stamp(older.FixtureId if side=="previous" else latest.FixtureId):return false
    if not check(saved==await read_return(),"Reading spent another hour"):return false
    print("GODOT RETURN VISIT PASS ",root.size," ",older.Date," -> ",latest.Date)
    return true
