extends "phase8_supporter_start.gd"

func run()->void:
    var flags:=OS.get_cmdline_user_args()
    if "--personal" in flags:
        await super.run()
        return
    var folder:="terrace-office-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",folder)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==folder and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=flags.has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new") or not await acceptance_profile():return
    if not await click("start-new",true) or not await wait_for("front-quote1"):return
    for i in 10:await process_frame
    var before:=await read_pointer_save()
    var what:="deadline" if "--skip" in flags else ("card-stripes" if "--cards" in flags else "coordinated-flags")
    if not await cover():return
    if what=="deadline":
        if not await date_checks(before):return
    elif not await buy(before,what):return
    print("GODOT HQ CREW PASS ",what," ",root.size," ",root.content_scale_factor)
    root.close_requested.emit()

func cover()->bool:
    var a:=find_button("front-quote1",true)
    var b:=find_button("front-quote2",true)
    var page:=node("campaign-scroll") as ScrollContainer
    if not check(a and b and page and page.get_global_rect().encloses(a.get_global_rect()) and
        page.get_global_rect().encloses(b.get_global_rect()),"Cover choices clipped"):return false
    print("DAY BOOK ",a.tooltip_text," / ",b.tooltip_text)
    if not await capture("01-cover.png"):return false
    return check("940" in a.tooltip_text and "860" in b.tooltip_text and "2026" in a.tooltip_text and
        choose("Needs 2","Нужно участников: 2") in a.tooltip_text and
        choose("Needs 4","Нужно участников: 4") in b.tooltip_text and
        choose("incomplete display","неполное оформление") in b.tooltip_text and
        a.tooltip_text==a.accessibility_name and b.tooltip_text==b.accessibility_name,"Cash, date or crew missing")

func inspect_step(key:String, warning:bool, personal:=false)->bool:
    var button:=find_button("campaign-advance-"+key,true)
    var notice:=node("clock-step-warning") as Label
    if not check(button and notice,"Clock unavailable"):return false
    if "--hover" in OS.get_cmdline_user_args():
        var move:=InputEventMouseMotion.new()
        move.position=button.get_global_rect().get_center()
        root.push_input(move,true)
    else:
        button.grab_focus()
    for i in 4:await process_frame
    print("STEP ",key," ",notice.visible," ",button.tooltip_text)
    if not check(notice.is_visible_in_tree()==warning and button.tooltip_text==button.accessibility_description and
        (choose("This step skips","При перемотке истечёт") in button.tooltip_text)==warning,"Bad deadline for "+key):return false
    if not check((notice.get_meta("deadlines",0)>0)==warning and notice.accessibility_description==notice.tooltip_text,
        "Warning count or accessible deadline stale"):return false
    if warning:
        var group:=choose("Group booking","Бронь группы")
        if not check((group in notice.text)!=personal and "9" in notice.text and choose("White Borough","Белая слобода") in button.tooltip_text and
            choose("To decision","К решению") in button.tooltip_text and root.get_visible_rect().encloses(notice.get_global_rect()),
            "Wrong actor, target or date "+notice.text):return false
    return true

func date_checks(before:Dictionary)->bool:
    if not await inspect_step("week",false) or not await inspect_step("fixture",true):return false
    if not await capture("02-match-jump.png"):return false
    if not check(before==await read_pointer_save(),"Looking ahead advanced the campaign"):return false
    if not await click("campaign-advance-week",true):return false
    if not await inspect_step("week",true) or not await inspect_step("day",false):return false
    if not await click("campaign-advance-decision",true):return false
    var due:=await read_pointer_save()
    if not check(due.CurrentDate=="2026-07-09","Protected clock missed the last day"):return false
    if not await inspect_step("day",true) or not await capture("03-last-day.png"):return false
    if not await click("nav-matchday",true) or not await click("matchday-book-on-ticket-home-banner",true):return false
    if not await inspect_step("day",false) or not await inspect_step("fixture",false):return false
    var paid:=await read_pointer_save()
    var plans:Array=paid.MatchdayPlans.filter(func(p):return p.OrganizationId==paid.SelectedOrganizationId and p.OptionId=="home-banner")
    print("DEADLINE PLANS group ",plans.size()," all ",paid.MatchdayPlans.size())
    if not check(plans.size()==1 and plans[0].Cost==80 and plans[0].ConfirmedOn=="2026-07-09","Missing entry"):return false
    if not await reload_career() or not await inspect_step("fixture",false):return false
    if not await click("campaign-advance-fixture",true):return false
    var end:=await read_pointer_save()
    return check(end.CurrentDate=="2026-07-10" and end.MatchdayPlans.any(func(p):return p.Id==plans[0].Id and p.Outcome!=null),"Explicit jump no longer works")

func inspect_opening(before:Dictionary)->bool:
    if not await inspect_step("fixture",true,true):return false
    if not await capture("02-own.png"):return false
    if not await click("campaign-career-mode",true) or not await inspect_step("fixture",true):return false
    if not await click("campaign-career-mode",true) or not await inspect_step("fixture",true,true):return false
    var after:=await read_pointer_save()
    print("GODOT PERSONAL STEP PASS ",root.size)
    return check(before.CurrentDate==after.CurrentDate and before.Transactions==after.Transactions,"Preview cost time or cash")

func buy(before:Dictionary, layout:String)->bool:
    var cards:=layout=="card-stripes"
    var quote:="front-quote2" if cards else "front-quote1"
    if not await click(quote,true):return false
    var choice:=find_button("hq-choice-"+layout,true)
    var confirm:=find_button("hq-confirm-choice",true)
    if not check(choice and choice.button_pressed and confirm and not confirm.disabled,"Cover and journal differ"):return false
    if not await capture_folio("02-order.png",choice):return false
    if not check(before==await read_pointer_save(),"Selection spent money"):return false
    if not await click("hq-confirm-choice",true):return false
    var paid:=await read_pointer_save()
    var cash:float=paid.Organizations.filter(func(o):return o.Id==paid.SelectedOrganizationId)[0].Cash
    if not check(cash==(860 if cards else 940) and paid.Choreographies.size()==1 and paid.Choreographies[0].LayoutId==layout and
        paid.Choreographies[0].MinimumParticipants==(4 if cards else 2),"Paid for a different order"):return false
    if not await reload_career() or not await click("nav-overview",true):return false
    if not await capture("03-next.png"):return false
    if not await click("campaign-advance-fixture",true):return false
    var game:=await read_pointer_save()
    var actual:Dictionary=game.Choreographies[0].Outcome
    if not check(actual.Result==(1 if cards else 2) and actual.OrganizerParticipantIds.size()==2 and
        game.Choreographies.size()==1 and game.Choreographies[0].Id==paid.Choreographies[0].Id,"Different outcome from the same crew"):return false
    print("SETTLED ",layout," ",cash," crew ",actual.OrganizerParticipantIds.size(),"/",paid.Choreographies[0].MinimumParticipants)
    return await capture("04-outcome.png")
