extends "phase71_art_route.gd"

# A reused speaker frame must follow the chair and clear the previous sitter's
# file date. Compare it to the mounted seat, then the membership register.
func faces(reopen: bool) -> bool:
    if not await click("nav-group", true): return false
    await settle()
    var row:=node("assembly-front-people")
    var holder:=node("council-speaker")
    if not check(row and holder and row.get_child_count()>=2,"No assembly to visit"):return false
    var speaker:=holder.get_child(0) as TextureRect
    var seen:={}
    var archival:={}
    for pass_no in 2:
        for seat in row.get_children():
            var id:=str(seat.get_meta("seat_member"))
            var face:=seat.get_child(0) as TextureRect
            var profile:=node("council-member-"+id) as Button
            profile.grab_focus()
            await settle()
            if not check(speaker.texture==face.texture and speaker.self_modulate==face.self_modulate and
                speaker.accessibility_name==face.accessibility_name and speaker.tooltip_text==speaker.accessibility_name,
                "Speaker and seat disagree "+id):return false
            for key in ["portrait_id","portrait_kind","portrait_cell","portrait_sheet","file_photo","file_imprint","intake_photo_year"]:
                if not check(speaker.get_meta(key,"-")==face.get_meta(key,"-"),"Stale "+key+" "+id):return false
            var filed:=face.has_meta("file_photo")
            if not check(filed==speaker.has_meta("file_imprint") and (filed or speaker.self_modulate==Color.WHITE),
                "Stale file ink "+id):return false
            archival[filed]=true
            seen[id]=hash(speaker.texture.get_image().get_data())
            if not reopen and pass_no==0 and seen.size()<=4:
                if not await capture_folio("speaker-"+id.right(4)+".png",holder):return false
    if not await super.faces(reopen):return false
    for id in seen:
        if not check(marks.has(id) and marks[id]==seen[id],"Register and speaker disagree "+id):return false
    print("P91 SPEAKERS ",seen.size()," archival ",archival.keys()," reopen=",reopen)
    return true
