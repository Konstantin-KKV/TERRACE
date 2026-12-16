extends "phase73_balance_route.gd"

# Century output from Directory_club_pages_preserve_exact_results_across_long_careers.
func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var club:String=before.Organizations.filter(func(o):return o.Id==owner)[0].ClubId
    var records:Array=before.History.filter(func(h):return h.Type=="FixtureResult" and h.RestrictedTo==null and club in h.RelatedEntityIds)
    if not check(records.size()==600 and records.front().Date=="2026-07-10" and records.back().Date=="2125-09-18","Wrong century"):return false
    if not await click("nav-records",true) or not await click("read-newspaper",true) or not await click("news-directory",true):return false
    if not await click("profile-Club",true):return false
    var years:=node("profile-year") as OptionButton
    if not check(years!=null and years.item_count==101 and years.get_item_id(1)==2125 and years.get_item_id(100)==2026
        and node("profile-totals")==null and visible_ids()==ids(records.slice(-3)),"Not the latest public page"):return false
    if not await capture("01-century.png"):return false
    if not await click("profile-open-year-2026",true):return false
    for frame in 5:await process_frame
    var won:=0
    var tied:=0
    var lost:=0
    var scored:=0
    var against:=0
    for fixture in before.Fixtures:
        if fixture.Date.left(4)!="2026" or club not in [fixture.HomeClubId,fixture.AwayClubId]:continue
        var home:bool=fixture.HomeClubId==club
        var us:int=int(fixture.Result.HomeGoals if home else fixture.Result.AwayGoals)
        var them:int=int(fixture.Result.AwayGoals if home else fixture.Result.HomeGoals)
        scored+=us
        against+=them
        if us>them:won+=1
        elif us<them:lost+=1
        else:tied+=1
    var totals:="2026   /   "+choose("W %d   D %d   L %d   /   Goals %d–%d","В %d   Н %d   П %d   /   Мячи %d–%d")%[won,tied,lost,scored,against]
    var label:=node("profile-totals") as Label
    if not check(label!=null and label.text==totals and visible_ids()==ids(records.slice(3,6))
        and node("profile-prev")==null,"Incorrect totals or result sources "+totals):return false
    if not await capture("02-year.png") or not await click("profile-next",true):return false
    if not check(visible_ids()==ids(records.slice(0,3)) and node("profile-next")==null and
        (node("profile-year") as OptionButton).get_selected_id()==2026,"Year boundary changed"):return false
    if not await capture("03-earliest.png"):return false
    if not await click("profile-open-year-2125",true):return false
    years=node("profile-year") as OptionButton
    if not check(years.get_selected_id()==2125 and visible_ids()==ids(records.slice(-3)),"The newest year is inaccessible"):return false
    years.select(100)
    years.item_selected.emit(100)
    for frame in 5:await process_frame
    if not check(visible_ids()==ids(records.slice(3,6)),"Year selection did not reset the page"):return false
    if not await click("profile-next",true):return false
    var source:=str(records.front().Id).replace("-","")
    if not await click("profile-source-"+source,true):return false
    if not check(str(node("archive-open-document").get_meta("history_id","")).replace("-","")==source,"Wrong earliest receipt"):return false
    if not await capture("04-source.png"):return false
    print("GODOT PUBLIC YEARS PASS ",choose("EN","RU")," ",root.size," years=100 results=600 retained=6 pages=2 source=1")
    return true

func visible_ids()->Array:
    var actual:=[]
    for link in current_scene.find_children("profile-source-*","Button",true,false):
        if link.is_visible_in_tree():actual.append(str(link.name).trim_prefix("profile-source-"))
    actual.sort()
    return actual

func ids(records:Array)->Array:
    var expected:=records.map(func(h):return str(h.Id).replace("-",""))
    expected.sort()
    return expected
