extends "phase9_routes.gd"

# Only isolated, generated campaign profiles from the native route suite.
# Keep the visual sample separate from measurement of time to open the page.
func page9(key:String,required:=true)->bool:
    var previous:=index9
    if not await super.page9(key,required):return false
    if index9==previous:return true
    var folder:=OS.get_environment("TERRACE_CAPTURE_DIR")
    var path:=folder.path_join("%02d-words.json"%index9)
    if not check(folder.is_absolute_path() and not FileAccess.file_exists(path),"New evidence folder required"):return false
    var entries:Array=[]
    for item in current_scene.find_children("*","Control",true,false):
        var field:=item as Control
        if not field.is_visible_in_tree() or field.get_window()!=root:continue
        var clip:=field.get_global_rect().intersection(root.get_visible_rect())
        var parent:=field.get_parent_control()
        while parent and clip.has_area():
            if parent.clip_contents:clip=clip.intersection(parent.get_global_rect())
            parent=parent.get_parent_control()
        if not clip.has_area():continue
        var lines:Array[String]=[]
        if field is Button or field is Label:
            lines.append(field.text)
        elif field is ItemList:
            for index in field.item_count:
                var line:Rect2=field.get_item_rect(index)
                line.position.y-=field.get_v_scroll_bar().value
                if line.intersects(Rect2(Vector2.ZERO,field.size)):
                    lines.append(field.get_item_text(index))
        elif field is RichTextLabel:
            lines.append(field.get_parsed_text())
        for line in lines:
            if not line.strip_edges().is_empty():entries.append([str(field.name),line,str(field.get_path())])
    var dest:=FileAccess.open(path,FileAccess.WRITE)
    if not check(dest!=null and entries.size()>0,"Cannot record visible labels "+key):return false
    dest.store_string(JSON.stringify({"page":key,"entries":entries}))
    dest.close()
    return true
