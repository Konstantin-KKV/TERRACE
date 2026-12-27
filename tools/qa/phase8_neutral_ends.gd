extends "phase8_match_sky_route.gd"

# A separately funded two-party control, generated before the final.
func capacity(before:Dictionary)->bool:
    var games:Array=before.Fixtures.filter(func(f):return f.Id.begins_with("8e0b0000-"))
    var final:Dictionary=games.back()
    if not check(final.Result==null and before.ChantPlans.filter(func(c):return c.FixtureId==final.Id).size()==2,
        "Expected two rehearsals before kick-off"):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    if not await reload_career():return false
    var settled:=read_slot()
    var seasons:Array=settled.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-000b"))
    var played:Dictionary=settled.Fixtures.filter(func(f):return f.Id==final.Id)[0]
    var shootout:bool=played.Result.HomeGoals==played.Result.AwayGoals
    for team in [played.HomeClubId,played.AwayClubId]:
        var first:bool=team==played.HomeClubId
        var won:bool=seasons[2].ParticipantClubIds.has(team)
        var group:String=settled.Organizations.filter(func(o):return o.ClubId==team)[0].Id
        var picker:=node("campaign-group") as OptionButton
        for index in picker.item_count:
            if picker.get_item_metadata(index)==group:
                picker.select(index)
                picker.item_selected.emit(index)
                break
        for i in 4:await process_frame
        var song:Dictionary=settled.ChantPlans.filter(func(c):return c.FixtureId==final.Id and c.OrganizationId==group)[0].Outcome
        var expected:=20+5*mini(12,song.Voices.size())+(20 if song.Voices.size()>=2 else 0)+(8 if won else -8)
        if not check(song.Voices.size()>0 and song.CrowdIntensity==mini(expected,100),"Wrong end reacted to the result"):return false
        if not await click("nav-world",true) or not await click("promotion-game-5",true):return false
        if not await click("travel-open-end",true):return false
        for i in 4:await process_frame
        if not await click("stand-open-review",true):return false
        for i in 5:await process_frame
        var stage:=node("matchday-stand-stage")
        var window:=current_scene.find_child("stand-review",true,false) as Window
        var menu:=node("review-moment") as OptionButton
        if not check(window!=null and window.visible and menu!=null and menu.item_count>=6,"Missing review"):return false
        var title:=node("review-occasion") as Label
        if not check(title!=null and title.text==choose("PROMOTION FINAL","ФИНАЛ ЗА ВЫХОД В ЛИГУ"),"Lost neutral final context"):return false
        if not await sky_pick(menu,menu.item_count-1):return false
        var caption:=choose("Victory","Победа") if won else choose("Defeat","Поражение")
        if shootout:caption=choose("Won on penalties","Победа по пенальти") if won else choose("Lost on penalties","Поражение по пенальти")
        if not check(window.get_meta("moment")=="Response" and caption in menu.text and
                stage.get_meta("crowd_mood")== (8 if won else 6),"Final mood mismatched the promoted club: "+menu.text):return false
        if not await capture("end-first.png" if first else "end-second.png"):return false
        if not await gate_button(window,"review-close"):return false
        for i in 4:await process_frame
    if not await click("campaign-save-command",true):return false
    var reread:=read_slot()
    for key in ["ChantPlans","Transactions","Fixtures","History","Memories"]:
        if not check(settled[key]==reread[key],"Review changed "+key):return false
    print("GODOT NEUTRAL ENDS PASS ",choose("EN","RU")," ",played.Result," shootout=",shootout)
    return true
