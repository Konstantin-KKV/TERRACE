extends "phase9_light.gd"

var visits:=0

func gate_button(window:Window,key:String)->bool:
    if key=="review-close":
        visits+=1
        if not await preload("phase9_count_check.gd").verify(self,window,read_slot(),"flags-"+str(visits),false):return false
    return await super.gate_button(window,key)
