extends "phase8_study_match_route.gd"

var examined:=false

# Exercise the existing lesson before, through and after its single real payment.
func progress(step:int,done:=false)->bool:
    if not await super.progress(step,done):return false
    if step!=3 or examined:return true
    examined=true
    var ordinary:=named("matchday-book-in-details-home-banner") as Button
    var pay:=named("matchday-choreography-commit") as Button
    if not need(ordinary!=null and not ordinary.is_visible_in_tree() and pay.is_visible_in_tree()
        and "72" in pay.text,"Workshop exposes another purchase"):return false
    if not await use("study-locate") or not need(root.gui_get_focus_owner()==pay,"Wrong payment target"):return false
    if not await shot("03a-payment",named("home-order-sheet")):return false
    if not await use("order-crew-preview"):return false
    sheet=current_scene.find_child("run-desk",true,false) as Window
    if not need(sheet!=null and sheet.visible,"Missing prepayment forecast"):return false
    if not await check_frame("03b-forecast",3,72,24):return false
    var source:=named("run-source")
    var design:=str(source.get_meta("design",""))
    if not need(source.get_meta("quoted",false) and not source.has_meta("order")
        and design.length()==36 and source.get_meta("revision")==1 and
        not named("run-review").is_visible_in_tree() and not named("run-apply").is_visible_in_tree(),
        "Not a read-only unpaid revision"):return false
    if not await tap("close",true) or not await super.progress(3):return false
    if not await use("order-all-bookings") or not need(ordinary.is_visible_in_tree() and not ordinary.disabled
        and not named("order-all-bookings").is_visible_in_tree(),"Ordinary booking lost"):return false
    if not await use("home-order-defer") or not await super.progress(3):return false
    var unpaid:=await exit_match(3)
    if not need(unpaid.get("Choreographies",[]).is_empty() and unpaid.get("MatchdayPlans",[]).is_empty()
        and unpaid.StandDesigns.size()==1 and unpaid.StandDesigns[0].Id==design
        and unpaid.Transactions.filter(func(t):return t.Amount<0).is_empty(),
        "A preview or deferral cost money"):return false
    if not await start_match(true,3) or not await use("nav-culture"):return false
    if not await select_revision(local("Three stripes","Три полосы")):return false
    if not await use("workshop-review-saved-design") or not await super.progress(3):return false
    print("P9 UNPAID ORDER CHECK ",root.size," ",local("EN","RU"))
    return true
