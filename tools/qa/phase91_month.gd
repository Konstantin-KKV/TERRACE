extends "phase9_month.gd"

# Keep the original away-day proof intact, then cross the calendar boundary
# with the regular time controls. The next month's autosave is not a fixture.
func rest_of_month()->bool:
    if not await super.rest_of_month():return false
    if "--through-away" in OS.get_cmdline_user_args():return true
    await mark("monthend")
    if not await use("campaign-advance-week",3.0):return false
    var closing:=await saved()
    if not need(closing.get("CurrentDate","")=="2026-07-31","Week stopped on "+str(closing.get("CurrentDate"))):return false
    await mark("august")
    if not await use("campaign-advance-day",3.0):return false
    var opening:=await saved()
    if not need(opening.get("CurrentDate","")=="2026-08-01","Did not reach August"):return false
    if not need(opening.PersonalCareer.CharacterId==closing.PersonalCareer.CharacterId and
        opening.PersonalCareer.AwayDays[0]==closing.PersonalCareer.AwayDays[0] and
        opening.Choreographies[0].Outcome==closing.Choreographies[0].Outcome,
        "July history changed across August"):return false
    if not await use("campaign-load-command",2.5):return false
    var status:=view("campaign-status") as Label
    if not need(status!=null and status.text=="Кампания загружена.","August reload did not finish"):return false
    if not need(opening==await saved(),"August save drift"):return false
    await wait_for_reader(3.0)
    print("CALENDAR PASS ",closing.CurrentDate," ",opening.CurrentDate," ",total_inputs)
    return true

func exercise()->void:
    var mix:=preload("phase91_bus.gd").new()
    if not need(mix.start(self,folder),"Cannot start isolated Master capture"):return
    await super.exercise()
    need(mix.stop(0 if dry else origin,last),"Incomplete Master recording")
