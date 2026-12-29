extends "phase8_personal_stand_route.gd"

func contribution(before:Dictionary)->bool:
    if not await super.contribution(before):return false
    var volunteer:="--volunteer" in OS.get_cmdline_user_args()
    var separate:="--separate" in OS.get_cmdline_user_args()
    var stage:="Arrival" if volunteer else ("Display" if separate else "Interval")
    var fact:="Welcome" if volunteer else ("Display" if separate else "Interval")
    var receipt:="WelcomeDeskClosed" if volunteer else ("ChoreographyOutcome" if separate else "IntervalClosed")
    var played:=await read_pointer_save()
    var trip:Dictionary=played.PersonalCareer.Trips[0]
    var fixture:String=trip.FixtureId.Value
    if not await click("read-career-path",true) or not await click("career-path-Matches",true):return false
    if not await welcome_entry(trip.OutcomeId.Value) or not await click("career-stand-review",true):return false
    for frame in 5:await process_frame
    var review:=current_scene.find_child("stand-review",true,false) as Window
    if not check(review and review.visible,"No private replay"):return false
    if review.get_meta("playing",false):await review_key(review,KEY_SPACE)
    for i in 12:
        if review.get_meta("moment","")==stage:break
        if not await review_action(review,"review-next"):return false
    if not check(review.get_meta("moment","")==stage,"Missing "+stage):return false
    if not await capture("06-replay.png") or not await review_action(review,"review-memory"):return false
    for i in 9:await process_frame
    var moments:=platform_control("passport-moment") as OptionButton
    var caption:=platform_control("passport-scrapbook-caption") as LineEdit
    if not check(moments and moments.selected>0 and moments.get_item_metadata(moments.selected)==fact and
        caption and caption.has_focus(),"Incorrect suggestion for "+stage):return false
    for row in range(1,moments.item_count):
        if separate and not check(moments.get_item_metadata(row)!="Interval","A missed meeting became a memory"):return false
    if not check(played==await read_pointer_save(),"The suggested source filed itself"):return false
    var line:=choose("Near the rail, after the rain.","У перил после дождя.")
    # The explicit QA save above moved keyboard focus to the Save button.
    caption.grab_focus()
    for i in line.length():
        for down in [true,false]:
            var key:=InputEventKey.new()
            key.unicode=line.unicode_at(i)
            key.pressed=down
            root.push_input(key)
    await process_frame
    if not check(caption.text==line,"Typing lost focus") or not await capture("07-linked.png"):return false
    if not await click("passport-scrapbook-file",true):return false
    var saved:=await read_pointer_save()
    var page:Dictionary=saved.PersonalCareer.Keepsakes[0]
    var events:Array=played.History.filter(func(h):return fixture in h.RelatedEntityIds and h.Type==receipt)
    if not check(events.size()==1 and page.Source.Record.Value==events[0].Id and
        page.Source.Stamp==trip.Interval.End.HolderStamp and page.Source.Fixture.Value==fixture and
        saved.History.size()==played.History.size()+2 and saved.History[-1].RestrictedTo==[] and
        saved.Transactions==played.Transactions and saved.Relationships==played.Relationships and
        saved.PassportStamps==played.PassportStamps,"Invalid linked evidence"):return false
    if not await reload_career() or not await click("read-career-path",true) or not await click("career-path-Matches",true):return false
    if not await welcome_entry(page.HistoryId.Value):return false
    var record:=platform_control("story-memory-fact")
    if not check(record and record.get_meta("source")==events[0].Id and saved==await read_pointer_save(),"Wrong source on reload"):return false
    print("GODOT SPECTATOR LINK PASS ",fact," via ",stage)
    return true
