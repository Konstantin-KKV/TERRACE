extends "phase9_month.gd"

# Time keyboard input through the first post-draw with the resulting state.
# No viewport readback and no forced rendering in this process.
func measure(id:String,tag:String)->bool:
    var command:=view(id) as Button
    if not need(command and not command.disabled,"Unavailable "+id):return false
    command.grab_focus()
    for i in 4:await process_frame
    var started:=[-1]
    command.pressed.connect(func():started[0]=Time.get_ticks_usec(),CONNECT_ONE_SHOT)
    var begin:=Time.get_ticks_usec()
    await key(KEY_SPACE)
    if not need(started[0]>=begin,"Activation failed "+id):return false
    var limit:=begin+20000000
    while Time.get_ticks_usec()<limit:
        await RenderingServer.frame_post_draw
        var now:=Time.get_ticks_usec()
        var status:=view("campaign-status") as Label
        if id=="start-new":
            if view("nav-group")==null:continue
        elif status==null or status.text!=("Кампания загружена." if id=="campaign-load-command" else "Кампания сохранена."):
            if now-begin>5000000 and status:print("WAIT ",status.text)
            continue
        print("LATENCY ",tag," ",now-begin," ",now-started[0])
        return true
    return need(false,"Late "+id)

func exercise()->void:
    if not need(ru and DisplayServer.get_name()!="headless" and not OS.get_cmdline_user_args().has("--qa-draw")
        and not FileAccess.file_exists("user://campaign-save.json"),"Use a fresh RU window"):return
    for i in 8:await process_frame
    if not await measure("start-new","new"):return
    var digest:=""
    for cycle in 3:
        if not await measure("campaign-save-command","save"+str(cycle)):return
        var actual:=FileAccess.get_sha256("user://campaign-save.json")
        if not need(actual.length()==64 and (cycle==0 or digest==actual),"Save differed after reload"):return
        digest=actual
        if not await measure("campaign-load-command","load"+str(cycle)):return
    print("GODOT OPENING COST PASS ",root.size," ",digest)
