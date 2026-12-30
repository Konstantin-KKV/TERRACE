extends "phase9_shortlist.gd"

func measure_region(panel:Window)->bool:
    for key in ["region-heading","region-back","region-search","region-list","region-status","region-title",
        "region-facts","region-limits","region-select","region-tally"]:
        var box:=named_control(key) as Control
        if box==null:return check(false,"Missing "+key)
        if not box.visible:continue
        if not check(panel.get_visible_rect().encloses(box.get_global_rect()),"Clipped "+key+" "+str(box.get_global_rect())):return false
        if box is Label and not check(box.get_line_count()<=box.get_visible_line_count(),"Lost lines in "+key):return false
    return true

func filter_book(panel:Window,query:String,count:int)->bool:
    var search:=named_control("region-search") as LineEdit
    search.grab_focus()
    search.select_all()
    await type_query(panel,query)
    for i in 4:await process_frame
    var names:=named_control("region-list") as ItemList
    if names.item_count!=count:await capture("00-search.png")
    print("SHELF ",query," [",search.text,"] editable=",search.is_editing()," focus=",search.has_focus()," "," ",names.item_count," ",(named_control("region-status") as Label).text)
    return check(names.item_count==count and measure_region(panel),"Search results for "+query)

func run()->void:
    var profile:="terrace-regions-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private slot"):return
    var flags:=OS.get_cmdline_user_args()
    russian=flags.has("--language=ru")
    var menu:=str(ProjectSettings.get_setting("application/run/main_scene"))
    change_scene_to_file(menu)
    await scene_changed
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    var setup:=named_control("start-setup") as FoldableContainer
    var direct:="--from-cover" in flags
    if direct:
        for tick in 8:await process_frame
        var rect:=root.get_visible_rect()
        for id in ["start-group-path","start-personal-path","start-supporter","start-new","start-regions",
                "start-save-slot","start-slot-details","start-registration-title","start-slot-state"]:
            var item:=named_control(id) as Control
            if not check(item and item.is_visible_in_tree() and rect.encloses(item.get_global_rect()),"Cover bounds "+id):return
            if item is Label and not check(item.get_visible_line_count()==item.get_line_count(),"Clipped "+id):return
        if not check(setup.folded and not named_control("start-continue").visible and
            choose("Lead the group","Вести группу") in named_control("start-group-path").text and
            choose("Personal career","Личный путь") in named_control("start-personal-path").text,"Path descriptions missing"):return
        if not await capture("00-cover.png"):return
    else:setup.folded=false
    var format:=named_control("start-format") as OptionButton
    var seed_field:=named_control("start-seed") as LineEdit
    seed_field.text="99"
    for i in 6:await process_frame
    if not await click("start-regions",true):return
    for i in 5:await process_frame
    var panel:=named_control("start-region-book") as Window
    var names:=named_control("region-list") as ItemList
    var action:=named_control("region-select") as Button
    var facts:=named_control("region-facts") as Label
    if not check(panel!=null and names.item_count==45 and measure_region(panel),"Missing regions"):return
    if not await capture("01-regions.png"):return
    var titles:={}
    names.grab_focus()
    for i in 45:
        if i>0:await key_in(panel,KEY_DOWN)
        for t in 2:await process_frame
        var headline:=(named_control("region-title") as Label).text
        var status:=(named_control("region-status") as Label).text
        var kind:=0 if i<18 else 1 if i<27 else 2
        var label:String=[choose("LIMITED","ЧАСТИЧНЫЕ"),choose("BACKGROUND","СПРАВОЧНИК"),choose("PLANNED","В ПЛАНАХ")][kind]
        if not check(names.get_selected_items()[0]==i and headline in names.get_item_text(i) and
            label in status and action.visible==(kind==0) and action.disabled==(kind!=0) and
            facts.tooltip_text.begins_with("https://")==(kind==1) and not titles.has(headline)
            and not FileAccess.file_exists(save_path) and measure_region(panel),"Region "+str(i)+" "+headline+" "+status):return
        titles[headline]=true
    if not await filter_book(panel,"Ливерпуль",1):return
    if not await filter_book(panel,"Anfield",1):return
    if not check("Liverpool FC" in facts.text and action.disabled,"Unexpected reference match"):return
    if not await capture("02-reference.png"):return
    await key_in(panel,KEY_ENTER)
    await key_in(panel,KEY_ENTER)
    if not check(panel.visible and format.get_selected_id()==0,"Reference changed format"):return
    if not await filter_book(panel,choose("Португалия","Portugal"),1):return
    if not check(not action.visible and action.disabled and facts.tooltip_text=="" and facts.text=="","Leaked ground"):return
    if not await capture("03-plan.png"):return
    if not await filter_book(panel,"zzz",0):return
    if not check(action.disabled and facts.text=="" and (named_control("region-status") as Label).text=="","Empty match"):return
    await key_in(root,KEY_ESCAPE)
    for i in 5:await process_frame
    if not check(not is_instance_valid(panel) and setup.folded==direct and format.get_selected_id()==0 and root.gui_get_focus_owner()==named_control("start-regions")
        and seed_field.text=="99" and not FileAccess.file_exists(save_path),"Cancel altered setup"):return
    await key_in(root,KEY_SPACE)
    for i in 5:await process_frame
    panel=named_control("start-region-book") as Window
    action=named_control("region-select") as Button
    var brasil:=flags.has("--brasil")
    var linked:=flags.has("--combined")
    var area:=choose("Бразилия","Brazil") if brasil else choose("Сербия","Serbia")
    if not await filter_book(panel,area,2):return
    facts=named_control("region-facts") as Label
    if not check(not action.disabled and ("Várzea" if brasil else "Liga mostova") in facts.text,"Missing calendar"):return
    if linked:
        names=named_control("region-list") as ItemList
        names.grab_focus()
        await key_in(panel,KEY_DOWN)
        for t in 4:await process_frame
        if not check("67" in facts.text and names.get_selected_items()[0]==1,"Combined calendar missing"):return
    if not await capture("04-season.png"):return
    if not await press_choice(panel,action,russian):return
    for i in 6:await process_frame
    var home:=named_control("start-directory") as Window
    if not check(not setup.folded and home!=null and home.visible and format.get_selected_id()==(8 if linked else 22 if brasil else 6),"Missing shortlist"):return
    var search:=named_control("directory-filter") as LineEdit
    search.grab_focus()
    await type_query(home,"Hausanteil" if linked else "Sao Paulo" if brasil else "Peta skela")
    for i in 5:await process_frame
    var groups:=named_control("directory-list") as ItemList
    if not check(groups.item_count==(2 if brasil else 1),"Group match"):return
    if brasil:
        groups.grab_focus()
        await key_in(home,KEY_DOWN)
        for i in 3:await process_frame
    var group:=(named_control("directory-group") as Label).text
    if not await capture("05-shortlist.png"):return
    if not await press_choice(home,named_control("directory-choose"),not russian):return
    if not check(seed_field.text=="99" and not FileAccess.file_exists(save_path) and
        group in (named_control("start-home-end") as Button).text,"Preview changed setup"):return
    if not await click("start-new",true):return
    for i in 16:await process_frame
    var before:=await read_pointer_save()
    if not check(not before.is_empty() and before.SelectedOrganizationId==before.CircuitOrigin.Group and
        before.CircuitOrigin.Key==("terrace-rhine" if linked else "terrace-varzea" if brasil else "terrace-danube") and before.CircuitOrigin.Seed==99
        and before.get("LinkedCircuit",{}).get("Key","")==("terrace-danube" if linked else "")
        and before.Organizations.any(func(o):return o.Id==before.SelectedOrganizationId and o.Name==group),
        "Bad opening group "+group):return
    if not await click("campaign-advance-week",true):return
    var after:=await read_pointer_save()
    if not check(after.CurrentDate!=before.CurrentDate and after.CircuitOrigin==before.CircuitOrigin,"Advance failed"):return
    change_scene_to_file(menu)
    await scene_changed
    for i in 5:await process_frame
    if direct:
        var resume:=named_control("start-continue") as Button
        if not check(resume and resume.is_visible_in_tree() and root.get_visible_rect().encloses(resume.get_global_rect()),
                "Resume is not reachable"):return
        if not await capture("05b-resume.png"):return
    if not await click(choose("Continue campaign","Продолжить кампанию")):return
    var limit:=Time.get_ticks_msec()+60000
    while find_button("nav-group",true)==null and Time.get_ticks_msec()<limit:await process_frame
    if not check(await read_pointer_save()==after,"Campaign changed on resume"):return
    if flags.has("--read-quote"):
        var front:=named_control("hq-front")
        if not check(front and front.is_visible_in_tree(),"Missing current room"):return
        for index in [1,2]:
            var link:=named_control("front-quote"+str(index)) as Button
            var cost:=str(front.get_meta("quote_price_"+str(index),""))
            if not check(link and link.is_visible_in_tree() and cost.ends_with(choose(" CU"," ед.")) and
                cost in link.tooltip_text and not "…" in cost,"Price differs from quote "+cost):return
            print("REGION PRICE ",group," ",index," ",cost)
    if not await capture("06-return.png"):return
    print("GODOT REGION BOOK PASS ",choose("EN","RU")," entries=",titles.size()," ",group," ",after.CurrentDate)
    root.close_requested.emit()
