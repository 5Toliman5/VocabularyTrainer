"""Renders the textures of the casino table with Cycles.

blender -b --factory-startup --python design/blender/casino.py -- [asset ...]

One unit is 100 pixels of the 1440x900 design surface; images are twice that size.
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', 'VocabularyTrainer.Desktop', 'Assets'))
FONTS = 'C:/Windows/Fonts/'
SCALE = 2
PI = math.pi


def srgb(code):
    """Hex colour as the linear RGBA Blender expects."""
    channels = [int(code[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in channels) + (1.0,)


# ---- Scene -------------------------------------------------------------------

def reset(samples=192):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    prefs = bpy.context.preferences.addons['cycles'].preferences
    prefs.compute_device_type = 'OPTIX'
    prefs.get_devices()
    for device in prefs.devices:
        device.use = device.type == 'OPTIX'
    scene.cycles.device = 'GPU'
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.view_settings.view_transform = 'Standard'
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.film_transparent = True
    return scene


def world(strength, top='fff4e2', bottom='3a2a20'):
    """A warm gradient around the scene, so that metal has something to reflect."""
    scene = bpy.context.scene
    scene.world = bpy.data.worlds.new('w')
    scene.world.use_nodes = True
    nodes, links = scene.world.node_tree.nodes, scene.world.node_tree.links
    coords = nodes.new('ShaderNodeTexCoord')
    noise = nodes.new('ShaderNodeTexNoise')
    noise.inputs['Scale'].default_value = 1.6
    ramp = nodes.new('ShaderNodeValToRGB')
    ramp.color_ramp.elements[0].position = 0.38
    ramp.color_ramp.elements[0].color = srgb(bottom)
    ramp.color_ramp.elements[1].position = 0.68
    ramp.color_ramp.elements[1].color = srgb(top)
    links.new(coords.outputs['Generated'], noise.inputs['Vector'])
    links.new(noise.outputs['Fac'], ramp.inputs['Fac'])
    background = nodes['Background']
    links.new(ramp.outputs['Color'], background.inputs['Color'])
    background.inputs['Strength'].default_value = strength


def sun(energy, tilt, heading, softness, colour='fff0dc'):
    light = bpy.data.lights.new('sun', 'SUN')
    light.energy = energy
    light.angle = math.radians(softness)
    light.color = srgb(colour)[:3]
    ob = bpy.data.objects.new('sun', light)
    # Tilted towards the upper left of the picture.
    ob.rotation_euler = (math.radians(-tilt), 0, math.radians(heading))
    bpy.context.scene.collection.objects.link(ob)


def area(energy, size, location, colour='ffe3bd'):
    light = bpy.data.lights.new('area', 'AREA')
    light.energy = energy
    light.size = size
    light.color = srgb(colour)[:3]
    ob = bpy.data.objects.new('area', light)
    ob.location = location
    ob.rotation_euler = (-Vector(location)).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.collection.objects.link(ob)


def studio():
    """The same light for every loose object, matching the lamp over the table."""
    world(0.55)
    sun(2.2, 38, 40, 25)
    area(45, 2.5, (-2.5, 2.0, 3.0))


def camera(width, height, lean=0.0):
    """Orthographic, looking down; lean shows the near side of thick things."""
    scene = bpy.context.scene
    cam = bpy.data.cameras.new('cam')
    cam.type = 'ORTHO'
    cam.ortho_scale = max(width, height) / 100
    ob = bpy.data.objects.new('cam', cam)
    angle = math.radians(lean)
    ob.location = (0, -20 * math.sin(angle), 20 * math.cos(angle))
    ob.rotation_euler = (angle, 0, 0)
    scene.collection.objects.link(ob)
    scene.camera = ob
    scene.render.resolution_x = int(width * SCALE)
    scene.render.resolution_y = int(height * SCALE)


def render(name, jpeg=False):
    scene = bpy.context.scene
    if jpeg:
        scene.render.film_transparent = False
        scene.render.image_settings.file_format = 'JPEG'
        scene.render.image_settings.color_mode = 'RGB'
        scene.render.image_settings.quality = 93
    scene.render.filepath = os.path.join(OUT, name + ('.jpg' if jpeg else '.png'))
    bpy.ops.render.render(write_still=True)


def shadow_catcher(size=12, z=0.0):
    bpy.ops.mesh.primitive_plane_add(size=size, location=(0, 0, z))
    bpy.context.object.is_shadow_catcher = True


def clear_haze(name, floor=0.09):
    path = os.path.join(OUT, name + '.png')
    image = bpy.data.images.load(path)
    pixels = np.empty(len(image.pixels), np.float32)
    image.pixels.foreach_get(pixels)
    rgba = pixels.reshape(-1, 4)
    shade = rgba[:, :3].max(axis=1) < 0.04
    rgba[shade, 3] = np.clip((rgba[shade, 3] - floor) / (1 - floor), 0, 1)
    image.pixels.foreach_set(pixels)
    image.filepath_raw = path
    image.file_format = 'PNG'
    image.save()


def silhouette_shadow(name, margin, layers):
    """
    A shadow made from the outline of a rendered object, kept apart from it so that the app can leave it
    on the cloth while the object moves. layers = (shift x, shift y, blur, strength) in design pixels.
    """
    source = bpy.data.images.load(os.path.join(OUT, name + '.png'))
    width, height = source.size
    pixels = np.empty(width * height * 4, np.float32)
    source.pixels.foreach_get(pixels)
    pad = margin * SCALE
    # Rows run bottom to top in Blender, so "down" is towards row zero.
    outline = np.pad(pixels.reshape(height, width, 4)[..., 3], pad)
    light = np.ones_like(outline)
    for dx, dy, blur, strength in layers:
        moved = np.roll(outline, (-dy * SCALE, dx * SCALE), (0, 1))
        sigma = blur * SCALE
        kernel = np.exp(-0.5 * (np.arange(-3 * sigma, 3 * sigma + 1) / sigma) ** 2)
        kernel /= kernel.sum()
        for axis in (0, 1):
            moved = np.apply_along_axis(lambda line: np.convolve(line, kernel, 'same'), axis, moved)
        light *= 1 - strength * moved
    result = np.zeros(outline.shape + (4,), np.float32)
    result[..., 3] = 1 - light
    image = bpy.data.images.new(name + '-shadow', outline.shape[1], outline.shape[0], alpha=True)
    image.pixels.foreach_set(result.ravel())
    image.filepath_raw = os.path.join(OUT, name + '-shadow.png')
    image.file_format = 'PNG'
    image.save()


# ---- Materials ---------------------------------------------------------------

def material(name, colour, roughness=0.5, metallic=0.0, bump=None, mottling=None, sheen=0.0, coat=0.0):
    """bump = (noise scale, strength, distance); mottling = (noise scale, other colour)."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = nodes['Principled BSDF']
    shader.inputs['Base Color'].default_value = srgb(colour)
    shader.inputs['Roughness'].default_value = roughness
    shader.inputs['Metallic'].default_value = metallic
    shader.inputs['Coat Weight'].default_value = coat
    if sheen:
        shader.inputs['Sheen Weight'].default_value = sheen
        shader.inputs['Sheen Roughness'].default_value = 0.4
        shader.inputs['Sheen Tint'].default_value = srgb('9fe0bd')
    coords = nodes.new('ShaderNodeNewGeometry')

    def noise(scale, detail=3.0):
        node = nodes.new('ShaderNodeTexNoise')
        node.inputs['Scale'].default_value = scale
        node.inputs['Detail'].default_value = detail
        links.new(coords.outputs['Position'], node.inputs['Vector'])
        return node

    if mottling:
        ramp = nodes.new('ShaderNodeValToRGB')
        ramp.color_ramp.elements[0].position = 0.35
        ramp.color_ramp.elements[0].color = srgb(colour)
        ramp.color_ramp.elements[1].position = 0.65
        ramp.color_ramp.elements[1].color = srgb(mottling[1])
        links.new(noise(mottling[0], 6).outputs['Fac'], ramp.inputs['Fac'])
        links.new(ramp.outputs['Color'], shader.inputs['Base Color'])
    if bump:
        node = nodes.new('ShaderNodeBump')
        node.inputs['Strength'].default_value = bump[1]
        node.inputs['Distance'].default_value = bump[2]
        links.new(noise(bump[0]).outputs['Fac'], node.inputs['Height'])
        links.new(node.outputs['Normal'], shader.inputs['Normal'])
    return mat


