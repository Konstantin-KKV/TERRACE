extends SceneTree

# The Campaign tab contains the shipped scene with an isolated pilot save directory.
# The other tab deliberately supplies edge-case copy and rehearsal states.
const STATES := [
    ["normal", "Ready to print", "Готово к печати", "information"],
    ["hover", "Inspect the proof", "Посмотреть оттиск", "information"],
    ["focus", "Printer selected by keyboard", "Типография выбрана клавиатурой", "information"],
    ["disabled", "Print run locked", "Печать недоступна", "disabled"],
    ["empty", "No copies in the box", "В ящике пока нет экземпляров", "information"],
    ["loading", "Reading the printing ledger…", "Открываем книгу тиражей…", "information"],
    ["error", "The print order could not be read", "Не удалось прочитать заказ", "error"],
    ["insufficient_funds", "The print deposit exceeds the treasury", "В кассе не хватает денег на задаток", "warning"],
    ["pending_vote", "Council vote outstanding", "Совет ещё голосует", "pending"],
    ["approved", "Print run approved", "Тираж одобрен", "success"],
    ["rejected", "The proposal was rejected", "Предложение отклонено", "error"],
    ["cancelled", "Print order cancelled", "Заказ отменён", "information"],
    ["refunded", "Deposit returned", "Задаток возвращён", "success"],
    ["unknown_information", "Printer's name unknown", "Имя печатника неизвестно", "information"],
    ["long_translation", "North Quays Inter-District Association of Independent Travelling Supporters", "Межрайонное объединение независимых выездных болельщиков Северных причалов", "information"],
    ["old_save", "Earlier ledger opened", "Открыта книга из прежней версии", "information"],
    ["missing_asset", "Portrait unavailable · register entry retained", "Портрет отсутствует · запись в картотеке сохранена", "warning"],
]
const INKS := [
    ["red", "Red / white", "Красный / белый"],
    ["blue", "Blue / white", "Синий / белый"],
    ["black_white", "Black / white", "Чёрный / белый"],
    ["green", "Green / black", "Зелёный / чёрный"],
    ["yellow", "Yellow / black", "Жёлтый / чёрный"],
    ["burgundy", "Burgundy", "Бордовый"],
]
var russian := false
var tabs: TabContainer
var work: VBoxContainer
var theme: Theme
var field: ColorRect
var state_text: Label
var state_menu: OptionButton
var ink_menu: OptionButton
var action: Button
var reading: ProgressBar
var campaign: Control
var failure := false
var states:Array[Button]=[]

func _initialize() -> void:
    run.call_deferred()

func t(en: String, ru: String) -> String:
    return ru if russian else en

func expect(value: bool, message: String) -> void:
    if not value:
        push_error(message)
        failure = true

func title(parent: Control, content: String, font: String, size: int) -> Label:
    var label := Label.new()
    label.text = content
    label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
    label.add_theme_font_override("font", load("res://fonts/" + font))
    label.add_theme_font_size_override("font_size", size)
    parent.add_child(label)
    return label

func button(parent: Control, caption: String, variation: StringName = &"") -> Button:
    var node := Button.new()
    node.text = caption
    node.theme_type_variation = variation
    parent.add_child(node)
    return node

func apply_state(index: int) -> void:
    var entry: Array = STATES[index]
    state_text.text = entry[2 if russian else 1]
    state_text.add_theme_color_override("font_color", theme.get_color(entry[3], "TerraceState"))
    reading.visible = entry[0] == "loading"
    action.disabled = entry[0] in ["disabled", "loading", "insufficient_funds"]
    if entry[0] == "focus":
        action.grab_focus()

func apply_ink(index: int) -> void:
    field.color = theme.get_color(INKS[index][0], "TerraceClub")

