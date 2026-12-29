extends "phase73_stand_gallery.gd"

# Use the actual print editor. Stage numbers remain rehearsal counts.
# Replay the parent's real vote, purchase, display, credits and reload after
# releasing the measurement fixtures. See PHASE_9_GANGWAYS.md for the build.
func check_empty_plates(proof:Control,picker:OptionButton,expected:int)->bool:
    if not need(proof.has_method("StartAudienceStudy") and not folder.is_empty(),
        "Requires a native TerraceCrowdQa build and an isolated output folder"):return false
    var log:=FileAccess.open(folder.path_join("ordinary.csv"),FileAccess.WRITE)
    if not need(log!=null,"Cannot write the plate register"):return false
    log.store_line("plate,seed,people,wide,study,total,upper,feet")
    var dress:=FileAccess.open(folder.path_join("poses.csv"),FileAccess.WRITE)
    if not need(dress!=null,"Cannot write the silhouette register"):return false
    dress.store_line("plate,seed,people,wide,study,total,upper,poses")
    var previous:=picker.selected
    var amount:float=proof.get_meta("public_fraction",-1.0)
    var closed:bool=proof.get_meta("public_closed",false)
    var tag:=mark_study(proof)
    var samples:=0
    var marks:=0
    var names:={}
    for i in picker.item_count:
        picker.select(i)
        picker.item_selected.emit(i)
        var key:String=proof.get_meta("preview_venue")
        if not need(key!="" and not names.has(key),"Missing or repeated source"):return false
        names[key]=true
        for seed in [11,72]:
            if not need(proof.call("StartAudienceStudy",seed),"Cannot mount isolated crowd"):return false
            for people in [0,3,200]:
                proof.call("Stage",people,0.0,false,0)
                for wide in [true,false]:
                    proof.call("SetWide",wide)
                    var dense:=PackedVector2Array()
                    var first:=PackedVector4Array()
                    for value in [100,22,0,100]:
                        proof.call("SetPublicOccupancy",float(value)*.01,value==0)
                        await process_frame
                        await present_frame()
                        var drawn:PackedVector2Array=proof.get_meta("audit_markers")
                        var upper:int=proof.get_meta("audit_gallery",-1)
                        var poses:PackedVector4Array=proof.get_meta("audit_wardrobe")
                        if not need(poses.size()==drawn.size(),"Missing sprite identity"):return false
                        if not need(proof.get_meta("rendered_people",-1)==people and
                            proof.get_meta("background_marks",-1)==drawn.size() and upper>=0 and upper<=drawn.size() and
                            (not drawn.is_empty() if value else drawn.is_empty()) and (wide or upper==0),
                            "Wrong mark count in "+key+" "+str([people,wide,value,upper,drawn.size()])):return false
                        if value==100:
                            if not dense.is_empty():
                                if not need(dense==drawn and first==poses,"Reopening the bank changed places or poses"):return false
                                continue
                            dense=drawn
                            first=poses
                        if wide and people==3 and seed==11 and value>0:
                            tag.text=local("Render test","Проверка отрисовки")+" · "+key+" · "+str(value)+"%"
                            if not await shot("ordinary-"+key+"-"+str(value),proof,.1):return false
                        var points:=PackedStringArray()
                        for foot in drawn:points.append("%.2f:%.2f"%[foot.x,foot.y])
                        log.store_line("%s,%d,%d,%d,%d,%d,%d,%s"%[key,seed,people,int(wide),value,drawn.size(),upper," ".join(points)])
                        var figures:=PackedStringArray()
                        for cut in poses:figures.append("%.3f:%d:%d:%d"%[cut.x,int(cut.y),int(cut.z),int(cut.w)])
                        dress.store_line("%s,%d,%d,%d,%d,%d,%d,%s"%[key,seed,people,int(wide),value,drawn.size(),upper," ".join(figures)])
                        samples+=1
                        marks+=drawn.size()
            proof.call("EndAudienceStudy")
        print("GALLERY ",key," samples ",samples," figures ",marks)
    log.close()
    dress.close()
    tag.queue_free()
    picker.select(previous)
    picker.item_selected.emit(previous)
    proof.call("SetWide",false)
    proof.call("SetPublicOccupancy",amount,closed)
    proof.call("Stage",-1,1.0,false,0)
    await process_frame
    await present_frame()
    if not need(samples==216 and proof.get_meta("rendered_people")==expected and not proof.has_meta("audit_markers"),
        "Study settings survived in the workshop"):return false
    print("GALLERY ROUTE PASS ",samples," samples ",marks," marks")
    return true
