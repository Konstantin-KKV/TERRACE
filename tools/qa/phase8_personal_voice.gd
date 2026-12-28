extends "phase8_welcome_route.gd"

func contribution(before:Dictionary)->bool:
    var join:bool="--join" in OS.get_cmdline_user_args()
    var who:String=before.PersonalCareer.CharacterId.Value
    var ticket:Dictionary=before.PersonalCareer.Trips[0]
    var game:String=ticket.FixtureId.Value
    if not await click("post-"+game,true):return false
    var terms:=platform_control("voice-terms") as Label
    if not check(terms!=null and "North Stand Collective" in terms.text and "1" in terms.text and "2" in terms.text,
        "Expected an individual choice on a booked chorus"):return false
    if not await capture_folio("01-terms.png",terms) or not await click("voice-listen",true):return false
    var quiet:=await read_pointer_save()
    var notes:Array=quiet.History.filter(func(h):return h.Type=="ListenFromStand")
    if not check(quiet.FormatVersion==289 and quiet.Transactions==before.Transactions and quiet.MatchdayPlans==before.MatchdayPlans and
        quiet.ChantPlans==before.ChantPlans and notes.size()==1 and notes[0].RestrictedTo==[] and
        quiet.PersonalCareer.Trips[0].Voice.Chorus.Value==before.ChantPlans[0].Id,"Wrong privacy, payment or rehearsal"):return false
    if not await reload_career() or not await click("post-"+game,true):return false
    if not check(platform_control("voice-join")!=null and platform_control("voice-listen")==null,"Choice lost after load"):return false
    if join and not await click("voice-join",true):return false
    if not await capture_folio("02-choice.png",platform_control("voice-resumed" if join else "voice-join")):return false
    if not await click("campaign-advance-week",true):return false
    var after:=await read_pointer_save()
    var stamps:Array=after.PassportStamps.filter(func(t):return t.FixtureId==game and t.CharacterId==who)
    var receipt:Dictionary=after.ChantPlans[0].Outcome
    var party:Dictionary=after.MatchdayPlans.filter(func(p):return p.OrganizationId==before.SelectedOrganizationId and p.FixtureId==game)[0]
    if not check(party.Outcome.AttendeeIds.size()==2 and who in party.Outcome.AttendeeIds and stamps.size()==1 and
        stamps[0].OrganizationId==before.SelectedOrganizationId and after.PersonalCareer.Trips[0].Id==ticket.Id and
        receipt.Performance==(2 if join else 1) and receipt.Voices.size()==(2 if join else 1) and
        (who in receipt.Voices)==join,"Attendance and singing are being conflated"):return false
    if not await reload_career() or not await click("read-career-path",true) or not await click("career-path-Matches",true):return false
    if not await welcome_entry(notes[0].Id):return false
    if join and not await welcome_entry(after.History.filter(func(h):return h.Type=="RejoinChorus")[0].Id):return false
    var result:=platform_control("voice-result") as Label
    if not check(result!=null and (("2/2" if join else "1/2") in result.text) and
        result.get_meta("source")==receipt.HistoryId.replace("-","") and str(int(receipt.CrowdIntensity))+"/100" in result.text,
        "Journal and chorus receipt disagree"):return false
    print("PERSONAL-VOICE ",receipt.Voices.size()," of ",party.Outcome.AttendeeIds.size()," intensity ",receipt.CrowdIntensity)
    return await capture_folio("03-history.png",platform_control("career-path-events"))
