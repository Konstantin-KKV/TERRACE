extends "phase8_joint_scope_route.gd"

func capacity(before:Dictionary)->bool:
    if "--workshop" in OS.get_cmdline_user_args():return await yard_project(before)
    var funded:bool=before.Interruption.Share!=null
    var seats:=2 if funded else 1
    var key:="7a180000-0000-0115-0000-000000000005"
    if not await click("nav-matchday",true):return false
    if not await click(choose("Bookings, partners and designs for any fixture","Бронь, партнёры и эскизы по матчам"),false,true):return false
    if not await pick_terms("matchday-fixture-picker",key):return false
    for design in before.StandDesigns:
        if not await pick_terms("matchday-layout-picker",design.Id):return false
        var line:=node("home-order-roster") as Label
        var pay:=node("matchday-choreography-commit") as Button
        if not check(line!=null and line.get_meta("yard","")==before.Interruption.Reissued.Value.replace("-","") and
            "Mill Yard" in line.text and choose("paper","бумага") in line.text and pay!=null and pay.disabled,
            "Missing material restriction for "+design.Name):return false
    if not await capture_folio("01-material.png",node("home-order-roster")):return false
    if not await pick_terms("matchday-layout-picker","card-stripes"):return false
    if not check(node("matchday-choreography-commit").disabled and
        choose("more holders","больше людей") in node("home-order-roster").text,"Oversized card display offered"):return false
    if not await pick_terms("matchday-layout-picker","coordinated-flags"):return false
    if not check(node("matchday-choreography-commit").disabled!=funded and before==await read_pointer_save(),
        "Quota or preview changed the campaign"):return false
    if not await capture_folio("02-flags.png",node("home-order-roster")):return false
    if funded:
        if not await click("matchday-choreography-commit",true):return false
        if not await click("campaign-save-command",true) or not await reload_career():return false
        if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
        var after:=await read_pointer_save()
        var shows:Array=after.Choreographies.filter(func(c):return c.FixtureId==key)
        if not check(shows.size()==1 and shows[0].Cost==60 and shows[0].Outcome!=null,"Missing paid display"):return false
        var members:Array=shows[0].Outcome.OrganizerParticipantIds
        var orders:Array=after.MatchdayPlans.filter(func(p):return p.FixtureId==key and p.OrganizationId==before.SelectedOrganizationId)
        print("YARD DATA hands=",members.size()," game plans=",orders.size()," all plans=",before.MatchdayPlans.size(),"->",after.MatchdayPlans.size())
        if not check(members.size()==2 and members[0]!=members[1],"Wrong flag bearers after load"):return false
        if not check(orders.is_empty(),"Unexpected second payment for a matchday plan"):return false
        if not check(after.StandDesigns==before.StandDesigns,"Prior artwork changed"):return false
    print("GODOT MILL YARD PASS ",choose("EN","RU")," places=",seats," paid=",funded)
    return true

func yard_project(before:Dictionary)->bool:
    if not await click("nav-culture",true):return false
    if not find_button("workshop-review-saved-design",true):
        if not await click("design-projects",true):return false
        var projects:=current_scene.find_child("project-register",true,false) as Window
        var opener:=node("project-open") as Button
        if not check(projects!=null and opener!=null and not opener.disabled,"Missing workshop project"):return false
        opener.grab_focus()
        for i in 6:await process_frame
        for down in [true,false]:
            var event:=InputEventKey.new()
            event.keycode=KEY_ENTER
            event.pressed=down
            projects.push_input(event)
            await process_frame
        for i in 12:await process_frame
    var quote:=node("design-print-deadline") as Label
    if not check(quote!=null and quote.get_meta("yard_refusal",false) and "Mill Yard" in quote.text,
        "Material warning is missing from the workshop"):return false
    var warning:String=node("design-sector-proof").get_meta("site_warning","")
    var label:=node("design-preview-fill") as Label
    if not check(not warning.is_empty() and warning in label.text and warning in quote.text,
        "Ground rules differ between the rehearsal and the order"):return false
    if not await capture_folio("01-proof.png",node("design-sector-proof")):return false
    var prep:=node("workshop-order-window") as Label
    if not check(prep!=null and "Mill Yard" in prep.text and not choose("Start by","Начать до") in prep.text,
        "An ineligible cut has a conflicting print deadline"):return false
    if not await capture_folio("01-draft.png",quote):return false
    if not await click("workshop-review-saved-design",true):return false
    var paper:=node("home-order-roster") as Label
    if not check(paper!=null and "Mill Yard" in paper.text and node("matchday-choreography-commit").disabled,
        "Workshop review and the venue disagree"):return false
    if not await capture_folio("02-order.png",paper):return false
    if not check(before==await read_pointer_save(),"Review changed or paid for a drawing"):return false
    print("GODOT YARD WORKSHOP PASS ",choose("EN","RU"))
    return true
