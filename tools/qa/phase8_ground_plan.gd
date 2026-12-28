extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var visiting:=flags.has("--guest")
    var later:=flags.has("--moved")
    var international:=flags.has("--select")
    var club:String=before.Organizations.filter(func(o):return o.Id==before.SelectedOrganizationId)[0].ClubId
    var game:Dictionary
    if visiting:
        var purchase:Dictionary=before.MatchdayPlans.filter(func(p):return p.OrganizationId==before.SelectedOrganizationId)[0]
        game=before.Fixtures.filter(func(f):return f.Id==purchase.FixtureId)[0]
    elif international:game=before.Fixtures.filter(func(f):return f.get("Kind",0)==2)[0]
    elif later:game=before.Fixtures.filter(func(f):return f.HomeClubId==club and f.Date>before.OldEnd.LastMatch)[0]
    else:game=before.Fixtures.filter(func(f):return f.HomeClubId==club and f.Date=="2026-07-10")[0]
    var venue:String="73000000-0000-0008-0081-000000000001" if later else "73000000-0000-0000-0000-000000000001"
    if visiting:venue=before.Clubs.filter(func(c):return c.Id==game.HomeClubId)[0].HomeVenueId
    if international:venue="73000000-0000-0000-0000-000000000007"
    if not await click("nav-matchday",true):return false
    var found:=false
    for button in node("fixture-binding").find_children("*","Button",true,false):
        if button.get_meta("fixture_id","")==game.Id.replace("-",""):
            found=true
            if not button.button_pressed and not await click_button(button):return false
            break
    if not check(found,"Missing game "+game.Date):return false
    if not await click("ground-seating",true):return false
    var seats:=platform_control("ground-capacity") as Label
    if not check(seats!=null and seats.get_meta("ground")==venue,"Seating for a different ground"):return false
    var note:=platform_control("matchday-ground-note") as Label
    if not check(note!=null and not "unknown" in note.text and not "неизвестны" in note.text,"Capacity disclaimer contradicts the plan"):return false
    var total:int=seats.get_meta("capacity")
    var known:={"compact-english":12720,"modern-arena":55200,"eastern-europe":21760,
        "balkan-terrace":8544,"italian-curved":36720,"south-american":74360}
    var key:String=seats.get_meta("plate")
    var limit:=6 if visiting or later else (0 if international else 4)
    if not check(known.get(key,-1)==total and int(seats.get_meta("quota",0))==limit and
        platform_control("ground-home-seats")!=null and platform_control("ground-away-seats")!=null and
        platform_control("matchday-ground-locator")!=null,"Invalid sectors or sale count "+key+" "+str(total)+" "+str(seats.get_meta("quota",0))):return false
    print("GROUND ",game.Date," ",key," ",total," allocation ",limit)
    if not await capture_folio("01-ground.png",node("matchday-ground-survey")):return false
    if visiting and game.Result==null:return check(before==await read_pointer_save(),"Sale window changed the order")
    if visiting and not await click("travel-open-end",true):return false
    var stage:=platform_control("matchday-stand-stage")
    if not check(stage!=null and stage.get_meta("preview_venue","")==key and stage.get_meta("fixture_id")==game.Id.replace("-","") and
        stage.get_meta("fixture_light") and stage.get_meta("empty_bank_verified"),"Wrong camera or light"):return false
    var sky:=platform_control("matchday-light") as OptionButton
    if not await capture_folio("02-end.png",node("stand-camera-bar")):return false
    if not await click("matchday-stand-stage-wide",true):return false
    sky.select(5)
    sky.item_selected.emit(5)
    for frame in 6:await process_frame
    if not check(stage.get_meta("wide_view") and stage.get_meta("night") and not stage.get_meta("fixture_light") and
        seats.get_meta("capacity")==total and seats.get_meta("quota",0)==limit,"Lighting changed capacity or inventory"):return false
    if not await capture_folio("03-lamps.png",node("stand-camera-bar")):return false
    sky.select(6)
    sky.item_selected.emit(6)
    if not await click("matchday-stand-stage-wide",true):return false
    return check(before==await read_pointer_save(),"Camera changes rewrote campaign or tickets")
