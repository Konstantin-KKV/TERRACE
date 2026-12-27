extends "phase8_gate_review.gd"

func capacity(before:Dictionary)->bool:
    var unplayed:Array=before.MatchdayPlans.filter(func(p):return p.OrganizationId==before.SelectedOrganizationId and p.get("Outcome")==null)
    if not check(unplayed.size()==1,"Expected the next paid home game"):return false
    var id:String=unplayed[0].FixtureId.replace("-","")
    if not await click("nav-matchday",true):return false
    var found:=false
    for b in node("fixture-binding").find_children("*","Button",true,false):
        if b.get_meta("fixture_id","")==id:
            found=true
            if not b.button_pressed and not await click_button(b):return false
            break
    if not check(found,"Next paid date missing"):return false
    if not await click("matchday-open-rehearsal",true):return false
    var quote:=node("chant-quote") as Label
    var motif:=node("chant-motif") as OptionButton
    var cost:=node("chant-prepare") as Button
    var offer:=node("chant-proposal") as Button
    if not check(quote!=null and motif!=null and motif.selected==0 and quote.get_meta("suggestion")=="two-ends-echo" and
            quote.get_meta("suggested_pair") and "20" in cost.text and offer!=null and offer.is_visible_in_tree() and
            "60" in offer.text and choose("home end","домашней трибуны") in quote.text and
            "Red Stars" in (node("chant-feedback") as Label).text,"Past singing did not suggest a feasible change or overwrote the current draft"):return false
    if not await capture_folio("01-suggestion.png",offer) or not await click("chant-proposal",true):return false
    var pair:=node("chant-pairs") as CheckBox
    if not check(motif.selected==1 and pair.button_pressed and "60" in cost.text and not offer.visible,
        "Pair terms lost before checkout"):return false
    if not await capture_folio("02-rehearsal.png",cost) or not await click("campaign-save-command",true):return false
    var draft:=read_slot()
    if not check(before.Transactions==draft.Transactions and before.ChantPlans==draft.ChantPlans and before.History==draft.History,
            "Preview spent cash or started a rehearsal"):return false
    var manual:=OS.get_cmdline_user_args().has("--manual")
    if manual:
        motif.select(0)
        motif.item_selected.emit(0)
        await process_frame
        if not check(not pair.button_pressed and "20" in cost.text and offer.visible,"Manual choice lost"):return false
    if not await click("chant-prepare",true) or not await click("campaign-save-command",true):return false
    var paid:=read_slot()
    var booked:Dictionary=paid.ChantPlans.back()
    var amount:=20 if manual else 60
    if not check(booked.FixtureId==unplayed[0].FixtureId and booked.Cost==amount and
            booked.MotifId==("north-bank-pulse" if manual else "two-ends-echo") and
            paid.Transactions.size()==before.Transactions.size()+1 and paid.Transactions.back().Amount==-amount,
            "Wrong amount, date or charge count"):return false
    if not await reload_career():return false
    for i in 6:
        if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
        var state:=read_slot()
        var sung:Dictionary=state.ChantPlans.filter(func(c):return c.Id==booked.Id)[0]
        if sung.get("Outcome")==null:continue
        if not check(sung.Outcome.Voices.size()==2 and sung.Outcome.CrowdIntensity>0 and
            state.Transactions.filter(func(t):return t.Id==booked.TransactionId).size()==1,"Lost song or duplicate receipt"):return false
        print("GODOT REHEARSAL CHOICE PASS ",choose("EN","RU")," paid=",amount," voices=",sung.Outcome.Voices.size())
        return true
    return check(false,"The paid performance never took place")
