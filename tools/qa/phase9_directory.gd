extends "phase9_shortlist.gd"

# Layout sweep only. Explicit booking and reload use phase9_departure.gd.
func run()->void:
    var profile:="terrace-directory-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private slot"):return
    var flags:=OS.get_cmdline_user_args()
    russian=flags.has("--language=ru")
    change_scene_to_file(str(ProjectSettings.get_setting("application/run/main_scene")))
    await scene_changed
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    (named_control("start-setup") as FoldableContainer).folded=false
    var format:=named_control("start-format") as OptionButton
    var total:=0
    var holds:=0
    var failures:=0
    var lowest_margin:=INF
    for id in [6,7,10,11,12,13,14,15,16,17,18,19,20,21,22,23]:
        format.select(format.get_item_index(id))
        format.item_selected.emit(format.selected)
        for i in 4:await process_frame
        if not await click("start-home-end",true):return
        for i in 4:await process_frame
        var panel:=named_control("start-directory") as Window
        var list:=named_control("directory-list") as ItemList
        var confirm:=named_control("directory-choose") as Button
        var trip:=named_control("directory-departure") as Label
        for index in list.item_count:
            list.select(index)
            list.item_selected.emit(index)
            for i in 3:await process_frame
            var bounds:=panel.get_visible_rect()
            var margin:=confirm.global_position.y-trip.get_global_rect().end.y
            lowest_margin=minf(lowest_margin,margin)
            if choose("Group travel on hold","Выезды на паузе") in trip.text:holds+=1
            if trip.get_meta("fixture_id","")=="" or not trip.is_visible_in_tree() or not bounds.encloses(trip.get_global_rect()) or margin<0 or not bounds.encloses(confirm.get_global_rect()) or trip.get_visible_line_count()!=trip.get_line_count():
                if failures<3 and not await capture("clip-%s-%s.png"%[id,index]):return
                failures+=1
                print("CLIP ",id," ",index," ",trip.text.replace("\n"," ")," ",margin," ",bounds," ",confirm.get_global_rect())
            total+=1
        print("DIRECTORY ",id," groups=",list.item_count," clipped=",failures)
        await key_in(root,KEY_ESCAPE)
        for i in 5:await process_frame
        if not check(not is_instance_valid(panel),"Directory did not close"):return
    if not check(total==401 and holds==7 and failures==0 and not FileAccess.file_exists(save_path),"Directory audit failed %s, holds %s, clipped %s"%[total,holds,failures]):return
    print("GODOT DIRECTORY PASS ",choose("EN","RU")," groups=",total," held=",holds," margin=",lowest_margin)
    root.close_requested.emit()
