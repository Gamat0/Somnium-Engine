# SPDX-License-Identifier: MIT
"""Somnium | Guia, an original hand-authored flying companion and FBX fixtures.

blender --background --factory-startup --threads 2 --python-exit-code 1 \
    --python art/guide/Guia.py -- build/fbx-fixture

Add --no-render to skip the Cycles reference, or --quick for a small preview.
Source coordinates are metres, +Z up, front -Y. FBX uses metres, +Y up, front +Z.
No external assets, Blender UI or .blend file are needed.
"""
import argparse
import math
import sys
from math import cos, sin, radians, pi, tau
from pathlib import Path

import bpy
from mathutils import Vector


def rgb(code):
    values = bytes.fromhex(code)
    return tuple(c / 3294.6 if c <= 10 else ((c + 14.025) / 269.025) ** 2.4 for c in values) + (1.,)


def material(name, code, roughness, metal=0., glow=0.):
    m = bpy.data.materials.new(name)
    if bpy.app.version < (5, 0, 0):
        m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    m.diffuse_color = bsdf.inputs['Base Color'].default_value = rgb(code)
    m.roughness = bsdf.inputs['Roughness'].default_value = roughness
    m.metallic = bsdf.inputs['Metallic'].default_value = metal
    if glow:
        bsdf.inputs['Emission Color'].default_value = rgb(code)
        bsdf.inputs['Emission Strength'].default_value = glow
    return m


def palette():
    global WHITE, TEAL, INK, RUBBER, METAL, GOLD, AQUA, EYES, LAMP
    WHITE = material('Porcelana', 'f4f6ef', .28, .045)
    TEAL = material('Esmalte marinho', '009e9c', .26, .32)
    INK = material('Vidro polarizado', '071525', .24, .22)
    RUBBER = material('Grafite', '152535', .47, .1)
    METAL = material('Titanio', '577084', .3, .73)
    GOLD = material('Acafrao', 'ff9017', .28, .27)
    AQUA = material('Plasma', '21f6df', .28, .1, .68)
    EYES = material('Farol', '9ffff4', .24, .03, 1.45)
    LAMP = material('Sinal', 'ffad28', .26, .12, .8)


def obj(name, parent=None, xyz=(0., 0., 0.), data=None):
    o = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(o)
    o.parent = parent
    o.location = xyz
    o.rotation_mode = 'XYZ'
    return o


def power(x, exponent):
    return math.copysign(abs(x) ** exponent, x)


