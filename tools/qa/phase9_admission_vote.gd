extends "phase8_sponsor_register.gd"

func in_archive(key:String,code:String)->bool:
    if not await click(key,true):return false
    for frame in 20:await process_frame
    var ledger:=platform_control("archive-selected-detail") as Label
    if not check(ledger and "Nikita" in ledger.text,"Wrong source record from "+key):return false
    if not check(code in ledger.text.to_lower(),"Wrong file "+ledger.text):return false
    return await capture("04-receipt.png")

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    if not await click("nav-group",true) or not await click("read-admissions",true):return false
    for frame in 10:await process_frame
    if not await capture("01-roll.png"):return false
    var decline:=choose("declined","отклоня")
    if "--none" in flags:
        if not check(platform_control("assembly-recruitment-list")==null and platform_control("admission-next")==null
            and platform_control("assembly-admit-member")==null,"Empty register has stale commands"):return false
        if not await in_archive("admission-last-record",decline):return false
        return check(before==await read_pointer_save(),"Reading the last refusal changed the file")
    var people:=platform_control("assembly-recruitment-list") as ItemList
    var file:=platform_control("application-notes") as ScrollContainer
    var profile:=platform_control("assembly-candidate-grounds") as Label
    var title:=platform_control("admission-name") as Label
    var advice:=platform_control("admission-next") as Label
    var page:=platform_control("campaign-scroll") as ScrollContainer
    var portrait:=platform_control("admission-portrait") as TextureRect
    if not check(file and title and advice and people and profile and portrait and portrait.texture and "Nikita" in title.text
        and choose("Candidate","Кандидат").to_lower() in title.text.to_lower(),"No pending dossier"):return false
    if "--source" in flags:
        if not await in_archive("admission-nomination-record",choose("candidate","кандидат")):return false
        return check(before==await read_pointer_save(),"Reviewing nomination changed slot")
    var leader: String = before.Organizations.filter(func(o):return o.Id==before.SelectedOrganizationId)[0].LeaderId
    var signer:String
    if "--many" in flags:
        var people_count:=platform_control("assembly-sponsor-list") as ItemList
        if not check(people_count.item_count==200 and "Member 003" not in profile.text and
            "Member 200" in profile.text and profile.text.count("Peters")==40,"Not public ties only"):return false
        var earlier:=page.scroll_vertical
        file.grab_focus()
        await roll_key(KEY_PAGEDOWN)
        if not check(file.scroll_vertical>0 and page.scroll_vertical==earlier,"Can't scroll facts separately"):return false
        await roll_key(KEY_END)
        if not check(file.get_global_rect().end.y+1>=profile.get_global_rect().end.y and page.scroll_vertical==earlier,"Last tie partly lost"):return false
        if not await capture("02-last-tie.png"):return false
        people.grab_focus()
        await roll_key(KEY_END)
        if not check(people.is_selected(people.item_count-1) and "Nikita" not in title.text and file.scroll_vertical==0
            and platform_control("assembly-sponsor-list")==null,"Next applicant inherited decision or scroll"):return false
        await roll_key(KEY_HOME)
        if not check(people.is_selected(0) and "Nikita" in title.text,"Home did not restore applicant"):return false
        if not await search_for("003"):return false
        var hint:=platform_control("assembly-sponsor-tie") as Label
        if not check(choose("no known","не подтверждено") in hint.text,"Private tie affected forecast"):return false
        if not await search_for("200") or not await click("assembly-vouch",true):return false
        signer="34000000-0000-0000-0000-000000000200"
    else:
        signer=before.MembershipCandidacies[0].Recommendation.CharacterId
    for frame in 7:await process_frame
    if not check(platform_control("admission-signature-record") and (choose("trust in the leader","доверие поручителя") in advice.text)==(signer!=leader)
        and not (platform_control("assembly-admit-member") as Button).disabled,"Refusal consequence wrong "+advice.text):return false
    if not await capture("03-signed.png"):return false
    if "--word" in flags:
        if not await in_archive("admission-signature-record",choose("recommended","поруч")):return false
        return check(before==await read_pointer_save(),"Reviewing signature changed the campaign")
    var accept:="--yes" in flags
    if not await click("assembly-admit-member" if accept else "assembly-decline-member",true):return false
    var after:=await read_pointer_save()
    var bid:Dictionary=after.MembershipCandidacies[0]
    if not check(bid.Status==(1 if accept else 2) and bid.ResolutionHistoryId!=null and
        after.Transactions==before.Transactions and after.CurrentDate==before.CurrentDate,"Decision took money or lost resolution"):return false
    var links:Array=after.Relationships.filter(func(r):return r.From==signer and r.To==leader)
    var old:Array=before.Relationships.filter(func(r):return r.From==signer and r.To==leader)
    if accept or signer==leader:
        if not check(links==old,"Spurious refusal"):return false
    elif not check(links.size()==1 and int(links[0].Trust)==(int(old[0].Trust) if old else 0)-8,"Wrong loss of trust"):return false
    if not await reload_career() or not check(after==await read_pointer_save(),"Resolution not durable"):return false
    if not await click("nav-group",true) or not await click("read-admissions",true):return false
    if not await in_archive("admission-last-record",choose("admitted","теперь") if accept else decline):return false
    print("BID CHOICE ",signer," leader=",signer==leader," accept=",accept)
    return check(after==await read_pointer_save(),"Reading a verdict changed the campaign")
