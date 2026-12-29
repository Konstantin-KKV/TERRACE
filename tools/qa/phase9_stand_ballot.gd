extends "phase9_week.gd"

func contribution(before:Dictionary)->bool:
    if not await open_book():return false
    var group:String=before.SelectedOrganizationId
    var flags:=OS.get_cmdline_user_args()
    var choice:=1 if flags.has("--reopen") else (3 if flags.has("--abstain") else 2)
    if not await click("week-stand-response-"+group,true):return false
    for i in 12:await process_frame
    var picker:=platform_control("stand-response-"+group) as OptionButton
    var submit:=find_button("stand-sign-"+group,true)
    if not check(picker and picker.has_focus() and picker.selected==0 and submit and submit.disabled,
        "An unsigned response needs an explicit choice and keyboard focus"):return false
    await step(KEY_SPACE)
    for i in picker.item_count:
        if picker.get_popup().get_focused_item()==choice:break
        await step(KEY_DOWN)
    await step(KEY_ENTER)
    if not check(picker.selected==choice and not submit.disabled,"Response unavailable"):return false
    var question:=platform_control("stand-statement-"+group)
    if not await capture("01-choice.png"):return false
    if not check(question and root.get_visible_rect().encloses(question.get_global_rect()),
        "Decision context outside the window"):return false
    if not check(before==await read_pointer_save(),"Reading the options changed the campaign"):return false
    if not await click("stand-sign-"+group,true):return false
    for i in 10:await process_frame
    var filed:=find_button("stand-signed-"+group,true)
    if not check(filed and filed.has_focus() and not platform_control("stand-response-"+group),
        "The signed reply must be final and reachable"):return false
    if not await capture("02-signed.png"):return false
    var proof:=str(filed.get_meta("entry"))
    var after:=await read_pointer_save()
    var papers:Array=after.History.filter(func(h):return h.Type=="PersonalStandBallot")
    if not check(after.FormatVersion==319 and after.PersonalCareer.StandBallots.size()==1
        and after.PersonalCareer.StandBallots[0].Answer==choice-1 and papers.size()==1
        and papers[0].Id==proof and papers[0].RestrictedTo==[group]
        and after.Transactions==before.Transactions and after.StandMinutes==before.StandMinutes
        and after.CurrentDate==before.CurrentDate,"Wrong audience, opinion, cash or council decision"):return false
    if not await reload_career() or not check(after==await read_pointer_save(),"Lost the signed statement"):return false
    if not await click("read-day",true) or not await click("stand-signed-"+group,true):return false
    for i in 10:await process_frame
    var detail:=platform_control("career-path-detail")
    if not check(detail and detail.get_meta("history_id","")==proof,"Diary opened the wrong response"):return false
    if not await capture_folio("03-diary.png",detail):return false
    print("GODOT SIGNED ANSWER PASS ",root.size," answer=",choice-1," proof=",proof)
    return true

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var held:=func(m):return m.Group.Value==owner
    var old:Array=before.StandMinutes.filter(held)
    var paper:Dictionary=before.History.filter(func(h):return h.Type=="PersonalStandBallot").back()
    if not await click("front-compact",true):return false
    for i in 12:await process_frame
    var link:=node("stand-signed-answer") as Label
    if not check(link and link.get_meta("entry","")==paper.Id and node("stand-call")!=null,
        "No signature in the room"):return false
    var statement:=link.text
    if not await capture_folio("01-hearing.png",link) or not await click("stand-call",true):return false
    var after:=await read_pointer_save()
    var entries:Array=after.StandMinutes.filter(held)
    var last:Dictionary=entries.back()
    if not check(entries.size()==old.size()+1 and entries[0]==old[0] and last.Against==2
        and last.For==2 and last.Result==1 and last.Motion==2 and last.Reply.Value==paper.Id
        and before.Transactions==after.Transactions and node("stand-active")==null,
        "A tie must preserve the pause and the original response"):return false
    if not await capture_folio("02-vote.png",node("stand-verdict")) or not await click("stand-signed-file",true):return false
    for i in 10:await process_frame
    var detail:=node("archive-selected-detail") as Label
    if not check(detail and statement in detail.text,"Council cannot read the original response"):return false
    if not await capture_folio("03-archive.png",detail):return false
    if not await reload_career() or not check(after==await read_pointer_save(),"Vote changed on reload"):return false
    print("GODOT SIGNED HEARING PASS ",root.size," vote=",last.For,"/",last.Against," proof=",paper.Id)
    return true
