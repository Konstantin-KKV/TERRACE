extends "phase8_gate_review.gd"

func contribution(before:Dictionary)->bool:
    var alone:=OS.get_cmdline_user_args().has("--independent")
    var who:String=before.PersonalCareer.CharacterId.Value
    var vote:Dictionary=before.ClubTransitions[0].Boycotts[0]
    var game:String=vote.FixtureId.Value
    if not check(vote.Approved and vote.Pledged.size()==2 and before.PersonalCareer.Trips[0].Cost==20,"Missing vote and paid card entry"):return false
    if not await click("post-"+game,true):return false
    if not check(node("boycott-stay")!=null and node("boycott-independent")!=null and
        "Fan ID" in node("boycott-personal-terms").text,"No credentialled reply"):return false
    if not check(node("fan-id")==null and node("fan-id-issued")!=null and
        choose("Fan ID issued","Fan ID оформлен") in node("fan-id-issued").text and "North Stand Collective" in node("fan-id-issued").text,
        "Missing credential payer or language"):return false
    if not await capture_folio("01-choice.png",node("career-fixture-page")):return false
    if not await click("boycott-independent" if alone else "boycott-stay",true):return false
    var filed:=await read_pointer_save()
    var choice:Dictionary=filed.PersonalCareer.Trips[0].Pledge
    if not check(filed.FormatVersion==156 and choice.Alone==alone and choice.Vote==vote.RecordId and
        filed.Transactions==before.Transactions and filed.ClubTransitions==before.ClubTransitions,
        "An individual reply altered the vote or cash"):return false
    if not await reload_career() or not await click("post-"+game,true):return false
    if not check(node("boycott-stay")==null and node("boycott-independent")==null and
        node("boycott-personal-reply")!=null,"Missing choice on reload"):return false
    if not await capture_folio("02-reply.png",node("career-fixture-page")):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true) or not await reload_career():return false
    var end:=read_slot()
    var actual:Dictionary=end.ClubTransitions[0].Boycotts[0]
    var signed:Dictionary=actual.Result
    var party:Array=end.MatchdayPlans.filter(func(p):return p.OrganizationId==before.SelectedOrganizationId and p.FixtureId==game)
    var marks:Array=end.PassportStamps.filter(func(t):return t.FixtureId==game and t.CharacterId==who)
    var count:=1 if alone else 2
    if not check(actual.Pledged==vote.Pledged and signed.Participation.size()==count and signed.AccessSimplified!=alone and
        signed.Participation.any(func(c):return c.Value==who)!=alone and party.size()==1 and
        party[0].Outcome.AttendeeIds.size()==1 and not party[0].Outcome.AttendeeIds.has(who) and
        end.PersonalCareer.Trips[0].Result==(0 if alone else 7) and marks.size()==(1 if alone else 0) and
        (not alone or marks[0].OrganizationId==null) and end.Transactions.all(func(t):return t.Category!="Personal: Ticket refund"),
        "Attendance, protest or credential outcome drift"):return false
    if not await click("read-personal-profile",true) or not await click("profile-home-books",true):return false
    var line:=node("home-date-"+game) as Label
    if not check(line!=null and int(node("home-book-summary").get_meta("attended"))==marks.size() and
        (alone or choose("Chose to stay away","Решение не идти") in line.text),"Profile confused absence and denial"):return false
    if not await capture_folio("03-history.png",node("home-book-season")):return false
    if OS.get_cmdline_user_args().has("--gate-stand") and not await stand_gate(false,alone):return false
    if OS.get_cmdline_user_args().has("--review") and not await gate_review(false,alone):return false
    print("GODOT BOYCOTT CHOICE PASS ",choose("EN","RU")," ",root.size," inside=",marks.size()," abstain=",count," group=1 reload=2")
    return true
