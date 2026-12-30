extends "phase73_matchday_route.gd"

# A real-time viewport observer. No frame stepping or simulation writes.
var dry:=false
var chapter:="menu"
var origin:=0
var count:=0
var last:=-1
var journal:FileAccess
var camera:Window
var total_inputs:=0

func observe()->void:
    var tick:=Time.get_ticks_usec()-origin
    if failed or tick-last<39000 and last>=0:return
    var image:=root.get_texture().get_image()
    var path:=folder.path_join("frames/%05d.jpg"%count)
    if not need(image and image.get_size()==root.size and image.save_jpg(path,0.93)==OK,"Native viewport capture failed"):return
    var event:=""
    if is_instance_valid(camera) and camera.visible and camera.get_meta("playing",false):
        event=str(camera.get_meta("moment",""))
    journal.store_line("%d,%d,%s,%d,%s"%[count,tick,chapter,total_inputs,event])
    count+=1
    last=tick

func mark(tag:String)->void:
    chapter=tag
    print("TAKE ",tag," ",Time.get_ticks_msec()," ",total_inputs)
    if dry:
        await RenderingServer.frame_post_draw
        var image:=root.get_texture().get_image()
        if image:image.save_png(folder.path_join(tag+".png"))

func wait_for_reader(seconds:float)->void:
    if dry:
        for i in 3:await process_frame
    else:await create_timer(seconds).timeout

func view(id:String)->Control:
    for c in current_scene.find_children(id,"Control",true,false):
        if c.is_visible_in_tree():return c
    return null

func diagnostics()->void:
    var lines:PackedStringArray=[]
    for b in current_scene.find_children("*","Button",true,false):
        if b.is_visible_in_tree() and not b.disabled:lines.append(str(b.name)+"="+b.text.left(28))
    print("VISIBLE ",", ".join(lines).left(4200))

func key(code:Key)->void:
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.pressed=down
        event.keycode=code
        root.push_input(event,true)
        await process_frame

func press(target:Button,seconds:=1.0)->bool:
    if not need(target and target.is_visible_in_tree() and not target.disabled,"Action missing at "+chapter+" "+str(target)):return false
    target.grab_focus()
    for i in 3:await process_frame
    var scroll:=view("campaign-scroll") as ScrollContainer
    if scroll and scroll.is_ancestor_of(target):scroll.ensure_control_visible(target)
    await wait_for_reader(0.65)
    if not need(target.has_focus(),"Focus lost "+str(target.name)):return false
    var hit:=[false]
    var id:=str(target.name)
    target.pressed.connect(func():hit[0]=true,CONNECT_ONE_SHOT)
    await key(KEY_SPACE)
    if not need(hit[0],"Did not activate "+id):return false
    total_inputs+=1
    await wait_for_reader(seconds)
    return true

func use(id:String,seconds:=1.0)->bool:
    print("INPUT ",id)
    return await press(view(id) as Button,seconds)

func pick(id:String,index:int)->bool:
    var field:=view(id) as OptionButton
    if not need(field!=null and index>=0 and index<field.item_count and not field.disabled,"Option "+id):return false
    field.grab_focus()
    await wait_for_reader(0.5)
    await key(KEY_SPACE)
    var menu:=field.get_popup()
    for i in 50:
        if menu.visible and menu.has_focus():break
        await process_frame
    if not need(menu.visible and menu.has_focus(),"Popup focus "+id):return false
    await wait_for_reader(0.5)
    for i in field.item_count+4:
        var focused:=menu.get_focused_item()
        print("POPUP ",id," ",focused," -> ",index," ",menu.has_focus())
        if focused==index:break
        await key(KEY_DOWN if focused<index else KEY_UP)
    if not need(menu.visible and menu.has_focus() and menu.get_focused_item()==index,
        "Menu lost selection "+id):return false
    await key(KEY_ENTER)
    for i in 6:await process_frame
    total_inputs+=1
    return need(field.selected==index,"Option did not change "+id)

func saved()->Dictionary:
    if not await use("campaign-save-command",0.9):return {}
    var data:=FileAccess.get_file_as_bytes("user://campaign-save.json")
    if data.size()>=2 and data[0]==31 and data[1]==139:
        data=data.decompress_dynamic(128*1024*1024,FileAccess.COMPRESSION_GZIP)
    return JSON.parse_string(data.get_string_from_utf8())