class Shell:
    """One object per articulated part. Profiles run in positive axial order.

    Each ring is (depth, radius U, radius V [, offset U, offset V]). The
    material of each interval follows the matching pair of profile rows.
    Closed profiles form hollow parts, e.g. fan ducts, without booleans.
    """
    def __init__(self):
        self.vertices = []
        self.faces = []
        self.slots = []
        self.shading = []

    def face(self, indices, mat, smooth=True):
        self.faces.append(indices)
        if mat not in self.slots:
            self.slots.append(mat)
        self.shading.append((self.slots.index(mat), smooth))

    def loft(self, center, axis, profile, colors, n=16, exponent=1., closed=False, roll=0.):
        start = len(self.vertices)
        if not isinstance(colors, (list, tuple)):
            colors = [colors] * (len(profile) if closed else len(profile) - 1)
        assert len(colors) == len(profile) - (0 if closed else 1)
        cx, cy, cz = center
        for h, ru, rv, *offset in profile:
            du, dv = offset or (0., 0.)
            for j in range(n):
                a = tau * j / n
                u = ru * power(cos(a), exponent)
                v = rv * power(sin(a), exponent)
                u, v = u*cos(roll) - v*sin(roll) + du, u*sin(roll) + v*cos(roll) + dv
                # These are right-handed frames, including on the face of the visor.
                x, y, z = (h, u, v) if axis == 'X' else (u, h, -v) if axis == 'Y' else (u, v, h)
                self.vertices.append((x + cx, y + cy, z + cz))
        for k, color in enumerate(colors):
            a = start + k*n
            b = start + ((k+1) % len(profile))*n
            for i in range(n):
                j = (i+1) % n
                self.face((a+i, a+j, b+j, b+i), color)
        if not closed:
            self.face(tuple(reversed(range(start, start+n))), colors[0], False)
            end = len(self.vertices)
            self.face(tuple(range(end-n, end)), colors[-1], False)

    def rounded(self, pos, axis, width, height, depth, color, n=16, shape=.65, bevel=.2, roll=0.):
        x, y, h = width/2, height/2, depth/2
        b = min(x, y, h) * bevel
        self.loft(pos, axis, [(-h, x-b, y-b), (b-h, x, y), (h-b, x, y), (h, x-b, y-b)],
                  color, n=n, exponent=shape, roll=roll)

    def disc(self, pos, axis, profile, colors, n=16):
        self.loft(pos, axis, [(z, r, r) for z, r in profile], colors, n)

    def ball(self, pos, radius, mat, n=12):
        self.disc(pos, 'Z', [(radius*sin(a*pi/180), radius*cos(a*pi/180))
                             for a in (-84, -55, -28, 0, 28, 55, 84)], mat, n)

    def finish(self, name, parent=None, xyz=(0., 0., 0.)):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.vertices, [], self.faces)
        for m in self.slots:
            mesh.materials.append(m)
        for p, (slot, smooth) in zip(mesh.polygons, self.shading):
            p.material_index, p.use_smooth = slot, smooth
        if mesh.validate():
            raise ValueError(f"Invalid mesh in {name}")
        mesh.update()
        return obj(name, parent, xyz, mesh)


def head(root):
    m = Shell()
    # The gasket, porcelain cowl and navy glass have independent silhouettes.
    m.loft((0, 0, 0), 'Y', [
        (-.454, .543, .302), (-.44, .59, .342), (-.404, .628, .376),
        (-.327, .666, .402), (-.15, .687, .42), (.054, .684, .417),
        (.062, .674, .407), (.084, .674, .407), (.092, .684, .417),
        (.258, .667, .407), (.379, .612, .376), (.45, .516, .32), (.477, .34, .205)
    ], [TEAL, WHITE, WHITE, WHITE, WHITE, METAL, RUBBER, METAL, WHITE, WHITE, WHITE, WHITE], 32, .65)
    m.loft((0, 0, .014), 'Y', [
        (-.548, .27, .16), (-.54, .436, .246), (-.522, .536, .282),
        (-.496, .575, .302), (-.483, .58, .304), (-.469, .591, .314),
        (-.451, .598, .318), (-.426, .59, .31)
    ], [INK, INK, INK, INK, METAL, RUBBER, RUBBER], 32, .61)
    # Inset cheek indicators and a curved smile float just over the glass.
    for s in (-1, 1):
        for i in range(2):
            m.rounded((s*(.357 + .043*i), -.541, -.082), 'Y', .022, .066, .02,
                      LAMP, 8, .77, .48, s*.41)
        ear = [(d*s, r) for d, r in [(.647, .173), (.687, .19), (.705, .19),
                                    (.719, .164), (.743, .16), (.759, .143),
                                    (.759, .115), (.77, .108), (.775, .077), (.785, .067)]]
        slots = [RUBBER, RUBBER, METAL, TEAL, TEAL, TEAL, RUBBER, METAL, LAMP]
        m.disc((0, -.01, .033), 'X', ear[::s], slots[::s], 20)
        # Two back intake slots per side.
        for dz in (0, -.063):
            m.rounded((s*.26, .471, .015+dz), 'Y', .19, .031, .019, RUBBER, 10, .62)
    m.loft((0, -.552, -.113), 'X', [
        (j*.018, .009, .013 if abs(j) < 5 else .006, 0, .034*(j/5)**2)
        for j in range(-5, 6)], AQUA, 8)
    m.disc((0, .458, .006), 'Y', [(-.035, .136), (.017, .136), (.03, .122),
                                  (.032, .08), (.043, .072)], [RUBBER, TEAL, TEAL, LAMP])
    skull = m.finish('Cabeca', root, (0, 0, .266))
    eyes = []
    for side, x in [('E', -.218), ('D', .218)]:
        m = Shell()
        m.loft((0, 0, 0), 'Y', [(-.021, .032, .083), (-.015, .043, .096),
                                 (-.009, .05, .106), (.009, .05, .106), (.015, .047, .102)],
               [EYES, EYES, AQUA, TEAL], 20, .71)
        eyes.append(m.finish('Olho.' + side, skull, (x, -.555, .066)))
    m = Shell()
    m.disc((0, 0, 0), 'Z', [(-.039, .086), (.026, .086), (.045, .069), (.045, .023),
                             (.153, .021), (.163, .045), (.176, .048)],
           [RUBBER, TEAL, METAL, METAL, RUBBER, GOLD])
    m.ball((0, 0, .195), .071, LAMP, 16)
    antenna = m.finish('Antena', skull, (0., .035, .392))
    return skull, eyes, antenna


