extends "phase9_routes.gd"

# New group -> real schedule rollover -> choose an adult from the new intake.
# Switch presentation on the live applicant, then prove the committed identity.
func set_locale(ru:bool)->bool:
    var language:=node("interface-language") as OptionButton
    if not check(language!=null,"Missing language selector"):return false
    if language.selected!=int(ru):
        language.select(int(ru))
        language.item_selected.emit(int(ru))
        for frame in 15:await process_frame
    var next:=node("interface-language") as OptionButton
    return check(next!=null and next.selected==int(ru),"Language did not switch")

func capacity(before:Dictionary)->bool:
    if not check(before.Seasons.size()==1,"Expected a new season"):return false
    var initial:={}
    for c in before.Characters:initial[c.Id]=true
    for i in 6:
        if not await click("campaign-advance-fixture",true):return false
        for frame in 8:await process_frame
    if not await click("campaign-save-command",true):return false
    var first:=read_slot()
    if not check(first.Seasons.size()==2 and first.Fixtures.size()==24 and first.Seasons[0].CompletedOn!=null,
        "Expected an archived season and a full next season on "+str(first.CurrentDate)):return false
    if not await reload_career() or not await click("nav-world",true):return false
    var found:=false
    for line in current_scene.find_children("*","Label",true,false):
        if line.is_visible_in_tree() and choose("Pilot League","Пилотная лига") in line.text:found=true
    if not check(found,"Missing competition name after rollover"):return false
    if not await capture("season-boundary.png"):return false
    if not await click("campaign-advance-fixture",true):return false
    if not await click("campaign-save-command",true):return false
    var year:=read_slot()
    if not check(first.Seasons[0]==year.Seasons[0],"Previous season changed"):return false
    var arrivals:={}
    for c in year.Characters:
        if not initial.has(c.Id):arrivals[c.Name]=c.Id
    if not check(arrivals.size()==4,"Expected four adult supporters, got "+str(arrivals.size())):return false
    if not await click("campaign-career-mode",true) or not await set_locale(false):return false
    var list:=node("career-candidate") as OptionButton
    if not check(list!=null,"Missing applicant list"):return false
    var indices:=[]
    for i in list.item_count:
        var name:=list.get_item_text(i).get_slice(" · ",0)
        if arrivals.has(name):indices.append(i)
    if not check(indices.size()==4,"Missing intake in chooser "+str(indices.size())):return false
    var index:int=indices[0]
    var english:=list.get_item_text(index)
    var person:String=arrivals[english.get_slice(" · ",0)]
    list.select(index)
    list.item_selected.emit(index)
    for frame in 8:await process_frame
    if not await set_locale(true):return false
    list=node("career-candidate") as OptionButton
    if not check(list!=null and list.selected==index,"Lost selected applicant"):return false
    var name_ru:=list.get_item_text(index).get_slice(" · ",0)
    var start:=find_button("application-start",true)
    if not check(name_ru.unicode_at(0)>=0x0400 and start!=null and name_ru in start.text,
        "Name on the application changed "+name_ru):return false
    var venue_rows:=node("career-applicant-fixtures")
    if not check(venue_rows!=null,"Missing upcoming fixtures"):return false
    var names:=0
    for line in venue_rows.find_children("*","Label",true,false):
        for venue in ["Северный берег","Овал Белой слободы","Речной луг","Литейный парк"]:
            if venue in line.text:names+=1
    var caption:=list.get_item_text(index)
    var ink:=list.get_theme_font("font").get_string_size(caption,HORIZONTAL_ALIGNMENT_LEFT,-1,
        list.get_theme_font_size("font")).x
    if not check(names==3 and list.get_item_metadata(index)==person and list.tooltip_text==caption and
        list.size.x>=ink+40.0,"Unreadable applicant or fixture list "+str([names,list.size.x,ink])):return false
    if not await capture("applicant-ru.png") or not await set_locale(false):return false
    list=node("career-candidate") as OptionButton
    if not check(list!=null and list.get_item_text(list.selected)==english,"Original spelling lost"):return false
    if not await capture("applicant-en.png") or not await set_locale(russian):return false
    if not await click("application-start",true) or not await click("campaign-save-command",true):return false
    var signed:=read_slot()
    if not check(signed.PersonalCareer.CharacterId.Value==person and signed.Seasons==year.Seasons,
        "Career points at another person"):return false
    if not await reload_career() or not await click("campaign-save-command",true):return false
    if not check(read_slot()==signed,"Reload rewrote the career"):return false
    print("P91 COHORT PASS ",year.CurrentDate," ",person," ",english," ",name_ru)
    return true