func first_day()->bool:
    await mark("menu")
    await wait_for_reader(2.4)
    if not await use("start-new",2.0):return false
    for i in 180:
        if view("nav-group"):break
        await process_frame
    await mark("headquarters")
    await wait_for_reader(5.5)
    if not await use("nav-group",3):return false
    await mark("council")
    if not await use("assembly-raise-club-funded-materials",3.9):return false
    if not await use("assembly-review-action",2) or not await pick("assembly-policy-commitment",1):return false
    if not await press(button("Put this settlement to those who decide","Вынести условия соглашения на решение"),4.5):return false
    if not need(view("council-materials-terms")!=null,"Missing vote receipt"):return false
    if not await use("council-cost-stand",3.8):return false
    await mark("workshop")
    if not await pick("design-sector",1):return false
    var title:=view("design-name-input") as LineEdit
    title.grab_focus()
    title.select_all()
    for char_text in "Город у ворот":
        var e:=InputEventKey.new()
        e.keycode=char_text.to_upper().unicode_at(0)
        e.unicode=char_text.unicode_at(0)
        e.pressed=true
        root.push_input(e,true)
        await wait_for_reader(.09)
    if not need(title.text=="Город у ворот","Lost design title"):return false
    for entry in [["cards",2],["shape",6],["flags",11]]:
        if not await use("design-cut-"+entry[0],.7):return false
        var board:=view("design-canvas")
        board.grab_focus()
        for i in entry[1]:
            await key(KEY_RIGHT)
            await wait_for_reader(.07)
        await wait_for_reader(1.6)
    if not await use("design-save",3):return false
    if not await use("workshop-review-saved-design",4.4):return false
    var cut:=view("order-proof-cuts") as Label
    if not need(cut and "бумага × 7" in cut.text and "картон × 10" in cut.text and "ткань × 15" in cut.text and
        not view("order-proof-reason"),"Wrong saved revision in cut list"):return false
    var forecast:=view("home-order-quality") as Label
    if not need(forecast and "Прогноз · 49 × 2/3 ≈ 33/100" in forecast.text and
        not view("home-order-rent") and not view("matchday-display-grade"),"Wrong estimate, rent or leaked outcome"):return false
    await mark("print")
    if not await use("matchday-choreography-commit",2.8):return false
    if not await pick("stand-edition-menu",4):return false
    await wait_for_reader(3.1)
    if not await use("stand-edition-order",3.5):return false
    var paid:=await saved()
    if not need(paid.PolicyDisputes.size()==1 and paid.PolicyDisputes[0].SettledHistoryId!=null and
        paid.Choreographies.size()==1 and paid.Choreographies[0].Edition.Cost==48 and
        paid.Choreographies[0].Cost==66 and paid.Transactions.any(func(t):return t.Amount==-66) and
        paid.Transactions.any(func(t):return t.Amount==-48),"Unpaid show or missing vote"):return false
    print("RECEIPT ",paid.Choreographies[0].Cost," + 48")
    if not await use("campaign-advance-fixture",3.2):return false
    var score:=view("matchday-display-grade") as Label
    var debit:=view("matchday-net-paid") as Label
    if not need(score and score.text=="Итог · 49 × 2/3 ≈ 33/100" and debit and
        debit.text.replace(char(160)," ")=="114 ед.","Grade or actual paid amount differs"):return false
    await mark("match")
    if not await use("stand-open-review",0.08):return false
    camera=current_scene.find_child("stand-review",true,false) as Window
    if not need(camera and camera.visible,"No stand review"):return false
    if not dry:
        var stop:=Time.get_ticks_msec()+50000
        while camera.get_meta("playing") and Time.get_ticks_msec()<stop:await process_frame
        if not need(not camera.get_meta("playing"),"Replay did not end"):return false
    await wait_for_reader(1)
    if not await press_review(camera,"review-close"):return false
    for i in 6:await process_frame
    total_inputs+=1
    var game:=await saved()
    if not need(game.CurrentDate=="2026-07-10" and game.Choreographies[0].Outcome!=null and
        game.Choreographies[0].Outcome.Result==1 and game.Choreographies[0].MinimumParticipants==3 and
        game.Choreographies[0].Design.EstimatedQuality==49 and game.Choreographies[0].Outcome.Quality==33 and
        game.Choreographies[0].Outcome.OrganizerParticipantIds.size()==2,"Missing attendance or wrong paid grade"):return false
    print("RESULT ",game.Choreographies[0].Outcome.Result," ",game.CurrentDate)
    return true

