extends "phase73_stand_gallery.gd"

# A party occupying the end without a display. Bearers have their own
# deployment and are surveyed separately. Reuse the same isolated study.
func check_empty_plates(proof:Control,picker:OptionButton,expected:int)->bool:
    if not need(proof.has_method("StartAudienceStudy") and not folder.is_empty(),
        "Requires a native TerraceCrowdQa build and an isolated output folder"):return false
    var log:=FileAccess.open(folder.path_join("party.csv"),FileAccess.WRITE)
    if not need(log!=null,"Missing output file"):return false
    log.store_line("plate,seed,people,feet")
    var previous:=picker.selected
    var amount:float=proof.get_meta("public_fraction",-1.0)
    var closed:bool=proof.get_meta("public_closed",false)
    var tag:=mark_study(proof)
    var samples:=0
    var marks:=0
    for i in picker.item_count:
        picker.select(i)
        picker.item_selected.emit(i)
        var key:String=proof.get_meta("preview_venue")
        for seed in [11,72]:
            if not need(proof.call("StartAudienceStudy",seed),"Cannot mount isolated crowd"):return false
            for people in [17,96,97,200,600,1008]:
                var points:=PackedStringArray()
                var original:=PackedVector2Array()
                proof.call("Stage",people,0.0,false,0)
                for lens in [-1,0,1,2,3]:
                    proof.call("SetWide",lens==-1)
                    proof.call("SetLens",maxi(lens,0))
                    proof.call("SetPublicOccupancy",0.0,true)
                    await process_frame
                    await present_frame()
                    var feet:PackedVector2Array=proof.get_meta("audit_party")
                    if not need(people==feet.size() and proof.get_meta("rendered_people",-1)==people and
                        proof.get_meta("background_marks",-1)==0,"Lost a ticket in "+key+" "+str([people,lens,feet.size()])):return false
                    if lens==-1:
                        original=feet
                        for foot in feet:points.append("%.2f:%.2f"%[foot.x,foot.y])
                        if people in [96,1008] and seed==11:
                            tag.text=local("Render test","Проверка отрисовки")+" · "+key+" · "+str(people)
                            if not await shot("party-"+key+"-"+str(people),proof,.1):return false
                    else:
                        for j in people:
                            if not need(original[j].distance_to(feet[j])<.2,"Lens reassigned a supporter "+key+" "+str([people,lens,j,feet[j],original[j]])):return false
                    samples+=1
                marks+=people
                log.store_line("%s,%d,%d,%s"%[key,seed,people," ".join(points)])
            proof.call("EndAudienceStudy")
        print("PARTY ",key," frames ",samples," positions ",marks)
    log.close()
    tag.queue_free()
    picker.select(previous)
    picker.item_selected.emit(previous)
    proof.call("SetLens",0)
    proof.call("SetWide",false)
    proof.call("SetPublicOccupancy",amount,closed)
    proof.call("Stage",-1,1.0,false,0)
    await process_frame
    await present_frame()
    if not need(samples==360 and proof.get_meta("rendered_people")==expected and not proof.has_meta("audit_party"),
        "Study settings survived in the workshop"):return false
    print("GODOT PARTY GEOMETRY PASS ",samples," frames ",marks," positions")
    return true
