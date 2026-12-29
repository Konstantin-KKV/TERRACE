extends RefCounted

# Independently count the people in the stored receipts. No private names or
# identifiers in the capture, and the camera's crowd marks are never added.
static func verify(host,window:Window,save:Dictionary,tag:String,neutral:=false)->bool:
    var stage:=window.find_child("matchday-stand-stage",true,false) as Control
    var button:=window.find_child("review-count",true,false) as Button
    var slip:=window.find_child("review-count-sheet",true,false) as Control
    var bounds:=Rect2(Vector2.ZERO,window.size)
    if not host.check(stage and button and slip and not slip.visible and bounds.encloses(button.get_global_rect()),
        "Attendance action missing or clipped"):return false
    var game:String=stage.get_meta("fixture_id")
    var people:=[{},{}]
    for stamp in save.PassportStamps:
        if stamp.FixtureId.replace("-","")==game:people[int(stamp.Venue)][stamp.CharacterId]=true
    for job in save.Choreographies:
        if job.FixtureId.replace("-","")==game and job.Outcome!=null:
            for person in job.Outcome.OrganizerParticipantIds+job.Outcome.PartnerParticipantIds:
                if not people[1].has(person):people[0][person]=true
    var total:int=people[0].size()+people[1].size()
    if not host.check(total>0,"This control needs real attendance records"):return false
    button.grab_focus()
    await host.process_frame
    var moment:String=window.get_meta("moment")
    for key in [KEY_SPACE,KEY_ESCAPE]:
        for pressed in [true,false]:
            if not is_instance_valid(window):return host.check(false,"Lost review on input")
            var event:=InputEventKey.new()
            event.keycode=key
            event.pressed=pressed
            window.push_input(event)
            await host.process_frame
        for frame in 5:await host.process_frame
        if is_instance_valid(window):
            print("REGISTER KEY ",key," ",window.get_meta("moment")," ",window.get_meta("playing")," ",slip.visible," ",button.button_pressed)
        if not host.check(is_instance_valid(window) and window.visible and window.get_meta("moment")==moment and
            not window.get_meta("playing") and button.button_pressed==slip.visible and slip.visible==(key==KEY_SPACE),
            "Opening the count changed the moment, resumed playback or dismissed the review"):return false
        if key==KEY_ESCAPE:break
        var headline:=slip.find_child("review-count-total",true,false) as Label
        var sides:=slip.find_child("review-count-sides",true,false) as Label
        var capacity:=slip.find_child("review-count-capacity",true,false) as Label
        var figures:=slip.find_child("review-count-figures",true,false) as Label
        var crowd:int=stage.get_meta("background_marks",-1)
        if not host.check(bounds.encloses(slip.get_global_rect()) and stage.get_global_rect().encloses(slip.get_global_rect()) and
            ("   "+str(total)) in headline.text and figures.text.ends_with("   "+str(crowd)) and crowd>0,
            "Incomplete attendance slip "+str([total,crowd,headline.text,figures.text,slip.get_global_rect(),stage.get_global_rect()])):return false
        var split:bool=host.choose("Neutral venue","Нейтральное поле") in sides.text
        if not host.check(split==neutral and (split or ("   "+str(people[0].size())+" ") in sides.text and
            sides.text.ends_with("   "+str(people[1].size()))) and capacity.text.count("·")==int(not neutral),
            "Mixed up visiting and home records"):return false
        for label in slip.find_children("*","Label",true,false):
            if not host.check(slip.get_global_rect().encloses(label.get_global_rect()),"Clipped attendance row "+str(label.name)):return false
        print("REGISTER ",tag," ",headline.text," ",sides.text," ",capacity.text," sample=",crowd)
        if not await host.capture("count-"+tag+".png"):return false
        var wide:=window.find_child("matchday-stand-stage-wide",true,false) as Button
        var standby:=wide.button_pressed
        for lens in [not standby,standby]:
            wide.button_pressed=lens
            for frame in 5:await host.process_frame
            var latest:int=stage.get_meta("background_marks",-1)
            var printed:=figures.text.replace(",","").replace(" ","").replace(" ","")
            if not host.check(printed.ends_with("   "+str(latest)) and stage.get_meta("wide_view")==lens and
                (latest==crowd)==(lens==standby) and headline.text.contains(str(total)),
                "Camera and current illustration disagree "+str([latest,printed,crowd])):return false
    return host.check(window.gui_get_focus_owner()==button,"Escape failed to return focus")