func rest_of_month()->bool:
    await mark("career")
    if not await use("campaign-career-mode",2):return false
    var candidates:=view("career-candidate") as OptionButton
    if not need(candidates!=null,"Missing candidates"):return false
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with(local("Aida Karimova","Аида Каримова")):
            if not await pick("career-candidate",i):return false
            break
    await wait_for_reader(2.4)
    if not await press(button("Begin as Aida Karimova","Начать за: Аида Каримова"),4):return false
    if not await use("read-day",4.4):return false
    await mark("day")
    if not await use("day-review-option",2.5):return false
    if not await use("act-Study",4):return false
    await mark("choice")
    var attend:Button
    for b in current_scene.find_children("away-day-WithGroup-*","Button",true,false):
        if b.is_visible_in_tree() and not b.disabled:
            attend=b
            break
    if not await press(attend,4.0):return false
    var personal:=await saved()
    if not need(personal.PersonalCareer.EducationSessions==1 and personal.PersonalCareer.Activities.size()==1 and
        personal.PersonalCareer.Activities[0].Hours==3 and personal.Transactions[-1].Amount==-12 and
        personal.PersonalCareer.AwayDays.size()==1 and personal.PersonalCareer.AwayDays[0].Day=="2026-07-24","Missing own day"):return false
    if not await use("campaign-career-mode",2.5):return false
    if not await use("nav-matchday",2.5):return false
    await mark("journey")
    for b in current_scene.find_children("*","Button",true,false):
        if b.is_visible_in_tree() and b.text.begins_with("24 июля"):
            if not await press(b,3.8):return false
            break
    if not await use("match-programme",3.9):return false
    if not await use("programme-options",2.4):return false
    if not await use("matchday-book-in-details-away-rail",3.9):return false
    var trip:=await saved()
    if not need(trip.Transactions.size()==personal.Transactions.size()+1 and
        trip.Transactions[-1].Amount==-90,"Rail not paid"):return false
    await mark("train")
    if not await use("campaign-advance-fixture",4.6):return false
    var after:=await saved()
    if not need(after.CurrentDate=="2026-07-24" and after.MatchdayPlans.any(func(p):return p.Outcome!=null),
        "No away match on "+after.CurrentDate):return false
    var day:Dictionary=after.PersonalCareer.AwayDays[0]
    var who:String=after.PersonalCareer.CharacterId.Value
    var booked:Array=after.MatchdayPlans.filter(func(p):return p.TransactionId==trip.Transactions[-1].Id)
    if not need(booked.size()==1 and booked[0].OptionId=="away-rail" and booked[0].Outcome!=null and
        booked[0].FixtureId==day.Fixture.Value and who in booked[0].Outcome.AttendeeIds,"Wrong roster"):return false
    print("DEPARTURE ",day.Result," ",booked[0].Outcome.AttendeeIds.size())
    if not need(day.Result==0 and day.Outcome!=null and after.PassportStamps.any(func(s):
        return s.CharacterId==who and s.FixtureId==day.Fixture.Value),"No dated trip for Aida"):return false
    if not await use("nav-museum",3.0) or not await use("read-visits",1.3):return false
    await mark("album")
    await wait_for_reader(5.2)
    if not await use("campaign-load-command",2.5):return false
    var status:=view("campaign-status") as Label
    if not need(status!=null and status.text=="Кампания загружена.","Reload did not finish"):return false
    await mark("resume")
    if not need(after==await saved(),"Save drift after reload"):return false
    await wait_for_reader(4.0)
    return true

func exercise()->void:
    dry=OS.get_cmdline_user_args().has("--probe")
    if not need(root.gui_embed_subwindows and DisplayServer.get_name()!="headless" and
        ru and shortfall and not folder.is_empty(),"Use RU in a dedicated capture directory with --shortfall"):return
    if not dry:
        if not need(DirAccess.make_dir_absolute(folder.path_join("frames"))==OK,"Frames folder exists"):return
        journal=FileAccess.open(folder.path_join("frames.csv"),FileAccess.WRITE)
        if not need(journal!=null,"Cannot create timing log"):return
        journal.store_line("frame,us,chapter,inputs,beat")
        origin=Time.get_ticks_usec()
        RenderingServer.frame_post_draw.connect(observe)
    var ok:=await first_day()
    if ok:ok=await rest_of_month()
    if not dry:
        RenderingServer.frame_post_draw.disconnect(observe)
        journal.close()
    if not ok or failed:
        diagnostics()
        failed=true
        return
    print("NATIVE MONTH PASS ",count," frames ",total_inputs," actions ",last," us")
