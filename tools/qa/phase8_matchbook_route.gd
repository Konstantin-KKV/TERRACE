extends "phase8_self_route.gd"

func run()->void:
    var profile:="terrace-report-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var reverse:=OS.get_cmdline_user_args().has("--return")
    var query:=choose("Lugansk","Луганськ") if reverse else choose("Donetsk","Донецк")
    var origin:=702658 if reverse else 709717
    var venue:=703448 if reverse else 702550
    var number:=14941 if reverse else 14828
    var other:=14828 if reverse else 14941
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new") or not await career_open("Aida Karimova"):return
    if not await click("read-personal-profile",true):return
    if not await fill_field("career-citizenships","East; West") or not await click("career-identity-save",true):return
    if not await click("profile-tab-1",true) or not await fill_field("self-birth",query):return
    if not check(not node("self-birth-index").button_pressed,"Birthplace linked without consent"):return
    if not await click("self-birth-index",true) or not await option("self-politics",2 if reverse else 1):return
    if not await capture_folio("01-birth.png",node("self-birth")) or not await click("self-commit",true):return
    var initial:=await read_pointer_save()
    var card:Dictionary=initial.PersonalCareer.Descriptions[0].Description
    if not check(initial.FormatVersion==119 and card.Birthplace==query and card.BirthCity.Value.ends_with(str(origin)) and
        not card.SharePlace and not card.SharePolitics and initial.PersonalCareer.Identity.Citizenships==["East","West"],"Invalid birthplace"):return
    if not await reload_career() or not await click("read-city-life",true) or not await click("city-reports",true):return
    if not await fill_field("report-find",query) or not await click("personal-report-"+str(number),true):return
    if not check(node("book-plot").is_visible_in_tree() and "ES-11/4" in node("book-region").text and "UAF" in node("book-town").text,
        "Missing source context"):return
    var field:=node("book-destination") as OptionButton
    if not check(field!=null,"Missing logistics destination"):return
    if not await option("book-destination",field.get_item_index(origin)):return
    if not check(node("book-study").disabled,"Club address accepted as venue"):return
    if not await capture_folio("02-address.png",node("personal-matchbook")):return
    var wrong:=await read_pointer_save()
    if not check(wrong.Transactions==initial.Transactions and wrong.PersonalCareer==initial.PersonalCareer,"Bad destination consumed a class"):return
    if not await option("book-destination",field.get_item_index(venue)) or not await click("book-study",true):return
    if not check(node("book-filed")!=null,"Study did not update atlas"):return
    if not await capture_folio("03-filed.png",node("personal-matchbook")) or not await click("book-match-"+str(other),true):return
    if not check(node("book-blocked")!=null and node("book-study")==null,"Second session same day"):return
    if not await capture_folio("04-reverse.png",node("personal-matchbook")):return
    var paid:=await read_pointer_save()
    if not check(paid.PersonalCareer.Activities.size()==1 and paid.PersonalCareer.Activities[0].ReportNumber==number and
        paid.PersonalCareer.Activities[0].Hours==3 and paid.Transactions.size()==initial.Transactions.size()+1 and
        paid.Transactions[-1].Amount==-12 and paid.Transactions[-1].Category=="Personal: Study logistics","Wrong invoice"):return
    if not await reload_career() or not await click("read-city-life",true):return
    if node("city-reports")!=null and not await click("city-reports",true):return
    if not await fill_field("report-find",str(number)) or not await click("personal-report-"+str(number),true):return
    if not check(node("book-filed")!=null and "1 / 3" in node("book-progress").text,"Lost report after loading"):return
    if not await capture_folio("05-reload.png",node("personal-matchbook")) or not await click("book-return",true):return
    var final:=await read_pointer_save()
    if not check(final.PersonalCareer==paid.PersonalCareer and final.Organizations==initial.Organizations and final.PersonalCareer.Trips.is_empty() and
        initial.PersonalCareer.Identity==final.PersonalCareer.Identity and final.PersonalCareer.Descriptions[0].Description==card and
        initial.Fixtures==final.Fixtures and initial.Cities==final.Cities and final.History==paid.History,"Activity changed identity or invented a visit"):return
    if not await click("campaign-career-mode",true) or not await click("nav-world",true):return
    if not await fill_field("atlas-find",query) or not await click("atlas-report-"+str(number),true):return
    if not check(node("book-venue")!=null and node("book-study")==null and node("book-filed")==null,"Shared atlas leaked a personal class"):return
    if not await capture_folio("06-public.png",node("matchbook")) or not await click("book-close",true):return
    print("GODOT MATCHBOOK PASS ",choose("EN","RU")," ",root.size," report=",number," city=",origin," venue=",venue," fee=12 hours=3 double=blocked reload=2")
    root.close_requested.emit()
