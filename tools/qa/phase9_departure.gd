extends "phase9_shortlist.gd"

func arrival(fixture:String)->String:
    var scene:=named_control("travel-arrival-print")
    var study:=named_control("travel-study-legend") as Label
    var locator:=named_control("matchday-ground-locator")
    if not check(scene and study and locator,"Missing travel panel or plan"):return ""
    var plate:=str(scene.get_meta("arrival_plate"))
    var tiers:=int(locator.get_meta("layout_tiers"))
    var expected:=str(locator.get_meta("layout_plate"))
    print("ARRIVAL ",fixture," ",expected," ",tiers," image=",plate," label=",study.text)
    if OS.get_cmdline_user_args().has("--without-local-kit"):
        if not check(plate.is_empty() and not expected.is_empty() and study.text==choose("ARRIVAL","ПРИБЫТИЕ"),
            "Missing plate changed ground or retained a false illustration"):return ""
        return "fallback"
    if not check(plate!="" and plate==expected and tiers>0 and study.text.begins_with(choose("STUDY","ЭСКИЗ")) and
        study.text.ends_with(str(tiers)) and scene.get_global_rect().encloses(study.get_global_rect()),
        "Illustration differs from the ground plan"):return ""
    return plate

func run()->void:
    var profile:="terrace-departure-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private slot"):return
    var flags:=OS.get_cmdline_user_args()
    russian=flags.has("--language=ru")
    var held:=flags.has("--berezina")
    var id:=10 if held else 6 if flags.has("--danube") else 7 if flags.has("--rhine") else 22
    var query:String={10:"Minsk",6:"Nis Rani",7:"Dresden Papierkahn",22:"Sao Paulo Linotipo"}[id]
    var code:String={10:"terrace-berezina",6:"terrace-danube",7:"terrace-rhine",22:"terrace-varzea"}[id]
    var menu:=str(ProjectSettings.get_setting("application/run/main_scene"))
    change_scene_to_file(menu)
    await scene_changed
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    (named_control("start-setup") as FoldableContainer).folded=false
    var format:=named_control("start-format") as OptionButton
    format.select(format.get_item_index(id))
    format.item_selected.emit(format.selected)
    (named_control("start-seed") as LineEdit).text="99"
    for i in 5:await process_frame
    if not await click("start-home-end",true):return
    for i in 5:await process_frame
    var panel:=named_control("start-directory") as Window
    var search:=named_control("directory-filter") as LineEdit
    var list:=named_control("directory-list") as ItemList
    var confirm:=named_control("directory-choose") as Button
    var trip:=named_control("directory-departure") as Label
    if not check(trip!=null,"Missing trip preview"):return
    await type_query(panel,"zzzz")
    if not check(not trip.visible and not trip.has_meta("fixture_id") and trip.text.is_empty(),"Stale first trip"):return
    search.select_all()
    await type_query(panel,query)
    for i in 5:await process_frame
    var fixture:String=trip.get_meta("fixture_id","")
    print("DEPARTURE ",code," results=",list.item_count," fixture=",fixture," ",trip.text.replace("\n"," / "))
    if not await capture("01-directory.png"):return
    if not check(list.item_count==1 and trip.visible and not fixture.is_empty() and
        panel.get_visible_rect().encloses(trip.get_global_rect()) and trip.get_visible_line_count()==trip.get_line_count() and
        choose("First away","Первый выезд") in trip.text and
        (choose("Book by","Бронь по") in trip.text)!=held and (choose("Group travel on hold","Выезды на паузе") in trip.text)==held,
        "Expected an exact opening trip in the directory"):return
    var line:=trip.text.get_slice("\n",1)
    var distance:=line.get_slice(" · ",0)
    if not await press_choice(panel,confirm,true):return
    if not check(not FileAccess.file_exists(save_path),"Directory wrote a slot") or not await click("start-new",true):return
    for i in 15:await process_frame
    if not await capture("02-hq.png") or not await click("campaign-advance-day",true):return
    var start:=await read_pointer_save()
    var origin:Dictionary=start.CircuitOrigin
    if not check(origin.Key==code and origin.Seed==99 and start.SelectedOrganizationId==origin.Group and
        start.Fixtures.any(func(f):return f.Id==fixture and f.AwayClubId==origin.Club),"Directory disagreed with the save"):return
    if not await click("nav-world",true):return
    for i in 6:await process_frame
    var action:=find_button("season-away-action",true)
    if not check(action and action.get_meta("fixture_id","")==fixture and action.get_meta("booking_open",false)!=held,"Wrong season fixture"):return
    if held:
        var status:=named_control("season-away-status") as Label
        var reason:=choose("no mandate","приостановил")
        if not check(status and reason in status.text,"No explanation on the calendar"):return
        if not await capture_folio("03-atlas.png",action) or not await click_button(action):return
        for i in 6:await process_frame
        if not await capture("04-hold.png") or arrival(fixture)=="":return
        if not check(not current_scene.find_children("travel-pay-*","Button",true,false).any(
            func(b):return b.is_visible_in_tree() and not b.disabled) and await read_pointer_save()==start,"A mandate was bypassed"):return
        var when:=named_control("travel-booking-date") as Label
        var detail:=named_control("travel-fare-detail") as Label
        var warning:=named_control("travel-fare-warning") as Label
        if not check(when and when.text==choose("Group travel on hold","Выезды на паузе") and
            detail and not detail.is_visible_in_tree() and warning and reason in warning.text and
            not find_button("travel-focus-fare",true),"A paused route promised seats or payment"):return
        if not await click("travel-read-compact",true):return
        for i in 9:await process_frame
        var minutes:=named_control("stand-current") as Label
        var accounts:=named_control("stand-testimonies")
        if not check(minutes and "2020" in minutes.text and accounts and accounts.is_visible_in_tree(),
            "No original decision behind the pause"):return
        if not await capture("05-minute.png"):return
        var clip:=minutes.get_parent()
        while clip and not clip is ScrollContainer:clip=clip.get_parent()
        var decision:=named_control("stand-verdict")
        print("MINUTES clip=",clip.get_global_rect()," decision=",decision.get_global_rect(),
            " current=",minutes.get_global_rect()," voices=",accounts.get_global_rect()," focus=",root.gui_get_focus_owner())
        if not check(clip and decision and accounts.has_focus() and clip.get_global_rect().encloses(decision.get_global_rect()) and
            clip.get_global_rect().encloses(minutes.get_global_rect()) and clip.get_global_rect().encloses(accounts.get_global_rect()),
            "Opening decision outside the viewport"):return
        if not check(await read_pointer_save()==start,"Reading minutes changed the slot"):return
        change_scene_to_file(menu)
        await scene_changed
        for i in 5:await process_frame
        if not await click("start-continue",true):return
        for i in 18:await process_frame
        if not check(start==await read_pointer_save(),"Reload lost the paused charter"):return
        print("GODOT HOLD PASS ",choose("EN","RU")," ",distance," mandate=0 charges=0 reload=1")
        root.close_requested.emit()
        return
    if not await capture_folio("03-atlas.png",action) or not await click_button(action) or not await click("room-open-fixture-plan",true):return
    var route:=named_control("serrandia-journey") as Label
    if not check(route and distance in route.text,"Wrong distance in match programme "+distance):return
    if not await capture_folio("03a-departure.png",named_control("fixture-poster")):return
    var before_booking:=route.text
    var plate:=arrival(fixture)
    if plate=="":return
    var selection:Button
    for item in current_scene.find_children("travel-preview-*","Button",true,false):
        if item.is_visible_in_tree() and item.button_pressed and not item.disabled:
            selection=item
            break
    if not check(selection!=null,"No default fare"):return
    var option:=str(selection.name).trim_prefix("travel-preview-")
    if not check(find_button("travel-pay-"+option,true)==null,"Preview alone authorized a charge"):return
    if not await click_button(selection):return
    var submit:=find_button("travel-pay-"+option,true)
    if not check(submit!=null and not submit.disabled,"No accessible group offer"):return
    if not await capture_folio("04-trip.png",submit):return
    if not check(await read_pointer_save()==start,"Preview changed the campaign") or not await click_button(submit):return
    var paid:=await read_pointer_save()
    var plans:Array=paid.MatchdayPlans.filter(func(p):return p.OrganizationId==origin.Group and p.FixtureId==fixture)
    if not check(plans.size()==1 and plans[0].OptionId==option and
        paid.Transactions.size()==start.Transactions.size()+1 and
        paid.Transactions.any(func(t):return t.Id==plans[0].TransactionId and t.Amount==-plans[0].Cost),
        "Opening journey charged the wrong group"):return
    change_scene_to_file(menu)
    await scene_changed
    for i in 5:await process_frame
    if not await click("start-continue",true):return
    for i in 18:await process_frame
    if not check(paid==await read_pointer_save(),"Restart changed the reservation"):return
    if not await click("nav-world",true):return
    for i in 6:await process_frame
    action=find_button("season-away-action",true)
    if not check(action and action.get_meta("fixture_id","")==fixture and not action.get_meta("booking_open",true),
        "Reload offered a duplicate booking"):return
    if not await capture_folio("05-receipt.png",action) or not await click_button(action):return
    for i in 6:await process_frame
    var filed:=named_control("serrandia-journey") as Label
    if not check(filed and filed.text==before_booking,"Filing changed the city names or still asked to book"):return
    var receipt:=named_control("travel-arrival-print") as TextureRect
    if plate!="fallback":
        if not check(receipt and receipt.texture and receipt.get_meta("arrival_plate","")==plate and
            choose("STUDY","ЭСКИЗ") in receipt.accessibility_name,"Paid receipt changed the illustrated ground"):return
        if not await capture_folio("06-filed.png",named_control("travel-departure-board")):return
    elif not check(receipt==null,"Unexpected photograph on fallback receipt"):return
    if not check(await read_pointer_save()==paid,"Inspecting filed ticket changed payment"):return
    print("GODOT DEPARTURE PASS ",choose("EN","RU")," ",code," ",distance," ",option," paid=",plans[0].Cost," reload=1")
    root.close_requested.emit()
