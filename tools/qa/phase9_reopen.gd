extends "phase9_routes.gd"

# Compare the first entry in a new process with returns to the same unchanged campaign.
func inspect_reopen(before:Dictionary,target:String,other:String,anchor:String)->bool:
    begin9(before)
    for count in 5:
        if count>0 and not await page9(other):return false
        if not await page9(target):return false
        var control:=node(anchor) as Control
        if not check(control!=null and control.is_visible_in_tree(),"Target not open "+anchor):return false
    if not await click("campaign-save-command",true):return false
    if not check(before==read_slot(),"Reopening changed campaign"):return false
    print("P9 REOPEN PASS ",target," ",FileAccess.get_sha256(save_path))
    return true

func capacity(before:Dictionary)->bool:
    return await inspect_reopen(before,"nav-matchday","nav-overview","fixture-binding")

func contribution(before:Dictionary)->bool:
    return await inspect_reopen(before,"read-career-path","read-day","career-path")
