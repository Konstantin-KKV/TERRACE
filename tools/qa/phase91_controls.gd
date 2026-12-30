extends "phase9_lab.gd"

# Sample the interior of the actual campaign styles. Borders and focus frames are separate.
func ink_test(style:StyleBox, fg:Color, tag:String)->void:
    var surfaces:Array[Color]=[]
    if style is StyleBoxFlat:
        surfaces.append(style.bg_color)
    elif style is StyleBoxTexture:
        var texture:Image=style.texture.get_image()
        if texture.is_compressed():texture.decompress()
        for u in range(2,9):
            for v in range(3,8):
                surfaces.append(texture.get_pixel(int(u*texture.get_width()/10.),int(v*texture.get_height()/10.))*style.modulate_color)
    if surfaces.is_empty():
        expect(false,"No paint "+tag)
        return
    var ratio:=21.
    for bg in surfaces:
        # Keep the more demanding of a light and dark backing if the stock is translucent.
        for ground in [Color("101316"),Color("eeede5")]:
            var paper:Color=ground.blend(bg)
            var lo:=paper.srgb_to_linear().get_luminance()
            var hi:=paper.blend(fg).srgb_to_linear().get_luminance()
            ratio=minf(ratio,(maxf(lo,hi)+.05)/(minf(lo,hi)+.05))
    contrast[tag]=ratio
    if ratio<4.5:print("LOW INK ",tag," ",ratio," ",fg.to_html(false)," ",surfaces[0].to_html())

func printing()->bool:
    var frame:Theme=campaign.find_child("campaign-navigation",true,false).theme
    for t0 in [theme,frame]:
        var layer:Theme=t0
        var prefix:="page/" if layer==theme else "frame/"
        var roles:=["Button","OptionButton"]
        if layer==theme:roles.append_array(["TerracePaperLink","TerraceDeskLink","TerracePayment","TerracePrimary","TerraceDestructive","TerraceTool","CheckBox","CheckButton"])
        for role in roles:
            for state in ["normal","hover","pressed","hover_pressed","disabled","focus"]:
                var box:=layer.get_stylebox("normal" if state=="focus" else state,role)
                var key:String="font_color" if state=="normal" else "font_"+state+"_color"
                ink_test(box,layer.get_color(key,role),prefix+role+"/"+state)
        for state in ["font_color","font_disabled_color","font_hover_color","font_accelerator_color"]:
            ink_test(layer.get_stylebox("hover" if state=="font_hover_color" else "panel","PopupMenu"),
                layer.get_color(state,"PopupMenu"),prefix+"popup/"+state)
    for role in ["LineEdit","TextEdit"]:
        for key in ["font_color","font_placeholder_color","font_readonly_color","font_selected_color"]:
            var box:=theme.get_stylebox("read_only" if key=="font_readonly_color" else "normal",role)
            if key=="font_selected_color":
                box=StyleBoxFlat.new()
                box.bg_color=theme.get_color("selection_color",role)
            ink_test(box,theme.get_color(key,role),role+"/"+key)
    print("SAMPLED ",contrast.size()," min=",contrast.values().min())
    expect(contrast.size()==88 and contrast.values().min()>=4.5,"Insufficient control contrast")
    return not failure and await super.printing()