def body(root):
    m = Shell()
    m.disc((0, 0, 0), 'Z', [(-.23, .24), (-.188, .236), (-.17, .224), (-.137, .224),
                              (-.106, .251), (-.067, .25)], [RUBBER, METAL, AQUA, RUBBER, RUBBER], 24)
    m.loft((0, 0, 0), 'Z', [
        (-.672, .227, .213), (-.66, .277, .25), (-.63, .314, .271),
        (-.579, .35, .293), (-.558, .357, .304), (-.54, .365, .311),
        (-.43, .415, .352), (-.306, .433, .362), (-.238, .395, .33),
        (-.207, .331, .289), (-.199, .267, .253)
    ], [RUBBER, TEAL, TEAL, METAL, WHITE, WHITE, WHITE, WHITE, WHITE, RUBBER], 24, .8)
    # Front aperture with stepped metal housing and amber pilot light.
    m.disc((0, 0, -.393), 'Y', [(-.406, .06), (-.399, .079), (-.393, .08), (-.392, .106),
                                 (-.397, .111), (-.397, .127), (-.39, .139), (-.38, .152),
                                 (-.354, .16), (-.303, .169)],
           [LAMP, GOLD, RUBBER, METAL, AQUA, TEAL, TEAL, RUBBER, RUBBER], 24)
    for s in (-1, 1):
        m.rounded((s*.226, -.305, -.39), 'Y', .042, .093, .045, METAL, 10, .7, .28, s*.24)
    m.rounded((0, .313, -.382), 'Y', .46, .339, .208, TEAL, 20, .55, .46)
    for i in range(4):
        m.rounded((0, .414, -.292-.057*i), 'Y', .326, .03, .023, RUBBER, 10, .67)
    # Recessed ceramic exhaust shroud with a turquoise ion core.
    m.disc((0, 0, 0), 'Z', [(-.894, .065), (-.874, .115), (-.823, .154), (-.81, .16),
                             (-.819, .18), (-.819, .208), (-.811, .226), (-.783, .233),
                             (-.773, .224), (-.755, .215), (-.74, .213), (-.717, .23),
                             (-.707, .242), (-.68, .24), (-.652, .23)],
           [AQUA, AQUA, AQUA, RUBBER, METAL, METAL, RUBBER, RUBBER, TEAL, AQUA, METAL, METAL, RUBBER, RUBBER], 24)
    return m.finish('Nucleo', root)


