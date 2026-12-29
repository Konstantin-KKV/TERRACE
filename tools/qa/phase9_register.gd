extends "phase9_spectator.gd"

var visits:=0

func recorded_day(ticket:Dictionary)->Window:
    var replay:=await super.recorded_day(ticket)
    if not replay:return null
    visits+=1
    if not await preload("phase9_count_check.gd").verify(self,replay,JSON.parse_string(FileAccess.get_file_as_string(save_path)),"visit-"+str(visits)):return null
    return replay
