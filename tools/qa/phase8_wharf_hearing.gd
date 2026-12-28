extends "phase8_home_ends.gd"

func capacity(before:Dictionary)->bool:
    var reject:=OS.get_cmdline_user_args().has("--no-repeat")
    var ramp:=OS.get_cmdline_user_args().has("--ramp")
    if not await desk():return false
    var vote:=node("wharf-hearing") as FoldableContainer
    if not check(vote!=null,"Missing the inaugural layout choice"):return false
    vote.folded=false
    for i in 4:await process_frame
    if not await capture_folio("01-debate.png",node("end-ground")):return false
    if not await click("wharf-Ramp" if ramp else "wharf-Gallery",true):return false
    var filed:=await read_pointer_save()
    var record:Dictionary=filed.OldEnd.Hearing
    if not check(filed.FormatVersion==238 and record.Request==int(ramp) and record.Verdict==(2 if reject else int(ramp)) and
        record.Opens=="2026-09-04" and filed.Transactions==before.Transactions and filed.Choreographies==before.Choreographies and
        filed.OldEnd.Settlement==before.OldEnd.Settlement,"The venue ignored actual service or changed a prior order"):return false
    if not await reload_career() or not await desk():return false
    if not check(node("wharf-hearing")==null and (node("end-carry")!=null)==(not ramp and not reject) and
        node("wharf-result")!=null,"Decision missing or incompatible reprint available"):return false
    if not await capture_folio("02-layout.png",node("end-ground")):return false
    if not await click("wharf-record",true):return false
    for i in 20:await process_frame
    var detail:=node("archive-selected-detail") as Label
    if not check(detail!=null and detail.is_visible_in_tree() and "Wharf Park" in detail.text and
        detail.global_position.y>=45 and detail.global_position.y+detail.size.y<=root.size.y+2,
        "Expected the actual layout decision in view: "+str(detail.get_global_rect() if detail else null)+" / "+str(detail.text if detail else "")):return false
    if not await capture("03-decision.png"):return false
    if not await desk() or not await click("wharf-opening",true):return false
    if not await capture("04-opening.png"):return false
    if not check(filed==await read_pointer_save(),"The decision was applied twice"):return false
    print("WHARF LAYOUT ",record.Request," verdict=",record.Verdict)
    return true