func specimens(parent: Control) -> void:
    var scroll := ScrollContainer.new()
    scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
    scroll.follow_focus = true
    parent.add_child(scroll)
    scroll.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
    var wrap := MarginContainer.new()
    wrap.size_flags_horizontal = Control.SIZE_EXPAND_FILL
    for side in ["top", "bottom", "left", "right"]:
        wrap.add_theme_constant_override("margin_" + side, 30)
    scroll.add_child(wrap)
    work = VBoxContainer.new()
    work.add_theme_constant_override("separation", 13)
    wrap.add_child(work)
    title(work, t("Printer’s proof book", "Книга пробных оттисков"), "RobotoCondensed.ttf", 46)
    var stock := HFlowContainer.new()
    work.add_child(stock)
    for entry in INKS:
        var sample := ColorRect.new()
        sample.color = theme.get_color(entry[0], "TerraceClub")
        sample.custom_minimum_size = Vector2(76, 20)
        sample.tooltip_text = entry[2 if russian else 1]
        stock.add_child(sample)
    var settings := HFlowContainer.new()
    work.add_child(settings)
    ink_menu = OptionButton.new()
    settings.add_child(ink_menu)
    for entry in INKS:
        ink_menu.add_item(entry[2 if russian else 1])
    ink_menu.item_selected.connect(apply_ink)
    state_menu = OptionButton.new()
    state_menu.fit_to_longest_item = false
    state_menu.custom_minimum_size.x = 600
    settings.add_child(state_menu)
    for entry in STATES:
        state_menu.add_item(entry[2 if russian else 1])
    state_menu.item_selected.connect(apply_state)
    var issue := PanelContainer.new()
    work.add_child(issue)
    var paper := HBoxContainer.new()
    issue.add_child(paper)
    field = ColorRect.new()
    field.custom_minimum_size.x = 19
    paper.add_child(field)
    var body := VBoxContainer.new()
    body.size_flags_horizontal = Control.SIZE_EXPAND_FILL
    paper.add_child(body)
    title(body, t("North Quays Independent Supporters’ Printing Cooperative", "Независимая типографская артель болельщиков Северных причалов"), "PT_Serif-Web-Regular.ttf", 32)
    title(body, t("Annual print ledger  /  £1,245,600.00", "Годовой оборот типографии  /  1 245 600,00 £"), "IBMPlexSans.ttf", 23)
    var controls := HFlowContainer.new()
    body.add_child(controls)
    action = button(controls, t("Print proof", "Снять оттиск"), &"TerracePrimary")
    var inspect := button(controls, t("Inspect plates", "Осмотреть формы"))
    inspect.name = "proof-inspect"
    inspect.toggle_mode = true
    inspect.tooltip_text = t("Keep this plate selected", "Оставить эту форму выбранной")
    var cancel := button(controls, t("Cancel order", "Отменить заказ"), &"TerraceDestructive")
    var blocked := button(controls, t("Send to press", "Передать в печать"))
    blocked.disabled = true
    var notice := PanelContainer.new()
    var backing := StyleBoxFlat.new()
    backing.bg_color = Color("#232629")
    backing.content_margin_left = 16
    backing.content_margin_top = 9
    backing.content_margin_bottom = 9
    notice.add_theme_stylebox_override("panel", backing)
    body.add_child(notice)
    state_text = Label.new()
    state_text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
    notice.add_child(state_text)
    reading = ProgressBar.new()
    reading.indeterminate = true
    body.add_child(reading)
    action.pressed.connect(func(): state_menu.select(9); apply_state(9))
    cancel.pressed.connect(func(): state_menu.select(11); apply_state(11))
    var catalogue := HFlowContainer.new()
    catalogue.add_theme_constant_override("h_separation", 20)
    catalogue.add_theme_constant_override("v_separation", 9)
    work.add_child(catalogue)
    for entry in STATES:
        var specimen := HBoxContainer.new()
        specimen.custom_minimum_size.x = 323
        catalogue.add_child(specimen)
        var stripe := ColorRect.new()
        stripe.custom_minimum_size.x = 7
        stripe.color = theme.get_color(entry[3], "TerraceState")
        specimen.add_child(stripe)
        var sample := Button.new()
        sample.text = entry[2 if russian else 1]
        sample.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
        states.append(sample)
        sample.tooltip_text = sample.text
        sample.size_flags_horizontal = Control.SIZE_EXPAND_FILL
        specimen.add_child(sample)
        var index := STATES.find(entry)
        sample.pressed.connect(func(): state_menu.select(index); apply_state(index))
    var settings_tools := HFlowContainer.new()
    work.add_child(settings_tools)
    var search := LineEdit.new()
    search.placeholder_text = t("Find a press proof", "Найти оттиск")
    search.custom_minimum_size.x = 250
    settings_tools.add_child(search)
    search.text_changed.connect(func(query: String):
        for specimen in catalogue.get_children():
            var example := specimen.get_child(1) as Button
            specimen.visible = query.is_empty() or example.text.to_lower().contains(query.to_lower()))
    var tools := MenuButton.new()
    tools.flat = false
    tools.name = "proof-tools"
    tools.focus_mode = Control.FOCUS_ALL
    tools.text = t("Proof tools", "Инструменты пробной печати")
    settings_tools.add_child(tools)
    tools.get_popup().add_item(t("Inspect selected proof", "Осмотреть выбранный оттиск"), 1)
    var modal := AcceptDialog.new()
    modal.name = "proof-modal"
    modal.title = t("Print inspection", "Проверка оттиска")
    var panel := StyleBoxFlat.new()
    var design := (campaign.find_child("campaign-navigation", true, false) as Control).theme
    panel.bg_color = design.get_color("panel", "TerraceDesign")
    for edge in [SIDE_LEFT, SIDE_RIGHT]: panel.set_content_margin(edge, 24)
    for edge in [SIDE_TOP, SIDE_BOTTOM]: panel.set_content_margin(edge, 22)
    modal.add_theme_stylebox_override("panel", panel)
    modal.dialog_autowrap = true
    modal.min_size = Vector2i(548, 216)
    modal.get_label().add_theme_color_override("font_color", design.get_color("text", "TerraceDesign"))
    modal.get_label().add_theme_font_override("font", load("res://fonts/PT_Serif-Web-Regular.ttf"))
    modal.get_label().add_theme_font_size_override("font_size", 21)
    parent.add_child(modal)
    tools.get_popup().id_pressed.connect(func(_id: int):
        modal.dialog_text = state_text.text
        modal.popup_centered())
    apply_ink(0)
    apply_state(0)

