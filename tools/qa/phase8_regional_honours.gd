extends "phase8_season_album.gd"

func inspect_run()->bool:
    var entries:=node("honours-index") as ItemList
    if not check(entries!=null,"Missing edition"):return false
    for i in entries.item_count:
        if entries.get_item_metadata(i)=="Reliability":
            entries.select(i)
            entries.ensure_current_is_visible()
            entries.item_selected.emit(i)
            for frame in 6:await process_frame
            return check(node("honours-run")!=null and (node("honours-sources") as OptionButton).item_count==3,
                "Incorrect public record count")
    return check(false,"No fully staffed run in the completed edition")

func capacity(_before:Dictionary)->bool:
    if not await show_year("2027") or not await click("honours-Regional",true):return false
    if not check(node("honours-district")!=null and node("yearbook-region")!=null,"Missing region in comparison"):return false
    if not check((node("honours-Regional") as Button).button_pressed and
        not (node("honours-National") as Button).button_pressed,"Lost active tier"):return false
    for key in ["yearbook-peer","yearbook-club"]:
        var entry:=node(key)
        if not check(entry!=null,"Missing verified highlight "+key):return false
        var record:String=entry.get_meta("source")
        if not await click(key,true):return false
        if not check(node("honours-record").get_meta("source")==record,"Highlight opened another receipt"):return false
    if not await click("honours-Regional",true) or not await inspect_run():return false
    var source:String=node("honours-record").get_meta("source")
    if not await capture_folio("01-region.png",node("honours-run")):return false
    if not await click("honours-International",true) or not await inspect_run():return false
    if not check(node("honours-withheld")!=null and node("honours-prior")==null,
        "An international title was issued to a single country"):return false
    if not await capture_folio("02-withheld.png",node("honours-withheld")):return false
    if not await click("honours-Regional",true) or not await inspect_run():return false
    if not await click("honours-prior",true):return false
    var year:=node("honours-year") as OptionButton
    var ref:=node("honours-reference") as OptionButton
    if not check(year.get_item_text(year.selected)=="2026" and ref.get_item_text(ref.selected)=="2027"
        and node("honours-run")!=null and node("honours-prior")==null,"Losing selection after jump"):return false
    var prior:String=node("honours-record").get_meta("source")
    if not check(prior!=source,"Receipt reused across years"):return false
    if not await click("honours-record",true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==prior.replace("-",""),
        "Jump missed the awarded event"):return false
    if not await capture_folio("03-receipt.png",node("archive-desk")):return false
    print("GODOT REGIONAL HONOURS PASS ",prior," / ",source)
    return true
