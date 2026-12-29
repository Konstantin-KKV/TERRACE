extends "phase8_match_sky_route.gd"

func bank(stage:Node)->Array:
    return [stage.get_meta("event_seed"),stage.get_meta("background_marks"),stage.get_meta("visible_poses"),
        stage.get_meta("alternate_coats"),stage.get_meta("rendered_people"),stage.get_meta("holder_feet")]

# Compare the same paused half-time scene under each study, then resume
# the original result, procession and archive checks from the sky route.
func sky_pick(menu:OptionButton,index:int)->bool:
    if not await super.sky_pick(menu,index):return false
    if index!=4 or menu.name!="review-moment":return true
    var stage:=node("matchday-stand-stage")
    var study:=node("review-light") as OptionButton
    var before:=bank(stage)
    if not check(before[1]>0 and before[2]>1 and before[3]>0,"Need a populated, dressed crowd"):return false
    for light in [0,1,2,3,4,5,6]:
        if not await super.sky_pick(study,light):return false
        var sample:=bank(stage)
        print("LIGHT ",light," crowd=",sample)
        if light==4 and not await capture("03-night-study.png"):return false
        if not check(sample==before,"Light study "+str(light)+" changed spectators from "+str(before)+" to "+str(sample)):return false
    return true
