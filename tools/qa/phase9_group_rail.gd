extends "phase9_front.gd"

# A group rail and a paid sheet coexist. The second fixture size forces
# the larger bank without a sheet. Record the actual projected support.
func check_empty_plates(proof:Control,picker:OptionButton,expected:int)->bool:
    if not need(proof.has_method("StudyGroupRail") and not folder.is_empty(),"Requires TerraceCrowdQa"):return false
    var previous:=picker.selected
    var amount:float=proof.get_meta("public_fraction",-1.0)
    var closed:bool=proof.get_meta("public_closed",false)
    var tag:=mark_study(proof)
    var failures:=0
    var count:=0
    var sites:={}
    for i in picker.item_count:
        picker.select(i)
        picker.item_selected.emit(i)
        var key:String=proof.get_meta("preview_venue")
        if not need(proof.call("StartAudienceStudy",11),"Expected the isolated workshop"):return false
        proof.call("SetPublicOccupancy",0.0,true)
        for size in [2,17,200,1008]:
            proof.call("Stage",size,1.0 if size==2 else 0.0,false,2 if size==2 else 0)
            for lens in [-1,0,1,2,3]:
                proof.call("StudyGroupRail",false)
                proof.call("SetWide",lens==-1)
                proof.call("SetLens",maxi(lens,0))
                proof.call("StudyGroupRail",true)
                await process_frame
                await present_frame()
                if not need(proof.has_meta("audit_anchor") and proof.get_meta("rendered_people")==size,
                    "No support in "+str([key,size,lens])):return false
                var spot:Vector2=proof.get_meta("audit_anchor")
                if not sites.has(key):sites[key]=spot
                if not BAYS[key].has_point(spot) or sites[key].distance_to(spot)>.2:failures+=1
                if lens==-1 and size==2:
                    tag.text=local("Render test","Проверка отрисовки")+" · "+key
                    if not await shot("mount-"+key,proof,.1):return false
                count+=1
        proof.call("EndAudienceStudy")
    tag.queue_free()
    picker.select(previous)
    picker.item_selected.emit(previous)
    proof.call("SetLens",0)
    proof.call("SetWide",false)
    proof.call("SetPublicOccupancy",amount,closed)
    proof.call("Stage",-1,1.0,false,0)
    await process_frame
    await present_frame()
    print("BANNER SITES ",count," anomalies=",failures," ",sites)
    if not need(count==120 and failures==0 and sites.size()==6 and not proof.has_meta("audit_anchor")
        and proof.get_meta("rendered_people")==expected,"Rail anchor outside front bay or test settings left over"):return false
    print("GODOT RAIL MOUNT PASS ",count," checks")
    return true
