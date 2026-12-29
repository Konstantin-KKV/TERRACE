extends "phase9_week.gd"

func save_meeting()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    if not await open_book():return false
    var c:Dictionary=before.PersonalCareer
    var me:String=c.CharacterId.Value
    var first:Dictionary=before.PassportStamps.filter(func(s):return s.CharacterId==me and s.PlanId!=null)[0]
    var peer:String=before.PassportStamps.filter(func(s):return s.CharacterId!=me and s.PlanId==first.PlanId)[0].CharacterId
    var key:="week-reunion-"+peer
    if flags.has("--eve"):
        if not check(not platform_control("week-anniversary"),"Anniversary opened early"):return false
        if not await click("week-date-1",true):return false
        if not check(platform_control("week-anniversary") and not platform_control(key)
            and before==await save_meeting(),"Future conversation booked or name disclosed"):return false
        if not await capture("01-eve.png") or not await click("campaign-advance-day",true):return false
        if not await open_book() or not await click("week-date-0",true):return false
        if not check(platform_control("week-anniversary") and not platform_control(key),
            "Meeting on a fixture date"):return false
        if not await capture("02-football.png") or not await click("campaign-advance-day",true):return false
        if not await open_book() or not await click("week-date-0",true):return false
        before=await save_meeting()
    var headline:=platform_control("week-anniversary") as Label
    if not check(headline and headline.get_meta("opening")==first.HistoryId and first.Ground in headline.text
        and before==await save_meeting(),"Wrong first stamp or reading changed play"):return false
    if flags.has("--skip"):
        if not check(find_button(key,true) and not platform_control("week-reunion-diary"),"Missing last day"):return false
        if not await capture_folio("01-last.png",headline) or not await click("campaign-advance-day",true):return false
        if not await open_book():return false
        var late:=await save_meeting()
        if not check(late.CurrentDate=="2031-07-17" and late.PersonalCareer.Commitments==c.Commitments and
            not platform_control("week-anniversary") and not platform_control(key),"Expired meeting charged or still open"):return false
        return await capture("02-expired.png")
    if flags.has("--absent"):
        if not check(not platform_control(key) and not platform_control("week-reunion-diary") and
            find_button("week-alone",true),"A stranger or an unwilling guest disclosed"):return false
        if not await capture("01-no-guest.png") or not await click("week-alone",true):return false
        for frame in 7:await process_frame
        var pick:=platform_control("passport-scrapbook-fixture") as OptionButton
        var kind:=platform_control("passport-scrapbook-kind") as OptionButton
        var caption:=platform_control("passport-scrapbook-caption") as LineEdit
        if not check(caption and caption.has_focus() and pick and kind and kind.selected==0,
            "No personal alternative"):return false
        if not await capture("02-notebook.png"):return false
        var words:=choose("Back to the first match","Вспоминаю первый матч")
        for i in words.length():
            var event:=InputEventKey.new()
            event.unicode=words.unicode_at(i)
            event.pressed=true
            root.push_input(event)
            event=event.duplicate()
            event.pressed=false
            root.push_input(event)
        await process_frame
        if not check(caption.text==words,"Caption input failed") or not await click("passport-scrapbook-file",true):return false
        var filed:=await save_meeting()
        var note:Dictionary=filed.PersonalCareer.Keepsakes.back()
        if not check(note.Caption==words and note.FixtureId.Value==first.FixtureId and
            filed.FormatVersion<308 and filed.PersonalCareer.Commitments==c.Commitments and
            filed.Transactions==before.Transactions,"Solo note used the wrong visit"):return false
        if not await reload_career() or not await open_book() or not await click("week-alone",true):return false
        return check(platform_control("career-path-detail").get_meta("history_id")==note.HistoryId.Value and
            filed==await save_meeting(),"A note was lost on return")
    var join:=find_button(key,true)
    if flags.has("--regional") and not join:
        for record in c.Commitments:
            if record.get("Counterpart") and record.Kind==0:
                peer=record.Counterpart.Value
                key="week-reunion-"+peer
                join=find_button(key,true)
                if join:break
    if not check(join!=null and not join.disabled,"No shared anniversary action"):return false
    var second:String=join.get_meta("later")
    if not await capture_folio("03-choice.png",headline) or not await click(key,true):return false
    var after:=await save_meeting()
    var act:Dictionary=after.PersonalCareer.Commitments.back()
    if not check(after.FormatVersion==308 and after.PersonalCareer.Commitments.size()==before.PersonalCareer.Commitments.size()+1 and
        act.Hours==2 and act.Counterpart.Value==peer and act.Reunion.First.Value==first.HistoryId and
        act.Reunion.Later.Value==second and second!=first.HistoryId and after.PassportStamps==before.PassportStamps and
        after.Transactions==before.Transactions and after.Organizations==before.Organizations and after.Relationships!=before.Relationships
        and after.History.back().RestrictedTo==[] and after.History.back().Id==act.RecordId.Value,
        "Time, contact, money or private receipt changed incorrectly"):return false
    if not await reload_career():return false
    for link in ["first","later","contact"]:
        if not await open_book():return false
        if not check(not platform_control(key),"Reunion offered twice"):return false
        if not await click("week-reunion-diary",true):return false
        var detail:=platform_control("career-path-detail")
        if not check(detail and detail.get_meta("history_id")==act.RecordId.Value and
            platform_control("reunion-first").get_meta("stamp")==first.HistoryId and
            platform_control("reunion-later").get_meta("stamp")==second,"Diary lost both visits"):return false
        var first_link:=find_button("reunion-first",true)
        var last_link:=find_button("reunion-later",true)
        for b in [first_link,last_link]:
            var rect:Rect2=b.get_global_rect()
            if not check(rect.size.x>250 and rect.size.y>=38 and rect.size.y<145 and
                root.get_visible_rect().encloses(rect) and "–" in b.text,"Collapsed match link "+str(rect)):return false
        if not check(first_link.get_global_rect().end.y<=last_link.global_position.y,"Buttons overlap"):return false
        if link=="first" and not await capture("04-linked.png"):return false
        if not await click("reunion-"+link,true):return false
        var expected:String=act.Reunion[link.capitalize()].Value
        if not check(platform_control("career-path-detail").get_meta("history_id")==expected,"Wrong source "+link):return false
        if not await capture("05-"+link+".png"):return false
    print("GODOT REUNION PASS ",before.CurrentDate," / ",first.Date," / ",second)
    return check(after==await save_meeting(),"History links changed the result")
