extends "phase73_balance_route.gd"

func ballot_option(id: String, index: int) -> bool:
    var picker := node(id) as OptionButton
    if not check(picker != null and picker.is_visible_in_tree() and index < picker.item_count, "Missing option " + id): return false
    if picker.selected == index: return true
    picker.grab_focus()
    await step(KEY_SPACE)
    var popup := picker.get_popup()
    if not check(popup.visible,"Cannot open " + id): return false
    for i in picker.item_count:
        if popup.get_focused_item() == index: break
        await step(KEY_DOWN if popup.get_focused_item() < index else KEY_UP)
    if not check(popup.get_focused_item() == index, "Wrong popup item for " + id): return false
    await step(KEY_ENTER)
    for frame in 4: await process_frame
    # Changing a career contract rebuilds its chooser during the signal.
    var active:=node(id) as OptionButton
    return check(active!=null and active.selected==index,"Failed choosing "+id)

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var person:String=before.PersonalCareer.CharacterId.Value
    var amount:=6 if OS.get_cmdline_user_args().has("--deep") else 2
    var card:=OS.get_cmdline_user_args().has("--join")
    var single:=20.46 if amount==6 else 18.60
    var paid:=single-1.86 if card else single
    var options:Array=before.MatchdayPlans.filter(func(p):return p.OrganizationId==owner and p.OptionId=="home-banner" and p.Outcome==null)
    if not check(options.size()==1,"Missing paid display"):return false
    var game:String=options[0].FixtureId
    var vote:=OS.get_cmdline_user_args().has("--instruction")
    if vote:
        if not await click("campaign-career-mode",true) or not await click("read-personal-profile",true):return false
        if not await click("profile-tab-2",true) or not await ballot_option("self-topic",8):return false
        if not await ballot_option("self-view",0) or not await ballot_option("self-audience",2):return false
        if not await click("self-instruct",true) or not await click("self-confirm-view",true):return false
        if not await click("campaign-career-mode",true):return false
    if not await click("nav-matchday",true):return false
    var terms:=node("home-price-terms") as Label
    if not check(terms!=null and terms.get_theme_color("font_color").get_luminance()>0.45 and "90" in terms.text and node("home-price-2")!=null and node("home-price-6")!=null,
        "Missing both proposals or proof rule"):return false
    if vote and not check(choose("your vote for","ваш голос за") in (node("home-price-6") as Button).text,"Missing vote in price terms"):return false
    if not await capture_folio("00-ground.png",node("fixture-poster")):return false
    if not await capture_folio("01-vote.png",terms) or not await click("home-price-"+str(amount),true):return false
    var tally:=node("home-price-response") as Label
    if not check(tally!=null and ("7" if vote else "6") in tally.text and "4" in tally.text and node("home-price-2")==null,
        "Missing count or duplicate vote"):return false
    if not await capture_folio("02-pending.png",tally):return false
    var waiting:=await read_pointer_save()
    var filed:Dictionary=waiting.MatchdayPlans.filter(func(p):return p.Id==options[0].Id)[0].AdmissionVote
    if not check(waiting.FormatVersion==(215 if vote else 155) and filed.Reply==null and filed.Ballot.size()==7 and
        filed.Ballot.all(func(v):return v.Person.Value!=person or v.Supports==vote) and waiting.Transactions==before.Transactions,
        "Private signature, bill or early letter"):return false
    if not await reload_career() or not await click("campaign-advance-day",true) or not await click("nav-matchday",true):return false
    tally=node("home-price-response") as Label
    var reply:=choose("Club agreed","Клуб согласился") if amount==2 else choose("Club declined","Клуб отказал")
    if not check(tally!=null and reply in tally.text and node("home-price-6")==null,"Wrong answer"):return false
    if not await capture_folio("03-letter.png",tally):return false
    if not await click("home-price-minutes",true):return false
    for frame in 5:await process_frame
    var letter:=node("archive-selected-detail") as Label
    if not check(letter!=null and reply in letter.text and node("archive-payment-"+str(options[0].TransactionId).replace("-",""))!=null,
        "Letter has no link to original paid display"):return false
    if not await capture_folio("03a-archive.png",letter):return false
    if not await click("campaign-career-mode",true) or not await click("post-"+game,true):return false
    if not check((node("home-price-published")!=null)==(amount==2),"Price without consent"):return false
    if card and not await click("home-book-join",true):return false
    var price:=node("trip-HomeTicket") as Button
    var printed:=str(snappedf(paid,0.01))
    if not check(price!=null and choose(printed,printed.replace(".",",")) in price.text,"Wrong price on ticket"):return false
    if not await capture_folio("04-buy.png",node("career-fixture-page")) or not await click_button(price):return false
    var bought:=await read_pointer_save()
    var sales:Array=bought.Transactions.filter(func(t):return t.Category=="Personal: Home ticket" and t.Source==person)
    if not check(sales.size()==1 and abs(sales[0].Amount+paid)<0.001 and bought.PersonalCareer.Trips.size()==1 and
        bought.PersonalCareer.Trips[0].TransactionId==sales[0].Id,"Sale and charged price disagree"):return false
    if not await reload_career() or not await click("campaign-advance-week",true):return false
    var end:=await read_pointer_save()
    if not check(end.History.filter(func(h):return h.Type=="HomePriceReply").size()==1 and
        end.PassportStamps.filter(func(t):return t.CharacterId==person and t.FixtureId==game).size()==1 and
        end.Transactions.filter(func(t):return t.Category=="Personal: Home ticket" and t.Source==person)==sales,
        "Lost attendance or duplicated ticket"):return false
    print("GODOT HOME PRICE PASS ",choose("EN","RU")," ",root.size," reduction=",amount," cents=",roundi(paid*100)," visits=1 reload=2")
    return true
