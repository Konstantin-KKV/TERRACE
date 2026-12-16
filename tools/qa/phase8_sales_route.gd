extends "phase8_portfolio_route.gd"

func exercise()->void:
    await super.exercise()
    if failed:return
    var state:=await snapshot()
    var sale:Dictionary=state.PersonalCareer.Press.Publication[1]
    if not await use("read-honours"):return
    if not need(named("honours-stall")==null,"Group could read private sales"):return
    if not await use("campaign-career-mode") or not await use("read-annual"):return
    var label:=named("honours-sales") as Label
    if not need(label!=null and label.is_visible_in_tree() and "8" in label.text and
        gid(named("honours-stall").get_meta("source",""))==gid(sale.Id),"Wrong annual issue or sold count"):return
    if not await shot("14-year",label):return
    if not await use("honours-stall"):return
    var line:=named("print-year-source") as Label
    if not need(line!=null and line.is_visible_in_tree() and gid(line.get_meta("source",""))==gid(sale.Id)
        and named("print-cover-book").is_visible_in_tree(),"Sale link did not reach original ledger"):return
    if not await shot("15-units",line):return
    var after:=await snapshot()
    if not need(after.Transactions==state.Transactions and after.PersonalCareer.Press==state.PersonalCareer.Press and
        not after.PersonalCareer.has("Portfolio"),"Review changed credit, accounts or circulation"):return
    print("GODOT YEAR SALES PASS ",local("EN","RU")," ",root.size," sold=8 issues=1 joint=8 receipt=1 private=1")