def fan(root, s, side):
    # The bent spars attach to the backpack and to the gimbal behind each arm.
    m = Shell()
    spar = [(s*x, w, h, .212, z) for x, w, h, z in [
        (.238, .1, .08, -.325), (.393, .09, .08, -.313), (.47, .087, .079, -.266),
        (.64, .079, .068, -.205), (.815, .067, .061, -.154), (.88, .05, .045, -.123)]]
    m.loft((0, 0, 0), 'X', spar[::s], [RUBBER, METAL, TEAL, TEAL, METAL][::s], 10, .65)
    m.finish('Suporte.' + side, root)
    m = Shell()
    rings = [(-.092, .271), (-.079, .292), (-.041, .298), (-.033, .304),
             (.024, .304), (.033, .304), (.057, .301), (.084, .285),
             (.088, .247), (.084, .231), (.069, .216), (.047, .212),
             (-.041, .211), (-.062, .218), (-.083, .23), (-.092, .244)]
    m.loft((0, 0, 0), 'Z', [(z, r, r) for z, r in rings],
           [METAL, RUBBER, AQUA, TEAL, TEAL, WHITE, WHITE, WHITE, GOLD, METAL, RUBBER,
            RUBBER, AQUA, METAL, METAL, METAL], 24, closed=True)
    for i in range(3):
        a = i*tau/3 + pi/2
        m.rounded((.124*cos(a), .124*sin(a), -.046), 'Z', .229, .026, .03, METAL,
                  8, .67, .32, a)
    m.disc((0, 0, 0), 'Z', [(-.117, .04), (-.097, .068), (-.078, .081),
                             (-.03, .082), (0, .068)], [AQUA, TEAL, RUBBER, RUBBER], 12)
    duct = m.finish('Turbina.' + side, root, (1.084*s, .212, -.083))
    m = Shell()
    m.disc((0, 0, 0), 'Z', [(-.044, .055), (.033, .072), (.065, .063),
                             (.072, .054), (.087, .041)], [METAL, TEAL, GOLD, LAMP], 16)
    for i in range(4):
        a = i*pi/2 + .17
        # A pitched blade with a sweep and a high-visibility tip.
        blade = Shell()
        blade.loft((0, 0, 0), 'X', [
            (.041, .019, .008, 0., .017), (.1, .036, .011, .011*s, .023),
            (.17, .038, .009, .029*s, .023), (.19, .03, .007, .03*s, .019),
            (.198, .022, .006, .026*s, .018)
        ], [METAL, METAL, GOLD, GOLD], 8, .68, roll=s*.22)
        offset = len(m.vertices)
        m.vertices.extend((x*cos(a)-y*sin(a), y*cos(a)+x*sin(a), z) for x, y, z in blade.vertices)
        for face, (slot, smooth) in zip(blade.faces, blade.shading):
            m.face(tuple(offset+j for j in face), blade.slots[slot], smooth)
    rotor = m.finish('Helice.' + side, duct)
    return duct, rotor


