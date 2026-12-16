extends "phase8_society_route.gd"

func ticket(day: String) -> bool:
    var menu := node("society-history") as OptionButton
    if not check(menu!=null,"Missing hall visits"):return false
    for i in menu.item_count:
        if menu.get_item_text(i).begins_with(day):
            menu.select(i)
            menu.item_selected.emit(i)
            for tick in 5:await process_frame
            return true
    return check(false,"Lost ticket "+day)

func run() -> void:
    var dir := "terrace-section-friend-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Unsafe meeting slot"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing main menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Mikhail Orlov") or not await sections():return
    for date in ["20260710","20260718"]:
        if not await click("society-date-"+date,true) or not await click("society-buy",true):return
    if not await click("campaign-advance-fixture",true) or not await sections() or not await ticket("10.07"):return
    if not check(node("section-contact-empty")!=null,"People are already at football"):return
    if not await capture("01-other-stand.png") or not await click("campaign-advance-day",true):return
    if not await sections() or not await ticket("10.07"):return
    var people := node("section-contact") as OptionButton
    if not check(people!=null and people.item_count>=2,"Missing choice of contacts"):return
    for i in people.item_count:
        if people.get_item_text(i).begins_with("Elena Sokolova"):
            people.select(i)
            people.item_selected.emit(i)
            break
    if not check(people.text.begins_with("Elena Sokolova") and not node("section-answer").get_meta("shift"),
        "No exchange with a different supporter group"):return
    if not await capture("02-exchange.png") or not await click("section-answer",true):return
    var first := await read_pointer_save()
    if not check(first.FormatVersion==75 and first.PersonalCareer.SectionFriends.size()==1 and
        first.PersonalCareer.Commitments[-1].Hours==2,"Meeting did not cost time"):return
    if not await reload_career() or not await click("campaign-advance-week",true):return
    if not await sections() or not await ticket("18.07"):return
    if not check(node("section-answer")!=null and node("section-answer").get_meta("shift"),"No cross-section invitation"):return
    if not await capture("03-shift.png") or not await click("section-answer",true):return
    var after := await read_pointer_save()
    if not await reload_career() or not await sections() or not await ticket("18.07"):return
    if not check(node("section-contact-filed")!=null and node("section-answer")==null,"Repeated offer after load"):return
    if not await capture("04-filed.png"):return
    var saved := await read_pointer_save()
    var contacts: Array=saved.PersonalCareer.SectionFriends
    if not check(contacts.size()==2 and contacts==after.PersonalCareer.SectionFriends and
        contacts[0].Receipt==contacts[1].Introduction and contacts[0].Contact==contacts[1].Contact and
        contacts[1].Action==saved.PersonalCareer.Activities[-1].RecordId and saved.PersonalCareer.Activities[-1].Hours==3,
        "Broken personal connection"):return
    if OS.get_cmdline_user_args().has("--journal"):
        if not await check_journal(saved.PersonalCareer):return
        print("GODOT SECTION JOURNAL PASS ",choose("EN","RU")," ",root.size," visits=2 entries=6 source=returned purchase=linked")
    print("GODOT SECTION CONTACT PASS ",choose("EN","RU")," ",root.size," visits=2 conversation=2h shift=3h")
    root.close_requested.emit()

func check_journal(career: Dictionary) -> bool:
    if not await click("read-annual",true):return false
    var picker := node("section-year-list") as OptionButton
    var totals := node("section-annual-totals") as Label
    if not check(picker!=null and picker.item_count==6 and totals!=null and "25" in totals.text
        and choose("2 of 2","2 из 2") in totals.text and choose("Joint workshop","Общая смена") in picker.text,
        "Expected two visits, two purchases and both meetings"):return false
    if not await capture("05-year.png") or not await click("section-year-source",true):return false
    var pair: Array=career.SectionFriends
    if not check(node("career-path-detail").get_meta("history_id")==pair[1].Receipt.Value,"Wrong workshop"):return false
    if not await capture("06-journal.png") or not await click("section-action-source",true):return false
    if not check(node("career-path-detail").get_meta("history_id")==pair[1].Action.Value,"Unrelated activity"):return false
    if not await click("read-annual",true) or not await click("section-year-source",true):return false
    if not await click("section-intro-source",true):return false
    if not check(node("career-path-detail").get_meta("history_id")==pair[0].Receipt.Value,"Wrong introduction"):return false
    if not await click("section-ticket-source",true):return false
    if not check(node("society-score").get_meta("match")==pair[0].Match,"Different source ticket"):return false
    if not await capture("07-proof.png") or not await click("career-source-return",true):return false
    if not check(node("career-path-detail").get_meta("history_id")==pair[0].Receipt.Value,"Wrong journal on return"):return false
    if not await click("read-annual",true):return false
    picker=node("section-year-list") as OptionButton
    picker.select(5)
    picker.item_selected.emit(5)
    if not await click("section-year-source",true):return false
    return check(node("career-path-detail").get_meta("history_id")==career.SectionPasses[1].Receipt.Value
        and node("career-path-amount")!=null,"Missing original purchase")