# Test the fonts that this client actually resolved, with and without its local art catalog.
func reading_proof() -> void:
    var alphabet:="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789"
    alphabet+="АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя"
    var regional:="ČćĐđŽžŠšŁłĽľÉéĞğİıÑñÁáãõÜüØøŐő"
    var fonts:={}
    for file in ["IBMPlexSans.ttf","RobotoCondensed.ttf","PT_Sans-Web-Regular.ttf","PT_Serif-Web-Regular.ttf"]:
        var bundled:=load("res://fonts/"+file) as Font
        expect(bundled!=null,"Missing face "+file)
        fonts[file]=bundled
    for target in campaign.find_children("*","Control",true,false):
        if not (target is Button or target is Label):continue
        var face:Font=target.get_theme_font("font")
        if face==null:continue
        var family:=face.get_font_name()
        if family.is_empty() or fonts.has(family):continue
        fonts[family]=face
    for role in fonts:
        var face:Font=fonts[role]
        if face==null:continue
        var missing:=""
        var extra:=""
        for letter in alphabet:
            if not face.has_char(letter.unicode_at(0)):missing+=letter
        for letter in regional:
            if not face.has_char(letter.unicode_at(0)):extra+=letter
        var en:=face.get_string_size("Łódź · Niš · Jović · West stand",HORIZONTAL_ALIGNMENT_LEFT,-1,19)
        var ru:=face.get_string_size("Выезд · Нижний Новгород · 29 сентября",HORIZONTAL_ALIGNMENT_LEFT,-1,19)
        print("READING ",role," missing=[",missing,"] regional=[",extra,"] EN=",en," RU=",ru)
        expect(missing.is_empty() and extra.is_empty() and en.x>0 and ru.x>0,"Incomplete reading coverage for "+str(role))
    expect(fonts.size()>4,"No resolved campaign font")
    if "--require-kit-visuals" in OS.get_cmdline_user_args():
        for family in ["Oswald SemiBold","IBM Plex Sans SemiBold","IBM Plex Mono Medium"]:
            expect(fonts.has(family),"Expected local face "+family)
    if "--bundled-faces" in OS.get_cmdline_user_args():
        expect(fonts.has("Roboto Condensed") and fonts.has("IBM Plex Sans") and not fonts.has("Oswald SemiBold"),
            "Local type has masked the bundled test")