def arm(root, s, side):
    m = Shell()
    m.ball((0, 0, 0), .118, RUBBER, 14)
    m.disc((0, 0, 0), 'Y', [(-.133, .047), (-.126, .065), (-.119, .081), (-.074, .094)],
           [LAMP, TEAL, METAL], 12)
    m.disc((0, 0, 0), 'Z', [(-.316, .055), (-.269, .072), (-.25, .08), (-.227, .08),
                             (-.141, .092), (-.117, .083), (-.095, .064), (-.075, .063)],
           [METAL, TEAL, TEAL, WHITE, WHITE, METAL, METAL], 14)
    shoulder = m.finish('Braco.' + side, root, (s*.412, -.248, -.292))
    m = Shell()
    m.ball((0, 0, 0), .087, RUBBER)
    m.disc((0, 0, 0), 'Y', [(-.098, .038), (-.088, .046), (-.074, .06), (-.046, .064)],
           [GOLD, METAL, TEAL], 12)
    m.loft((0, 0, 0), 'Z', [(-.275, .054, .047), (-.254, .066, .054), (-.247, .091, .071),
                             (-.224, .102, .085), (-.194, .106, .092), (-.18, .105, .093),
                             (-.115, .099, .087), (-.098, .088, .08), (-.084, .062, .058),
                             (-.046, .05, .048)],
           [RUBBER, METAL, TEAL, TEAL, WHITE, WHITE, WHITE, METAL, METAL], 14, .76)
    elbow = m.finish('Antebraco.' + side, shoulder, (0, 0, -.335))
    m = Shell()
    m.rounded((0, 0, -.046), 'Y', .159, .126, .095, RUBBER, 12, .66, .51)
    m.rounded((0, -.044, -.04), 'Y', .126, .084, .043, TEAL, 12, .68, .49)
    m.rounded((0, -.065, -.041), 'Y', .057, .026, .014, AQUA, 8, .74)
    for sign in (-1, 1):
        m.loft((0, 0, 0), 'Z', [
            (-.205, .018, .017, sign*.062, -.017), (-.198, .029, .028, sign*.061, -.014),
            (-.145, .031, .028, sign*.052, .001), (-.132, .029, .026, sign*.049, .002),
            (-.093, .033, .03, sign*.042, .002), (-.074, .028, .024, sign*.04, .002)
        ], [WHITE, WHITE, RUBBER, WHITE, WHITE], 10, .7)
    m.loft((0, 0, 0), 'Z', [
        (-.124, .017, .016, s*.135, -.025), (-.109, .032, .026, s*.13, -.017),
        (-.067, .037, .03, s*.102, -.008), (-.055, .033, .027, s*.092, -.008),
        (-.021, .021, .022, s*.069, 0.)
    ], [WHITE, WHITE, RUBBER, WHITE], 10, .7)
    hand = m.finish('Mao.' + side, elbow, (0, 0, -.275))
    return shoulder, elbow, hand


def driver(root, o, path, axis):
    # Only the root owns actions. This produces one FBX animation stack per
    # performance, with all child curves baked to plain node transforms.
    key = f'{o.name}_{path}_{axis}'
    data_path = '["' + key + '"]'
    root[key] = 0.
    d = o.driver_add(path, axis).driver
    d.type = 'SUM'
    v = d.variables.new()
    v.type = 'SINGLE_PROP'
    v.targets[0].id = root
    v.targets[0].data_path = data_path

    def pose(frame, value):
        root[key] = value
        root.keyframe_insert(data_path=data_path, frame=frame)

    return pose


def nla(o, track, name, start):
    anim = o.animation_data
    action = anim.action
    action.name = name
    anim.action = None
    strip = track.strips.new(name, start, action)
    strip.name = name
    strip.extrapolation = 'NOTHING'


def build_guide(scene):
    root = obj('Guia')
    body(root)
    skull, eyes, antenna = head(root)
    rot = lambda o, axis: driver(root, o, 'rotation_euler', axis)
    nod, tilt, look = [rot(skull, axis) for axis in range(3)]
    bounce = rot(antenna, 1)
    blink = [driver(root, eye, 'scale', 2) for eye in eyes]
    channels = {}
    for s, side in [(-1, 'E'), (1, 'D')]:
        duct, rotor = fan(root, s, side)
        upper, lower, hand = arm(root, s, side)
        channels[s] = rot(duct, 0), rot(rotor, 2), rot(upper, 1), rot(lower, 1), rot(hand, 1), rot(upper, 0)
    scene.frame_end = 153
    track = root.animation_data_create().nla_tracks.new()
    for greeting, name, start in [(False, 'VOAR', 1), (True, 'ACENAR', 81)]:
        for f in range(1, 74):
            t = (f-1)/72
            a = t*tau
            blend = min(1., t*4., (1-t)*4.) if greeting else 0.
            wave = .5-.5*cos(pi*blend)
            root.location = (.029*sin(a), .018*sin(2*a), .051*sin(2*a))
            root.rotation_euler = (.019*sin(2*a), .035*sin(a), .069*sin(a))
            root.keyframe_insert(data_path='location', frame=f)
            root.keyframe_insert(data_path='rotation_euler', frame=f)
            nod(f, .04*sin(2*a) - .064*wave)
            tilt(f, -.055*sin(a) - .078*wave)
            look(f, -.112*sin(a) + .074*wave)
            bounce(f, .10*sin(2*a) + .13*sin(4*a)*wave)
            for eye in blink:
                b = min(1., abs(t-.18)*24., abs(t-.755)*24.)
                eye(f, .1 + .9*(.5 - .5*cos(b*pi)))
            for s, (pitch, spin, shoulder, elbow, wrist, lean) in channels.items():
                salute = wave if s > 0 else 0.
                pitch(f, radians(21 + 4*sin(a*2 + s*.3)))
                spin(f, s*5*a)
                shoulder(f, -s*radians(62 + 4*sin(2*a) + 51*salute))
                elbow(f, -s*radians(-29 + 5*sin(a) + (59 + 10*sin(4*a))*salute))
                wrist(f, -s*radians(4*sin(2*a) + (9 + 11*sin(4*a+.32))*salute))
                lean(f, radians(-7 - 4*sin(a) - 19*salute))
        nla(root, track, name, start)
    scene.frame_set(1)
    return root


