extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var prior:=flags.has("--prior")
    var org:Dictionary=before.Organizations.filter(func(o):return o.Id==before.SelectedOrganizationId).front()
    var home:Array=before.Fixtures.filter(func(f):return f.HomeClubId==org.ClubId and f.Date>=before.CurrentDate and not f.get("Result"))
    home.sort_custom(func(a,b):return a.Date<b.Date)
    var id:String=home.front().Id.replace("-","")
    if not await click("nav-matchday",true):return false
    for b in node("fixture-binding").find_children("*","Button",true,false):
        if b.get_meta("fixture_id","")==id:
            if not b.button_pressed and not await click_button(b):return false
            break
    for i in 12:await process_frame
    var stage:=node("matchday-stand-stage")
    if not check(stage and stage.is_visible_in_tree() and stage.get_meta("fixture_id","")==id,"No stand in the fixture"):return false
    var actual:String=stage.get_meta("preview_venue","")
    var study:bool=stage.get_meta("illustrative",false)
    if not await capture_folio("01-ground.png",stage):return false
    if not await click("nav-culture",true):return false
    for i in 12:await process_frame
    var proof:=node("design-sector-proof")
    var selector:=node("design-venue-preview") as OptionButton
    var caption:=node("design-preview-fill") as Label
    if not check(proof and proof.is_visible_in_tree() and caption,"Missing workshop proof"):return false
    var shown:String=proof.get_meta("preview_venue","")
    print("E01 venue ",actual," vs ",shown," study=",study," label=",caption.text," ",caption.get_global_rect()," proof=",proof.get_global_rect())
    if not await capture_folio("02-proof.png",proof):return false
    if prior:
        return check(actual!=shown and shown=="compact-english","Control did not reproduce")
    var dates:=node("design-print-match") as OptionButton
    var exact:=node("design-rehearsal-scale") as Label
    if not check(actual==shown and proof.get_meta("fixture_id")==id and study==proof.get_meta("illustrative") and
        dates.get_item_metadata(dates.selected)==id and "12×4" in exact.text,"Wrong proof "+exact.text):return false
    var fallback:=flags.has("--without-local-kit")
    if fallback:
        if not check(proof.get_meta("diagram") and selector==null and actual.is_empty() and
            choose("Diagram","Схема") in caption.text,"Wrong fallback"):return false
    elif not check(selector and selector.item_count==6 and not actual.is_empty(),"Missing reference views"):return false
    var roll:=node("workshop-holder-roll") as Label
    if not check(choose("Available holders","Свободных держателей") in roll.text and
        "34×12" in exact.text,"Empty draft demands a holder or lost its scale"):return false
    if not await click("design-cut-cards",true):return false
    if flags.has("--move"):
        for edge in ["right","bottom"]:
            if not await click("design-cut-cards",true) or not await click("design-align-"+edge,true):return false
    for i in 12:await process_frame
    var seats:=node("design-print-deadline")
    var missing:int=proof.get_meta("missing_holders")
    print("E01 holders ",missing," date ",seats.get_meta("missing")," legend ",caption.text)
    if not check(proof.get_meta("fixture_id")==id and "80%" in caption.text and (not flags.has("--move") or missing==1) and
        choose("Holders","Держатели") in caption.text and missing==seats.get_meta("missing") and
        (missing==0 or choose("Short by","Не хватает") in caption.text),"Missing shortfall"):return false
    if not await capture_folio("03-cut.png",proof):return false
    if not await click("design-view-stage",true):return false
    for i in 8:await process_frame
    var fill:=node("preview-crowd") as OptionButton
    var sky:=node("preview-weather") as OptionButton
    await choose_study(fill,1)
    await choose_study(sky,2)
    if not fallback:
        var back:=node("design-venue-reset") as Button
        var other:=(selector.selected+1)%6
        await choose_study(selector,other)
        if not check(not back.disabled and proof.get_meta("other_ground") and proof.get_meta("preview_venue")!=actual and
            choose("Other ground","Другая арена") in caption.text and "25%" in caption.text,"Wrong reference"):return false
        if not await capture_folio("04-compare.png",back):return false
        if not await click("design-venue-reset",true):return false
        for i in 6:await process_frame
        if not check(back.disabled and selector.has_focus() and not proof.get_meta("other_ground") and
            proof.get_meta("preview_venue")==actual and proof.get_meta("weather_study")==2,"Did not return focus or ground"):return false
        if flags.has("--move"):
            await choose_study(selector,other)
            if not check(dates.item_count>=2 and actual=="compact-english" and "1–10" in exact.text,"No farewell date"):return false
            await choose_study(dates,1)
            if not check(proof.get_meta("fixture_id")==dates.get_item_metadata(1) and not proof.get_meta("other_ground")
                and proof.get_meta("preview_venue")=="modern-arena" and "Wharf Park" in caption.text and
                "1–16" in exact.text and "25%" in caption.text and selector.selected==1,"New ground missing "+exact.text):return false
            if not await capture_folio("05-new-home.png",exact):return false
            await choose_study(dates,0)
    if not check(proof.get_meta("preview_venue")==actual and proof.get_meta("weather_study")==2 and
        "25%" in caption.text and proof.get_meta("missing_holders")==missing and
        proof.get_global_rect().encloses(caption.get_global_rect()),"Forecast displaced after study"):return false
    if not await capture_folio("06-set.png",exact):return false
    if not await click("design-inspect",true):return false
    for i in 8:await process_frame
    if not check(proof.get_window()!=root and proof.get_meta("preview_venue")==actual and
        caption.is_visible_in_tree() and proof.get_global_rect().encloses(caption.get_global_rect()) and
        "25%" in caption.text and (missing==0 or choose("Short by","Не хватает") in caption.text),
        "Lost a warning in the large window"):return false
    var escape:=InputEventKey.new()
    escape.keycode=KEY_ESCAPE
    escape.pressed=true
    root.push_input(escape)
    for i in 6:await process_frame
    if not check(proof.get_window()==root and node("design-inspect").has_focus(),"Did not return to the same sketch"):return false
    var book:=await read_pointer_save()
    if not check(not book.is_empty() and before.Transactions==book.Transactions and
        before.Choreographies==book.Choreographies and before.StandDesigns==book.StandDesigns and
        before.CurrentDate==book.CurrentDate,"Preview changed a record"):return false
    if not await reload_career() or not await click("nav-culture",true):return false
    for i in 8:await process_frame
    proof=node("design-sector-proof")
    if not check(proof.get_meta("preview_venue")==actual and not proof.get_meta("other_ground") and
        proof.get_meta("fixture_id")==id,"Wrong date after reload"):return false
    print("GODOT WORKSHOP GROUND PASS ",root.size," ",actual," missing=",missing," fallback=",fallback)
    return true

func choose_study(menu:OptionButton,index:int)->void:
    menu.select(index)
    menu.item_selected.emit(index)
    for i in 6:await process_frame