func bounded_samples() -> void:
    for frame in 5:await process_frame
    var wrapped:=0
    for sample in states:
        var plate:=sample.get_theme_stylebox("normal")
        var face:=sample.get_theme_font("font")
        var size:=sample.get_theme_font_size("font_size")
        var content:=sample.size-plate.get_minimum_size()
        var single:=face.get_string_size(sample.text,HORIZONTAL_ALIGNMENT_LEFT,-1,size)
        if single.x>content.x+1:
            wrapped+=1
            expect(not sample.clip_text and content.y>=single.y*2-2,"Lost line: "+sample.text)
        expect(sample.get_global_rect().end.x<=root.get_visible_rect().end.x+1,"Horizontal overflow: "+sample.text)
    print("PROOF SIZE ",root.size," scale=",root.content_scale_factor," wrapped=",wrapped)

func activate_samples() -> void:
    var hit:=states[0].get_global_rect().get_center()
    expect(root.get_visible_rect().has_point(hit),"First state is not reachable")
    var hover:=InputEventMouseMotion.new()
    hover.position=hit
    root.push_input(hover,true)
    await process_frame
    for down in [true,false]:
        var pointer:=InputEventMouseButton.new()
        pointer.button_index=MOUSE_BUTTON_LEFT
        pointer.position=hit
        pointer.pressed=down
        root.push_input(pointer,true)
        await process_frame
    expect(state_menu.selected==0 and state_text.text==states[0].text and not action.disabled,"Pointer selection")
    states[3].grab_focus()
    for down in [true,false]:
        var key:=InputEventKey.new()
        key.keycode=KEY_SPACE
        key.pressed=down
        root.push_input(key)
        await process_frame
    expect(state_menu.selected==3 and state_text.text==states[3].text and action.disabled,"Keyboard selection")

func run() -> void:
    await exercise_library()
    if not OS.get_cmdline_user_args().has("--interactive") or failure:
        quit(1 if failure else 0)

