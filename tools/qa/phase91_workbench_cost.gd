extends "phase9_opening_cost.gd"

# Time the visible canvas, not construction of its tab. Keep the three
# same-process visits separate from process-cold starts. Never read a viewport.
func open_tab(id:String, tag:String, target:String)->bool:
    var command:=view(id) as Button
    if not need(command!=null and not command.disabled and not view(target),"Not a cold tab change: "+id):
        return false
    command.grab_focus()
    for frame in 5: await process_frame
    var started:=[-1]
    command.pressed.connect(func():started[0]=Time.get_ticks_usec(),CONNECT_ONE_SHOT)
    var begin:=Time.get_ticks_usec()
    await key(KEY_SPACE)
    if not need(started[0]>=begin,"Activation failed "+id):return false
    while Time.get_ticks_usec()-begin<20000000:
        await RenderingServer.frame_post_draw
        var now:=Time.get_ticks_usec()
        var control:=view(target)
        if not control or not control.size.x>0 or not control.size.y>0:continue
        if id=="nav-culture":
            var sheet:Rect2=control.get_meta("print_rect",Rect2())
            if not sheet.has_area() or not view("design-save"):continue
            if not need(view("campaign-scroll").get_global_rect().intersects(control.get_global_rect()),
                "Canvas outside viewport"):return false
        print("LATENCY ",tag," ",now-begin," ",now-started[0])
        return true
    return need(false,"Late "+id)

func exercise()->void:
    if not need(ru and DisplayServer.get_name()!="headless" and not OS.get_cmdline_user_args().has("--qa-draw")
        and not FileAccess.file_exists("user://campaign-save.json"),"Use a fresh RU window"):return
    for frame in 8:await process_frame
    if not await measure("start-new","new"):return
    for i in 3:
        if not await open_tab("nav-culture","workshop"+str(i),"design-canvas"):return
        if not await open_tab("nav-overview","hq"+str(i),"hq-rent-room"):return
    if not await measure("campaign-save-command","save"):return
    print("GODOT BENCH COST PASS ",root.size," ",FileAccess.get_sha256("user://campaign-save.json"))
