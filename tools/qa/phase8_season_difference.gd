extends "phase8_platform_route.gd"

func number(metric:String,column:String)->int:
    var cell:=platform_control("compare-"+metric+"-"+column) as Label
    return cell.text.to_int() if cell!=null else -1

func capacity(before:Dictionary)->bool:
    if not await click("nav-records",true) or not await click("read-comparison",true):return false
    if not await click("season-review-open",true):return false
    var picker:=platform_control("season-review-year") as OptionButton
    if not check(picker!=null and picker.get_item_index(2027)>=0,"Missing review year"):return false
    picker.select(picker.get_item_index(2027))
    picker.item_selected.emit(picker.selected)
    for i in 5:await process_frame
    if not await click("season-compare-activity",true):return false
    var dates:=platform_control("compare-range-selected") as Label
    if not check(dates!=null and "01.07.2027" in dates.text,"Wrong date range"):return false
    if not check(number("stories","previous")>0 and number("stories","selected")==0 and
        number("parcels","previous")==0 and number("parcels","selected")>0 and
        number("hours","previous")==5 and number("hours","selected")==5 and
        number("copies","previous")==0 and number("copies","selected")==20 and
        number("visits","previous")==0 and number("visits","selected")>0,"Comparison includes the wrong receipts"):return false
    print("PAIR stories=",number("stories","previous")," parcels=",number("parcels","selected"),
        " visits=",number("visits","selected"))
    if not await capture_folio("01-compare.png",platform_control("season-comparison-table")):return false
    if not await click("season-return-sources",true):return false
    if not check(platform_control("season-proof-work")!=null,"Missing underlying documents"):return false
    if not await click("season-compare-activity",true):return false
    picker.select(picker.get_item_index(2026))
    picker.item_selected.emit(picker.selected)
    for i in 5:await process_frame
    if not check(platform_control("season-comparison-table")==null and platform_control("season-compare-activity")==null,
        "Comparison shown before opening season"):return false
    if not await click("season-proof-work",true):return false
    if not check(platform_control("archive-open-document")!=null,"Missing original story receipt"):return false
    var viewed:=await read_pointer_save()
    if not check(viewed.Transactions==before.Transactions and viewed.History==before.History,"Changes while reading"):return false
    if not await reload_career():return false
    var copy:=await read_pointer_save()
    return check(copy==viewed,"Comparison did not survive reload")