def build_arm(scene):
    # A separate two-bone deformation fixture. Quads straddle the joint, so
    # incorrect weights or missing inverse bind matrices are visible at once.
    rig = obj('Braco', data=bpy.data.armatures.new('Braco'))
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    base = rig.data.edit_bones.new('Base')
    base.head, base.tail = (0, 0, -.76), (0, 0, 0)
    tip = rig.data.edit_bones.new('Ponta')
    tip.head, tip.tail = base.tail, (0, 0, .76)
    tip.parent = base
    tip.use_connect = True
    bpy.ops.object.mode_set(mode='OBJECT')
    m = Shell()
    radii = [(-.76, .1), (-.745, .125), (-.7, .125), (-.68, .102), (-.25, .102),
             (-.19, .1), (-.135, .09), (-.09, .085), (-.045, .085), (0., .085),
             (.045, .085), (.09, .085), (.135, .09), (.19, .1), (.25, .102),
             (.58, .102), (.63, .125), (.71, .125), (.76, .08)]
    m.disc((0, 0, 0), 'Z', radii,
           [TEAL]*3+[WHITE, TEAL]+[RUBBER]*8+[TEAL, WHITE, GOLD, GOLD, LAMP], 12)
    bar = m.finish('Manga', rig)
    groups = [bar.vertex_groups.new(name=name) for name in ('Base', 'Ponta')]
    for v in bar.data.vertices:
        w = min(1., max(0., (v.co.z + .19)/.38))
        for g, weight in zip(groups, (1.-w, w)):
            if weight > 0:
                g.add([v.index], weight, 'REPLACE')
    bar.modifiers.new('Dobra', type='ARMATURE').object = rig
    track = rig.animation_data_create().nla_tracks.new()
    for frame in range(1, 50):
        a = tau * (frame-1)/48
        for bone, value in [('Base', -.15*sin(a)), ('Ponta', 1.13*sin(a))]:
            p = rig.pose.bones[bone]
            p.rotation_mode = 'XYZ'
            p.rotation_euler = (0., 0., value)
            p.keyframe_insert(data_path='rotation_euler', frame=frame)
    nla(rig, track, 'DOBRAR', 1)
    scene.frame_set(1)
    return rig


