extends "phase73_balance_route.gd"

func open_port() -> bool:
    if not await click("nav-world",true):return false
    var search:=node("atlas-find") as LineEdit
    if not check(search!=null,"Missing city search"):return false
    search.grab_focus()
    search.select_all()
    for letter in choose("Old Customs","Пуэрто-Каландра"):
        var event:=InputEventKey.new()
        event.pressed=true
        event.keycode=letter.to_upper().unicode_at(0)
        event.unicode=letter.unicode_at(0)
        root.push_input(event,true)
        await process_frame
    await step(KEY_ENTER)
    for i in 12:await process_frame
    var plates:={"official":"serrandia-02","region":"coast-01","association":"union-ports-01","memory":"quay-01"}
    for kind in plates:
        var plate:=node("atlas-"+kind) as TextureRect
        var expected:String=plates[kind]
        if not check(plate!=null and plate.is_visible_in_tree() and plate.texture!=null and
            plate.get_meta("plate","")=="symbol/"+expected,"Wrong current issuer "+kind):return false
    return true

func capacity(before:Dictionary)->bool:
    var fresh:bool=before.PortDistricts.size()==1
    var active:bool=before.PortDistricts.back().Edition!=null
    if not await open_port():return false
    var facts:=node("atlas-registration") as Label
    if not check(facts!=null and choose("Fictional campaign","Вымышленная кампания") in facts.text and
        (choose("original only","только оригинал") in facts.text)==(fresh or not active) and
        (choose("Union update","Решение союза") in facts.text)==fresh,"Incorrect current mandate"):return false
    if not await capture_folio("01-port.png",node("world-atlas-city-title")):return false
    if not await click("port-ruling",true):return false
    var report:=node("archive-selected-detail") as Label
    if not check(report!=null and choose("open bay","открытая бухта") in report.text and
        (choose("revision 2","версия 2") in report.text)==active and
        (node("port-carried")!=null)==active,"Wrong dated ruling "+str(report.text if report else "none")):return false
    if not await capture_folio("02-ruling.png",node("archive-desk")):return false
    if not await click("port-previous",true):return false
    report=node("archive-selected-detail") as Label
    if not check(report!=null and (choose("The city kept","оставили городу") in report.text if fresh else
        "24.07.2031" in report.text),"Wrong predecessor "+str(report.text if report else "none")):return false
    if fresh and not await open_port():return false
    if not await click("port-application" if fresh else "port-original",true):return false
    report=node("archive-selected-detail") as Label
    if not check(report!=null and choose("Regional office","Ведает регион") in report.text and
        choose("two capes","два мыса") in report.text and "31.12.2027" in report.text,"Rewrote 2026 filing"):return false
    if not await capture_folio("03-filing.png",node("archive-desk")):return false
    if fresh:
        for i in 2:
            if not await click("campaign-advance-week",true):return false
        if not await open_port():return false
        facts=node("atlas-registration") as Label
        if not check(facts!=null and choose("registered revision","закреплённую правку") in facts.text,
            "The union did not recognize the new filing"):return false
        if not await capture_folio("04-union.png",node("world-atlas-city-title")):return false
    var after:=await read_pointer_save()
    if not await click("campaign-load-command",true):return false
    for i in 800:
        await process_frame
        if node("campaign-loading")==null:break
    var status:=node("campaign-status") as Label
    if not check(status!=null and status.text==choose("Campaign loaded.","Кампания загружена."),"Load failed"):return false
    var saved:=await read_pointer_save()
    return check(saved.PortDistricts==before.PortDistricts and after.CurrentDate==saved.CurrentDate and
        saved.Harbour==before.Harbour and saved.History==after.History and saved.Transactions==after.Transactions,
        "Reload changed the register or ledger")
