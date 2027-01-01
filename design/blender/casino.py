"""Renders the textures of the casino table with Cycles.

blender -b --factory-startup --python design/blender/casino.py -- [asset ...]

With VT_CPU=1 it renders on the processor and leaves the graphics card alone.

One unit is 100 pixels of the 1440x900 design surface; images are twice that size.
"""
import math
import os
import random
import shutil
import struct
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', 'src/clients/app/VocabularyTrainer.Ui', 'Assets'))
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
    if os.environ.get('VT_CPU'):
        samples = min(samples, 96)
    else:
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
    # VT_PERCENT=35 gives a quick look at a large picture; never commit what it writes.
    scene.render.resolution_percentage = int(os.environ.get('VT_PERCENT', 100))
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


def seated(point=None, width=1440, height=900, frame=(1440, 900)):
    """The perspective camera; renders only the rectangle of the screen centred on the table point."""
    scene = bpy.context.scene
    cam = bpy.data.cameras.new('cam')
    cam.sensor_width = 36
    cam.sensor_fit = 'HORIZONTAL'
    cam.lens = DISTANCE / frame[0] * 36
    ob = bpy.data.objects.new('cam', cam)
    ob.location = (0, -DISTANCE / 100 * math.sin(LEAN), DISTANCE / 100 * math.cos(LEAN))
    ob.rotation_euler = (LEAN, 0, 0)
    scene.collection.objects.link(ob)
    scene.camera = ob
    scene.render.resolution_x, scene.render.resolution_y = frame[0] * SCALE, frame[1] * SCALE
    if point:
        x, y = screen(*point)
        scene.render.use_border = scene.render.use_crop_to_border = True
        scene.render.border_min_x = (x - width / 2) / 1440
        scene.render.border_max_x = (x + width / 2) / 1440
        scene.render.border_min_y = 1 - (y + height / 2) / 900
        scene.render.border_max_y = 1 - (y - height / 2) / 900
    return cam


# Training/CasinoTable.cs centres a picture of this size on the design surface.
CLOTH = (1760, 1120)


def table():
    reset(384)
    seated(frame=CLOTH)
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
    lettering = '♠  V O C A B U L A R Y    T R A I N E R  ♠'
    path = arc(562, 640, 330, 1110, 400)
    for i, char in enumerate(lettering):
        index = int((i + 0.5) / len(lettering) * 400)
        (x1, y1), (x2, y2) = path[max(0, index - 1)], path[min(400, index + 1)]
        if char != ' ':
            glyph(char, 0.36 if char != '♠' else 0.55, foil, (path[index][0], path[index][1], 0.006), 0.002,
                  'georgia.ttf' if char != '♠' else 'seguisym.ttf', math.atan2(y2 - y1, x2 - x1))

    render('table', jpeg=True)


def grain(name, dark, light, roughness, stretch, scale, bump=0.25, coat=0.0):
    """Wood: noise drawn out along x gives the fibres, a broad one the darker bands."""
    mat = material(name, dark, roughness, coat=coat)
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = nodes['Principled BSDF']
    position = nodes.new('ShaderNodeNewGeometry').outputs['Position']

    def noise(factor, detail):
        mapping = nodes.new('ShaderNodeMapping')
        mapping.inputs['Scale'].default_value = (factor / stretch, factor, factor)
        node = nodes.new('ShaderNodeTexNoise')
        node.inputs['Scale'].default_value = scale
        node.inputs['Detail'].default_value = detail
        node.inputs['Distortion'].default_value = 0.6
        links.new(position, mapping.inputs['Vector'])
        links.new(mapping.outputs['Vector'], node.inputs['Vector'])
        return node.outputs['Fac']

    mix = nodes.new('ShaderNodeMath')
    mix.operation = 'ADD'
    links.new(noise(1.0, 7), mix.inputs[0])
    links.new(noise(0.22, 2), mix.inputs[1])
    ramp = nodes.new('ShaderNodeValToRGB')
    ramp.color_ramp.elements[0].position = 0.42
    ramp.color_ramp.elements[0].color = srgb(dark)
    ramp.color_ramp.elements[1].position = 0.6
    ramp.color_ramp.elements[1].color = srgb(light)
    half = nodes.new('ShaderNodeMath')
    half.operation = 'MULTIPLY'
    half.inputs[1].default_value = 0.5
    links.new(mix.outputs[0], half.inputs[0])
    links.new(half.outputs[0], ramp.inputs['Fac'])
    links.new(ramp.outputs['Color'], shader.inputs['Base Color'])
    ridges = nodes.new('ShaderNodeBump')
    ridges.inputs['Strength'].default_value = bump
    ridges.inputs['Distance'].default_value = 0.02
    links.new(noise(2.4, 3), ridges.inputs['Height'])
    links.new(ridges.outputs['Normal'], shader.inputs['Normal'])
    return mat


def leather(colour, other, roughness=0.5, pores=26):
    return material('leather', colour, roughness, bump=(pores, 0.65, 0.02), mottling=(1.4, other), coat=0.12)


def sheet(x_from, x_to, y_from, y_to, z, thickness, mat, bevel=0.0, radius=0.0):
    """A rectangle given in design pixels."""
    a, b = at(x_from, y_to), at(x_to, y_from)
    centre = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
    points = rounded(b[0] - a[0], b[1] - a[1], max(radius, 0.001))
    return slab([(x + centre[0], y + centre[1]) for x, y in points], z, thickness, mat, bevel)


def stitches(x_from, y_from, x_to, y_to, mat, z, step=0.13):
    length = math.hypot(x_to - x_from, y_to - y_from)
    count = max(1, int(length / step))
    for i in range(count):
        a, b = (i + 0.1) / count, (i + 0.72) / count
        wire([(x_from + (x_to - x_from) * a, y_from + (y_to - y_from) * a),
              (x_from + (x_to - x_from) * b, y_from + (y_to - y_from) * b)], 0.009, mat, z)


def table_night():
    """A black table for the night: greys only, and little light for tired eyes."""
    reset(384)
    seated(frame=CLOTH)
    world(0.06, 'd8d8d8', '020202')
    sun(0.22, 45, 50, 20, 'ffffff')
    area(150, 2.6, (-2.6, 2.2, 4.2), 'ffffff')
    area(45, 3.0, (4.5, -2.5, 4.0), 'ffffff')
    for ob in bpy.context.scene.collection.objects:
        if ob.type == 'LIGHT':
            ob.visible_glossy = False
            ob.visible_camera = False

    sheet(-420, 1860, -520, 1350, -0.2, 0.1, grain('ebonised', '070707', '151515', 0.6, 14, 3.2, 0.2))
    sheet(50, 1390, 125, 930, -0.1, 0.06, leather('101010', '181818', 0.62), 0.03, 0.3)
    tool = material('pewter', '5c5c5c', 0.55, 0.6, bump=(34, 0.5, 0.006))
    thread = material('thread', '3e3e3e', 0.8)
    for inset, radius in ((26, 0.01), (36, 0.004)):
        points = [at(720 + x * 100, 527.5 - y * 100)[:2] for x, y in rounded((1340 - 2 * inset) / 100, (805 - 2 * inset) / 100, 0.18)]
        wire(points, radius, tool, -0.038, True)
    for x1, y1, x2, y2 in ((66, 139, 1374, 139), (66, 916, 1374, 916), (64, 141, 64, 914), (1376, 141, 1376, 914)):
        stitches(*at(x1, y1)[:2], *at(x2, y2)[:2], thread, -0.035)
    render('table-night', jpeg=True)

def table_evening():
    """A desk in the evening: walnut, a blue leather mat, and one dim white lamp in the far right corner."""
    reset(384)
    seated(frame=CLOTH)
    world(0.22, 'dfe4ee', '120d0a')
    sun(0.45, 40, -45, 25, 'e8ecf6')
    area(270, 1.4, (5.6, 2.9, 2.8), 'eef2ff')
    area(90, 3.0, (-4.5, -2.0, 4.0), 'ffe6c8')
    for ob in bpy.context.scene.collection.objects:
        if ob.type == 'LIGHT':
            ob.visible_glossy = False
            ob.visible_camera = False

    sheet(-420, 1860, -520, 1350, -0.2, 0.1, walnut_boards('walnut'))
    sheet(50, 1390, 125, 930, -0.1, 0.06, leather('172745', '223458', 0.55), 0.03, 0.3)
    tool = material('brass', 'a8884c', 0.42, 1.0, bump=(34, 0.5, 0.006))
    thread = material('thread', '8d7a55', 0.8)
    for inset, radius in ((26, 0.012), (36, 0.005)):
        points = [at(720 + x * 100, 527.5 - y * 100)[:2] for x, y in rounded((1340 - 2 * inset) / 100, (805 - 2 * inset) / 100, 0.18)]
        wire(points, radius, tool, -0.038, True)
    for x1, y1, x2, y2 in ((66, 139, 1374, 139), (66, 916, 1374, 916), (64, 141, 64, 914), (1376, 141, 1376, 914)):
        stitches(*at(x1, y1)[:2], *at(x2, y2)[:2], thread, -0.035)
    render('table-evening', jpeg=True)


def table_day():
    """Pale oak boards with the sun coming through a window."""
    reset(384)
    seated(frame=CLOTH)
    world(0.62, 'fdf6ea', 'b7a48c')
    sun(2.5, 42, 38, 3.5, 'fff1d6')

    rng = random.Random(3)
    tones = [grain('oak%d' % i, dark, light, 0.5, 11, 3.6, 0.18)
             for i, (dark, light) in enumerate((('a98455', 'd3b384'), ('b49061', 'dcc095'), ('a07b4f', 'caa979')))]
    y = -520
    while y < 1350:
        x = -420 - rng.uniform(0, 500)
        while x < 1860:
            length = rng.uniform(700, 1300)
            sheet(x + 1.2, x + length - 1.2, y + 1.2, y + 148.8, -0.1, 0.1, rng.choice(tones), 0.008, 0.01)
            x += length
        y += 150
    sheet(-420, 1860, -520, 1350, -0.16, 0.02, material('seam', '6a4b2c', 0.9))

    # The window frame is out of the picture; only its shadow falls across the boards.
    frame = material('frame', '808080', 1.0)
    height = 9.0
    heading, tilt = math.radians(38), math.radians(-42)
    towards = Matrix.Rotation(heading, 3, 'Z') @ Matrix.Rotation(tilt, 3, 'X') @ Vector((0, 0, 1))
    shift = towards * (height / towards.z)

    def bar(x_from, x_to, y_from, y_to):
        a, b = at(x_from, y_to), at(x_to, y_from)
        points = [(a[0], a[1]), (b[0], a[1]), (b[0], b[1]), (a[0], b[1])]
        ob = slab([(px + shift.x, py + shift.y) for px, py in points], height, 0.02, frame)
        ob.visible_camera = False

    bar(-600, -40, -700, 1600)
    bar(1500, 2100, -700, 1600)
    bar(-600, 2100, -700, -60)
    bar(-600, 2100, 960, 1600)
    bar(500, 540, -700, 1600)
    bar(1010, 1050, -700, 1600)
    bar(-600, 2100, 330, 366)
    render('table-day', jpeg=True)


# ---- Chess -------------------------------------------------------------------

