extends "phase8_platform_route.gd"

# Use a private fresh world, or the isolated legacy copy provided by phase73_balance_route.
# --control advances the same world without inspecting, reloading or changing presentation.
var index9:=0
var launched:=Time.get_ticks_usec()
var here:=""
var prior:=0
var intervals:Array[int]=[]

func run()->void:
    if "--fresh" not in OS.get_cmdline_user_args():
        await super.run()
        return
    var folder:="terrace-route-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",folder)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==folder and not FileAccess.file_exists(save_path),"Private slot absent"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing start"):return
    await scene_changed
    for i in 5:await process_frame
    if not await click("start-new",true):return
    var end:=Time.get_ticks_msec()+60000
    while not find_button("nav-group",true) and Time.get_ticks_msec()<end:await process_frame
    if not await click("campaign-save-command",true):return
    if not await capacity(read_slot()):return
    print("GODOT FRESH PASS ",root.size)
    root.close_requested.emit()

func interval9()->void:
    var now:=Time.get_ticks_usec()
    if prior:intervals.append(now-prior)
    prior=now

func page9(key:String,required:=true)->bool:
    var cmd:=find_button(key,true)
    if cmd==null or cmd.disabled:
        print("P9 ABSENT ",key)
        return check(not required,"Missing primary route "+key)
    here=key
    intervals.clear()
    prior=0
    process_frame.connect(interval9)
    var start:=Time.get_ticks_usec()
    if not await click(key,true):return false
    var input:=Time.get_ticks_usec()-start
    for frame in 20:await process_frame
    process_frame.disconnect(interval9)
    print("P9 FRAME ",here," ",input," ",Performance.get_monitor(Performance.MEMORY_STATIC),
        " ",Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED)," ",intervals)
    index9+=1
    return await capture("%02d-%s.png"%[index9,key])

func presentation9()->bool:
    for lang in [int(not russian),int(russian)]:
        var picker:=node("interface-language") as OptionButton
        if not check(picker!=null and picker.selected!=lang,"Locale not switchable"):return false
        picker.select(lang)
        picker.item_selected.emit(lang)
        for frame in 12:await process_frame
        var now:=node("interface-language") as OptionButton
        if not check(now!=null and now.selected==lang and find_button("+1 день" if lang else "+1 day")!=null,
            "Language did not reach clock"):return false
    if not await click("presentation-open",true):return false
    var dialog:=current_scene.find_child("presentation-settings",true,false) as ConfirmationDialog
    if not check(dialog!=null and dialog.visible,"No presentation settings"):return false
    var reduced:=dialog.find_child("presentation-reduced-motion",true,false) as CheckButton
    if not check(reduced!=null,"Missing reduced motion"):return false
    var initial:=reduced.button_pressed
    reduced.button_pressed=not initial
    dialog.get_ok_button().pressed.emit()
    for frame in 12:await process_frame
    if not await click("presentation-open",true):return false
    dialog=current_scene.find_child("presentation-settings",true,false) as ConfirmationDialog
    if not check(dialog!=null and dialog.visible and
        (dialog.find_child("presentation-reduced-motion",true,false) as CheckButton).button_pressed!=initial,
        "Motion preference did not persist"):return false
    dialog.hide()
    for frame in 4:await process_frame
    return true

func begin9(data:Dictionary)->bool:
    print("P9 OPEN ",Time.get_ticks_usec()-launched," ",data.CurrentDate," v",data.FormatVersion,
        " ",root.size," ",choose("EN","RU")," ",FileAccess.get_sha256(save_path))
    return "--control" in OS.get_cmdline_user_args()

func finish9(before:Dictionary)->bool:
    if "--control" not in OS.get_cmdline_user_args():
        if not await presentation9():return false
        if not await click("campaign-save-command",true):return false
        var after:=read_slot()
        if not check(before==after,"Reading or preferences changed world"):return false
        if not await reload_career():return false
    if not await click("campaign-advance-day",true):return false
    for frame in 8:await process_frame
    if not await click("campaign-save-command",true):return false
    var next:=read_slot()
    if not check(next.CurrentDate>before.CurrentDate,"Day did not advance"):return false
    print("P9 RESULT ",next.CurrentDate," ",next.FormatVersion," ",FileAccess.get_sha256(save_path)," ",index9)
    return true

func capacity(before:Dictionary)->bool:
    if begin9(before):return await finish9(before)
    var sections:={
        "overview":[],
        "group":["constitution","leadership","admissions","branches","minutes"],
        "matchday":[],
        "relationships":["iceberg","dossier","chronicle","internal"],
        "culture":["programme","ranking","bench"],
        "museum":["register","display","exhibitions","editions","visits"],
        "world":[],
        "records":["receipts","audit","comparison","honours","archive","newspaper"]
    }
    for section in sections:
        if not await page9("nav-"+section):return false
        if section=="museum" and not await page9("museum-open-register"):return false
        for key in sections[section]:
            var prefix:="museum-tab-" if section=="museum" and key!="visits" else "read-"
            if not await page9(prefix+key,key not in ["exhibitions","editions"]):return false
    return await finish9(before)

func contribution(before:Dictionary)->bool:
    if begin9(before):return await finish9(before)
    for key in ["career-path","day","duties","personal-money","travel-book","ticket-box","shirt-counter",
        "reporting","city-life","sport","membership","personal-log","annual","personal-profile"]:
        if not await page9("read-"+key):return false
    return await finish9(before)
