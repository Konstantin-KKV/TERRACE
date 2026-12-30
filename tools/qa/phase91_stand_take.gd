extends "phase9_live_take.gd"

# Keep the original two lighting studies and the original post-reload proof.
func after_fixture(state:Dictionary,loaded:bool)->bool:
    if loaded:return await super.after_fixture(state,true)
    var mix:=preload("phase91_bus.gd").new()
    if not need(mix.start(self,folder),"Cannot start isolated Master capture"):return false
    var ok:=await super.after_fixture(state,false)
    if not need(mix.stop(start_us,last_us),"Incomplete Master recording"):return false
    return ok
