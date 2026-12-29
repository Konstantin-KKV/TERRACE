extends "phase73_stand_gallery.gd"

# Exercise the real density selector and the expanded workshop window.
func check_empty_plates(proof:Control,picker:OptionButton,expected:int)->bool:
    var fill:=named("preview-crowd") as OptionButton
    var inspect:=named("design-inspect") as Button
    var previous:=picker.selected
    var amount:=fill.selected
    var sky:int=proof.get_meta("weather_study")
    if not need(not folder.is_empty() and DisplayServer.get_name()!="headless","Requires native capture"):return false
    proof.call("SetWide",true)
    var samples:=0
    for i in picker.item_count:
        picker.select(i)
        picker.item_selected.emit(i)
        var key:String=proof.get_meta("preview_venue")
        for value in [0,3,4,0]:
            fill.select(value)
            fill.item_selected.emit(value)
            await process_frame
            await present_frame()
            var people:int=[0,252,504,806,1008][value]
            if not need(proof.get_meta("rendered_people")==people and proof.get_meta("weather_study")==sky,
                "Rehearsal count changed "+key+" "+str(value)):return false
            if value!=0:
                if not await activate(inspect):return false
                for frame in 4:await process_frame
                if not need(proof.get_window()!=root and proof.get_meta("rendered_people")==people and
                    proof.get_meta("preview_venue")==key and proof.get_meta("wide_view"),"Lost expanded projection"):return false
                if not await shot("full-"+key+"-"+str(people)):return false
                var escape:=InputEventKey.new()
                escape.keycode=KEY_ESCAPE
                escape.pressed=true
                root.push_input(escape)
                for frame in 4:await process_frame
                if not need(proof.get_window()==root and inspect.has_focus(),"Focus lost after inspection"):return false
            samples+=1
    picker.select(previous)
    picker.item_selected.emit(previous)
    fill.select(amount)
    fill.item_selected.emit(amount)
    proof.call("SetWide",false)
    await process_frame
    await present_frame()
    if not need(samples==24 and proof.get_meta("rendered_people")==expected,"Study settings leaked"):return false
    print("GODOT REHEARSAL PASS ",samples," readings and 12 expanded views")
    return true