def export(root, output):
    group = [root, *root.children_recursive]
    bpy.ops.object.select_all(action='DESELECT')
    for o in group:
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.context.view_layer.update()
    tris = sum(len(p.vertices)-2 for o in group if o.type == 'MESH' for p in o.data.polygons)
    coords = [o.matrix_world @ v.co for o in group if o.type == 'MESH' for v in o.data.vertices]
    extent = [(round(min(x), 4), round(max(x), 4)) for x in zip(*coords)]
    print(f"{root.name}: objects={len(group)}, triangles={tris}, XYZ metres={extent}", flush=True)
    if tris > 18000 or len(group) > 70:
        raise ValueError('Geometry budget exceeded')
    result = bpy.ops.export_scene.fbx(
        filepath=str(output), check_existing=False, use_selection=True,
        object_types={'EMPTY', 'MESH', 'ARMATURE'}, axis_forward='-Z', axis_up='Y',
        global_scale=1., apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=False, use_mesh_modifiers=False, mesh_smooth_type='OFF',
        use_triangles=True, add_leaf_bones=False, use_armature_deform_only=True,
        bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=True,
        bake_anim_step=1., bake_anim_simplify_factor=.1, bake_anim_force_startend_keying=True,
        use_custom_props=False, path_mode='STRIP', embed_textures=False, use_metadata=False)
    if result != {'FINISHED'} or not output.read_bytes().startswith(b'Kaydara FBX Binary'):
        raise RuntimeError(f"Failed to write binary FBX: {output}")
    print(f'Wrote {output} ({output.stat().st_size} bytes)', flush=True)


def point_at(o, target):
    o.rotation_euler = (Vector(target)-o.location).to_track_quat('-Z', 'Y').to_euler()


def studio(scene, output, quick):
    scene.render.engine = 'CYCLES'
    scene.render.threads_mode = 'FIXED'
    scene.render.threads = 2
    scene.cycles.device = 'CPU'
    scene.cycles.max_bounces = 4
    scene.cycles.samples = 6 if quick else 24
    scene.cycles.use_denoising = True
    scene.render.resolution_x = 540 if quick else 920
    scene.render.resolution_y = 458 if quick else 780
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGB'
    scene.render.film_transparent = False
    scene.render.filepath = str(output)
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.world = bpy.data.worlds.new('Luz ambiente')
    scene.world.color = (.27, .33, .42)
    c = obj('Camera', xyz=(-1.17, -8.7, 1.48), data=bpy.data.cameras.new('Camera'))
    c.data.type = 'ORTHO'
    c.data.ortho_scale = 3.29
    point_at(c, (0, 0, -.045))
    scene.camera = c
    floor = Shell()
    floor.vertices = [(-40., -40., -1.15), (40., -40., -1.15), (40., 40., -1.15), (-40., 40., -1.15)]
    floor.face((0, 1, 2, 3), material('Estudio', '35485c', .79), False)
    floor.finish('Estudio')
    for name, xyz, col, power, size in [
        ('Principal', (-3.3, -3.5, 5.), (1., .92, .8), 540., 3.2),
        ('Suave', (3., -4., .6), (.65, .85, 1.), 194., 3.),
        ('Contorno', (2., 2., 3.5), (.56, .91, 1.), 500., 2.3),
        ('Recorte', (-2., 1., 1.), (1., .68, .33), 80., 1.7)]:
        light = obj(name, xyz=xyz, data=bpy.data.lights.new(name, 'AREA'))
        light.data.color = col
        light.data.energy = power
        light.data.shape = 'DISK'
        light.data.size = size
        point_at(light, (0, 0, 0))
    scene.frame_set(123)
    bpy.ops.render.render(write_still=True)


def main():
    if not bpy.app.background or bpy.data.filepath:
        raise RuntimeError('Run only with --background --factory-startup and no source file')
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('directory', type=Path)
    parser.add_argument('--no-render', action='store_true')
    parser.add_argument('--quick', action='store_true')
    options = parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    path = options.directory.resolve()
    path.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.
    scene.render.fps = 24
    scene.frame_start = 1
    palette()
    guia = build_guide(scene)
    export(guia, path / 'Guia.fbx')
    rig = build_arm(scene)
    export(rig, path / 'Braco.fbx')
    if not options.no_render:
        for o in [rig, *rig.children_recursive]:
            o.hide_render = True
        studio(scene, path / 'Guia.png', options.quick)


if __name__ == '__main__':
    main()
