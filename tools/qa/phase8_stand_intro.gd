extends "phase8_platform_route.gd"

func show_stand(title:String)->bool:
    var picker:=platform_control("career-group") as OptionButton
    if not check(picker!=null,"Missing group selector"):return false
    for i in picker.item_count:
        if picker.get_item_text(i)!=title:continue
        picker.select(i)
        picker.item_selected.emit(i)
        for frame in 6:await process_frame
        return check(platform_control("career-group").text==title,"Different organization")
    return check(false,"No such group")

func contribution(before:Dictionary)->bool:
    var both:=not OS.get_cmdline_user_args().has("--miss")
    var who:String=before.PersonalCareer.CharacterId.Value
    var lead:="30000000-0000-0000-0000-000000000001"
    var witness:="career-home-witness-"+lead
    if not await click("read-membership",true):return false
    if not await show_stand("Railway Terrace Group"):return false
    var peer:=platform_control("career-group-profile") as Label
    if not check(peer!=null and choose("station cafe","привокзального кафе") in peer.text and
        platform_control(witness)==null and platform_control("career-admission-terms")==null,
        "An unrelated council inherited the other group's witness or terms"):return false
    if not await capture_folio("01-cafe.png",peer):return false
    if not await show_stand("North Stand Collective"):return false
    var ours:=platform_control("career-group-profile") as Label
    if not check(ours!=null and choose("north stand","северной трибуной") in ours.text and
        (platform_control(witness)!=null)==both and platform_control("career-admission-terms")!=null,
        "Missing public profile or wrong shared admission"):return false
    if not await capture_folio("02-group.png",ours):return false
    if not await click("person-MeetSupporter-"+lead,true):return false
    if not await click("role-Apply-",true,true):return false
    if both:
        var signed:=platform_control(witness) as Label
        if not check(signed!=null and choose("Spoke","Уже общались") in signed.text and "17" in signed.text and "24" not in signed.text,"Missing conversation"):return false
        if not await capture_folio("03-contact.png",signed):return false
    if not await click("person-SeekSponsor-"+lead,true):return false
    var applied:=await read_pointer_save()
    var bid:Dictionary=applied.MembershipCandidacies.filter(func(b):return b.CharacterId==who)[0]
    if not check(applied.FormatVersion==(267 if both else 266) and
        bid.Refusals.size()==(0 if both else 1) and (bid.get("Home")!=null)==both and
        applied.PersonalCareer.Commitments.size()==before.PersonalCareer.Commitments.size()+3 and
        applied.Transactions==before.Transactions, "Meeting and recommendation records disagree"):return false
    if not await reload_career() or not check(applied==await read_pointer_save(),"Changed after loading"):return false
    if not await click("campaign-advance-week",true) or not await click("read-membership",true):return false
    var settled:=await read_pointer_save()
    var result:Dictionary=settled.MembershipCandidacies.filter(func(b):return b.Id==bid.Id)[0]
    if not check(result.Status==(1 if both else 2) and (platform_control("career-home-reference")!=null)==both and
        result.get("Home")==bid.get("Home"), "Wrong admission or lost evidence"):return false
    if not await capture_folio("04-decision.png",platform_control("career-group")):return false
    print("REGISTERS shared=",both," status=",result.Status)
    return true
