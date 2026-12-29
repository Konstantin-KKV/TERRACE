extends "phase8_neutral_ends.gd"

var visits:=0

func gate_button(window:Window,key:String)->bool:
    if key=="review-close":
        visits+=1
        if not await preload("phase9_count_check.gd").verify(self,window,read_slot(),"final-"+str(visits),true):return false
    return await super.gate_button(window,key)
