extends "phase8_port_district.gd"

func capacity(before:Dictionary)->bool:
    var origin:=OS.get_cmdline_user_args().has("--first-filing")
    var current:bool=before.PortDistricts.size()>1 and not origin
    var marker:="symbol/serrandia-02" if current else "symbol/serrandia-01"
    var heading:=choose("Regional register","Реестр региона") if origin else (choose("Port district register","Реестр портового округа") if current else choose("City register","Реестр города"))
    if not await open_port():return false
    if not await click("port-application" if origin else "port-ruling",true):return false
    if not await click("port-match",true):return false
    var plate:=node("port-issue-flag") as TextureRect
    if not check(plate!=null and plate.is_visible_in_tree() and plate.texture!=null and
        plate.get_meta("plate","")==marker and node("port-issue-region").get_meta("plate","")=="symbol/coast-01" and
        node("port-issue-union").get_meta("plate","")=="symbol/union-ports-01","Fixture issuer mismatch"):return false
    var stamp:int=plate.get_meta("asof")
    if not check(heading in (plate.get_parent().get_child(-1) as Label).text,"Undated administration"):return false
    if not await capture_folio("01-result.png",node("archive-desk")):return false
    if not await click("archive-open-news-desk",true):return false
    plate=node("press-issuer-flag") as TextureRect
    if not check(plate!=null and plate.is_visible_in_tree() and plate.get_meta("plate","")==marker and
        plate.get_meta("asof")==stamp and heading in (plate.get_parent().get_child(-1) as Label).text,"Newspaper date mismatch"):return false
    if not await capture_folio("02-cutting.png",node("news-masthead")):return false
    if not await open_port():return false
    if not await click("port-application" if origin else "port-ruling",true):return false
    if not await click("port-match",true):return false
    if OS.get_cmdline_user_args().has("--no-ticket"):
        return check(node("port-stub")==null,"An unticketed crew acquired an album visit")
    if not await click("port-stub",true):return false
    plate=node("album-issuer-flag") as TextureRect
    if not check(plate!=null and plate.is_visible_in_tree() and plate.get_meta("plate","")==marker and
        plate.get_meta("asof")==stamp and heading in (plate.get_parent().get_child(-1) as Label).text,
        "Ticket date mismatch"):return false
    var caption:=plate.get_parent().get_child(-1) as Label
    if not check(caption.get_theme_color("font_color").get_luminance()>0.5 and caption.size.y>=16,
        "Dark or clipped ink on the album mount"):return false
    if not await capture_folio("03-ticket.png",node("album-spread")):return false
    var saved:=await read_pointer_save()
    return check(saved.History==before.History and saved.PortDistricts==before.PortDistricts and
        saved.Fixtures==before.Fixtures and saved.Transactions==before.Transactions and
        saved.Choreographies==before.Choreographies,"Historical read changed the campaign")
