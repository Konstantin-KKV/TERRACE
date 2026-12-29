extends "phase73_stand_gallery.gd"

# Bounds in the original 1672 by 941 plates, clear of the stair nosings.
# These measure occupied places, not ticket stock or identities.
const BAYS:={
    "compact-english":Rect2(455,443,775,162),
    "modern-arena":Rect2(520,510,295,122),
    "eastern-europe":Rect2(577,455,506,220),
    "balkan-terrace":Rect2(332,423,894,260),
    "italian-curved":Rect2(654,555,166,96),
    "south-american":Rect2(545,512,265,141)
}

func check_empty_plates(proof:Control,picker:OptionButton,expected:int)->bool:
    if not await super.check_empty_plates(proof,picker,expected):return false
    var previous:=picker.selected
    var old_fraction:float=proof.get_meta("public_fraction",-1.0)
    var old_closed:bool=proof.get_meta("public_closed",false)
    var tag:=mark_study(proof)
    proof.call("SetPublicOccupancy",0.0,true)
    var samples:=0
    var plates:={}
    for i in picker.item_count:
        picker.select(i)
        picker.item_selected.emit(i)
        var key:String=proof.get_meta("preview_venue")
        if not need(BAYS.has(key) and not plates.has(key),"Missing or repeated plate"):return false
        plates[key]=true
        var bay:Rect2=BAYS[key]
        for people in range(1,17):
            proof.call("Stage",people,0.0,false,0)
            var seen:=PackedVector2Array()
            for view in [0,-1,1,2,3]:
                proof.call("SetWide",view==-1)
                proof.call("SetLens",maxi(view,0))
                await process_frame
                await present_frame()
                var spots:PackedVector2Array=proof.get_meta("front_sites",PackedVector2Array())
                if not need(spots.size()==people and proof.get_meta("rendered_people")==people and
                    proof.get_meta("rail_support","")=="Plate" and
                    (view==0 or seen==spots),"Missing people or seats moved in "+key):return false
                if view==0:
                    seen=spots
                    for a in people:
                        var foot:=spots[a]*Vector2(1672,941)
                        if not need(bay.has_point(foot),key+" off the tread "+str(foot)):return false
                        for b in a:
                            var gap:=(spots[a]-spots[b])*Vector2(1672,941)
                            if not need(gap.length()>15.0,key+" duplicate or touching sites"):return false
                    if people in [3,16]:
                        tag.text=local("Render test","Проверка отрисовки")+" · "+key+" · "+str(people)
                        if not await shot("front-"+key+"-"+str(people),proof,.1):return false
                samples+=1
        print("FRONT PLATE ",key," 16 groups checked")
    tag.queue_free()
    picker.select(previous)
    picker.item_selected.emit(previous)
    proof.call("SetLens",0)
    proof.call("SetWide",false)
    proof.call("SetPublicOccupancy",old_fraction,old_closed)
    proof.call("Stage",-1,1.0,false,0)
    await process_frame
    await present_frame()
    if not need(samples==480 and proof.get_meta("rendered_people")==expected and proof.get_meta("front_sites").is_empty(),
        "Formation retained by design"):return false
    print("FRONT SITES PASS ",samples)
    return true