func exercise_library() -> void:
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var isolated := "terrace-component-lab-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    expect(ProjectSettings.globalize_path("user://campaign-save.json").get_base_dir().get_file() == isolated, "Unsafe test directory")
    if failure:
        quit(1)
        return
    var config := ConfigFile.new()
    config.set_value("interface", "language", "ru" if russian else "en")
    config.save("user://interface.cfg")
    tabs = TabContainer.new()
    root.add_child(tabs)
    tabs.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
    var samples := Control.new()
    samples.name = "Specimens"
    tabs.add_child(samples)
    campaign = load("res://MainScene.tscn").instantiate()
    tabs.add_child(campaign)
    theme = campaign.theme
    var nav := campaign.find_child("campaign-navigation", true, false) as Control
    for role in ["Button", "OptionButton", "CheckButton", "CheckBox", "TerracePrimary", "TerraceDestructive",
            "TerraceTool", "TerracePayment", "TerracePaperLink", "TerraceDeskLink"]:
        for slot in ["normal", "hover", "pressed", "hover_pressed", "disabled", "focus"]:
            expect(theme.has_stylebox(slot, role), "Missing control surface " + role + "/" + slot)
        var outline := theme.get_stylebox("focus", role) as StyleBoxFlat
        expect(outline != null and not outline.draw_center, "Opaque keyboard focus " + role)
    reading_proof()
    var frame := nav.theme
    for surface in ["TerraceState","TerracePaperState"]:
        var bg := frame.get_color("panel" if surface=="TerraceState" else "paper","TerraceDesign").srgb_to_linear().get_luminance()
        var seen := []
        for state in ["error","warning","pending","success"]:
            var value := theme.get_color(state,surface)
            var lum := value.srgb_to_linear().get_luminance()
            expect(value not in seen and frame.get_color(state,surface)==value,"Mixed signal: "+surface+"/"+state)
            seen.append(value)
            expect((maxf(bg,lum)+0.05)/(minf(bg,lum)+0.05)>=4.5,"Low signal contrast: "+surface+"/"+state)
            for club in INKS:
                expect(value!=theme.get_color(club[0],"TerraceClub"),"Club colour reused: "+club[0])
            print("SIGNAL ",surface," ",state," ",value.to_html(false)," ratio=",(maxf(bg,lum)+0.05)/(minf(bg,lum)+0.05))
    for palette in ["blue", "red", "chalk", "green"]:
        for pair in [["on_deep", "deep"], ["on_deep", "selected_hover"], ["on_accent", "accent"], ["ink", "panel"]]:
            var foreground: String = palette + "_" + pair[0]
            var background: String = "panel" if pair[1] == "panel" else palette + "_" + pair[1]
            var token_type := "TerraceDesign" if background == "panel" else "TerracePalette"
            expect(frame.has_color(foreground, "TerracePalette") and frame.has_color(background, token_type), "Missing palette tokens")
            var fg := frame.get_color(foreground, "TerracePalette").srgb_to_linear().get_luminance()
            var bg := frame.get_color(background, token_type).srgb_to_linear().get_luminance()
            expect((maxf(fg, bg) + 0.05) / (minf(fg, bg) + 0.05) >= 4.5, foreground + " on " + background)
    tabs.theme = theme
    tabs.set_tab_title(0, t("Printing bench", "Печатный стол"))
    tabs.set_tab_title(1, t("Pilot campaign", "Пилотная кампания"))
    specimens(samples)
    tabs.current_tab = 0
    await process_frame
    if "--large-ui" in OS.get_cmdline_user_args():root.content_scale_factor=1.25
    await bounded_samples()
    if "--live-resize" in OS.get_cmdline_user_args():
        var previous:=root.size
        for size in [Vector2i(1280,720),Vector2i(1920,1080),previous]:
            root.size=size
            await bounded_samples()
            expect(root.size==size,"Live resize failed")
    for i in STATES.size():
        apply_state(i)
        await process_frame
        expect(root.get_visible_rect().encloses(action.get_global_rect()), "Action outside viewport " + str(i))
        expect(state_text.text == STATES[i][2 if russian else 1], "State text " + str(i))
        expect(theme.has_color(STATES[i][3], "TerraceState"), "Missing semantic ink " + STATES[i][3])
        if STATES[i][0] == "focus":
            expect(action.has_focus(), "Keyboard focus")
        if STATES[i][0] == "loading":
            expect(reading.visible and action.disabled, "Loading action failed")
    for i in INKS.size():
        apply_ink(i)
        var ink := theme.get_color(INKS[i][0], "TerraceClubText").srgb_to_linear().get_luminance()
        var panel := frame.get_color("panel", "TerraceDesign").srgb_to_linear().get_luminance()
        expect(theme.has_color(INKS[i][0], "TerraceClubText") and (ink + 0.05) / (panel + 0.05) >= 4.5, "Unreadable field ink " + INKS[i][0])
        expect(theme.has_color(INKS[i][0], "TerraceClub"), "Missing club ink " + INKS[i][0])
    for n in ["campaign-club-identity", "design-name-input", "world-atlas", "assembly-governance-kind", "workshop-tabs", "nav-matchday", "nav-museum", "nav-relationships", "nav-records"]:
        expect(campaign.find_child(n, true, false) != null, "Missing campaign specimen " + n)
    if "--exercise" in OS.get_cmdline_user_args():await activate_samples()
    apply_ink(5)
    ink_menu.select(5)
    state_menu.select(7)
    apply_state(7)
    states[7].grab_focus()
    await process_frame
    var capture_dir := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not capture_dir.is_empty() and DisplayServer.get_name() != "headless":
        await RenderingServer.frame_post_draw
        var target := capture_dir.path_join("component-laboratory-%s.png" % ("ru" if russian else "en"))
        expect(root.get_texture().get_image().save_png(target) == OK, "Could not capture laboratory")
    if not failure:
        print("GODOT COMPONENT LAB PASS: 17 bounded actions, four palettes, six field inks, nine live campaign controls, ", "RU" if russian else "EN")
