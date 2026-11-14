extends SceneTree

# CPU-only FreeType/SVG rasterization. No installed-font fallback or GPU rendering.
func _initialize():
    var args = OS.get_cmdline_user_args()
    if args.size() != 4:
        push_error("Expected definitions.json font-directory svg-directory output-directory")
        quit(1)
        return
    var definitions = JSON.parse_string(FileAccess.get_file_as_string(args[0]))
    DirAccess.make_dir_recursive_absolute(args[3])
    for entry in definitions:
        var image: Image
        if entry.has("text"):
            var font = FontFile.new()
            if font.load_dynamic_font(args[1].path_join(entry.font)) != OK:
                fail("Cannot load font: " + entry.font)
                return
            font.antialiasing = TextServer.FONT_ANTIALIASING_GRAY
            font.multichannel_signed_distance_field = false
            var em = 1024
            var canvas = Image.create(em * (entry.text.length() + 1), em * 2, false, Image.FORMAT_RGBA8)
            var pen = Vector2(64, 1440)
            for index in entry.text.length():
                var code = entry.text.unicode_at(index)
                if not font.has_char(code):
                    fail("Missing glyph: " + entry.id + " U+%04X" % code)
                    return
                var glyph = font.get_glyph_index(em, code, 0)
                if glyph == 0:
                    fail("Tofu glyph: " + entry.id)
                    return
                var size = Vector2i(em, 0)
                font.render_glyph(0, size, glyph)
                var atlas = font.get_texture_image(0, size, font.get_glyph_texture_idx(0, size, glyph))
                atlas.convert(Image.FORMAT_RGBA8)
                var uv = font.get_glyph_uv_rect(0, size, glyph)
                var offset = font.get_glyph_offset(0, size, glyph)
                canvas.blend_rect(atlas, Rect2i(uv), Vector2i(pen + offset))
                pen.x += font.get_glyph_advance(0, em, glyph).x
            image = canvas
        else:
            image = Image.new()
            var svg = FileAccess.get_file_as_string(args[2].path_join(entry.svg))
            svg = svg.replace('stroke="currentColor"', 'stroke="#ffffff"')
            # Rasterize at 2x final resolution before downsampling.
            if image.load_svg_from_string(svg, 1024.0 / 24.0) != OK:
                fail("Cannot rasterize SVG: " + entry.id)
                return
        var ink = image.get_used_rect()
        if ink.size.x <= 0 or ink.size.y <= 0:
            fail("Empty candidate: " + entry.id)
            return
        image = image.get_region(ink)
        var ratio = 480.0 / max(image.get_width(), image.get_height())
        image.resize(max(1, roundi(image.get_width() * ratio)), max(1, roundi(image.get_height() * ratio)), Image.INTERPOLATE_LANCZOS)
        image.convert(Image.FORMAT_RGBA8)
        for y in image.get_height():
            for x in image.get_width():
                image.set_pixel(x, y, Color(1, 1, 1, image.get_pixel(x, y).a))
        var output = Image.create(512, 512, false, Image.FORMAT_RGBA8)
        output.blit_rect(image, Rect2i(Vector2i.ZERO, image.get_size()), (Vector2i(512,512) - image.get_size()) / 2)
        if output.save_png(args[3].path_join(entry.id + ".png")) != OK:
            fail("Cannot save: " + entry.id)
            return
    print("PASS: rendered ", definitions.size(), " white 512px candidates; every text glyph exists in its explicit font.")
    quit(0)

func fail(message: String):
    push_error(message)
    quit(1)