def turned(profile, location, mat, steps=64):
    """A piece off the lathe: the profile, as (radius, height), spun about the upright axis."""
    bm = bmesh.new()
    rings = []
    for radius, z in profile:
        rings.append([bm.verts.new((location[0] + radius * math.cos(2 * PI * i / steps),
                                    location[1] + radius * math.sin(2 * PI * i / steps), location[2] + z)) for i in range(steps)])
    for low, high in zip(rings, rings[1:]):
        for i in range(steps):
            bm.faces.new((low[i], low[(i + 1) % steps], high[(i + 1) % steps], high[i]))
    bm.faces.new(rings[-1])
    bm.faces.new(list(reversed(rings[0])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new('piece')
    bm.to_mesh(mesh)
    bm.free()
    for polygon in mesh.polygons:
        polygon.use_smooth = len(polygon.vertices) == 4
    ob = link('piece', mesh, mat)
    bevel = ob.modifiers.new('bevel', 'BEVEL')
    bevel.width, bevel.segments, bevel.limit_method = 0.012, 2, 'ANGLE'
    return ob


def ball(radius, z, count=12):
    return [(radius * math.sin(PI * i / count) + 0.004, z - radius * math.cos(PI * i / count)) for i in range(1, count)]


FOOT = [(0.36, 0), (0.37, 0.07), (0.31, 0.11), (0.33, 0.16), (0.25, 0.22)]


def piece(kind, x, y, mat):
    """A chess piece standing on the table at a point given in design pixels."""
    place = at(x, y)
    if kind == 'pawn':
        profile = FOOT + [(0.14, 0.52), (0.24, 0.57), (0.13, 0.62)] + ball(0.19, 0.79)
    elif kind == 'rook':
        profile = FOOT + [(0.21, 0.8), (0.29, 0.86), (0.29, 1.04), (0.2, 1.04), (0.2, 0.96), (0.01, 0.96)]
    elif kind == 'bishop':
        profile = FOOT + [(0.13, 0.82), (0.25, 0.9), (0.12, 0.95), (0.21, 1.1), (0.19, 1.24), (0.06, 1.41)] + ball(0.07, 1.47)
    elif kind == 'queen':
        profile = FOOT + [(0.14, 1.02), (0.27, 1.09), (0.13, 1.15), (0.28, 1.46), (0.17, 1.44), (0.08, 1.54)] + ball(0.09, 1.63)
    else:
        profile = FOOT + [(0.16, 1.12), (0.29, 1.19), (0.15, 1.25), (0.27, 1.55), (0.09, 1.58), (0.08, 1.66)]
    turned(profile, place, mat)
    if kind == 'king':
        for width, height, z in ((0.09, 0.34, 1.64), (0.28, 0.09, 1.8)):
            points = rounded(width, 0.09, 0.02)
            slab([(px + place[0], py + place[1]) for px, py in points], place[2] + z, height, mat, 0.015)


def table_chess():
    """A walnut table with an inlaid board and a few pieces standing by."""
    reset(384)
    seated(frame=CLOTH)
    world(0.16, 'ffe4bc', '0a0604')
    sun(0.55, 42, 40, 14, 'ffe0b8')
    area(520, 2.6, (-2.6, 2.2, 4.4), 'ffd8a6')
    area(110, 3.0, (4.5, -2.0, 4.0), 'ffe8cf')
    for ob in bpy.context.scene.collection.objects:
        if ob.type == 'LIGHT':
            ob.visible_glossy = False
            ob.visible_camera = False

    sheet(-420, 1860, -520, 1350, -0.2, 0.1, walnut_boards('walnut'))
    size, left, top = 100, 320, 68
    sheet(left - 52, left + 8 * size + 52, top - 46, top + 8 * size + 46, -0.1, 0.05,
          grain('frame', '2a1408', '4e2a14', 0.3, 9, 4.0, coat=0.25), 0.025, 0.08)
    maple = [grain('maple%d' % i, dark, light, 0.34, 8, 5.0, 0.1, 0.18) for i, (dark, light) in enumerate((('8d693f', 'a5804f'), ('866339', '9e7949')))]
    ebony = [grain('ebony%d' % i, dark, light, 0.32, 8, 5.0, 0.1, 0.18) for i, (dark, light) in enumerate((('2e170a', '4a2813'), ('281308', '41220f')))]
    for row in range(8):
        for column in range(8):
            tones = ebony if (row + column) % 2 else maple
            sheet(left + column * size + 0.4, left + (column + 1) * size - 0.4, top + row * size + 0.4, top + (row + 1) * size - 0.4,
                  -0.05, 0.012, tones[(row * 3 + column) % 2], 0.003)
    brass = material('brass', 'b8924c', 0.32, 1.0, bump=(30, 0.3, 0.008), mottling=(3, '8e6c34'))
    for inset, radius in ((8, 0.014), (40, 0.007)):
        points = [at(x, y)[:2] for x, y in ((left - inset, top - inset * 0.9), (left + 800 + inset, top - inset * 0.9),
                                            (left + 800 + inset, top + 800 + inset * 0.9), (left - inset, top + 800 + inset * 0.9))]
        wire(points, radius, brass, -0.04, True)
    for i in range(8):
        a, b = at(left + i * size + size / 2, top + 800 + 26), at(left - 26, top + i * size + size / 2)
        glyph('abcdefgh'[i], 0.22, brass, (a[0], a[1], -0.042), 0.002, 'georgia.ttf')
        glyph(str(8 - i), 0.22, brass, (b[0], b[1], -0.042), 0.002, 'georgia.ttf')

    ivory = material('boxwood', 'e2c48e', 0.26, mottling=(3, 'cfae74'), coat=0.45)
    black = material('blackwood', '1a0d08', 0.22, mottling=(3, '2b160c'), coat=0.5)
    for kind, x, y, mat in (('king', 140, 620, ivory), ('rook', 226, 680, ivory), ('pawn', 160, 745, ivory), ('pawn', 244, 792, ivory),
                            ('queen', 1300, 600, black), ('bishop', 1222, 680, black), ('pawn', 1300, 735, black), ('pawn', 1196, 792, black),
                            ('pawn', 222, 195, black), ('bishop', 140, 238, black), ('pawn', 1225, 205, ivory), ('rook', 1305, 235, ivory)):
        piece(kind, x, y, mat)
    render('table-chess', jpeg=True)


# ---- Cards -------------------------------------------------------------------

CARD_W, CARD_H, CARD_R = 5.0, 3.3, 0.2
THICK = 0.035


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


def inside(points, half_w, half_h, step=0.012):
    """The parts of a polyline that lie within the rectangle, sampled finely enough to stop at its edge."""
    runs, run = [], []
    for (x1, y1), (x2, y2) in zip(points, points[1:]):
        count = max(1, int(math.hypot(x2 - x1, y2 - y1) / step))
        for i in range(count + 1):
            x, y = x1 + (x2 - x1) * i / count, y1 + (y2 - y1) * i / count
            if abs(x) <= half_w and abs(y) <= half_h:
                run.append((x, y))
            elif run:
                runs.append(run)
                run = []
    if run:
        runs.append(run)
    return [r for r in runs if len(r) > 1]


def diamond(radius, centre=(0, 0), tall=1.0):
    x, y = centre
    return [(x + radius, y), (x, y + radius * tall), (x - radius, y), (x, y - radius * tall)]


def lattice(ink, ground, z, half_w, half_h):
    """A silver trellis with a stud on every crossing and a diamond in the middle."""
    pitch = 0.34
    reach = half_w + half_h
    for k in range(-int(reach / pitch) - 1, int(reach / pitch) + 2):
        c = k * pitch
        for hand in (1, -1):
            for run in inside([(-reach, -hand * reach + c), (reach, hand * reach + c)], half_w, half_h):
                wire(run, 0.011, ink, z)
                wire([(x, y + 0.05) for x, y in run if abs(y + 0.05) <= half_h], 0.004, ink, z)
    # The two families y = x + c and y = -x + d cross at ((d - c) / 2, (d + c) / 2).
    for i in range(-14, 15):
        for j in range(-14, 15):
            x, y = (j - i) * pitch / 2, (j + i) * pitch / 2
            if abs(x) < half_w - 0.05 and abs(y) < half_h - 0.05:
                slab(diamond(0.045, (x, y)), z, 0.012, ink)

    slab(diamond(1.02, tall=0.9), z + 0.012, 0.006, ground)
    top = z + 0.022
    for radius, thickness in ((1.02, 0.02), (0.92, 0.008), (0.6, 0.014)):
        wire(diamond(radius, tall=0.9), thickness, ink, top, True)
    for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        wire(circle(0.09, (sx * 0.74, sy * 0.66)), 0.012, ink, top, True)
    wire(circle(0.36), 0.012, ink, top, True)
    glyph('♠', 0.56, ink, (0, 0, top + 0.01), 0.004)


def checks(ink, ground, z, half_w, half_h):
    """A checkerboard with a knight on a round plate in the middle."""
    step = half_w / 8
    for i in range(-8, 8):
        for j in range(-int(half_h / step) - 1, int(half_h / step) + 1):
            if (i + j) % 2:
                continue
            x_from, x_to = i * step, (i + 1) * step
            y_from, y_to = max(j * step, -half_h), min((j + 1) * step, half_h)
            if y_to - y_from > 0.01:
                slab([(x_from, y_from), (x_to, y_from), (x_to, y_to), (x_from, y_to)], z - 0.004, 0.006, ink)
    wire([(-half_w, -half_h), (half_w, -half_h), (half_w, half_h), (-half_w, half_h)], 0.012, ink, z, True)
    disc(0.86, z, 0.012, ground)
    foil = gold(0.24)
    top = z + 0.016
    for radius, thickness in ((0.86, 0.03), (0.76, 0.008), (0.6, 0.014)):
        wire(circle(radius), thickness, foil, top, True)
    for k in range(32):
        a = 2 * PI * k / 32
        disc(0.018, top - 0.008, 0.012, foil, (0.68 * math.cos(a), 0.68 * math.sin(a)), 0.006)
    glyph('♞', 1.0, foil, (0, 0.02, top + 0.004), 0.008)


# Six more backs in the manner of well-known poker decks; the designs themselves are our own.

def mirrored(points, ink, thickness, z, cyclic=False):
    """The line in all four quarters of the card."""
    for sx in (1, -1):
        for sy in (1, -1):
            wire([(sx * x, sy * y) for x, y in points], thickness, ink, z, cyclic)


def clipped(points, thickness, ink, z, half_w, half_h):
    for run in inside(points, half_w, half_h):
        wire(run, thickness, ink, z)


def scrolls(ink, z, half_w, half_h, taken, radii=(0.26, 0.19, 0.13, 0.09, 0.065), seed=3):
    """Fills one quarter with scrolls wherever the taken circles leave room, and mirrors them."""
    rng = random.Random(seed)
    taken = list(taken)
    for radius in radii:
        for _ in range(600):
            x, y = rng.uniform(radius * 0.7, half_w - radius), rng.uniform(radius * 0.7, half_h - radius)
            if not all(math.hypot(x - cx, y - cy) > radius * 0.9 + r for (cx, cy), r in taken):
                continue
            taken.append(((x, y), radius * 0.9))
            start, hand = rng.uniform(0, 2 * PI), rng.choice((-1, 1))
            mirrored(spiral((x, y), radius, 1.6, start, hand), ink, 0.012 if radius > 0.13 else 0.009, z)
            mirrored(spiral((x, y), radius * 0.7, 0.6, start + PI, -hand), ink, 0.007, z)
            tip = (x + radius * math.cos(start), y + radius * math.sin(start))
            for sx in (1, -1):
                for sy in (1, -1):
                    disc(radius * 0.16, z - 0.004, 0.006, ink, (sx * tip[0], sy * tip[1]))


def wheels(ink, ground, z, half_w, half_h):
    """Two spoked wheels side by side in a thicket of scrolls."""
    x = 0.92
    for sx in (-1, 1):
        for radius, thickness in ((0.78, 0.022), (0.70, 0.007), (0.30, 0.014)):
            wire(circle(radius, (sx * x, 0)), thickness, ink, z, True)
        for i in range(32):
            a = 2 * PI * i / 32
            wire([(sx * x + f * math.cos(a), f * math.sin(a)) for f in (0.33, 0.67 if i % 2 else 0.56)], 0.009, ink, z)
            if not i % 2:
                disc(0.026, z - 0.004, 0.008, ink, (sx * x + 0.62 * math.cos(a), 0.62 * math.sin(a)))
        wire(petals((sx * x, 0), 0.8, 0.88, 28), 0.008, ink, z, True)
        disc(0.22, z - 0.002, 0.008, ink, (sx * x, 0))
        glyph('♠' if sx < 0 else '♥', 0.3, ground, (sx * x, 0, z + 0.012), 0.002)
    for sy in (1, -1):
        wire([(0, sy * 0.16), (0.14, sy * 0.5), (0, sy * 1.0), (-0.14, sy * 0.5)], 0.012, ink, z, True)
    slab(diamond(0.13, tall=1.4), z, 0.01, ink)
    taken = [((x, 0), 0.9), ((0, 0.55), 0.22), ((0, 0.9), 0.16), ((0, 0.15), 0.18)]
    scrolls(ink, z, half_w, half_h, taken)


def rosette(ink, ground, z, half_w, half_h):
    """One great round window on a field of small diamonds."""
    pitch = 0.155
    for i in range(-int(half_w / pitch), int(half_w / pitch) + 1):
        for j in range(-int(half_h / pitch), int(half_h / pitch) + 1):
            x, y = i * pitch + (pitch / 2 if j % 2 else 0), j * pitch
            corner = math.hypot(abs(x) - (half_w - 0.28), abs(y) - (half_h - 0.28))
            if abs(x) < half_w - 0.05 and abs(y) < half_h - 0.04 and math.hypot(x, y) > 1.46 and corner > 0.34:
                slab(diamond(0.042, (x, y)), z, 0.008, ink)
    for radius, thickness in ((1.38, 0.026), (1.28, 0.007), (0.98, 0.012), (0.42, 0.016)):
        wire(circle(radius), thickness, ink, z, True)
    for i in range(48):
        a = 2 * PI * i / 48
        wire([(f * math.cos(a), f * math.sin(a)) for f in (1.01, 1.25)], 0.011, ink, z)
        disc(0.022, z - 0.004, 0.008, ink, (1.33 * math.cos(a + PI / 48), 1.33 * math.sin(a + PI / 48)))
    wire(petals((0, 0), 0.5, 0.95, 24), 0.009, ink, z, True)
    wire(petals((0, 0), 0.55, 0.82, 24, PI / 24), 0.006, ink, z, True)
    wire(petals((0, 0), 0.12, 0.38, 8), 0.012, ink, z, True)
    disc(0.1, z - 0.002, 0.01, ink)
    for sx in (1, -1):
        for sy in (1, -1):
            wheel((sx * (half_w - 0.28), sy * (half_h - 0.28)), 0.2, 12, ink, z)


def diamonds(ink, ground, z, half_w, half_h):
    """A close trellis from edge to edge, with nothing in the middle."""
    pitch = 0.215
    reach = half_w + half_h
    for k in range(-int(reach / pitch) - 1, int(reach / pitch) + 2):
        for hand in (1, -1):
            line = [(-reach, -hand * reach * 1.25 + k * pitch * 1.25), (reach, hand * reach * 1.25 + k * pitch * 1.25)]
            clipped(line, 0.024, ink, z, half_w, half_h)
    wire([(-half_w, -half_h), (half_w, -half_h), (half_w, half_h), (-half_w, half_h)], 0.028, ink, z + 0.004, True)


def engraved(ink, ground, z, half_w, half_h):
    """Gold engraving on black: rays, a laurel and a great spade."""
    for i in range(120):
        a = 2 * PI * i / 120
        clipped([(1.12 * math.cos(a), 1.02 * math.sin(a)), (4 * math.cos(a), 4 * math.sin(a))],
                0.004, ink, z - 0.002, half_w - 0.07, half_h - 0.07)
    for sx in (1, -1):
        centre = (sx * (half_w - 0.42), half_h - 0.38)
        for sy in (1, -1):
            disc(0.3, z, 0.008, ground, (centre[0], sy * centre[1]))
            wire(circle(0.3, (centre[0], sy * centre[1])), 0.016, ink, z + 0.012, True)
            glyph('✦', 0.8, ink, (centre[0], sy * centre[1], z + 0.012), 0.004)
    disc(1.08, z, 0.01, ground)
    top = z + 0.014
    for radius, thickness in ((1.08, 0.022), (1.0, 0.006)):
        wire(circle(radius), thickness, ink, top, True)
    # Two branches of leaves rising from below.
    for sx in (1, -1):
        for i in range(11):
            a = -PI / 2 + sx * (0.22 + i * 0.23)
            for r, lean in ((0.79, 0.5), (0.93, -0.5)):
                centre = (r * math.cos(a), r * math.sin(a))
                along = a + sx * (PI / 2 - lean)
                leaf = [(centre[0] + 0.085 * math.cos(t) * math.cos(along) - 0.03 * math.sin(t) * math.sin(along),
                         centre[1] + 0.085 * math.cos(t) * math.sin(along) + 0.03 * math.sin(t) * math.cos(along))
                        for t in (2 * PI * k / 12 for k in range(12))]
                slab(leaf, top, 0.01, ink)
    glyph('♠', 3.1, ink, (0, 0.04, top + 0.004), 0.012)
    disc(0.17, top + 0.02, 0.008, ground, (0, 0.06))
    wire(circle(0.17, (0, 0.06)), 0.014, ink, top + 0.034, True)
    glyph('✦', 0.34, ink, (0, 0.06, top + 0.034), 0.004)


def crown(ink, ground, z, half_w, half_h):
    """Fine stripes, a crowned medallion and a jewel on either side."""
    foil = gold(0.24)
    for i in range(-int(half_w / 0.085), int(half_w / 0.085) + 1):
        wire([(i * 0.085, -half_h + 0.07), (i * 0.085, half_h - 0.07)], 0.005, ink, z - 0.002)
    for centre_x, radius in ((0, 0.98), (-1.68, 0.4), (1.68, 0.4)):
        disc(radius, z, 0.01, ground, (centre_x, 0))
        for r, thickness in ((radius, 0.022), (radius * 0.9, 0.006)):
            wire(circle(r, (centre_x, 0)), thickness, foil, z + 0.014, True)
    for k in range(28):
        a = 2 * PI * k / 28
        disc(0.026, z + 0.008, 0.012, foil, (0.77 * math.cos(a), 0.77 * math.sin(a)), 0.006)
    glyph('♛', 2.3, foil, (0, 0.03, z + 0.016), 0.01)
    for sx in (1, -1):
        glyph('♦', 1.1, foil, (sx * 1.68, 0, z + 0.016), 0.006)
    for sy in (1, -1):
        mirrored([(0, 1.22), (0.42, 1.1), (0.75, 1.24), (1.1, 1.14)], foil, 0.012, z + 0.006)
    for sx in (1, -1):
        for sy in (1, -1):
            centre = (sx * (half_w - 0.24), sy * (half_h - 0.24))
            disc(0.17, z, 0.01, ground, centre)
            wire(circle(0.17, centre), 0.012, foil, z + 0.014, True)
            glyph('♛', 0.42, foil, (centre[0], centre[1], z + 0.016), 0.004)


def compass(ink, ground, z, half_w, half_h):
    """A compass rose over running waves."""
    for row in range(-9, 10):
        for phase in (0, PI):
            line = [(x / 40, row * 0.19 + 0.075 * math.sin(x / 40 * 9 + phase)) for x in range(-110, 111)]
            clipped(line, 0.007, ink, z - 0.002, half_w - 0.07, half_h - 0.07)
    disc(1.24, z, 0.01, ground)
    top = z + 0.014
    for radius, thickness in ((1.24, 0.024), (1.15, 0.006), (0.78, 0.01)):
        wire(circle(radius), thickness, ink, top, True)
    for k in range(64):
        a = 2 * PI * k / 64
        wire([(f * math.cos(a), f * math.sin(a)) for f in (1.01 if k % 4 else 0.95, 1.11)], 0.006, ink, top)

    def point(angle, radius):
        return (radius * math.cos(angle), radius * math.sin(angle))

    for count, length, turn, height in ((4, 0.74, PI / 4, 0.0), (4, 1.12, 0.0, 0.012)):
        for k in range(count):
            a = turn + 2 * PI * k / count
            tip, left, right = point(a, length), point(a + PI / 4, 0.2), point(a - PI / 4, 0.2)
            # Half of every arm is solid and half only outlined, which gives the star its relief.
            slab([(0, 0), tip, left], top + height, 0.012, ink)
            wire([(0, 0), right, tip], 0.012, ink, top + height + 0.006)
    disc(0.17, top + 0.02, 0.012, ground)
    wire(circle(0.17), 0.016, ink, top + 0.036, True)
    disc(0.06, top + 0.03, 0.012, ink)
    for sx in (1, -1):
        for sy in (1, -1):
            wheel((sx * (half_w - 0.27), sy * (half_h - 0.27)), 0.19, 8, ink, z + 0.006)


def bar(a, b, width, mat, z):
    """A straight beam with square ends, so that beams meeting at a corner close it."""
    dx, dy = b[0] - a[0], b[1] - a[1]
    length = math.hypot(dx, dy)
    ux, uy = dx / length * width / 2, dy / length * width / 2
    slab([(a[0] - ux + uy, a[1] - uy - ux), (b[0] + ux + uy, b[1] + uy - ux),
          (b[0] + ux - uy, b[1] + uy + ux), (a[0] - ux - uy, a[1] - uy + ux)], z, 0.004, mat)


def cube(ink, ground, z, half_w, half_h):
    """The impossible cube: an edge at the back passes in front of an edge at the front."""
    pitch = 0.3
    for i in range(-20, 21):
        for hand in (1, -1):
            clipped([(-4, -hand * 4 * 0.577 + i * pitch), (4, hand * 4 * 0.577 + i * pitch)], 0.004, ink, z - 0.002, half_w - 0.07, half_h - 0.07)
    disc(1.42, z, 0.008, ground)
    for radius, thickness in ((1.42, 0.022), (1.35, 0.006)):
        wire(circle(radius), thickness, ink, z + 0.012, True)
    h, dx, dy, width = 0.7, 0.55, 0.42, 0.17
    front = [(-h - dx / 2, -h - dy / 2), (h - dx / 2, -h - dy / 2), (h - dx / 2, h - dy / 2), (-h - dx / 2, h - dy / 2)]
    back = [(x + dx, y + dy) for x, y in front]
    top = z + 0.012
    edges = [(back[i], back[(i + 1) % 4]) for i in range(4)] + list(zip(front, back)) + [(front[i], front[(i + 1) % 4]) for i in range(4)]
    for i, (a, b) in enumerate(edges):
        level = top + i * 0.0006
        dx_, dy_ = b[0] - a[0], b[1] - a[1]
        inset = width / 2 / math.hypot(dx_, dy_)
        bar((a[0] + dx_ * inset, a[1] + dy_ * inset), (b[0] - dx_ * inset, b[1] - dy_ * inset), width, ink, level)
        for point in (a, b):
            disc(width / 2, level + 0.00025, 0.004, ink, point)

    def over(at, along, level):
        """Draws one beam again across the other, with a gap on either side of it."""
        def piece(reach):
            return (at[0] - along[0] * reach, at[1] - along[1] * reach), (at[0] + along[0] * reach, at[1] + along[1] * reach)

        bar(*piece(0.005), width + 0.08, ground, level)
        bar(*piece(0.2), width, ink, level + 0.006)

    # The impossible crossing: the far upright lies over the near top edge. The other one is honest.
    over((back[0][0], front[2][1]), (0, 1), top + 0.02)
    over((front[1][0], back[0][1]), (0, 1), top + 0.02)
    for sx in (1, -1):
        for sy in (1, -1):
            wheel((sx * (half_w - 0.27), sy * (half_h - 0.27)), 0.19, 6, ink, z + 0.006)


def stairs(ink, ground, z, half_w, half_h):
    """The endless staircase of Penrose: sixteen steps upwards end where they began."""
    sides, wall = (6, 6, 2, 2), 1.0
    rise = (sides[0] - sides[2]) / sum(sides)
    cells = [(i, 0) for i in range(6)] + [(6, j) for j in range(6)] + [(6 - i, 6) for i in range(2)] + [(4, 6 - j) for j in range(2)]

    def seen(x, y, height):
        return ((x - y) * 0.866, height - (x + y) / 2)

    faces = []
    for step, (x, y) in enumerate(cells):
        top = step * rise
        low = top - wall
        for shade, corners in (
                (0, ((x + 1, y, low), (x + 1, y + 1, low), (x + 1, y + 1, top), (x + 1, y, top))),
                (1, ((x, y + 1, low), (x + 1, y + 1, low), (x + 1, y + 1, top), (x, y + 1, top))),
                (2, ((x, y, top), (x + 1, y, top), (x + 1, y + 1, top), (x, y + 1, top)))):
            faces.append((x + y, shade, [seen(*corner) for corner in corners]))
    faces.sort(key=lambda face: face[0])

    xs = [p[0] for _, _, points in faces for p in points]
    ys = [p[1] for _, _, points in faces for p in points]
    unit = min((half_w * 2 - 0.5) / (max(xs) - min(xs)), (half_h * 2 - 0.25) / (max(ys) - min(ys)))
    middle = ((max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2)
    shades = (material('stair side', 'b9ad8e', 0.6), material('stair front', '6f6751', 0.6), ink)

    # Fine rays behind, as on an engraving.
    for i in range(96):
        a = 2 * PI * i / 96
        clipped([(1.6 * math.cos(a), 1.2 * math.sin(a)), (4 * math.cos(a), 4 * math.sin(a))], 0.004, ink, z - 0.002, half_w - 0.07, half_h - 0.07)
    for order, (_, shade, points) in enumerate(faces):
        placed = [((px - middle[0]) * unit, (py - middle[1]) * unit) for px, py in points]
        level = z + order * 0.007
        slab(placed, level, 0.001, shades[shade])
        wire(placed, 0.004, ground, level + 0.002, True)


scraps = random.Random(21)


def scrap():
    """A piece of printer paper cut out by hand: never quite the size or the shape of the last one."""
    w, h = CARD_W / 2 * scraps.uniform(0.87, 0.99), CARD_H / 2 * scraps.uniform(0.87, 0.99)
    corners = [(sx * w + scraps.uniform(-0.05, 0.05), sy * h + scraps.uniform(-0.05, 0.05)) for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
    points = []
    for (ax, ay), (bx, by) in zip(corners, corners[1:] + corners[:1]):
        for i in range(6):
            s = i / 6
            jitter = scraps.uniform(-0.012, 0.012) if i else 0
            length = math.hypot(bx - ax, by - ay)
            points.append((ax + (bx - ax) * s - (by - ay) / length * jitter, ay + (by - ay) * s + (bx - ax) / length * jitter))
    return points


def whitened(name):
    """The warm lamp turns every white to ivory; printer paper has to stay white."""
    image = bpy.data.images.load(os.path.join(OUT, name + '.png'))
    pixels = np.empty(len(image.pixels), np.float32)
    image.pixels.foreach_get(pixels)
    rgba = pixels.reshape(-1, 4)
    rgba[:, :3] = np.clip(rgba[:, :3] * np.array([1.09, 1.16, 1.28], np.float32), 0, 1)
    image.pixels.foreach_set(pixels)
    image.save()


def office_paper():
    return material('office paper', 'f3f3f0', 0.75, bump=(130, 0.25, 0.006), mottling=(3.0, 'ebebe7'))


def paper_sheet():
    """Plain paper to the very edges; the client cuts its own pieces out of it."""
    reset()
    camera(520, 350)
    world(0.8)
    sun(1.9, 34, 40, 30)
    slab([(x * 3, y * 2) for x, y in ((1, 1), (-1, 1), (-1, -1), (1, -1))], 0, THICK, office_paper())
    render('paper-sheet')
    whitened('paper-sheet')


# style: (builder, ink, how far the print stops short of the edges)
EXTRA = {
    'wheels': (wheels, None, 0.44),
    'rosette': (rosette, None, 0.44),
    'diamonds': (diamonds, None, 0.3),
    'engraved': (engraved, 'gold', 0.24),
    'crown': (crown, 'silver', 0.3),
    'compass': (compass, None, 0.34),
    'cube': (cube, None, 0.34),
    'stairs': (stairs, None, 0.34),
}


def fans(ink, ground, z, half_w, half_h):
    """Art deco shell fans in staggered rows, the lower half a mirror of the upper."""
    radius = half_w / 5
    rows = int(half_h / radius) + 1

    def arc_of(centre, r):
        return [(centre[0] + r * math.cos(PI * i / 40), centre[1] + r * math.sin(PI * i / 40)) for i in range(41)]

    for sy in (1, -1):
        for row in range(rows):
            for column in range(-6, 7):
                centre = (column * 2 * radius + (radius if row % 2 else 0), row * radius)
                lines = [(arc_of(centre, radius * 0.97), 0.014), (arc_of(centre, radius * 0.72), 0.006),
                         (arc_of(centre, radius * 0.3), 0.01)]
                for k in range(1, 6):
                    a = PI * k / 6
                    lines.append(([(centre[0] + radius * f * math.cos(a), centre[1] + radius * f * math.sin(a)) for f in (0.3, 0.72)], 0.006))
                for points, thickness in lines:
                    for run in inside(points, half_w, half_h):
                        wire([(x, sy * y) for x, y in run], thickness, ink, z)
    for run in inside([(-half_w, 0), (half_w, 0)], half_w, half_h):
        wire(run, 0.01, ink, z)

    def octagon(r):
        return [(r * math.cos(PI / 8 + PI * i / 4), r * math.sin(PI / 8 + PI * i / 4)) for i in range(8)]

    slab(octagon(0.92), z + 0.012, 0.006, ground)
    top = z + 0.022
    for r, thickness in ((0.92, 0.022), (0.82, 0.007), (0.56, 0.012)):
        wire(octagon(r), thickness, ink, top, True)
    for i in range(16):
        a = 2 * PI * i / 16
        wire([(f * math.cos(a), f * math.sin(a)) for f in (0.6, 0.76)], 0.008, ink, top)
    wire(circle(0.4), 0.01, ink, top, True)
    glyph('♣', 0.62, ink, (0, 0, top + 0.01), 0.004)


def back_of_card(z=0.0, turn=0.0, shift=(0, 0), detailed=True, colour='800612', style='filigree'):
    """A card lying face down; returns its parts grouped under one empty."""
    before = set(bpy.context.scene.collection.objects)
    if style == 'index':
        index_card(detailed=detailed)
        detailed = False
    elif style == 'paper':
        slab(scrap(), 0, THICK, office_paper())
        detailed = False
    else:
        slab(rounded(CARD_W, CARD_H, CARD_R), 0, THICK, paper('f6f1e4', 'efe9d8'), 0.012)
    if detailed:
        # Printed ink on white stock with a wide white margin, as on a classic poker deck.
        red = material('back', colour, 0.62, bump=(60, 0.3, 0.008))
        ivory = material('white ink', 'f4efe2', 0.55, bump=(60, 0.3, 0.008))
        if style in EXTRA:
            build, metal, margin = EXTRA[style]
            width, height = CARD_W - margin, CARD_H - margin
        else:
            build, metal, width, height = None, None, CARD_W - 0.44, CARD_H - 0.44
        slab(rounded(width, height, 0.1), THICK, 0.003, red)
        top = THICK + 0.006
        if build:
            ink = ivory
            if metal == 'gold':
                ink = gold(0.3)
            elif metal == 'silver':
                ink = material('silver', 'cfd6e2', 0.34, 0.85, bump=(60, 0.3, 0.008))
            wire(rounded(width - 0.1, height - 0.1, 0.07), 0.014, ink, top, True)
            build(ink, red, top, (width - 0.2) / 2, (height - 0.2) / 2)
        else:
            ink = ivory
            if style == 'lattice':
                ink = material('silver', 'cfd6e2', 0.34, 0.85, bump=(60, 0.3, 0.008))
            elif style == 'fans':
                ink = gold(0.34)
            wire(rounded(width - 0.1, height - 0.1, 0.07), 0.014, ink, top, True)
            wire(rounded(width - 0.2, height - 0.2, 0.05), 0.006, ink, top, True)
            if style == 'lattice':
                lattice(ink, red, top, (width - 0.24) / 2, (height - 0.24) / 2)
            elif style == 'chess':
                checks(ink, red, top, (width - 0.24) / 2, (height - 0.24) / 2)
            elif style == 'fans':
                fans(ink, red, top, (width - 0.24) / 2, (height - 0.24) / 2)
            else:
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


# The four card themes of the WinForms client, in its colours; the middle stays plain for the writing.

def blank(stock):
    slab(rounded(CARD_W, CARD_H, CARD_R), 0, THICK, paper(*stock), 0.012)
    return THICK + 0.004


def corners(inset):
    x, y = CARD_W / 2 - inset, CARD_H / 2 - inset
    return (-x, y), (x, y), (-x, -y), (x, -y)


def face_parchment(translation):
    """Aged paper with thumbed edges, double rules and a scroll in every corner."""
    top = blank(('e1cda4', 'c9ad7c') if translation else ('e8d8b2', 'd2b988'))
    ink = material('ink', '7a241e' if translation else '62482e', 0.55, bump=(60, 0.25, 0.006))
    stain = material('stain', '8a6a3c', 0.8)
    rng = random.Random(7)
    for _ in range(170):
        side = rng.randrange(4)
        along, depth = rng.uniform(-1, 1), abs(rng.gauss(0, 0.12))
        if side < 2:
            x, y = along * (CARD_W / 2 - 0.08), (1 if side else -1) * (CARD_H / 2 - 0.05 - depth)
        else:
            x, y = (1 if side == 3 else -1) * (CARD_W / 2 - 0.05 - depth), along * (CARD_H / 2 - 0.08)
        disc(rng.uniform(0.003, 0.014), top - 0.005, 0.002, stain, (x, y), 0.0005)
    wire(rounded(CARD_W - 0.3, CARD_H - 0.3, 0.12), 0.011, ink, top, True)
    wire(rounded(CARD_W - 0.44, CARD_H - 0.44, 0.08), 0.005, ink, top, True)
    for x, y in corners(0.42):
        sx, sy = math.copysign(1, x), math.copysign(1, y)
        turn = math.atan2(sy, sx)
        wire(spiral((x, y), 0.15, 1.5, turn, sx * sy), 0.008, ink, top)
        wire(spiral((x - sx * 0.27, y + sy * 0.03), 0.08, 1.3, turn + PI, -sx * sy), 0.0055, ink, top)
        wire(spiral((x + sx * 0.03, y - sy * 0.27), 0.08, 1.3, turn + PI, sx * sy), 0.0055, ink, top)


def face_silver(translation):
    """Polished silver: a brushed band with pinstripes, a coloured frame and diamonds in the corners."""
    top = blank(('bcbbc4', 'aaa9b6') if translation else ('b6beca', 'a4adbc'))
    silver = material('silver', 'eef2f8', 0.26, 0.9, bump=(90, 0.25, 0.006))
    accent = material('accent', 'a06c22' if translation else '1e7a8e', 0.3, 0.5, coat=0.4)
    for inset, thickness in ((0.12, 0.03), (0.34, 0.016)):
        wire(rounded(CARD_W - inset, CARD_H - inset, 0.15), thickness, silver, top, True)
    half_w, half_h = CARD_W / 2 - 0.08, CARD_H / 2 - 0.08
    for i in range(-60, 61):
        c = i * 0.09
        for run in inside([(c - half_h, -half_h), (c + half_h, half_h)], half_w, half_h):
            # Only the band between the two silver frames is striped.
            band = [p for p in run if abs(p[0]) > CARD_W / 2 - 0.17 or abs(p[1]) > CARD_H / 2 - 0.17]
            if len(band) > 1 and math.dist(band[0], band[-1]) < 0.3:
                wire(band, 0.004, silver, top)
    wire(rounded(CARD_W - 0.44, CARD_H - 0.44, 0.1), 0.01, accent, top, True)
    for centre in corners(0.25):
        slab(diamond(0.11, centre), top, 0.02, silver)
        slab(diamond(0.07, centre), top + 0.02, 0.012, accent)


def face_blueprint(translation):
    """A cyanotype drafting sheet: a grid in the margin, a dashed cut line, registration marks."""
    top = blank(('0a3270', '07285a') if translation else ('0c438c', '093774'))
    white = material('white', 'e4f0ff', 0.6)
    faint = material('faint', '8fb6e4', 0.7)
    half_w, half_h = CARD_W / 2 - 0.07, CARD_H / 2 - 0.07
    edge_w, edge_h = CARD_W / 2 - 0.27, CARD_H / 2 - 0.27
    for i in range(-30, 31):
        c = i * 0.1
        if abs(c) <= half_w:
            for low, high in (((-half_h, half_h),) if abs(c) > edge_w else ((-half_h, -edge_h), (edge_h, half_h))):
                wire([(c, low), (c, high)], 0.003, faint, top)
        if abs(c) <= half_h:
            for low, high in (((-half_w, half_w),) if abs(c) > edge_h else ((-half_w, -edge_w), (edge_w, half_w))):
                wire([(low, c), (high, c)], 0.003, faint, top)
    for axis, length, other in ((0, edge_w, edge_h), (1, edge_h, edge_w)):
        for sign in (1, -1):
            at = -length
            while at < length:
                ends = [(at, sign * other), (min(at + 0.13, length), sign * other)]
                wire(ends if axis == 0 else [(y, x) for x, y in ends], 0.007, white, top)
                at += 0.21
    for x, y in corners(0.27):
        wire(circle(0.075, (x, y)), 0.007, white, top, True)
        wire([(x - 0.14, y), (x + 0.14, y)], 0.007, white, top)
        wire([(x, y - 0.14), (x, y + 0.14)], 0.007, white, top)
    wire(rounded(CARD_W - 0.1, CARD_H - 0.1, 0.16), 0.01, faint, top, True)


def face_royal(translation):
    """A court card: velvet paper, a gilded band, a gold frame and jewelled corners."""
    top = blank(('2c0c5e', '21074a') if translation else ('5e0820', '4a0418'))
    foil = gold()
    jewel = material('jewel', 'd63e56', 0.12, 0.2, coat=0.8)
    wire(rounded(CARD_W - 0.12, CARD_H - 0.12, 0.15), 0.035, foil, top, True)
    wire(rounded(CARD_W - 0.46, CARD_H - 0.46, 0.09), 0.012, foil, top, True)
    for k in range(-19, 20):
        for sy in (1, -1):
            disc(0.016, top - 0.004, 0.012, foil, (k * 0.11, sy * (CARD_H / 2 - 0.145)), 0.006)
    for k in range(-11, 12):
        for sx in (1, -1):
            disc(0.016, top - 0.004, 0.012, foil, (sx * (CARD_W / 2 - 0.145), k * 0.11), 0.006)
    for centre, suit in zip(corners(0.25), '♠♥♦♣'):
        disc(0.15, THICK, 0.035, jewel, centre, 0.02)
        wire(circle(0.15, centre), 0.022, foil, THICK + 0.035, True)
        glyph(suit, 0.34, foil, (centre[0], centre[1], THICK + 0.042))


def face_medallions(translation):
    """The first face of this client: ivory, gold rules and the four suits."""
    top = blank(('eedfbb', 'e6d4ac') if translation else ('f6eeda', 'f0e6cc'))
    foil = gold()
    wire(rounded(CARD_W - 0.34, CARD_H - 0.34, 0.13), 0.026, foil, top, True)
    wire(rounded(CARD_W - 0.52, CARD_H - 0.52, 0.08), 0.008, material('ink', '8d1c30', 0.35, coat=0.3), top, True)
    enamel = material('enamel', '8d1c30', 0.18, coat=0.6, bump=(20, 0.12, 0.02))
    for centre, suit in zip(corners(0.26), '♠♥♦♣'):
        disc(0.17, THICK, 0.035, enamel, centre, 0.02)
        wire(circle(0.17, centre), 0.022, foil, THICK + 0.035, True)
        glyph(suit, 0.4, foil, (centre[0], centre[1], THICK + 0.042))


def face_onyx(translation):
    """Polished black stone, a fine silver frame and small onyx cabochons."""
    stock = material('onyx', '11151a' if translation else '07090c', 0.26, mottling=(4, '151a20'), coat=0.55)
    slab(rounded(CARD_W, CARD_H, CARD_R), 0, THICK, stock, 0.012)
    top = THICK + 0.004
    silver = material('silver', 'b5bdc7', 0.27, 0.8)
    wire(rounded(CARD_W - 0.20, CARD_H - 0.20, 0.13), 0.025, silver, top, True)
    wire(rounded(CARD_W - 0.48, CARD_H - 0.48, 0.08), 0.008, silver, top, True)
    for centre, suit in zip(corners(0.26), '♠♥♦♣'):
        disc(0.15, THICK, 0.025, stock, centre, 0.014)
        wire(circle(0.15, centre), 0.014, silver, THICK + 0.025, True)
        glyph(suit, 0.32, silver, (centre[0], centre[1], THICK + 0.03))

FACES = (('-medallions', face_medallions), ('', face_parchment),('-silver', face_silver), ('-blueprint', face_blueprint), ('-royal', face_royal), ('-onyx', face_onyx))


def card_face():
    for suffix, build in FACES:
        for side, translation in (('', False), ('-reverse', True)):
            reset()
            camera(520, 350)
            world(1.05)
            sun(2.1, 34, 40, 30)
            build(translation)
            render('card-face%s%s' % (suffix, side))

BACKS = (('', '800612', 'filigree'), ('-midnight', '0c1c52', 'lattice'), ('-emerald', '064a2c', 'fans'), ('-chess', '14110f', 'chess'),
         ('-wheels', '0b5560', 'wheels'), ('-rosette', '3a1a63', 'rosette'), ('-diamonds', 'a30f1c', 'diamonds'),
         ('-gold', '0d0b09', 'engraved'), ('-crown', '0a1638', 'crown'), ('-compass', '9a430a', 'compass'),
         ('-cube', '1d3a4a', 'cube'), ('-stairs', '3d3a1c', 'stairs'), ('-paper', 'ffffff', 'paper'))


def backs():
    """All the backs, or with VT_BACKS=wheels,crown only those, so that the others are not rendered anew."""
    only = os.environ.get('VT_BACKS')
    return [back for back in BACKS if not only or back[0][1:] in only.split(',')]


def card_back():
    for suffix, colour, style in backs():
        reset()
        camera(520, 350)
        world(0.8)
        sun(1.9, 34, 40, 30)
        back_of_card(colour=colour, style=style)
        render('card-back' + suffix)
        if style == 'paper':
            whitened('card-back' + suffix)


def decks():
    for suffix, colour, style in backs():
        for size, layers in (('full', 10), ('half', 4), ('last', 1)):
            deck('deck-%s%s' % (size, suffix), layers, colour, style)
            if style == 'paper':
                whitened('deck-%s%s' % (size, suffix))


def deck(name, layers, colour, style):
    reset()
    seated((270, 420), 340, 260)
    studio()
    random.seed(5)
    x, y, _ = at(270, 420)
    for i in range(layers):
        card = back_of_card(0, 0, (0, 0), i == layers - 1, colour, style)
        card.scale = (0.46, 0.46, 0.8)
        card.location = (x + random.uniform(-0.02, 0.02), y + random.uniform(-0.02, 0.02), i * 0.03)
        card.rotation_euler.z = math.radians(6 + random.uniform(-1.2, 1.2))
    shadow_catcher(z=-0.002)
    render(name)
    clear_haze(name)


# ---- Chips -------------------------------------------------------------------

def button(name, build):
    """A button lying where the answer row is; the app moves the same picture along that row."""
    reset()
    seated((720, 780), 150, 140)
    studio()
    before = set(bpy.context.scene.collection.objects)
    build()
    stand = bpy.data.objects.new('button', None)
    bpy.context.scene.collection.objects.link(stand)
    for part in [o for o in bpy.context.scene.collection.objects if o not in before and o != stand]:
        part.parent = stand
    stand.location = at(720, 780)
    render(name)
    # A tight dark line where it meets the table and a soft throw away from the lamp.
    silhouette_shadow(name, 30, ((2, 7, 2, 0.8), (9, 17, 7, 0.65)))


def chip(colour, symbol):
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


def tapered(bottom, top, height, mat, bevel):
    """A solid between an outline on the table and another above it, with the same number of points."""
    bm = bmesh.new()
    low = [bm.verts.new((x, y, 0)) for x, y in bottom]
    high = [bm.verts.new((x, y, height)) for x, y in top]
    bm.faces.new(low[::-1])
    bm.faces.new(high)
    for i in range(len(low)):
        j = (i + 1) % len(low)
        bm.faces.new((low[i], low[j], high[j], high[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new('tapered')
    bm.to_mesh(mesh)
    bm.free()
    mod = link('tapered', mesh, mat).modifiers.new('bevel', 'BEVEL')
    mod.width = bevel
    mod.segments = 4
    mod.limit_method = 'ANGLE'


def keycap(colour, symbol):
    """A key of a computer keyboard: sloped sides and a flat top set a little to the back."""
    plastic = material('plastic', colour, 0.42, bump=(90, 0.25, 0.004), coat=0.1)
    face = material('face', colour, 0.55, bump=(90, 0.3, 0.004))
    back = 0.06
    tapered(rounded(1.3, 1.12, 0.14), [(x, y + back) for x, y in rounded(1.02, 0.84, 0.13)], 0.36, plastic, 0.035)
    slab([(x, y + back) for x, y in rounded(0.9, 0.72, 0.11)], 0.35, 0.018, face, 0.008)
    glyph(symbol, 0.56, material('legend', 'f2ead6', 0.5), (0, back, 0.372), 0.004)


def paper_tag(colour, other, ink, symbol):
    """A luggage tag of thick paper with an eyelet and a bit of twine."""
    stock = paper(colour, other)
    outline = [(-0.66, -0.2), (-0.44, -0.43), (0.6, -0.43), (0.66, -0.37), (0.66, 0.37),
               (0.6, 0.43), (-0.44, 0.43), (-0.66, 0.2)]
    slab(outline, 0, 0.05, stock, 0.012)
    print_ink = material('ink', ink, 0.55, bump=(60, 0.3, 0.008))
    wire([(-0.3, -0.33), (0.56, -0.33), (0.56, 0.33), (-0.3, 0.33)], 0.008, print_ink, 0.052, True)
    brass = material('eyelet', 'b8924c', 0.3, 1.0)
    wire(circle(0.082, (-0.47, 0)), 0.026, brass, 0.056, True)
    disc(0.06, 0.04, 0.012, material('hole', '4a3420', 0.9), (-0.47, 0))
    twine = material('twine', 'a97f4f', 0.85, bump=(90, 0.8, 0.01))
    for bend in (0.13, -0.05):
        wire([(-0.47 - 0.24 * t, bend * math.sin(PI * t) + 0.2 * t * t) for t in (i / 20 for i in range(21))], 0.011, twine, 0.075)
    glyph(symbol, 0.55, print_ink, (0.13, 0, 0.056), 0.004)


def board_square(colour, symbol):
    """A square of the board as a button: a wooden block with an inlaid field."""
    wood = grain('block', '2a1408', '55301a', 0.3, 7, 6.0, 0.12, 0.25)
    slab(rounded(1.14, 1.02, 0.12), 0, 0.15, wood, 0.03)
    pale = grain('edge', 'b08a56', 'd0aa72', 0.34, 6, 7.0, 0.1, 0.2)
    slab(rounded(0.9, 0.8, 0.05), 0.14, 0.02, pale, 0.006)
    slab(rounded(0.78, 0.68, 0.04), 0.15, 0.02, material('field', colour, 0.34, mottling=(6, colour), coat=0.3), 0.006)
    brass = material('brass', 'c49c54', 0.3, 1.0)
    for x in (-0.5, 0.5):
        for y in (-0.44, 0.44):
            disc(0.026, 0.14, 0.022, brass, (x, y), 0.01)
    glyph(symbol, 0.6, material('boxwood', 'f0ddb4', 0.3, coat=0.3), (0, 0, 0.176), 0.012)


def boards():
    for kind, (symbol, colour, _, _) in KINDS.items():
        button('board-' + kind, lambda: board_square(colour, symbol))


KINDS = {
    # kind: symbol, chip colour, key colour, tag paper pair and ink
    'new': ('+', '005428', '2c533a', ('e2ead6', 'd3dec5', '23603a')),
    'back': ('↶', '0a1650', '2c3a5e', ('dde5ee', 'ccd6e3', '1f3a68')),
    'flip': ('⇅', '380878', '4a3362', ('e8e0ee', 'dbd0e4', '4a2a72')),
    'good': ('✓', '005428', '2c533a', ('e2ead6', 'd3dec5', '23603a')),
    'again': ('✕', '7c0a12', '742a22', ('f1ddd6', 'e8cbc1', '95251c')),
    'hard': ('≈', 'a85206', '7e4e16', ('f3e4c8', 'e9d5ae', '8d4d0a')),
    'easy': ('★', '03647e', '1d5864', ('d9ebea', 'c6dfde', '0e5c6a')),
}


def chips():
    for kind, (symbol, colour, _, _) in KINDS.items():
        button('chip-' + kind, lambda: chip(colour, symbol))


def keys():
    """The buttons of the two dark tables, muted for the evening and grey for the night."""
    for kind, (symbol, _, colour, _) in KINDS.items():
        button('key-' + kind, lambda: keycap(colour, symbol))
        dimmed('key-%s.png' % kind, 'evening-%s.png' % kind, 0.9)
        greyed('key-%s.png' % kind, 'night-%s.png' % kind, 0.75)
        for light in ('evening', 'night'):
            shutil.copyfile(os.path.join(OUT, 'key-%s-shadow.png' % kind), os.path.join(OUT, '%s-%s-shadow.png' % (light, kind)))
        os.remove(os.path.join(OUT, 'key-%s.png' % kind))
        os.remove(os.path.join(OUT, 'key-%s-shadow.png' % kind))


def tags():
    for kind, (symbol, _, _, tag) in KINDS.items():
        button('tag-' + kind, lambda: paper_tag(*tag, symbol))


# ---- The typewriter table ----------------------------------------------------

# The machine is modelled larger than it lies and then shrunk about this table point, to leave room for the sheet.
MACHINE_PIVOT, MACHINE_SCALE = (720, 474), 0.77


def wire_at(points, radius, mat):
    """A rod through points given as (design x, design y, height in units)."""
    curve = bpy.data.curves.new('rod', 'CURVE')
    curve.dimensions = '3D'
    curve.bevel_depth = radius
    curve.bevel_resolution = 4
    curve.use_fill_caps = True
    spline = curve.splines.new('POLY')
    spline.points.add(len(points) - 1)
    for point, (x, y, z) in zip(spline.points, points):
        px, py, _ = at(x, y)
        point.co = (px, py, z, 1)
    link('rod', curve, mat)


def box(x1, x2, y1, y2, z, height, mat, radius=20, bevel=0.05):
    return sheet(x1, x2, y1, y2, z, height, mat, bevel, radius / 100)


def rod(x1, x2, y, z, radius, mat):
    return wire([at(x1, y)[:2], at(x2, y)[:2]], radius, mat, z)


def crumpled(x, y, z, radius, mat):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=radius, location=(x, y, z))
    ball = bpy.context.object
    for v in ball.data.vertices:
        v.co *= random.uniform(0.72, 1.12)
    ball.data.materials.append(mat)


def walnut_boards(name):
    """Oiled walnut close up: wavering growth lines, open pores, figure, fine wear and a sheen that varies."""
    mat = material(name, '2b180d', 0.5, coat=0.08)
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = nodes['Principled BSDF']
    position = nodes.new('ShaderNodeNewGeometry').outputs['Position']

    def noise(x, y, detail, distortion=0.0, shift=0.0):
        mapping = nodes.new('ShaderNodeMapping')
        mapping.inputs['Scale'].default_value = (x, y, y)
        mapping.inputs['Location'].default_value = (shift, shift, 0)
        node = nodes.new('ShaderNodeTexNoise')
        node.inputs['Scale'].default_value = 1.0
        node.inputs['Detail'].default_value = detail
        node.inputs['Roughness'].default_value = 0.62
        node.inputs['Distortion'].default_value = distortion
        links.new(position, mapping.inputs['Vector'])
        links.new(mapping.outputs['Vector'], node.inputs['Vector'])
        return node.outputs['Fac']

    def math_of(operation, a, b=None):
        node = nodes.new('ShaderNodeMath')
        node.operation = operation
        for socket, value in zip(node.inputs, (a, b)):
            if value is None:
                continue
            if isinstance(value, float):
                socket.default_value = value
            else:
                links.new(value, socket)
        return node.outputs[0]

    def ramp(value, *stops):
        node = nodes.new('ShaderNodeValToRGB')
        elements = node.color_ramp.elements
        while len(elements) < len(stops):
            elements.new(0.5)
        for element, (at_, colour) in zip(elements, stops):
            element.position = at_
            element.color = srgb(colour)
        links.new(value, node.inputs['Fac'])
        return node.outputs['Color']

    def blend(mode, factor, a, b):
        node = nodes.new('ShaderNodeMix')
        node.data_type = 'RGBA'
        node.blend_type = mode
        if isinstance(factor, float):
            node.inputs['Factor'].default_value = factor
        else:
            links.new(factor, node.inputs['Factor'])
        for socket, value in ((node.inputs[6], a), (node.inputs[7], b)):
            if isinstance(value, str):
                socket.default_value = srgb(value)
            else:
                links.new(value, socket)
        return node.outputs[2]

    # Growth lines: bands across the board, pushed about by a slow noise so that they wander and pinch.
    y = nodes.new('ShaderNodeSeparateXYZ')
    links.new(position, y.inputs[0])
    wander = math_of('ADD', math_of('MULTIPLY', y.outputs['Y'], 2.3), math_of('MULTIPLY', noise(0.07, 0.45, 2, 0.2), 6.0))
    rings = math_of('FRACT', math_of('ADD', wander, math_of('MULTIPLY', noise(0.3, 3.2, 3), 0.45)))
    colour = ramp(rings, (0.0, '33190b'), (0.45, '4c2b15'), (0.8, '5c361c'), (0.92, '361b0c'), (1.0, '33190b'))
    # Broad figure, darker and lighter clouds.
    colour = blend('MULTIPLY', 0.75, colour, ramp(noise(0.08, 0.7, 4, 0.6, 7.3), (0.34, '8a786c'), (0.66, 'ffffff')))
    # Fibres, then the pores: short dark dashes along the grain.
    fibres = noise(1.4, 38, 4, 0.2)
    colour = blend('MULTIPLY', 0.5, colour, ramp(fibres, (0.36, '8a7a70'), (0.62, 'ffffff')))
    pores = ramp(noise(7.0, 62, 2, 0.0, 3.1), (0.6, '000000'), (0.68, 'ffffff'))
    colour = blend('MIX', math_of('MULTIPLY', pores, 0.55), colour, '140904')
    # Years of use: a few pale scratches running much their own way.
    scratch = ramp(noise(0.5, 90, 1, 2.5, 11.0), (0.71, '000000'), (0.75, 'ffffff'))
    colour = blend('MIX', math_of('MULTIPLY', scratch, 0.22), colour, '8c6a4c')
    links.new(colour, shader.inputs['Base Color'])

    # Where the oil has worn off the wood is duller.
    rough = math_of('ADD', math_of('MULTIPLY', noise(0.6, 1.3, 6, 0.8, 19.0), 0.3), 0.38)
    links.new(math_of('ADD', rough, math_of('MULTIPLY', pores, 0.25)), shader.inputs['Roughness'])
    shader.inputs['Coat Roughness'].default_value = 0.35

    ridges = nodes.new('ShaderNodeBump')
    ridges.inputs['Strength'].default_value = 0.35
    ridges.inputs['Distance'].default_value = 0.012
    links.new(math_of('SUBTRACT', fibres, math_of('MULTIPLY', pores, 0.6)), ridges.inputs['Height'])
    links.new(ridges.outputs['Normal'], shader.inputs['Normal'])
    return mat


def typewriter_light():
    """One warm desk lamp close by on the left, a faint cool window opposite and a strip for the lacquer to mirror."""
    world(0.3, 'e8d4b4', '140d08')
    sun(0.45, 40, -42, 35, 'ffe4bf')
    area(300, 2.6, (-4.4, 2.4, 3.8), 'ffc988')
    area(70, 3.5, (-4.5, -2.8, 4.6), 'ffdcb0')
    area(55, 4.0, (5.4, -1.2, 4.2), 'd3dcea')
    area(40, 1.6, (1.0, 5.2, 2.6), 'ffe9cc')
    for ob in bpy.context.scene.collection.objects:
        if ob.type == 'LIGHT':
            ob.visible_camera = False


def wastebasket():
    """The basket of the typewriter table as a picture of its own, so that the app can rock it."""
    reset(256)
    random.seed(3)
    bpy.context.scene.view_settings.exposure = 0.2
    # The crop is centred where the basket stands: the app turns the picture about that point.
    seated((1185, 195), 260, 260)
    typewriter_light()
    steel = material('steel', 'b8bcc0', 0.28, 1.0, bump=(60, 0.2, 0.004))
    cream = material('cream', 'efe5cb', 0.6, bump=(70, 0.3, 0.004))
    bx, by, _ = at(1185, 195)
    for radius, z in ((0.55, 0.02), (0.66, 0.45), (0.78, 0.92)):
        wire(circle(radius, (bx, by)), 0.028, steel, z, True)
    for i in range(24):
        a = 2 * PI * i / 24
        curve = bpy.data.curves.new('rib', 'CURVE')
        curve.dimensions = '3D'
        curve.bevel_depth = 0.012
        spline = curve.splines.new('POLY')
        spline.points.add(1)
        spline.points[0].co = (bx + 0.55 * math.cos(a), by + 0.55 * math.sin(a), 0.02, 1)
        spline.points[1].co = (bx + 0.78 * math.cos(a), by + 0.78 * math.sin(a), 0.92, 1)
        link('rib', curve, steel)
    for x, y, z, r in ((-0.08, 0.0, 0.3, 0.33), (0.22, 0.1, 0.55, 0.24)):
        crumpled(bx + x, by + y, z, r, cream)
    bpy.context.scene.render.film_transparent = True
    shadow_catcher(z=-0.045)
    render('wastebasket')
    clear_haze('wastebasket')


def table_typewriter():
    """A walnut desk with an office typewriter of the 1920s, a wire tray and a wastebasket; the sheet is the app's."""
    reset(256)
    random.seed(3)
    bpy.context.scene.view_settings.exposure = 0.2
    seated(frame=CLOTH)
    typewriter_light()

    black = material('black', '121212', 0.35, coat=0.4)
    rubber = material('rubber', '0c0c0c', 0.65)
    steel = material('steel', 'b8bcc0', 0.28, 1.0, bump=(60, 0.2, 0.004))
    cream = material('cream', 'efe5cb', 0.6, bump=(70, 0.3, 0.004))
    felt = material('felt', '1f1a17', 0.95, bump=(40, 0.4, 0.01))

    sheet(-500, 1940, -520, 1350, -0.25, 0.2, walnut_boards('walnut'))
    before = set(bpy.context.scene.collection.objects)
    # The machine, after an office typewriter of the 1920s: black lacquer, open type basket, keys on levers.
    lacquer = material('japan', '070707', 0.12, coat=1.0)
    nickel = material('nickel', 'b9b4a6', 0.24, 1.0, bump=(60, 0.2, 0.004))
    face = material('keyface', '10100f', 0.3, coat=0.5)
    green = material('green', '1f5b45', 0.35, coat=0.4)

    def key(x, y, z, radius, legend, size, top=face, font='arialbd.ttf'):
        px, py, _ = at(x, y)
        wire_at([(x, y, z - 0.05), (x, y - 6, 0.1), (x, 575, 0.08)], 0.018, steel)
        disc(radius, z - 0.05, 0.07, nickel, (px, py), 0.025)
        disc(radius - 0.035, z + 0.012, 0.018, top, (px, py), 0.005)
        for i, part in enumerate(legend.split()):
            offset = (len(legend.split()) - 1) / 2 - i
            glyph(part, size, cream, (px, py + offset * size * 0.8, z + 0.034), 0.002, font)

    def drum(x, y, z, radius, height, mat, bevel=0.03):
        disc(radius, z, height, mat, at(x, y)[:2], bevel)

    # Base plate, side cheeks and the front wall of the works.
    box(505, 935, 395, 590, 0.0, 0.3, lacquer, 24, 0.08)
    box(505, 590, 450, 590, 0.0, 0.86, lacquer, 14, 0.07)
    box(850, 935, 450, 590, 0.0, 0.86, lacquer, 14, 0.07)
    box(580, 860, 558, 590, 0.0, 0.72, lacquer, 8, 0.05)
    box(530, 910, 395, 440, 0.0, 0.95, lacquer, 12, 0.06)

    # The basket: type bars lie in a half bowl and all swing to one point.
    box(590, 850, 440, 555, 0.3, 0.05, felt, 60, 0.0)
    for i in range(47):
        a = math.radians(-84 + i * 168 / 46)
        tip = (720 + 128 * math.sin(a), 448 + 104 * math.cos(a), 0.74)
        foot = (720 + 30 * math.sin(a), 448 + 14 * math.cos(a), 0.52)
        wire_at([tip, foot], 0.0085, steel)
        wire_at([tip, (tip[0] + 5 * math.sin(a), tip[1] + 5 * math.cos(a), 0.80)], 0.016, nickel)
    bowl = [math.radians(-90 + i * 3) for i in range(61)]
    wire_at([(720 + 142 * math.sin(a), 448 + 120 * math.cos(a), 0.82) for a in bowl], 0.11, lacquer)
    wire_at([(720 + 44 * math.sin(a), 448 + 24 * math.cos(a), 0.62) for a in bowl], 0.035, nickel)
    glyph('VOCABULARY', 0.2, cream, (*at(720, 569)[:2], 0.945), 0.002, 'georgiab.ttf')

    # Two ribbon spools on their shoulders, with spoked lids, and the ribbon to the middle.
    for x, side in ((550, 1), (890, -1)):
        box(x - 48, x + 48, 462, 556, 0.82, 0.16, lacquer, 14, 0.07)
        drum(x, 505, 0.98, 0.45, 0.30, lacquer, 0.05)
        drum(x, 505, 1.27, 0.38, 0.02, black, 0.008)
        px, py, _ = at(x, 505)
        wire(circle(0.36, (px, py)), 0.022, nickel, 1.30, True)
        wire(circle(0.22, (px, py)), 0.012, lacquer, 1.30, True)
        for k in range(3):
            a = 2 * PI * k / 3 + 0.5
            wire([(px, py), (px + 0.34 * math.cos(a), py + 0.34 * math.sin(a))], 0.038, lacquer, 1.30)
        drum(x, 505, 1.30, 0.075, 0.05, nickel, 0.015)
        wire_at([(x + side * 40, 492, 1.14), (x + side * 120, 462, 1.02), (720 - side * 14, 452, 0.98)], 0.022, rubber)
    box(704, 736, 438, 456, 0.6, 0.45, nickel, 5, 0.02)

    # The carriage: platen, knobs, side plates, paper bail and return lever.
    PY, PZ = 410, 1.22
    rod(505, 935, PY, PZ, 0.25, rubber)
    for x in (495, 945):
        box(x - 9, x + 9, 388, 448, 0.55, 0.92, lacquer, 6, 0.04)
        rod(x - 7, x + 7, PY, PZ, 0.29, nickel)
    for x in (462, 978):
        rod(x - 24, x + 24, PY, PZ, 0.075, nickel)
    for x in (432, 1008):
        rod(x - 11, x + 11, PY, PZ, 0.25, black)
        for k in range(20):
            a = 2 * PI * k / 20
            px, py, _ = at(x, PY)
            wire([(px - 0.11, py + 0.25 * math.cos(a)), (px + 0.11, py + 0.25 * math.cos(a))], 0.016, black, PZ + 0.25 * math.sin(a))
    rod(515, 925, 372, 0.95, 0.05, nickel)
    wire_at([(505, 426, 1.50), (935, 426, 1.50)], 0.028, nickel)
    for x in (505, 935):
        wire_at([(x, 400, 1.3), (x, 426, 1.50)], 0.028, nickel)
    for x in (610, 830):
        rod(x - 17, x + 17, 426, 1.50, 0.075, rubber)
    for i in range(44):
        x = 520 + i * 9.3
        wire_at([(x, 424, 1.529), (x, 428, 1.529)], 0.004, black)
    wire_at([(492, 404, 1.42), (428, 420, 1.55), (362, 468, 1.55)], 0.033, nickel)
    wire_at([(362, 468, 1.55), (340, 494, 1.55)], 0.062, nickel)

    # The paper wraps the front of the platen before it stands up behind.
    bm = bmesh.new()
    half = 2.2
    rows = []
    for i in range(17):
        a = math.radians(15 + i * 140 / 16)
        py, pz = at(720, PY)[1] + 0.262 * math.cos(a), PZ + 0.262 * math.sin(a)
        rows.append([bm.verts.new((x, py, pz)) for x in (-half, half)])
    for low, high in zip(rows, rows[1:]):
        bm.faces.new((low[0], low[1], high[1], high[0]))
    mesh = bpy.data.meshes.new('curl')
    bm.to_mesh(mesh)
    bm.free()
    link('curl', mesh, cream)

    # The keyboard: four rows stepping down to the player, a tubular frame and the space bar.
    rows = (('" 2|# 3|$ 4|% 5|_ 6|& 7|\' 8|( 9|) 0|* -', 616, 0.70, 0), ('Q|W|E|R|T|Y|U|I|O|P', 652, 0.56, 9),
            ('A|S|D|F|G|H|J|K|L|;', 688, 0.42, 18), ('Z|X|C|V|B|N|M|,|.|/', 724, 0.28, 27))
    for legends, y, z, shift in rows:
        for i, legend in enumerate(legends.split('|')):
            key(720 + (i - 4.5) * 37 - 14 + shift, y, z, 0.158, legend, 0.11 if ' ' in legend else 0.17)
    key(500, 612, 0.74, 0.17, 'BACK SPACE', 0.066, green)
    key(506, 652, 0.56, 0.17, 'SHIFT LOCK', 0.066, green)
    key(515, 692, 0.42, 0.19, 'SHIFT KEY', 0.078, green)
    key(940, 620, 0.72, 0.19, 'TAB KEY', 0.078, green)
    key(940, 724, 0.28, 0.21, 'SHIFT KEY', 0.085, green)
    wire_at([(515, 570, 0.34), (492, 730, 0.2), (484, 772, 0.16), (498, 786, 0.16), (942, 786, 0.16), (956, 772, 0.16),
          (948, 730, 0.2), (925, 570, 0.34)], 0.1, lacquer)
    box(560, 880, 750, 768, 0.11, 0.08, black, 8, 0.03)
    for x in (575, 865):
        wire_at([(x, 755, 0.11), (x, 580, 0.06)], 0.022, steel)

    holder = bpy.data.objects.new('machine', None)
    bpy.context.scene.collection.objects.link(holder)
    for part in [o for o in bpy.context.scene.collection.objects if o not in before and o != holder]:
        part.parent = holder
    pivot = Vector(at(*MACHINE_PIVOT))
    holder.scale = (MACHINE_SCALE,) * 3
    holder.location = pivot * (1 - MACHINE_SCALE)

    # The tray lies where the app throws the sheets that are remembered.
    box(1025, 1315, 390, 590, -0.04, 0.03, black, 14, 0.01)
    rim = [at(1025, 390)[:2], at(1315, 390)[:2], at(1315, 590)[:2], at(1025, 590)[:2]]
    for z in (0.0, 0.2):
        wire(rim, 0.022, steel, z, True)
    for i in range(13):
        for y in (390, 590):
            wire_at([(1025 + i * 24.16, y, 0.0), (1025 + i * 24.16, y, 0.2)], 0.012, steel)

    render('table-typewriter', jpeg=True)


def typekeys():
    """The buttons of the typewriter table: round keys in nickel rings."""
    for kind, (symbol, colour, _, _) in KINDS.items():
        def build():
            nickel = material('nickel', 'b9b4a6', 0.24, 1.0, bump=(60, 0.2, 0.004))
            face = material('face', colour, 0.35, coat=0.4)
            disc(0.56, 0, 0.14, nickel, bevel=0.04)
            disc(0.47, 0.13, 0.04, face, bevel=0.012)
            wire(circle(0.42), 0.008, nickel, 0.172, True)
            glyph(symbol, 0.62, material('legend', 'f2ead6', 0.5), (0, 0, 0.176), 0.006)
        button('typekey-' + kind, build)


def typed_sheet():
    """The sheet in the machine, as large as a card: the app types the word on it."""
    for side in ('', '-reverse'):
        reset()
        camera(520, 350)
        world(1.0)
        sun(1.9, 34, 40, 30)
        slab(rounded(CARD_W, CARD_H, 0.04), 0, 0.02, material('cream', 'efe5cb', 0.62, bump=(70, 0.3, 0.004), mottling=(1.2, 'e6dabd')), 0.004)
        wire([(-2.05, 0.78), (2.05, 0.78)], 0.004, material('rule', 'a8957a', 0.8), 0.024)
        render('card-face-typewriter' + side)


def index_card(z=0.0, detailed=True):
    """A ruled card of a card index, face down on the stack."""
    slab(rounded(CARD_W, CARD_H, 0.08), z, THICK, material('card', 'ece0c0', 0.6, bump=(70, 0.3, 0.004)), 0.01)
    if detailed:
        wire([(-2.3, 0.95), (2.3, 0.95)], 0.012, material('redline', '96241c', 0.7), z + THICK)
        blue = material('blueline', '7f9ab8', 0.7)
        for y in (0.45, -0.05, -0.55, -1.05):
            wire([(-2.3, y), (2.3, y)], 0.008, blue, z + THICK)


def index_cards():
    reset()
    camera(520, 350)
    world(0.8)
    sun(1.9, 34, 40, 30)
    index_card()
    render('card-back-index')
    for size, layers in (('full', 10), ('half', 4), ('last', 1)):
        deck('deck-%s-index' % size, layers, None, 'index')


def sheets_toned():
    """The typed sheets and their index cards as they look in the evening and at night."""
    names = ['card-face-typewriter', 'card-face-typewriter-reverse', 'card-back-index', 'deck-full-index', 'deck-half-index', 'deck-last-index']
    for name in names:
        stem, side = (name[:-8], '-reverse') if name.endswith('-reverse') else (name, '')
        dimmed(name + '.png', stem + '-evening' + side + '.png', 0.72)
        greyed(name + '.png', stem + '-night' + side + '.png', 0.45)


def paper_ball():
    """A crumpled sheet: what a deleted word turns into on its way to the basket."""
    reset()
    random.seed(7)
    camera(160, 160)
    studio()
    crumpled(0, 0, 0, 0.66, material('cream', 'efe5cb', 0.7, bump=(70, 0.3, 0.004)))
    render('paper-ball')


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


# ---- Night -------------------------------------------------------------------

def face_night():
    """Graphite cards with quiet grey rules, for the evening table."""
    for side, stock in (('', ('232323', '1f1f1f')), ('-reverse', ('2a2a2a', '252525'))):
        reset()
        camera(520, 350)
        world(0.8, 'e0e0e0', '181818')
        sun(1.3, 34, 40, 30, 'ffffff')
        top = blank(stock)
        line = material('rule', '5e5e5e', 0.6)
        wire(rounded(CARD_W - 0.34, CARD_H - 0.34, 0.13), 0.016, line, top, True)
        wire(rounded(CARD_W - 0.52, CARD_H - 0.52, 0.08), 0.006, line, top, True)
        for centre, suit in zip(corners(0.26), '♠♥♦♣'):
            disc(0.15, THICK, 0.02, material('slate', '1c1c1c', 0.55), centre, 0.01)
            wire(circle(0.15, centre), 0.012, line, THICK + 0.02, True)
            glyph(suit, 0.32, line, (centre[0], centre[1], THICK + 0.024))
        render('card-face-night' + side)


def dimmed(source, target, strength):
    """A muted copy of a rendered picture: the colours stay, less of them and less light."""
    greyed(source, target, strength, colour=0.85)


def greyed(source, target, strength, colour=0.0):
    """A grey, dimmed copy of a rendered picture; the transparency stays."""
    name = os.path.join(OUT, source)
    image = bpy.data.images.load(name)
    pixels = np.empty(len(image.pixels), np.float32)
    image.pixels.foreach_get(pixels)
    rgba = pixels.reshape(-1, 4)
    grey = rgba[:, :3] @ np.array([0.299, 0.587, 0.114], np.float32) * strength
    rgba[:, :3] = grey[:, None] * (1 - colour) + rgba[:, :3] * strength * colour
    image.pixels.foreach_set(pixels)
    image.filepath_raw = os.path.join(OUT, target)
    image.file_format = 'PNG'
    image.save()


def night():
    """Everything the evening table borrows from the others, in grey."""
    greyed('paper-sheet.png', 'paper-sheet-night.png', 0.45)
    for suffix, _, _ in backs():
        greyed('card-back%s.png' % suffix, 'card-back%s-night.png' % suffix, 0.45)
        for size in ('full', 'half', 'last'):
            greyed('deck-%s%s.png' % (size, suffix), 'deck-%s%s-night.png' % (size, suffix), 0.45)
    for part in ('lower', 'upper'):
        greyed('scissors-%s.png' % part, 'scissors-%s-night.png' % part, 0.45)
        shutil.copyfile(os.path.join(OUT, 'scissors-%s-shadow.png' % part), os.path.join(OUT, 'scissors-%s-night-shadow.png' % part))


def evening():
    """The evening table keeps every colour, turned down."""
    for suffix, _ in FACES:
        for side in ('', '-reverse'):
            dimmed('card-face%s%s.png' % (suffix, side), 'card-face%s-evening%s.png' % (suffix, side), 0.74)
    dimmed('paper-sheet.png', 'paper-sheet-evening.png', 0.7)
    for suffix, _, _ in backs():
        dimmed('card-back%s.png' % suffix, 'card-back%s-evening.png' % suffix, 0.72)
        for size in ('full', 'half', 'last'):
            dimmed('deck-%s%s.png' % (size, suffix), 'deck-%s%s-evening.png' % (size, suffix), 0.72)
    for part in ('lower', 'upper'):
        dimmed('scissors-%s.png' % part, 'scissors-%s-evening.png' % part, 0.72)
        shutil.copyfile(os.path.join(OUT, 'scissors-%s-shadow.png' % part), os.path.join(OUT, 'scissors-%s-evening-shadow.png' % part))


# ---- Decks page --------------------------------------------------------------

def band(name, layers):
    """A thin white ribbon lying across a stack of the decks() picture, as thin on a full deck as on a single card."""
    reset()
    seated((270, 420), 340, 260)
    studio()
    x, y, _ = at(270, 420)
    top = (layers - 1) * 0.03 + THICK * 0.8 + 0.02
    stock = material('band', 'f4f2ee', 0.7, bump=(60, 0.25, 0.008))
    foil = gold()
    parts = [slab(rounded(CARD_W * 0.46 + 0.02, 0.52, 0.02), top, 0.012, stock, 0.003)]
    for edge in (-0.195, 0.195):
        parts.append(wire([(-1.14, edge), (1.14, edge)], 0.012, foil, top + 0.008))
    holder = bpy.data.objects.new('band', None)
    bpy.context.scene.collection.objects.link(holder)
    for part in parts:
        part.parent = holder
    holder.location = (x, y, 0)
    holder.rotation_euler.z = math.radians(6)
    render(name)


def bands():
    for size, layers in (('full', 10), ('half', 4), ('last', 1)):
        band('band-' + size, layers)


def pen():
    """A fountain pen lying upright, nib at the bottom; the app tips it over and writes with it."""
    reset()
    camera(60, 420)
    world(0.8)
    sun(2.0, 34, 40, 25)
    area(30, 1.5, (-2.0, 0.5, 2.5))
    lacquer = material('lacquer', '5a0d18', 0.16, coat=1.0)
    black = material('black', '141210', 0.3, coat=0.6)
    foil = gold(0.2)
    pieces = (
        ([(0.008, 0), (0.035, 0.1), (0.085, 0.3), (0.1, 0.46)], foil),
        ([(0.11, 0.46), (0.12, 0.6), (0.13, 0.95)], black),
        ([(0.165, 0.95), (0.17, 1.03)], foil),
        ([(0.16, 1.03), (0.175, 1.7), (0.165, 2.5)], lacquer),
        ([(0.18, 2.5), (0.18, 2.62)], foil),
        ([(0.175, 2.62), (0.175, 3.66), (0.14, 3.76), (0.06, 3.8)], lacquer),
        ([(0.065, 3.8), (0.05, 3.88), (0.015, 3.91)], foil),
    )
    for profile, mat in pieces:
        turned(profile, (0, 0, -1.95), mat).rotation_euler.x = math.radians(-90)
    slab([(px, py + 0.95) for px, py in rounded(0.075, 1.0, 0.035)], 0.175, 0.035, foil, 0.012)
    slit = material('slit', '2a1c08', 0.4)
    wire([(0, -1.86), (0, -1.58)], 0.006, slit, 0.075)
    disc(0.018, 0.07, 0.02, slit, (0, -1.56))
    render('pen')


# ---- App icon ----------------------------------------------------------------

def icon_card(parts, x, y, turn, z):
    """Hangs finished parts of a card on one holder, so that it can be fanned."""
    holder = bpy.data.objects.new('card', None)
    bpy.context.scene.collection.objects.link(holder)
    for part in parts:
        part.parent = holder
    holder.location = (x, y, z)
    holder.rotation_euler.z = math.radians(turn)


def icon_art(name, small):
    """Two fanned cards, a red back and an ivory face with a V. The small one drops what 16 pixels cannot hold."""
    reset()
    camera(512, 512)
    world(0.85)
    sun(1.8, 34, 40, 25)
    wide, high = (3.0, 4.1) if small else (2.8, 3.9)
    radius, thick = 0.3, 0.09
    red = material('red', '8d1426', 0.32, coat=0.5)
    ivory = material('ivory', 'f8efd8', 0.55)
    foil = gold(0.24)
    rule = 0.075 if small else 0.038

    behind = [slab(rounded(wide, high, radius), 0, thick, ivory, 0.02),
              slab(rounded(wide - 0.3, high - 0.3, radius - 0.1), thick, 0.012, red, 0.004),
              wire(rounded(wide - 0.56, high - 0.56, 0.14), rule * 0.8, foil, thick + 0.02, True)]
    icon_card(behind, -0.6, 0.12, 15, 0)

    front = [slab(rounded(wide, high, radius), 0, thick, ivory, 0.025),
             wire(rounded(wide - 0.32, high - 0.32, radius - 0.12), rule, foil, thick + 0.01, True),
             glyph('V', 3.0 if small else 2.6, material('ink', '7c1022', 0.3, coat=0.4),
                   (0, 0, thick + 0.012), extrude=0.03, font='georgiab.ttf')]
    if not small:
        for x, y in ((-0.9, 1.46), (0.9, -1.46)):
            front.append(glyph('\u2660', 0.6, foil, (x, y, thick + 0.012), extrude=0.02))
    icon_card(front, 0.45, -0.16, -7, 0.35)
    render(name)


def shrunk(pixels, size):
    """Averages the picture down to size x size; colours are weighed by their opacity."""
    edges = np.linspace(0, pixels.shape[0], size + 1)
    start = np.arange(pixels.shape[0])
    weight = np.clip(np.minimum(edges[1:, None], start + 1) - np.maximum(edges[:-1, None], start), 0, None)
    weight /= weight.sum(1, keepdims=True)
    solid = np.dstack((pixels[..., :3] * pixels[..., 3:], pixels[..., 3]))
    out = np.einsum('ik,jl,klc->ijc', weight, weight, solid, optimize=True)
    out[..., :3] /= np.maximum(out[..., 3:], 1e-6)
    return out.astype(np.float32)


def png_of(pixels, path):
    size = pixels.shape[0]
    image = bpy.data.images.new('size', size, size, alpha=True)
    image.pixels.foreach_set(np.ascontiguousarray(pixels).ravel())
    image.filepath_raw = path
    image.file_format = 'PNG'
    image.save()
    bpy.data.images.remove(image)
    with open(path, 'rb') as file:
        data = file.read()
    os.remove(path)
    return data


def app_icon():
    """Assets/icon.ico: up to 32 pixels from the plain drawing, above that from the detailed one."""
    pictures = []
    for name, small, sizes in (('icon-small', True, (16, 20, 24, 32)), ('icon-large', False, (40, 48, 64, 128, 256))):
        icon_art(name, small)
        path = os.path.join(OUT, name + '.png')
        image = bpy.data.images.load(path)
        pixels = np.empty(len(image.pixels), np.float32)
        image.pixels.foreach_get(pixels)
        pixels = pixels.reshape(image.size[1], image.size[0], 4)
        pictures += [(size, png_of(shrunk(pixels, size), path + '.tmp.png')) for size in sizes]
        os.remove(path)

    # An ICO file: a header, one entry for each size, then the PNG pictures themselves.
    head = struct.pack('<HHH', 0, 1, len(pictures))
    offset = len(head) + 16 * len(pictures)
    for size, data in pictures:
        head += struct.pack('<BBBBHHII', size % 256, size % 256, 0, 0, 1, 32, len(data), offset)
        offset += len(data)
    with open(os.path.join(OUT, 'icon.ico'), 'wb') as file:
        file.write(head + b''.join(data for _, data in pictures))


def new_buttons():
    global KINDS
    KINDS = {'new': KINDS['new']}
    chips()
    keys()
    tags()
    boards()
    typekeys()


def onyx_assets():
    for side, translation in (('', False), ('-reverse', True)):
        reset()
        camera(520, 350)
        world(1.05)
        sun(2.1, 34, 40, 30)
        face_onyx(translation)
        render('card-face-onyx' + side)
        dimmed('card-face-onyx%s.png' % side, 'card-face-onyx-evening%s.png' % side, 0.74)

ASSETS = {
    'new-buttons': new_buttons,
    'table': table,
    'table-evening': table_evening,
    'table-night': table_night,
    'table-typewriter': table_typewriter,
    'typekeys': typekeys,
    'wastebasket': wastebasket,
    'typed-sheet': typed_sheet,
    'index-cards': index_cards,
    'paper-ball': paper_ball,
    'sheets-toned': sheets_toned,
    'table-day': table_day,
    'table-chess': table_chess,
    'card-face': card_face,
    'face-onyx': lambda: onyx_assets(),
    'card-back': card_back,
    'paper-sheet': paper_sheet,
    'deck': decks,
    'band': bands,
    'pen': pen,
    'chips': chips,
    'keys': keys,
    'tags': tags,
    'boards': boards,
    'face-night': face_night,
    'night': night,
    'evening': evening,
    'scissors': scissors,
    'shadow': soft_shadow,
    'icon': app_icon,
}

wanted = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
os.makedirs(OUT, exist_ok=True)
for key in wanted or ASSETS:
    print('ASSET', key, flush=True)
    ASSETS[key]()