def gold(roughness=0.26):
    return material('gold', 'e2b65c', roughness, 1.0, bump=(38, 0.25, 0.01), mottling=(5, 'f4d488'))


def paper(colour, other):
    return material('paper', colour, 0.48, bump=(55, 0.35, 0.008), mottling=(2.2, other), coat=0.08)


# ---- Shapes ------------------------------------------------------------------

def link(name, data, mat=None):
    ob = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(ob)
    if mat:
        data.materials.append(mat)
    return ob


def rounded(width, height, radius, steps=8):
    points = []
    for cx, cy, start in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        for i in range(steps + 1):
            a = math.radians(start + 90 * i / steps)
            points.append((cx * (width / 2 - radius) + radius * math.cos(a),
                           cy * (height / 2 - radius) + radius * math.sin(a)))
    return points


def slab(points, z, thickness, mat, bevel=0.0, name='slab'):
    bm = bmesh.new()
    face = bm.faces.new([bm.verts.new((x, y, z)) for x, y in points])
    face.normal_update()
    if face.normal.z < 0:
        face.normal_flip()
    top = bmesh.ops.extrude_face_region(bm, geom=[face])
    bmesh.ops.translate(bm, vec=(0, 0, thickness), verts=[v for v in top['geom'] if isinstance(v, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    ob = link(name, mesh, mat)
    if bevel:
        mod = ob.modifiers.new('bevel', 'BEVEL')
        mod.width = bevel
        mod.segments = 3
        mod.limit_method = 'ANGLE'
    return ob


def wire(points, radius, mat, z=0.0, cyclic=False):
    curve = bpy.data.curves.new('wire', 'CURVE')
    curve.dimensions = '3D'
    curve.bevel_depth = radius
    curve.bevel_resolution = 4
    curve.use_fill_caps = True
    spline = curve.splines.new('POLY')
    spline.points.add(len(points) - 1)
    for point, (x, y) in zip(spline.points, points):
        point.co = (x, y, z, 1)
    spline.use_cyclic_u = cyclic
    return link('wire', curve, mat)


def glyph(value, size, mat, location, extrude=0.008, font='seguisym.ttf', angle=0.0):
    curve = bpy.data.curves.new('glyph', 'FONT')
    curve.body = value
    curve.font = bpy.data.fonts.load(FONTS + font, check_existing=True)
    curve.size = size
    curve.extrude = extrude
    curve.bevel_depth = extrude * 0.35
    curve.align_x = 'CENTER'
    curve.align_y = 'CENTER'
    ob = link('glyph', curve, mat)
    ob.location = location
    ob.rotation_euler = (0, 0, angle)
    return ob


def disc(radius, z, thickness, mat, location=(0, 0), bevel=0.0):
    points = [(location[0] + radius * math.cos(2 * PI * i / 96), location[1] + radius * math.sin(2 * PI * i / 96)) for i in range(96)]
    return slab(points, z, thickness, mat, bevel)


def circle(radius, centre=(0, 0)):
    return [(centre[0] + radius * math.cos(2 * PI * i / 96), centre[1] + radius * math.sin(2 * PI * i / 96)) for i in range(96)]


def velvet():
    """Short dense pile. The grain and the brushing are in the colour itself, where the denoiser keeps them."""
    mat = material('velvet', '0b5a39', 1.0, sheen=0.6)
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = nodes['Principled BSDF']
    shader.inputs['Specular IOR Level'].default_value = 0.08
    shader.inputs['Sheen Roughness'].default_value = 0.3
    position = nodes.new('ShaderNodeNewGeometry').outputs['Position']

    def noise(scale, detail, stretch=(1, 1, 1), turn=0.0):
        mapping = nodes.new('ShaderNodeMapping')
        mapping.inputs['Scale'].default_value = stretch
        mapping.inputs['Rotation'].default_value = (0, 0, turn)
        node = nodes.new('ShaderNodeTexNoise')
        node.inputs['Scale'].default_value = scale
        node.inputs['Detail'].default_value = detail
        links.new(position, mapping.inputs['Vector'])
        links.new(mapping.outputs['Vector'], node.inputs['Vector'])
        return node.outputs['Fac']

    def shade(source, low, high):
        """A factor around one that multiplies the colour."""
        node = nodes.new('ShaderNodeMapRange')
        node.inputs['From Min'].default_value, node.inputs['From Max'].default_value = 0.32, 0.68
        node.inputs['To Min'].default_value, node.inputs['To Max'].default_value = low, high
        links.new(source, node.inputs['Value'])
        return node.outputs['Result']

    def times(a, b):
        node = nodes.new('ShaderNodeMath')
        node.operation = 'MULTIPLY'
        links.new(a, node.inputs[0])
        links.new(b, node.inputs[1])
        return node.outputs['Value']

    tone = shade(noise(48, 2), 0.66, 1.38)                              # single tufts
    tone = times(tone, shade(noise(17, 3), 0.86, 1.15))                 # clumps
    tone = times(tone, shade(noise(1.1, 5, (1, 3.2, 1), 0.5), 0.84, 1.2))  # brushed nap
    tone = times(tone, shade(noise(0.45, 3), 0.9, 1.12))
    colour = nodes.new('ShaderNodeVectorMath')
    colour.operation = 'SCALE'
    colour.inputs[0].default_value = srgb('0b5a39')[:3]
    links.new(tone, colour.inputs['Scale'])
    links.new(colour.outputs['Vector'], shader.inputs['Base Color'])

    bump = nodes.new('ShaderNodeBump')
    bump.inputs['Strength'].default_value = 0.7
    bump.inputs['Distance'].default_value = 0.025
    links.new(noise(42, 2), bump.inputs['Height'])
    links.new(bump.outputs['Normal'], shader.inputs['Normal'])
    return mat


# ---- The table ---------------------------------------------------------------

def arc(y_ends, y_middle, x_from, x_to, steps=80):
    """A parabola given in design pixels."""
    points = []
    for i in range(steps + 1):
        t = i / steps
        x = x_from + (x_to - x_from) * t
        y = y_ends + (y_middle - y_ends) * (1 - (2 * t - 1) ** 2)
        points.append(((x - 720) / 100, (450 - y) / 100))
    return points


# The camera of someone at the table; Training/Projection.cs uses the same numbers.
DISTANCE, LEAN = 2000, math.radians(32)


def at(x, y, z=0.0):
    """A table point in design pixels as Blender units."""
    return ((x - 720) / 100, (450 - y) / 100, z / 100)


def screen(x, y, z=0.0):
    px, py = x - 720, y - 450
    depth = 1 - (py * math.sin(LEAN) + z * math.cos(LEAN)) / DISTANCE
    return 720 + px / depth, 450 + (py * math.cos(LEAN) - z * math.sin(LEAN)) / depth


def seated(point=None, width=1440, height=900):
    """The perspective camera; renders only the rectangle of the screen centred on the table point."""
    scene = bpy.context.scene
    cam = bpy.data.cameras.new('cam')
    cam.sensor_width = 36
    cam.sensor_fit = 'HORIZONTAL'
    cam.lens = DISTANCE / 1440 * 36
    ob = bpy.data.objects.new('cam', cam)
    ob.location = (0, -DISTANCE / 100 * math.sin(LEAN), DISTANCE / 100 * math.cos(LEAN))
    ob.rotation_euler = (LEAN, 0, 0)
    scene.collection.objects.link(ob)
    scene.camera = ob
    scene.render.resolution_x, scene.render.resolution_y = 1440 * SCALE, 900 * SCALE
    if point:
        x, y = screen(*point)
        scene.render.use_border = scene.render.use_crop_to_border = True
        scene.render.border_min_x = (x - width / 2) / 1440
        scene.render.border_max_x = (x + width / 2) / 1440
        scene.render.border_min_y = 1 - (y + height / 2) / 900
        scene.render.border_max_y = 1 - (y - height / 2) / 900
    return cam


def table():
    reset(384)
    seated()
    world(0.1, 'ffe0b8', '070505')
    sun(0.5, 40, 40, 12)
    # One lamp over the card: bright in the middle, falling off towards the edges.
    area(420, 3.0, (-1.4, 1.2, 4.6))

    felt = velvet()
    far, near = -520, 1350
    slab([at(-420, near)[:2], at(1860, near)[:2], at(1860, far)[:2], at(-420, far)[:2]], -0.1, 0.1, felt)

    foil = material('print', 'b99a55', 0.38, 0.75, bump=(34, 0.6, 0.006))
    wire(arc(150, 62, 170, 1270), 0.018, foil, 0.004)
    wire(arc(166, 82, 185, 1255), 0.007, foil, 0.004)
    wire(arc(600, 690, 90, 1350), 0.018, foil, 0.004)
    lettering = '♠  V O C A B U L A R Y    C L U B  ♠'
    path = arc(562, 640, 330, 1110, 400)
    for i, char in enumerate(lettering):
        index = int((i + 0.5) / len(lettering) * 400)
        (x1, y1), (x2, y2) = path[max(0, index - 1)], path[min(400, index + 1)]
        if char != ' ':
            glyph(char, 0.36 if char != '♠' else 0.55, foil, (path[index][0], path[index][1], 0.006), 0.002,
                  'georgia.ttf' if char != '♠' else 'seguisym.ttf', math.atan2(y2 - y1, x2 - x1))

    render('table', jpeg=True)


# ---- Cards -------------------------------------------------------------------

CARD_W, CARD_H, CARD_R = 5.0, 3.3, 0.2
THICK = 0.035


def face_of_card(stock=('f6eeda', 'f0e6cc')):
    cream = paper(*stock)
    slab(rounded(CARD_W, CARD_H, CARD_R), 0, THICK, cream, 0.012)
    top = THICK + 0.004
    foil = gold()
    wire(rounded(CARD_W - 0.34, CARD_H - 0.34, 0.13), 0.026, foil, top, True)
    wire(rounded(CARD_W - 0.52, CARD_H - 0.52, 0.08), 0.008, material('ink', '8d1c30', 0.35, coat=0.3), top, True)
    enamel = material('enamel', '8d1c30', 0.18, coat=0.6, bump=(20, 0.12, 0.02))
    for sx, sy, suit in ((-1, 1, '♠'), (1, 1, '♥'), (-1, -1, '♦'), (1, -1, '♣')):
        x, y = sx * (CARD_W / 2 - 0.26), sy * (CARD_H / 2 - 0.26)
        disc(0.17, THICK, 0.035, enamel, (x, y), 0.02)
        wire(circle(0.17, (x, y)), 0.022, foil, THICK + 0.035, True)
        glyph(suit, 0.4, foil, (x, y, THICK + 0.042))


def spiral(centre, radius, turns, start, hand, steps=60):
    """A scroll that winds inwards, the basic stroke of the filigree."""
    points = []
    for i in range(steps + 1):
        s = i / steps
        angle = start + hand * s * turns * 2 * PI
        r = radius * (1 - 0.82 * s)
        points.append((centre[0] + r * math.cos(angle), centre[1] + r * math.sin(angle)))
    return points


def petals(centre, inner, outer, count, turn=0.0, steps=240):
    points = []
    for i in range(steps):
        a = 2 * PI * i / steps
        r = inner + (outer - inner) * abs(math.sin(count * a / 2))
        points.append((centre[0] + r * math.cos(a + turn), centre[1] + r * math.sin(a + turn)))
    return points


def wheel(centre, radius, spokes, ink, z):
    wire(circle(radius, centre), 0.016, ink, z, True)
    wire(circle(radius * 0.8, centre), 0.007, ink, z, True)
    wire(circle(radius * 0.2, centre), 0.012, ink, z, True)
    for i in range(spokes):
        a = 2 * PI * i / spokes
        wire([(centre[0] + radius * f * math.cos(a), centre[1] + radius * f * math.sin(a)) for f in (0.22, 0.79)], 0.005, ink, z)
    wire(petals(centre, radius * 1.08, radius * 1.22, spokes), 0.007, ink, z, True)


def filigree(ink, z, half_w, half_h):
    """One quarter is drawn and mirrored, so the back reads the same either way up."""
    rng = random.Random(8)
    taken = [((0, 0), 0.86), ((half_w - 0.3, half_h - 0.3), 0.33), ((1.45, 0), 0.4)]
    scrolls = []
    # Fill the quarter with scrolls of shrinking size wherever there is room left.
    for radius in (0.3, 0.22, 0.16, 0.11, 0.075):
        for _ in range(500):
            x, y = rng.uniform(radius * 0.7, half_w - radius), rng.uniform(radius * 0.7, half_h - radius)
            if all(math.hypot(x - cx, y - cy) > radius * 0.92 + r for (cx, cy), r in taken):
                taken.append(((x, y), radius * 0.92))
                scrolls.append(((x, y), radius, rng.uniform(0, 2 * PI), rng.choice((-1, 1))))

    for sx in (1, -1):
        for sy in (1, -1):
            def mirror(points):
                return [(sx * x, sy * y) for x, y in points]
            for centre, radius, start, hand in scrolls:
                wire(mirror(spiral(centre, radius, 1.6, start, hand)), 0.011 if radius > 0.15 else 0.008, ink, z)
                wire(mirror(spiral(centre, radius * 0.72, 0.6, start + PI, -hand)), 0.006, ink, z)
                # A leaf at the root of each scroll.
                tip = (centre[0] + radius * 1.02 * math.cos(start), centre[1] + radius * 1.02 * math.sin(start))
                disc(radius * 0.13, z - 0.004, 0.006, ink, (sx * tip[0], sy * tip[1]))

    for sx in (1, -1):
        for sy in (1, -1):
            wheel((sx * (half_w - 0.3), sy * (half_h - 0.3)), 0.23, 16, ink, z)
        wheel((sx * 1.45, 0), 0.27, 24, ink, z)


def back_of_card(z=0.0, turn=0.0, shift=(0, 0), detailed=True, colour='800612'):
    """A card lying face down; returns its parts grouped under one empty."""
    before = set(bpy.context.scene.collection.objects)
    stock = paper('f6f1e4', 'efe9d8')
    slab(rounded(CARD_W, CARD_H, CARD_R), 0, THICK, stock, 0.012)
    if detailed:
        # Printed ink on white stock with a wide white margin, as on a classic poker deck.
        red = material('back', colour, 0.62, bump=(60, 0.3, 0.008))
        ivory = material('white ink', 'f4efe2', 0.55, bump=(60, 0.3, 0.008))
        width, height = CARD_W - 0.44, CARD_H - 0.44
        slab(rounded(width, height, 0.1), THICK, 0.003, red)
        top = THICK + 0.006
        wire(rounded(width - 0.1, height - 0.1, 0.07), 0.014, ivory, top, True)
        wire(rounded(width - 0.2, height - 0.2, 0.05), 0.006, ivory, top, True)
        filigree(ivory, top, (width - 0.26) / 2, (height - 0.26) / 2)

        # The centre: a scalloped medallion with the four suits.
        for radius, thickness in ((0.8, 0.014), (0.73, 0.006), (0.42, 0.012)):
            wire(circle(radius), thickness, ivory, top, True)
        wire(petals((0, 0), 0.82, 0.9, 32), 0.008, ivory, top, True)
        wire(petals((0, 0), 0.46, 0.71, 16), 0.008, ivory, top, True)
        wire(petals((0, 0), 0.5, 0.62, 16, PI / 16), 0.006, ivory, top, True)
        disc(0.38, top - 0.002, 0.008, ivory)
        for suit, x, y in (('♠', 0, 0.19), ('♥', 0.19, 0), ('♣', 0, -0.19), ('♦', -0.19, 0)):
            glyph(suit, 0.3, red, (x, y, top + 0.012), 0.002)
        disc(0.045, top + 0.004, 0.008, red)

    parts = [o for o in bpy.context.scene.collection.objects if o not in before]
    group = bpy.data.objects.new('card', None)
    bpy.context.scene.collection.objects.link(group)
    for part in parts:
        part.parent = group
    group.location = (shift[0], shift[1], z)
    group.rotation_euler.z = turn
    return group


def card_face():
    reset()
    camera(520, 350)
    world(1.05)
    sun(2.1, 34, 40, 30)
    face_of_card()
    render('card-face')


def card_face_reverse():
    reset()
    camera(520, 350)
    world(1.05)
    sun(2.1, 34, 40, 30)
    face_of_card(('eedfbb', 'e6d4ac'))
    render('card-face-reverse')


def card_back():
    reset()
    camera(520, 350)
    world(0.8)
    sun(1.9, 34, 40, 30)
    back_of_card()
    render('card-back')


def deck(name, layers):
    reset()
    seated((270, 420), 340, 260)
    studio()
    random.seed(5)
    x, y, _ = at(270, 420)
    for i in range(layers):
        card = back_of_card(0, 0, (0, 0), i == layers - 1)
        card.scale = (0.46, 0.46, 0.8)
        card.location = (x + random.uniform(-0.02, 0.02), y + random.uniform(-0.02, 0.02), i * 0.03)
        card.rotation_euler.z = math.radians(6 + random.uniform(-1.2, 1.2))
    shadow_catcher(z=-0.002)
    render(name)
    clear_haze(name)


# ---- Chips -------------------------------------------------------------------

def chip(name, colour, symbol, place):
    reset()
    seated((place, 780), 150, 140)
    studio()
    before_chip = set(bpy.context.scene.collection.objects)
    clay = material('clay', colour, 0.62, bump=(45, 0.3, 0.008))
    ivory = material('ivory', 'f1e8d0', 0.4, bump=(45, 0.3, 0.008), coat=0.15)
    radius, height = 0.54, 0.16
    body = disc(radius, 0, height, clay, bevel=0.028)
    body.data.materials.append(ivory)
    # Inlaid spots: blocks sunk into the rim, standing a hair proud of it.
    for k in range(8):
        a = 2 * PI * k / 8
        points = [(r * math.cos(a + d), r * math.sin(a + d))
                  for r, d in [(0.405, -0.13)] + [(radius + 0.004, -0.13 + 0.026 * i) for i in range(11)] + [(0.405, 0.13)]]
        slab(points, 0.004, height - 0.002, ivory, 0.006)
    foil = gold(0.22)
    wire(circle(0.375), 0.022, foil, height + 0.004, True)
    wire(circle(0.325), 0.007, foil, height + 0.004, True)
    disc(0.3, height - 0.01, 0.02, material('inlay', colour, 0.5, mottling=(8, colour)), bevel=0.006)
    glyph(symbol, 0.78, foil, (0, 0, height + 0.016), 0.012)
    stand = bpy.data.objects.new('chip', None)
    bpy.context.scene.collection.objects.link(stand)
    for part in [o for o in bpy.context.scene.collection.objects if o not in before_chip and o != stand]:
        part.parent = stand
    stand.location = at(place, 780)
    render(name)
    # A tight dark line where the chip meets the cloth and a soft throw away from the lamp.
    silhouette_shadow(name, 30, ((2, 7, 2, 0.8), (9, 17, 7, 0.65)))


# ---- Scissors ----------------------------------------------------------------

def smooth(points, sharp=(), steps=10):
    """A closed Catmull-Rom outline; the points numbered in sharp stay corners."""
    result, count = [], len(points)
    for i in range(count):
        p1, p2 = Vector(points[i]), Vector(points[(i + 1) % count])
        p0 = p1 if i in sharp else Vector(points[i - 1])
        p3 = p2 if (i + 1) % count in sharp else Vector(points[(i + 2) % count])
        for k in range(steps):
            t = k / steps
            p = 0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3)
            result.append((p.x, p.y))
    return result


def forged(outlines, z, thickness, bevel, mat):
    """One solid piece with rounded edges; outlines after the first are holes."""
    curve = bpy.data.curves.new('forged', 'CURVE')
    curve.dimensions = '2D'
    curve.fill_mode = 'BOTH'
    curve.extrude = thickness / 2
    curve.bevel_depth = bevel
    curve.bevel_resolution = 5
    curve.offset = -bevel
    for points in outlines:
        spline = curve.splines.new('POLY')
        spline.points.add(len(points) - 1)
        for point, (x, y) in zip(spline.points, points):
            point.co = (x, y, 0, 1)
        spline.use_cyclic_u = True
    ob = link('forged', curve, mat)
    ob.location.z = z + thickness / 2
    return ob


def scissors_half(side, z, steel, polished):
    """Blade, shank and finger bow forged in one, as on tailor's shears; side=1 has the lower bow."""
    before = set(bpy.context.scene.collection.objects)
    body = smooth([
        (1.46, 0.012), (1.2, 0.058), (0.82, 0.105), (0.42, 0.14), (0.1, 0.165), (-0.1, 0.14), (-0.24, 0.05),
        (-0.4, -0.04), (-0.58, -0.12), (-0.78, -0.11), (-1.03, -0.13), (-1.22, -0.26), (-1.27, -0.43),
        (-1.14, -0.58), (-0.9, -0.63), (-0.68, -0.54), (-0.54, -0.38), (-0.47, -0.25), (-0.32, -0.17),
        (-0.12, -0.11), (0.06, -0.085), (0.5, -0.062), (1.0, -0.042), (1.42, -0.026)], sharp=(0, 23))
    turn, cx, cy = math.radians(20), -0.89, -0.37
    hole = smooth([(cx + 0.245 * math.cos(a) * math.cos(turn) - 0.15 * math.sin(a) * math.sin(turn),
                    cy + 0.245 * math.cos(a) * math.sin(turn) + 0.15 * math.sin(a) * math.cos(turn))
                   for a in (2 * PI * i / 12 for i in range(12))])
    outlines = [[(x, y * side) for x, y in body], [(x, y * side) for x, y in hole]]
    forged(outlines, z, 0.052, 0.02, steel)
    # The polished grind along the cutting edge, a second plane that catches the lamp.
    grind = [(1.3, -0.004), (0.95, 0.012), (0.5, 0.022), (0.16, 0.012), (0.12, -0.05), (0.5, -0.052), (1.0, -0.031)]
    forged([[(x, y * side) for x, y in grind]], z + 0.052 + 0.014, 0.004, 0.005, polished)
    group = bpy.data.objects.new('half', None)
    bpy.context.scene.collection.objects.link(group)
    for part in [o for o in bpy.context.scene.collection.objects if o not in before and o != group]:
        part.parent = group
    return group


def brushed(name, colour, roughness):
    """Steel with fine scratches running along the blade."""
    mat = material(name, colour, roughness, 1.0)
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    coords = nodes.new('ShaderNodeTexCoord')
    stretch = nodes.new('ShaderNodeMapping')
    stretch.inputs['Scale'].default_value = (1.5, 520, 520)
    noise = nodes.new('ShaderNodeTexNoise')
    noise.inputs['Scale'].default_value = 1.0
    spread = nodes.new('ShaderNodeMapRange')
    spread.inputs['From Min'].default_value, spread.inputs['From Max'].default_value = 0.35, 0.65
    spread.inputs['To Min'].default_value, spread.inputs['To Max'].default_value = roughness * 0.9, roughness * 1.18
    links.new(coords.outputs['Object'], stretch.inputs['Vector'])
    links.new(stretch.outputs['Vector'], noise.inputs['Vector'])
    links.new(noise.outputs['Fac'], spread.inputs['Value'])
    links.new(spread.outputs['Result'], nodes['Principled BSDF'].inputs['Roughness'])
    return mat


def scissors():
    """Each half separately, the pivot in the middle of the image, so that the app can close them."""
    for name, side, z in (('scissors-lower', 1, 0.0), ('scissors-upper', -1, 0.056)):
        reset(256)
        camera(300, 300)
        # Steel is its surroundings: a room with dark and light patches and two soft boxes.
        world(0.9, 'ffffff', '1c1814')
        sun(2.0, 24, 40, 6)
        area(30, 1.6, (-1.5, 1.2, 2.6))
        area(22, 1.2, (1.2, 0.3, 2.0), 'dfe9ff')
        steel = brushed('steel', 'b9bdc1', 0.27)
        polished = brushed('grind', 'e8ebee', 0.1)
        scissors_half(side, z, steel, polished)
        if side < 0:
            screw = brushed('screw', 'a9adb2', 0.22)
            bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, radius=0.078, location=(0, 0, 0.126))
            head = bpy.context.object
            head.scale.z = 0.4
            bpy.ops.object.shade_smooth()
            head.data.materials.append(screw)
            wire([(-0.05, -0.033), (0.05, 0.033)], 0.011, material('slot', '1a1a1c', 0.5), 0.156)
        render(name)
        # The app shifts it away from the lamp, further the higher the scissors are.
        silhouette_shadow(name, 30, ((0, 0, 3, 0.75), (0, 0, 9, 0.35)))


# ---- Soft shadow -------------------------------------------------------------

def soft_shadow():
    """A blurred rounded rectangle; the app stretches and fades it instead of blurring every frame."""
    width, height, margin, blur = 640, 470, 70, 26.0
    ys, xs = np.mgrid[0:height, 0:width].astype(np.float32)
    half_w, half_h, radius = width / 2 - margin, height / 2 - margin, 26.0
    qx = np.abs(xs - width / 2) - (half_w - radius)
    qy = np.abs(ys - height / 2) - (half_h - radius)
    distance = np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - radius
    alpha = 1 / (1 + np.exp(distance / (blur * 0.55)))
    alpha *= np.clip((margin - distance) / 20, 0, 1)
    pixels = np.zeros((height, width, 4), np.float32)
    pixels[..., 3] = alpha
    image = bpy.data.images.new('shadow', width, height, alpha=True)
    image.pixels.foreach_set(pixels.ravel())
    image.filepath_raw = os.path.join(OUT, 'shadow.png')
    image.file_format = 'PNG'
    image.save()


ASSETS = {
    'table': table,
    'card-face': lambda: [card_face(), card_face_reverse()],
    'card-back': card_back,
    'deck': lambda: [deck('deck-full', 10), deck('deck-half', 4), deck('deck-last', 1)],
    'chips': lambda: [chip('chip-back', '0a1650', '↶', 560), chip('chip-flip', '380878', '⇅', 720), chip('chip-good', '005428', '✓', 880)],
    'scissors': scissors,
    'shadow': soft_shadow,
}

wanted = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
os.makedirs(OUT, exist_ok=True)
for key in wanted or ASSETS:
    print('ASSET', key, flush=True)
    ASSETS[key]()
