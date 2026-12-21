extends "phase8_banner_route.gd"

# Keep the interactive route, its input checks and the real price intact.
# The additional frames hold each control long enough to read in a 24 fps movie.
func tap(name: String, keyboard := false) -> bool:
    for i in 12: await process_frame
    var ok := await super.tap(name, keyboard)
    for i in 16: await process_frame
    return ok

func shot(key: String, anchor: Control = null, offset := 0.1) -> bool:
    if not await super.shot(key,anchor,offset): return false
    for i in 30: await process_frame
    return true

func exercise() -> void:
    if not need(film and not folder.is_empty(), "Use a fresh private film folder and --film"): return
    await super.exercise()
    if failed: return
    var state := await snapshot()
    if not need(state.StandDesigns.size()==1 and state.Choreographies.size()==1, "Missing paid proof"): return
    var order: Dictionary = state.Choreographies[0]
    var design: Dictionary = state.StandDesigns[0]
    var ledger: Array = state.Transactions.filter(func(t): return t.Id==order.TransactionId)
    if not need(ledger.size()==1 and ledger[0].Amount==-order.Cost and order.Design.DesignId==design.Id and
        state.History.any(func(e): return e.Id==order.ConfirmationHistoryId and e.Type=="ChoreographyConfirmed"),
        "Movie did not reach the paid order receipt"): return
    var file := folder.path_join("workshop-evidence.json")
    if not need(not FileAccess.file_exists(file), "Use a new evidence directory"): return
    var out := FileAccess.open(file,FileAccess.WRITE)
    if not need(out!=null, "Cannot write recording evidence"): return
    var stamps := {}
    for image in DirAccess.get_files_at(folder):
        if image.ends_with(".png"): stamps[image]=FileAccess.get_sha256(folder.path_join(image))
    if not need(stamps.size()==10, "Expected ten original screenshots"): return
    out.store_string(JSON.stringify({"language":local("en","ru"),"date":state.CurrentDate,
        "profile":ProjectSettings.globalize_path("user://").trim_suffix("/").get_file(),
        "design":design.Id,"edition":design.Revisions[0].HistoryId,"order":order.Id,"fixture":order.FixtureId,
        "approval":order.ConfirmationHistoryId,"transaction":order.TransactionId,"cost":order.Cost,
        "save_sha256":FileAccess.get_sha256("user://campaign-save.json"),"frames":stamps},"    "))
    out.close()
    print("GODOT WORKSHOP FOOTAGE PASS ",design.Id," receipt=",order.ConfirmationHistoryId," payment=",order.TransactionId)
