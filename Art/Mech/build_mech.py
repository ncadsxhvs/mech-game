"""Builds the SD mech model: armour parts, skeleton and skinning, then saves it and exports it for Unity.

Run it with Blender, from the project folder:

    /Applications/Blender.app/Contents/MacOS/Blender -b --python Art/Mech/build_mech.py -- [--preview DIR]

It writes Art/Mech/SdMech.blend and Assets/Mech/Models/SdMech.fbx. With --preview it also renders a few
pictures of each body into DIR.

Besides the bodies the file holds the gear every body shares: the eight guns and the two mages' staffs,
which ride on the right forearm, the three sword hilts, Reaper's scythe, Ironclad's hammer and Dirge's knell hammer, which
are held in the right fist, and the three sets of type gear, which ride on the chest. The game shows the ones in use.
Four of the guns, the two staffs, the scythe and the two hammers are the characters' own weapons.

The file holds every body a mech can wear, all on the one skeleton: the standard Vanguard and the themed
Nocturne, Seraph, Reaper, Ironclad, Oracle, Magus, Warlock and Dirge. Each body comes out as one mesh per paint colour, named Part_Colour
("Body_Armor", "Shield_Trim"), because the game repaints a mech by swapping the one material of each mesh.
The meshes of a themed body carry its name in front ("Reaper_Body_Armor"), which is how the game tells the
bodies apart.

Everything below is written in the game's own space: metres, Y up, Z forward, +X the mech's right, feet on
the ground at Y 0. The joints sit exactly where the block-built mech had them, so the game's procedural
animation drives this model unchanged. The conversion to Blender's space happens in one place, to_blender().
"""

import math
import os
import sys

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(HERE))
BLEND_PATH = os.path.join(HERE, "SdMech.blend")
FBX_PATH = os.path.join(PROJECT, "Assets", "Mech", "Models", "SdMech.fbx")

# ---- Materials: one slot per paintable kind of surface. The game repaints these per skin. ----

MATERIALS = {
    # name: (base colour, metallic, roughness, emission strength)
    "Armor": ((0.86, 0.88, 0.91), 0.15, 0.42, 0.0),
    "Trim": ((0.07, 0.33, 0.42), 0.2, 0.45, 0.0),
    "Accent": ((1.0, 0.42, 0.06), 0.1, 0.45, 0.0),
    "Frame": ((0.11, 0.12, 0.15), 0.6, 0.5, 0.0),
    "Visor": ((0.15, 0.95, 0.85), 0.0, 0.3, 2.0),
    # The glowing colour of each mech type, on its chest gem and its gear.
    "MarkMelee": ((1.0, 0.3, 0.2), 0.0, 0.3, 2.0),
    "MarkShooter": ((0.3, 0.65, 1.0), 0.0, 0.3, 2.0),
    "MarkSupport": ((0.35, 1.0, 0.45), 0.0, 0.3, 2.0),
}

# ---- Skeleton: name -> (parent, joint position). The names are the ones the game looks for. ----

BONES = {
    "Rig": (None, (0.0, 0.0, 0.0)),
    "Hips": ("Rig", (0.0, 0.66, 0.0)),
    "Chest": ("Hips", (0.0, 0.76, 0.0)),
    "Head": ("Chest", (0.0, 1.26, 0.0)),
    "Arm_L": ("Chest", (-0.36, 1.12, 0.0)),
    "Elbow_L": ("Arm_L", (-0.42, 0.82, 0.0)),
    "Hand_L": ("Elbow_L", (-0.42, 0.56, 0.0)),
    "Arm_R": ("Chest", (0.36, 1.12, 0.0)),
    "Elbow_R": ("Arm_R", (0.42, 0.82, 0.0)),
    "Hand_R": ("Elbow_R", (0.42, 0.56, 0.0)),
    "Leg_L": ("Hips", (-0.15, 0.58, 0.0)),
    "Knee_L": ("Leg_L", (-0.15, 0.32, 0.0)),
    "Foot_L": ("Knee_L", (-0.15, 0.09, 0.0)),
    "Leg_R": ("Hips", (0.15, 0.58, 0.0)),
    "Knee_R": ("Leg_R", (0.15, 0.32, 0.0)),
    "Foot_R": ("Knee_R", (0.15, 0.09, 0.0)),
}

# ---- Reaper's cape hangs from a grid of joints the game swings: columns across the back, each a chain from the
# ---- shoulders down. The top joint of each column hangs from the chest. Every body has them; only Reaper's cape
# ---- is skinned to them.

CAPE_COLUMNS = 5
CAPE_ROWS = 4
CAPE_TOP = 1.22
CAPE_STEP = 0.2


def cape_point(u, v):
    """A point of the cape at rest: u runs across it from the mech's left (0) to its right (1), v down it in
    joints, from 0 at the shoulders. It hangs a little behind the back, flares toward the hem and wraps forward
    round the shoulders at the top."""
    side = 2.0 * u - 1.0
    x = side * (0.44 + 0.035 * v)
    y = CAPE_TOP - CAPE_STEP * v
    z = -0.25 - 0.012 * v + 0.1 * side * side * max(0.0, 1.0 - v / 1.4)
    return (x, y, z)


def cape_bone(column, row):
    return f"Cape_{column}_{row}"


for _c in range(CAPE_COLUMNS):
    for _r in range(CAPE_ROWS):
        BONES[cape_bone(_c, _r)] = ("Chest" if _r == 0 else cape_bone(_c, _r - 1),
                                    cape_point(_c / (CAPE_COLUMNS - 1), _r))


def cape_weights(u, v):
    """How a point of the cape follows the joints: across, between the two nearest columns; down, blended
    between the joint whose length it lies on and the next one about the middle of each length. Above the first
    joint it follows the chest. At most four joints, which is what the game skins with."""
    across = min(max(u, 0.0), 1.0) * (CAPE_COLUMNS - 1)
    c0 = min(int(across), CAPE_COLUMNS - 2)
    fc = across - c0
    row = min(int(max(v, 0.0)), CAPE_ROWS - 1)
    f = max(v, 0.0) - row
    rows = []
    if f < 0.5:
        rows.append((row - 1, 0.5 - f))
        rows.append((row, 0.5 + f))
    elif row < CAPE_ROWS - 1:
        rows.append((row, 1.5 - f))
        rows.append((row + 1, f - 0.5))
    else:
        rows.append((row, 1.0))
    weights = {}
    for r, w in rows:
        if w <= 0.0:
            continue
        if r < 0:
            weights["Chest"] = weights.get("Chest", 0.0) + w
            continue
        for c, wc in ((c0, 1.0 - fc), (c0 + 1, fc)):
            if wc > 0.0:
                name = cape_bone(c, r)
                weights[name] = weights.get(name, 0.0) + w * wc
    return weights



def to_blender(v):
    """Game space (Y up, Z forward, left-handed) to Blender space (Z up, right-handed).

    In Blender the mech looks along +Y with its right arm on +X. With the export settings below, that is
    what comes out in the game facing forward, the right way round, with every joint square to the mech.
    """
    return Vector((v[0], v[2], v[1]))


# ---- Part builders. Each makes one closed, bevelled solid and files it under an object, a bone and a
# ---- material. Sizes and positions are in game space.

class Model:
    def __init__(self):
        # object name -> list of (vertices in Blender space, faces, bone name)
        self.parts = {}
        self._grow = None

    def grown(self, pivot, factor):
        """Everything made until shrink() is scaled about a point. Used to give the mech its big head."""
        self._grow = (Vector(pivot), factor)

    def shrink(self):
        self._grow = None

    def _add(self, obj, bone, mat, bm, rot, centre, weights=None):
        """Turns, places and converts the solid in bm, fixes its normals and stores it."""
        turn = Euler([math.radians(a) for a in rot], "ZXY").to_matrix() if rot else Matrix.Identity(3)
        centre = Vector(centre)
        for v in bm.verts:
            at = turn @ v.co + centre
            if self._grow:
                pivot, factor = self._grow
                at = pivot + (at - pivot) * factor
            v.co = to_blender(at)
        # Mirroring and the change of handedness both turn faces inside out. Every part is a closed shell,
        # so its faces are right when the volume they enclose comes out positive.
        bm.normal_update()
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        if bm.calc_volume(signed=True) < 0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
        assert bm.calc_volume(signed=True) > 0, f"A part of {obj} on {bone} is not a closed solid"
        bm.verts.index_update()
        verts = [v.co.copy() for v in bm.verts]
        faces = [[v.index for v in f.verts] for f in bm.faces]
        # A part follows one bone, or, given weights, each of its vertices follows the bones it names.
        self.parts.setdefault(f"{obj}_{mat}", []).append((verts, faces, weights if weights else bone))
        bm.free()

    @staticmethod
    def _bevel(bm, amount, segments, edges=None):
        if amount <= 0:
            return
        bmesh.ops.bevel(bm, geom=edges if edges is not None else bm.edges[:], offset=amount,
                        segments=segments, profile=0.5, affect="EDGES", clamp_overlap=True)

    def box(self, obj, bone, mat, centre, size, bevel=0.012, seg=2, top=(1.0, 1.0), bot=(1.0, 1.0),
            shear=(0.0, 0.0), rot=None):
        """A box. top and bot scale its upper and lower face in X and Z, shear slides the upper face."""
        sx, sy, sz = size[0] / 2, size[1] / 2, size[2] / 2
        bm = bmesh.new()
        ring = lambda y, k, off: [
            bm.verts.new((x * sx * k[0] + off[0], y, z * sz * k[1] + off[1]))
            for x, z in ((-1, -1), (1, -1), (1, 1), (-1, 1))
        ]
        low, high = ring(-sy, bot, (0.0, 0.0)), ring(sy, top, shear)
        bm.faces.new(low)
        bm.faces.new(high)
        for i in range(4):
            j = (i + 1) % 4
            bm.faces.new((low[i], low[j], high[j], high[i]))
        self._bevel(bm, bevel, seg)
        self._add(obj, bone, mat, bm, rot, centre)

    def prism(self, obj, bone, mat, centre, profile, thickness, plane="yz", bevel=0.01, seg=2, rot=None):
        """A convex outline pushed through a thickness. plane names the two axes the outline lies in."""
        bm = bmesh.new()
        place = {
            "yz": lambda a, b, t: (t, a, b),
            "xy": lambda a, b, t: (a, b, t),
            "xz": lambda a, b, t: (a, t, b),
        }[plane]
        near = [bm.verts.new(place(a, b, -thickness / 2)) for a, b in profile]
        far = [bm.verts.new(place(a, b, thickness / 2)) for a, b in profile]
        bm.faces.new(near)
        bm.faces.new(far)
        n = len(profile)
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((near[i], near[j], far[j], far[i]))
        self._bevel(bm, bevel, seg)
        self._add(obj, bone, mat, bm, rot, centre)

    def cyl(self, obj, bone, mat, centre, radius, length, axis="x", radius2=None, segments=20, bevel=0.008,
            seg=2, rot=None):
        """A cylinder, or a cone when radius2 differs, lying along an axis. radius is at the low end."""
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments, radius1=radius,
                              radius2=radius if radius2 is None else radius2, depth=length)
        if bevel > 0:
            rims = [e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-6]
            self._bevel(bm, bevel, seg, rims)
        swap = {"x": lambda c: (c.z, c.x, c.y), "y": lambda c: (c.x, c.z, c.y), "z": lambda c: (c.x, c.y, c.z)}[axis]
        for v in bm.verts:
            v.co = Vector(swap(v.co))
        self._add(obj, bone, mat, bm, rot, centre)

    def ring(self, obj, bone, mat, centre, radius, tube, segments=32, sides=8, rot=None):
        """A ring lying flat, of a round tube."""
        bm = bmesh.new()
        grid = []
        for i in range(segments):
            a = 2 * math.pi * i / segments
            row = []
            for j in range(sides):
                b = 2 * math.pi * j / sides
                r = radius + tube * math.cos(b)
                row.append(bm.verts.new((r * math.cos(a), tube * math.sin(b), r * math.sin(a))))
            grid.append(row)
        for i in range(segments):
            for j in range(sides):
                i2, j2 = (i + 1) % segments, (j + 1) % sides
                bm.faces.new((grid[i][j], grid[i2][j], grid[i2][j2], grid[i][j2]))
        self._add(obj, bone, mat, bm, rot, centre)

    def blade_arc(self, obj, bone, mat, centre, arc_centre, radius, start, end, width, thickness, steps=7,
                  rot=None):
        """A curved blade in the XY plane: it follows an arc from one angle to another and narrows to a point.

        It is made of short straight pieces, each a convex solid, so it survives any importer's triangulation.
        """
        def at(angle, r):
            a = math.radians(angle)
            return (arc_centre[0] + r * math.cos(a), arc_centre[1] + r * math.sin(a))

        for i in range(steps):
            t0, t1 = i / steps, (i + 1) / steps
            a0, a1 = start + (end - start) * t0, start + (end - start) * t1
            w0, w1 = width * (1 - t0), width * (1 - t1)
            outline = [at(a0, radius - w0), at(a0, radius), at(a1, radius)]
            if w1 > 1e-6:
                outline.append(at(a1, radius - w1))
            self.prism(obj, bone, mat, centre, outline, thickness, plane="xy", bevel=0.004, seg=1, rot=rot)

    def cloth(self, obj, bone, mat, outer, inner, weights=None):
        """A sheet of cloth with a thickness: two grids of points, the outer and the inner face, joined round
        their edges into one closed solid. Each grid is a list of rows, each row a list of points. weights, a
        grid of the same shape, says which bones each point follows; without it the sheet is stiff on bone."""
        bm = bmesh.new()
        rows, cols = len(outer), len(outer[0])
        o = [[bm.verts.new(p) for p in row] for row in outer]
        n = [[bm.verts.new(p) for p in row] for row in inner]
        for i in range(rows - 1):
            for j in range(cols - 1):
                bm.faces.new((o[i][j], o[i][j + 1], o[i + 1][j + 1], o[i + 1][j]))
                bm.faces.new((n[i][j], n[i + 1][j], n[i + 1][j + 1], n[i][j + 1]))
        for j in range(cols - 1):
            for i in (0, rows - 1):
                bm.faces.new((o[i][j], n[i][j], n[i][j + 1], o[i][j + 1]))
        for i in range(rows - 1):
            for j in (0, cols - 1):
                bm.faces.new((o[i][j], o[i + 1][j], n[i + 1][j], n[i][j]))
        flat = None
        if weights:
            # The vertices were made row by row, the outer face first, and keep that order.
            flat = [w for row in weights for w in row] * 2
        self._add(obj, bone, mat, bm, None, (0.0, 0.0, 0.0), flat)

    def rod(self, obj, bone, mat, a, b, radius, segments=10):
        """A round rod from one point to another."""
        a, b = Vector(a), Vector(b)
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments, radius1=radius,
                              radius2=radius, depth=(b - a).length)
        turn = Vector((0.0, 0.0, 1.0)).rotation_difference((b - a).normalized()).to_matrix()
        for v in bm.verts:
            v.co = turn @ v.co
        self._add(obj, bone, mat, bm, None, (a + b) / 2)

    def ball(self, obj, bone, mat, centre, radius, squash=(1.0, 1.0, 1.0)):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=18, v_segments=10, radius=radius)
        for v in bm.verts:
            v.co = Vector((v.co.x * squash[0], v.co.z * squash[1], v.co.y * squash[2]))
        self._add(obj, bone, mat, bm, None, centre)


# ---- Shared pieces. Every body is put together from these plus parts of its own. B is the name of the
# ---- object the parts are filed under.

def hips(m, B):
    m.box(B, "Hips", "Frame", (0, 0.655, 0), (0.33, 0.17, 0.23), bevel=0.03)
    m.box(B, "Hips", "Trim", (0, 0.725, 0), (0.41, 0.055, 0.31), bevel=0.014)
    m.box(B, "Hips", "Accent", (0, 0.725, 0.158), (0.1, 0.07, 0.03), bevel=0.01)
    # Crotch block and the two front skirt plates, which flare forward at the hem.
    m.box(B, "Hips", "Accent", (0, 0.6, 0.165), (0.1, 0.25, 0.09), bevel=0.02, bot=(0.7, 0.8))
    m.box(B, "Hips", "Frame", (0, 0.5, 0.0), (0.12, 0.1, 0.2), bevel=0.02)
    for s in (-1, 1):
        m.box(B, "Hips", "Armor", (0.115 * s, 0.6, 0.165), (0.15, 0.2, 0.05), bevel=0.014,
              bot=(1.05, 1.0), rot=(-14, 0, 0))
        m.box(B, "Hips", "Trim", (0.115 * s, 0.515, 0.196), (0.15, 0.035, 0.05), bevel=0.01, rot=(-14, 0, 0))
        # Side skirts hang over the hip joints.
        m.box(B, "Hips", "Trim", (0.25 * s, 0.6, 0.0), (0.06, 0.23, 0.27), bevel=0.016, bot=(1.0, 1.1),
              rot=(0, 0, 9 * s))
        m.box(B, "Hips", "Armor", (0.262 * s, 0.63, 0.0), (0.05, 0.1, 0.16), bevel=0.012, rot=(0, 0, 9 * s))
        m.box(B, "Hips", "Armor", (0.105 * s, 0.6, -0.16), (0.17, 0.2, 0.05), bevel=0.014, rot=(12, 0, 0))
        # Hip joints.
        m.cyl(B, "Hips", "Frame", (0.15 * s, 0.58, 0), 0.07, 0.15)
    m.box(B, "Hips", "Trim", (0, 0.61, -0.175), (0.07, 0.2, 0.06), bevel=0.014)


def torso(m, B):
    """Segmented waist, a chest that is wide at the shoulders, the shoulder mounts and the neck."""
    m.cyl(B, "Chest", "Frame", (0, 0.79, 0), 0.125, 0.07, axis="y")
    m.cyl(B, "Chest", "Frame", (0, 0.86, 0), 0.14, 0.07, axis="y")
    m.box(B, "Chest", "Trim", (0, 1.04, 0), (0.54, 0.3, 0.36), bevel=0.035, seg=3, bot=(0.72, 0.8))
    for s in (-1, 1):
        m.cyl(B, "Chest", "Frame", (0.3 * s, 1.12, 0), 0.085, 0.14)
    m.box(B, "Chest", "Armor", (0, 1.215, 0.0), (0.26, 0.07, 0.28), bevel=0.02, top=(0.8, 0.8))
    m.cyl(B, "Chest", "Frame", (0, 1.255, 0), 0.07, 0.06, axis="y")


def thruster_pods(m, B):
    for s in (-1, 1):
        m.box(B, "Chest", "Trim", (0.115 * s, 0.975, -0.325), (0.15, 0.16, 0.13), bevel=0.02)
        m.cyl(B, "Chest", "Frame", (0.11 * s, 0.96, -0.405), 0.045, 0.07, axis="z", radius2=0.075)
        m.cyl(B, "Chest", "Accent", (0.11 * s, 0.96, -0.385), 0.03, 0.03, axis="z", bevel=0.0)


def helmet_face(m, B):
    """The dark face with two slanted glowing eyes and cheek guards, shared by the helmeted bodies."""
    m.box(B, "Head", "Frame", (0, 1.42, 0.185), (0.31, 0.2, 0.09), bevel=0.02)
    for s in (-1, 1):
        # Eyes: slanted toward the nose, each a wedge that is tall at the outside.
        m.prism(B, "Head", "Visor", (0.08 * s, 1.462, 0.232),
                [(-0.066 * s, -0.012), (0.066 * s, -0.034), (0.066 * s, 0.04), (-0.066 * s, 0.014)], 0.02,
                plane="xy", bevel=0.005)
        # Cheek guards frame the face.
        m.box(B, "Head", "Armor", (0.165 * s, 1.385, 0.185), (0.1, 0.16, 0.1), bevel=0.022, bot=(0.7, 0.9),
              rot=(0, 0, -6 * s))
    m.box(B, "Head", "Frame", (0, 1.455, 0.236), (0.022, 0.07, 0.02), bevel=0.005)


def upper_arm(m, B, s, arm):
    m.box(B, arm, "Frame", (0.42 * s, 0.94, 0), (0.12, 0.2, 0.14), bevel=0.025)
    m.cyl(B, arm, "Frame", (0.42 * s, 0.82, 0), 0.07, 0.17)


def gauntlet(m, B, s, elbow):
    """Wider at the wrist, with a guard plate on the front."""
    m.box(B, elbow, "Armor", (0.42 * s, 0.7, 0), (0.17, 0.24, 0.19), bevel=0.03, seg=3, bot=(1.14, 1.14))
    m.box(B, elbow, "Trim", (0.42 * s, 0.705, 0.108), (0.1, 0.17, 0.03), bevel=0.01)
    m.box(B, elbow, "Trim", (0.42 * s, 0.6, 0), (0.205, 0.04, 0.225), bevel=0.012)
    m.cyl(B, elbow, "Frame", (0.42 * s, 0.575, 0), 0.055, 0.04, axis="y")


def fist(m, B, s, hand, mat="Frame", back="Armor"):
    """Palm block, four knuckles and a thumb."""
    m.box(B, hand, mat, (0.42 * s, 0.515, 0), (0.13, 0.1, 0.15), bevel=0.024)
    for k in range(4):
        m.box(B, hand, mat, (0.42 * s, 0.478, -0.054 + k * 0.036), (0.14, 0.05, 0.03), bevel=0.01)
    m.box(B, hand, back, (0.42 * s + 0.07 * s, 0.525, 0), (0.02, 0.07, 0.12), bevel=0.006)
    m.box(B, hand, mat, (0.42 * s - 0.05 * s, 0.5, 0.085), (0.05, 0.07, 0.04), bevel=0.012)


def thigh(m, B, s, leg):
    x = 0.15 * s
    m.box(B, leg, "Frame", (x, 0.45, 0), (0.15, 0.24, 0.18), bevel=0.03, bot=(0.85, 0.85))
    m.box(B, leg, "Armor", (x + 0.01 * s, 0.46, 0.085), (0.14, 0.18, 0.05), bevel=0.016, bot=(0.8, 1.0))
    m.box(B, leg, "Armor", (x + 0.075 * s, 0.46, 0.0), (0.04, 0.17, 0.14), bevel=0.012)
    m.cyl(B, leg, "Frame", (x, 0.32, 0), 0.075, 0.21)
    m.cyl(B, leg, "Accent", (x + 0.11 * s, 0.32, 0), 0.035, 0.015, bevel=0.004)


def shin(m, B, s, knee):
    """Kneecap, then a big boot of a shin that flares toward the ankle."""
    x = 0.15 * s
    m.prism(B, knee, "Trim", (x, 0.335, 0.125),
            [(-0.075, -0.07), (0.075, -0.07), (0.075, 0.03), (0.0, 0.1), (-0.075, 0.03)], 0.075, plane="xy",
            bevel=0.014)
    m.box(B, knee, "Armor", (x, 0.2, 0.0), (0.21, 0.24, 0.24), bevel=0.04, seg=3, bot=(1.16, 1.2))
    m.box(B, knee, "Frame", (x, 0.2, 0.123), (0.016, 0.2, 0.012), bevel=0.003)
    m.box(B, knee, "Trim", (x, 0.2, -0.14), (0.15, 0.17, 0.07), bevel=0.018)
    for row in (-1, 0, 1):
        m.box(B, knee, "Frame", (x, 0.2 + row * 0.04, -0.178), (0.11, 0.014, 0.012), bevel=0.003)
    m.box(B, knee, "Trim", (x, 0.092, 0.0), (0.26, 0.04, 0.3), bevel=0.014)
    m.cyl(B, knee, "Frame", (x, 0.09, 0), 0.06, 0.2)


def foot_part(m, B, s, foot):
    """A wedge of a sole with a toe cap, an instep guard and a heel."""
    x = 0.15 * s
    m.prism(B, foot, "Trim", (x, -0.02, 0.0),
            [(0.0, -0.15), (0.0, 0.3), (0.045, 0.31), (0.1, 0.2), (0.11, -0.13), (0.06, -0.17)], 0.25,
            bevel=0.016)
    m.box(B, foot, "Armor", (x, 0.05, 0.215), (0.2, 0.075, 0.16), bevel=0.024, top=(0.8, 0.55),
          shear=(0, -0.035))
    m.box(B, foot, "Accent", (x, 0.105, 0.125), (0.14, 0.06, 0.07), bevel=0.016, rot=(-25, 0, 0))
    m.box(B, foot, "Frame", (x, 0.045, -0.16), (0.16, 0.1, 0.05), bevel=0.014)
    m.box(B, foot, "Frame", (x, -0.012, 0.07), (0.2, 0.02, 0.36), bevel=0.006)


SIDES = ((-1, "L"), (1, "R"))
# The head is authored at the size of the body and then grown about the neck, which is what makes the mech
# an SD one.
NECK = (0, 1.27, 0)
HEAD_GROWTH = 1.2


# ---- The bodies ----

def build_vanguard(m, P):
    """The standard body: a big rounded helmet, heavy shoulders, a backpack and a shield."""
    B = P + "Body"
    hips(m, B)
    torso(m, B)
    # Breastplate: a slab that leans back toward the collar, split by a keel.
    m.box(B, "Chest", "Armor", (0, 1.07, 0.172), (0.36, 0.2, 0.07), bevel=0.02, top=(0.86, 1.0),
          shear=(0, -0.025))
    m.box(B, "Chest", "Frame", (0, 1.075, 0.2), (0.016, 0.19, 0.03), bevel=0.004)
    m.box(B, "Chest", "Accent", (0, 0.95, 0.178), (0.17, 0.085, 0.075), bevel=0.02, bot=(0.7, 1.0))
    m.box(B, "Chest", "Visor", (0, 0.953, 0.214), (0.09, 0.03, 0.01), bevel=0.003)
    for s in (-1, 1):
        # Intakes either side of the breastplate, each with three slats.
        m.box(B, "Chest", "Accent", (0.215 * s, 1.1, 0.165), (0.1, 0.12, 0.07), bevel=0.016)
        m.box(B, "Chest", "Frame", (0.215 * s, 1.1, 0.199), (0.074, 0.09, 0.012), bevel=0.003)
        for row in (-1, 0, 1):
            m.box(B, "Chest", "Accent", (0.215 * s, 1.1 + row * 0.03, 0.203), (0.074, 0.012, 0.016),
                  bevel=0.003, rot=(-25, 0, 0))
        m.box(B, "Chest", "Armor", (0.21 * s, 1.2, 0.0), (0.15, 0.05, 0.3), bevel=0.014, rot=(0, 0, -8 * s))

    # Backpack with two thruster pods and a tail fin.
    m.box(B, "Chest", "Armor", (0, 1.07, -0.265), (0.38, 0.32, 0.17), bevel=0.03, seg=3, top=(0.85, 0.9))
    m.box(B, "Chest", "Trim", (0, 1.1, -0.36), (0.2, 0.16, 0.03), bevel=0.01)
    m.prism(B, "Chest", "Accent", (0, 1.2, -0.3), [(0.0, 0.06), (0.24, -0.02), (0.22, -0.1), (0.0, -0.08)],
            0.045, bevel=0.01)
    thruster_pods(m, B)

    # A big rounded helmet over a dark face, with glowing eyes under a heavy brow.
    m.grown(NECK, HEAD_GROWTH)
    m.box(B, "Head", "Armor", (0, 1.475, -0.01), (0.46, 0.35, 0.44), bevel=0.08, seg=4, bot=(0.94, 0.94))
    helmet_face(m, B)
    for s in (-1, 1):
        # Ear discs, with a sensor in each.
        m.cyl(B, "Head", "Trim", (0.238 * s, 1.47, -0.005), 0.095, 0.05)
        m.cyl(B, "Head", "Frame", (0.262 * s, 1.47, -0.005), 0.055, 0.025)
        m.cyl(B, "Head", "Accent", (0.272 * s, 1.47, -0.005), 0.025, 0.02, bevel=0.004)
        # Head vulcans beside the crest mount.
        m.cyl(B, "Head", "Frame", (0.1 * s, 1.615, 0.17), 0.016, 0.08, axis="z", bevel=0.003)
    m.box(B, "Head", "Trim", (0, 1.565, 0.195), (0.36, 0.07, 0.1), bevel=0.02, top=(0.85, 0.8), rot=(8, 0, 0))
    m.box(B, "Head", "Accent", (0, 1.325, 0.2), (0.13, 0.085, 0.1), bevel=0.02, bot=(0.55, 0.8))
    for row in (-1, 1):
        m.box(B, "Head", "Armor", (0, 1.395 + row * 0.018, 0.226), (0.1, 0.012, 0.02), bevel=0.003)
    # A raised ridge runs over the top of the helmet to the back.
    m.box(B, "Head", "Trim", (0, 1.648, -0.02), (0.1, 0.03, 0.3), bevel=0.012)
    m.box(B, "Head", "Trim", (0, 1.53, -0.222), (0.1, 0.2, 0.03), bevel=0.012)
    m.box(B, "Head", "Frame", (0, 1.4, -0.226), (0.2, 0.08, 0.02), bevel=0.006)
    m.box(B, "Head", "Accent", (0, 1.615, 0.215), (0.06, 0.06, 0.04), bevel=0.012, rot=(0, 0, 45))

    # The two helmet ornaments are their own objects, a skin shows one of them.
    m.prism(P + "Crest_Fin", "Head", "Accent", (0, 1.655, 0.0),
            [(0.0, 0.14), (0.2, -0.06), (0.17, -0.22), (0.0, -0.14)], 0.045, bevel=0.012)
    for s in (-1, 1):
        m.box(P + "Crest_Horns", "Head", "Accent", (0.175 * s, 1.75, 0.03), (0.06, 0.3, 0.07), bevel=0.014,
              top=(0.3, 0.4), rot=(-14, 0, -24 * s))
        m.cyl(P + "Crest_Horns", "Head", "Frame", (0.13 * s, 1.63, 0.035), 0.045, 0.04, axis="y")
    m.shrink()

    for s, side in SIDES:
        arm, elbow, hand = f"Arm_{side}", f"Elbow_{side}", f"Hand_{side}"
        # Heavy shoulder armour: a block that narrows toward the top, with a stripe and a hanging lip.
        m.box(B, arm, "Armor", (0.445 * s, 1.14, 0), (0.3, 0.25, 0.34), bevel=0.045, seg=3, top=(0.74, 0.82),
              shear=(-0.02 * s, 0))
        m.box(B, arm, "Trim", (0.43 * s, 1.275, 0), (0.17, 0.03, 0.29), bevel=0.01)
        m.box(B, arm, "Trim", (0.56 * s, 1.07, 0), (0.07, 0.15, 0.24), bevel=0.02, bot=(0.8, 0.85))
        m.cyl(B, arm, "Accent", (0.6 * s, 1.14, 0), 0.05, 0.02, bevel=0.005)
        m.box(B, arm, "Frame", (0.445 * s, 1.14, 0.172), (0.016, 0.2, 0.01), bevel=0.003)
        upper_arm(m, B, s, arm)
        gauntlet(m, B, s, elbow)
        fist(m, B, s, hand)

    # Shield on the outside of the left forearm: a tall plate with a point at the bottom.
    S = P + "Shield"
    shield_x = -0.565
    m.prism(S, "Elbow_L", "Trim", (shield_x, 0.72, 0.02),
            [(0.27, -0.15), (0.27, 0.15), (0.2, 0.19), (-0.14, 0.17), (-0.33, 0.0), (-0.14, -0.17), (0.2, -0.19)],
            0.045, bevel=0.014)
    m.prism(S, "Elbow_L", "Armor", (shield_x - 0.022, 0.72, 0.02),
            [(0.21, -0.1), (0.21, 0.1), (-0.1, 0.12), (-0.24, 0.0), (-0.1, -0.12)], 0.025, bevel=0.008)
    m.box(S, "Elbow_L", "Accent", (shield_x - 0.036, 0.76, 0.02), (0.02, 0.22, 0.05), bevel=0.006)
    m.cyl(S, "Elbow_L", "Accent", (shield_x - 0.036, 0.61, 0.02), 0.035, 0.02, bevel=0.005)
    m.box(S, "Elbow_L", "Frame", (-0.525, 0.7, 0.02), (0.05, 0.1, 0.1), bevel=0.012)

    for s, side in SIDES:
        thigh(m, B, s, f"Leg_{side}")
        shin(m, B, s, f"Knee_{side}")
        foot_part(m, B, s, f"Foot_{side}")


def build_nocturne(m, P):
    """A night knight: a cowl with two tall ears, a scalloped cape and bladed gauntlets."""
    B = P + "Body"
    hips(m, B)
    # A belt of pouches.
    for s in (-1, 1):
        m.box(B, "Hips", "Accent", (0.155 * s, 0.727, 0.158), (0.065, 0.065, 0.04), bevel=0.012)
        m.box(B, "Hips", "Accent", (0.21 * s, 0.727, 0.07), (0.035, 0.065, 0.075), bevel=0.012)
        m.box(B, "Hips", "Accent", (0.21 * s, 0.727, -0.07), (0.035, 0.065, 0.075), bevel=0.012)

    torso(m, B)
    # Two chest plates over a plated stomach, underlined by a chevron.
    for s in (-1, 1):
        m.box(B, "Chest", "Armor", (0.1 * s, 1.1, 0.172), (0.19, 0.15, 0.07), bevel=0.03, seg=3,
              bot=(0.85, 1.0), rot=(0, 0, 5 * s))
        m.box(B, "Chest", "Accent", (0.085 * s, 1.0, 0.196), (0.17, 0.024, 0.03), bevel=0.006,
              rot=(0, 0, 18 * s))
        m.box(B, "Chest", "Armor", (0.225 * s, 1.09, 0.15), (0.07, 0.16, 0.08), bevel=0.02)
        m.box(B, "Chest", "Armor", (0.21 * s, 1.2, 0.0), (0.15, 0.05, 0.3), bevel=0.014, rot=(0, 0, -8 * s))
    m.box(B, "Chest", "Frame", (0, 1.05, 0.165), (0.3, 0.24, 0.06), bevel=0.012)
    for row in range(2):
        m.box(B, "Chest", "Armor", (0, 0.905 + row * 0.05, 0.158), (0.2 + row * 0.04, 0.042, 0.06), bevel=0.012)

    # A slim pack under the cape, which hangs from a mantle across the shoulders.
    m.box(B, "Chest", "Armor", (0, 1.07, -0.24), (0.34, 0.3, 0.13), bevel=0.03, seg=3, top=(0.85, 0.9))
    m.box(B, "Chest", "Trim", (0, 1.205, -0.2), (0.66, 0.06, 0.24), bevel=0.02, top=(0.9, 0.8))
    C = P + "Cape"
    width = 0.2
    for i, length in zip(range(-2, 3), (0.74, 0.88, 0.94, 0.88, 0.74)):
        at = (0.165 * i, 1.2, -0.37 + 0.03 * i * i)
        rot = (9, -19 * i, 0)
        # Each strip is two halves that meet in a notch, so the hem comes to a point where strips meet.
        m.prism(C, "Chest", "Trim", at,
                [(-width / 2, 0.0), (0.0, 0.0), (0.0, -length + 0.16), (-width / 2, -length)], 0.024,
                plane="xy", bevel=0.006, rot=rot)
        m.prism(C, "Chest", "Trim", at,
                [(0.0, 0.0), (width / 2, 0.0), (width / 2, -length), (0.0, -length + 0.16)], 0.024,
                plane="xy", bevel=0.006, rot=rot)
    thruster_pods(m, B)

    m.grown(NECK, HEAD_GROWTH)
    m.box(B, "Head", "Armor", (0, 1.475, -0.01), (0.44, 0.35, 0.44), bevel=0.09, seg=4, bot=(0.9, 0.92))
    helmet_face(m, B)
    for s in (-1, 1):
        # The ears: tall, narrow and leaning a little outward.
        m.box(B, "Head", "Armor", (0.15 * s, 1.74, -0.03), (0.1, 0.3, 0.12), bevel=0.02, top=(0.12, 0.2),
              rot=(-4, 0, -7 * s))
        m.box(B, "Head", "Frame", (0.15 * s, 1.7, 0.028), (0.04, 0.14, 0.02), bevel=0.006, top=(0.2, 1.0),
              rot=(-4, 0, -7 * s))
        # Vents where the ears of a helmet would be.
        for row in (-1, 0, 1):
            m.box(B, "Head", "Frame", (0.222 * s, 1.45 + row * 0.035, -0.02), (0.012, 0.016, 0.14), bevel=0.003)
    # A heavy brow that comes down to a point between the eyes, and a square jaw.
    m.box(B, "Head", "Armor", (0, 1.56, 0.195), (0.38, 0.085, 0.1), bevel=0.02, top=(0.85, 0.8), rot=(12, 0, 0))
    m.box(B, "Head", "Armor", (0, 1.5, 0.232), (0.07, 0.1, 0.035), bevel=0.01, bot=(0.25, 1.0))
    m.box(B, "Head", "Trim", (0, 1.33, 0.2), (0.2, 0.09, 0.1), bevel=0.02, bot=(0.7, 0.8))
    m.box(B, "Head", "Frame", (0, 1.36, 0.25), (0.11, 0.01, 0.01), bevel=0.002)
    m.box(B, "Head", "Trim", (0, 1.648, -0.04), (0.06, 0.03, 0.3), bevel=0.012)
    m.shrink()

    for s, side in SIDES:
        arm, elbow, hand = f"Arm_{side}", f"Elbow_{side}", f"Hand_{side}"
        # Rounded shoulders with a swept fin on top.
        m.box(B, arm, "Armor", (0.44 * s, 1.14, 0), (0.27, 0.23, 0.31), bevel=0.07, seg=4, top=(0.8, 0.85))
        m.prism(B, arm, "Trim", (0.47 * s, 1.24, 0.0),
                [(-0.1 * s, 0.0), (0.1 * s, -0.03), (0.2 * s, 0.13), (0.02 * s, 0.05)], 0.05, plane="xy",
                bevel=0.012)
        m.box(B, arm, "Trim", (0.55 * s, 1.07, 0), (0.06, 0.13, 0.22), bevel=0.02, bot=(0.8, 0.85))
        upper_arm(m, B, s, arm)
        gauntlet(m, B, s, elbow)
        # Three blades down the outside of each forearm.
        for k in range(3):
            m.prism(B, elbow, "Trim", (0.5 * s, 0.775 - k * 0.07, -0.01),
                    [(0.0, 0.035), (0.12 * s, -0.06), (0.0, -0.035)], 0.03, plane="xy", bevel=0.006)
        fist(m, B, s, hand)

    for s, side in SIDES:
        thigh(m, B, s, f"Leg_{side}")
        shin(m, B, s, f"Knee_{side}")
        # A fin sweeps up from the back of each calf.
        m.prism(B, f"Knee_{side}", "Trim", (0.15 * s, 0.2, -0.17),
                [(0.09, 0.0), (-0.08, 0.0), (0.12, -0.13)], 0.04, plane="yz", bevel=0.008)
        foot_part(m, B, s, f"Foot_{side}")


def build_seraph(m, P):
    """An angel: two feathered wings, a halo behind the helmet and swept shoulders."""
    B = P + "Body"
    hips(m, B)
    torso(m, B)
    m.box(B, "Chest", "Armor", (0, 1.07, 0.172), (0.36, 0.2, 0.07), bevel=0.03, seg=3, top=(0.86, 1.0),
          shear=(0, -0.025))
    m.box(B, "Chest", "Accent", (0, 0.95, 0.178), (0.17, 0.085, 0.075), bevel=0.02, bot=(0.7, 1.0))
    for s in (-1, 1):
        # A collar of two bars that rise from the breastbone to the shoulders.
        m.box(B, "Chest", "Accent", (0.115 * s, 1.155, 0.196), (0.22, 0.036, 0.03), bevel=0.008,
              rot=(0, 0, 24 * s))
        m.box(B, "Chest", "Armor", (0.215 * s, 1.08, 0.16), (0.1, 0.15, 0.08), bevel=0.025, bot=(0.8, 1.0))
        m.box(B, "Chest", "Armor", (0.21 * s, 1.2, 0.0), (0.15, 0.05, 0.3), bevel=0.014, rot=(0, 0, -8 * s))

    # The wing mount on the back, over the thrusters.
    m.box(B, "Chest", "Trim", (0, 1.1, -0.25), (0.32, 0.26, 0.15), bevel=0.03, seg=3, top=(0.85, 0.9))
    m.box(B, "Chest", "Accent", (0, 1.12, -0.33), (0.1, 0.16, 0.03), bevel=0.01)
    thruster_pods(m, B)

    W = P + "Wings"
    for s in (-1, 1):
        root = Vector((0.15 * s, 1.16, -0.34))
        tip = Vector((0.5 * s, 1.56, -0.4))
        span = tip - root
        lean = math.degrees(math.atan2(abs(span.x), span.y))
        # The arm of the wing rises up and out from the mount.
        m.cyl(W, "Chest", "Frame", root, 0.065, 0.1, axis="z")
        m.box(W, "Chest", "Armor", (root + tip) / 2, (0.085, Vector((span.x, span.y)).length + 0.06, 0.07),
              bevel=0.02, rot=(0, 0, -lean * s))
        m.cyl(W, "Chest", "Accent", tip, 0.05, 0.09, axis="z")
        # Flight feathers fan out from the arm: the inner ones hang down, the outer ones reach sideways.
        count = 6
        for i in range(count):
            t = i / (count - 1)
            at = root + span * t + Vector((0, 0, -0.035 - 0.007 * i))
            length = 0.44 + 0.3 * t
            w = 0.16
            m.prism(W, "Chest", "Armor", at,
                    [(-w / 2 * s, 0.03), (w / 2 * s, 0.03), (w * 0.42 * s, -0.7 * length), (0.0, -length),
                     (-w * 0.3 * s, -0.72 * length)], 0.022, plane="xy", bevel=0.007, rot=(0, 0, (8 + 62 * t) * s))
        # A row of short covert feathers over their roots, seen from behind.
        for i in range(count - 1):
            t = (i + 0.5) / (count - 1)
            at = root + span * t + Vector((0, 0, -0.1))
            w = 0.13
            m.prism(W, "Chest", "Trim", at,
                    [(-w / 2 * s, 0.03), (w / 2 * s, 0.03), (w * 0.4 * s, -0.19), (0.0, -0.28),
                     (-w * 0.3 * s, -0.2)], 0.02, plane="xy", bevel=0.006, rot=(0, 0, (8 + 62 * t) * s))

    m.grown(NECK, HEAD_GROWTH)
    m.box(B, "Head", "Armor", (0, 1.475, -0.01), (0.46, 0.35, 0.44), bevel=0.09, seg=4, bot=(0.92, 0.94))
    helmet_face(m, B)
    for s in (-1, 1):
        # Two feather fins sweep back from each side of the helmet.
        for row in range(2):
            m.prism(B, "Head", "Armor" if row else "Trim", (0.24 * s, 1.5 - row * 0.085, 0.02),
                    [(0.05, 0.05), (0.1 + row * 0.02, -0.3 + row * 0.07), (0.0, -0.22 + row * 0.06), (-0.045, 0.02)],
                    0.035, plane="yz", bevel=0.008, rot=(0, 0, -8 * s))
    m.box(B, "Head", "Trim", (0, 1.565, 0.195), (0.36, 0.07, 0.1), bevel=0.02, top=(0.85, 0.8), rot=(8, 0, 0))
    m.box(B, "Head", "Accent", (0, 1.325, 0.2), (0.13, 0.085, 0.1), bevel=0.02, bot=(0.55, 0.8))
    m.box(B, "Head", "Accent", (0, 1.62, 0.215), (0.07, 0.07, 0.04), bevel=0.012, rot=(0, 0, 45))
    m.box(B, "Head", "Trim", (0, 1.648, -0.02), (0.07, 0.03, 0.3), bevel=0.012)
    # The halo: a ring standing behind the helmet on two struts.
    m.ring(B, "Head", "Accent", (0, 1.57, -0.255), 0.27, 0.017, rot=(90, 0, 0))
    for s in (-1, 1):
        m.box(B, "Head", "Frame", (0.19 * s, 1.57, -0.24), (0.16, 0.022, 0.03), bevel=0.006)
    m.shrink()

    for s, side in SIDES:
        arm, elbow, hand = f"Arm_{side}", f"Elbow_{side}", f"Hand_{side}"
        # Shoulders that sweep up to a point.
        m.box(B, arm, "Armor", (0.44 * s, 1.14, 0), (0.27, 0.22, 0.31), bevel=0.05, seg=3, top=(0.8, 0.85))
        m.prism(B, arm, "Armor", (0.48 * s, 1.21, 0.0),
                [(-0.1 * s, 0.0), (0.1 * s, -0.04), (0.24 * s, 0.2), (0.0, 0.07)], 0.2, plane="xy", bevel=0.025)
        m.box(B, arm, "Accent", (0.52 * s, 1.24, 0.0), (0.2, 0.02, 0.06), bevel=0.006, rot=(0, 0, 40 * s))
        m.box(B, arm, "Trim", (0.55 * s, 1.07, 0), (0.06, 0.13, 0.22), bevel=0.02, bot=(0.8, 0.85))
        upper_arm(m, B, s, arm)
        gauntlet(m, B, s, elbow)
        fist(m, B, s, hand)

    for s, side in SIDES:
        thigh(m, B, s, f"Leg_{side}")
        shin(m, B, s, f"Knee_{side}")
        # A winglet on the outside of each ankle.
        m.prism(B, f"Knee_{side}", "Armor", (0.15 * s + 0.135 * s, 0.13, -0.02),
                [(0.0, 0.05), (0.0, -0.07), (0.2, -0.2), (0.08, -0.02)], 0.028, plane="yz", bevel=0.007)
        foot_part(m, B, s, f"Foot_{side}")


def cape(m, C, K):
    """Reaper's cape. The cloth, filed under K, hangs from the shoulders to the knees on the cape joints, which
    the game swings as the mech moves; its hem is torn into teeth with two deep rips. A rim set with studs runs
    along the shoulders where the cloth is fastened, with a clasp at each end; those are on the chest, under C."""
    cols, rows = 33, 17

    def hem(u, j):
        tooth = 0.28 if j % 2 else 0.0
        tear = sum(1.1 * max(0.0, 1.0 - abs(u - c) / 0.05) for c in (0.3, 0.68))
        return 4.0 - tooth - tear + 0.12 * math.sin(u * 23.0)

    outer, inner, weights = [], [], []
    for i in range(rows):
        t = i / (rows - 1)
        row_out, row_in, row_w = [], [], []
        for j in range(cols):
            u = j / (cols - 1)
            v = hem(u, j) * t
            x, y, z = cape_point(u, v)
            row_out.append((x, y, z))
            row_in.append((x, y, z + 0.022))
            row_w.append(cape_weights(u, v))
        outer.append(row_out)
        inner.append(row_in)
        weights.append(row_w)
    m.cloth(K, "Chest", "Trim", outer, inner, weights)

    # The rim along the shoulders, studs on it, and a round clasp at each end.
    line = []
    for k in range(9):
        x, y, z = cape_point(k / 8, 0.0)
        line.append((x, y + 0.01, z - 0.016))
    for k in range(8):
        m.rod(C, "Chest", "Frame", line[k], line[k + 1], 0.019)
        if k % 2 == 1:
            m.box(C, "Chest", "Accent", line[k], (0.042, 0.032, 0.042), bevel=0.006)
    for end in (line[0], line[-1]):
        m.cyl(C, "Chest", "Frame", end, 0.05, 0.03, axis="z", segments=16)
        m.ball(C, "Chest", "Accent", (end[0], end[1], end[2] - 0.018), 0.026, squash=(1.0, 1.0, 0.6))


def build_reaper(m, P):
    """Death itself: a skull in a hood, bare ribs and bones under a ragged cloak and a torn cape that swings as it
    moves, a scythe across the back."""
    B = P + "Body"

    def rag(bone, at, width, length, plane, rot, point=0.0):
        """A strip of cloth that hangs down and ends in a ragged point. point slides the point along the hem."""
        outline = [(-width / 2, 0.0), (width / 2, 0.0), (width / 2, -length + 0.13), (width * point, -length),
                   (-width / 2, -length + 0.07)]
        # Across the strip, then down it. Side on, in Y and Z, the first of the pair is the height, so swap them.
        if plane == "yz":
            outline = [(down, across) for across, down in outline]
        m.prism(P + "Cloak", bone, "Trim", at, outline, 0.022, plane=plane, bevel=0.006, rot=rot)

    # ---- Hips: a bare pelvis under a belt, with rags hanging from it that leave the legs free.
    m.box(B, "Hips", "Frame", (0, 0.655, 0), (0.3, 0.17, 0.2), bevel=0.03)
    m.box(B, "Hips", "Armor", (0, 0.725, 0), (0.4, 0.05, 0.3), bevel=0.014)
    m.box(B, "Hips", "Frame", (0, 0.5, 0.0), (0.12, 0.1, 0.2), bevel=0.02)
    m.ball(B, "Hips", "Accent", (0, 0.725, 0.155), 0.035, squash=(1.0, 1.0, 0.5))
    for s in (-1, 1):
        m.cyl(B, "Hips", "Frame", (0.15 * s, 0.58, 0), 0.07, 0.15)
        m.ball(B, "Hips", "Armor", (0.2 * s, 0.63, 0.0), 0.075, squash=(0.7, 1.0, 1.2))
        rag("Hips", (0.275 * s, 0.72, 0.07), 0.15, 0.4, "yz", (0, 0, 8 * s), 0.3)
        rag("Hips", (0.275 * s, 0.72, -0.07), 0.15, 0.5, "yz", (0, 0, 8 * s), -0.2)
    rag("Hips", (0, 0.72, 0.165), 0.085, 0.42, "xy", (-5, 0, 0))
    for x, length, point in ((-0.13, 0.5, 0.3), (0.0, 0.4, -0.3), (0.13, 0.56, 0.1)):
        rag("Hips", (x, 0.72, -0.165), 0.14, length, "xy", (8, 0, 0), point)

    # ---- Chest: a spine, a dark core and four ribs a side off a breastbone.
    m.cyl(B, "Chest", "Armor", (0, 0.79, 0), 0.07, 0.06, axis="y")
    m.cyl(B, "Chest", "Armor", (0, 0.86, 0), 0.075, 0.06, axis="y")
    m.box(B, "Chest", "Frame", (0, 1.04, 0), (0.42, 0.28, 0.28), bevel=0.035, seg=3, bot=(0.6, 0.7))
    m.box(B, "Chest", "Armor", (0, 1.05, 0.185), (0.05, 0.27, 0.07), bevel=0.014)
    for s in (-1, 1):
        for k in range(4):
            wide = 0.13 + 0.025 * k
            m.box(B, "Chest", "Armor", ((0.03 + wide / 2) * s, 0.94 + 0.064 * k, 0.16), (wide, 0.034, 0.06),
                  bevel=0.012, rot=(0, 0, -13 * s))
        m.box(B, "Chest", "Armor", (0.16 * s, 1.185, 0.11), (0.26, 0.036, 0.05), bevel=0.012, rot=(0, 0, 6 * s))
        m.cyl(B, "Chest", "Frame", (0.3 * s, 1.12, 0), 0.075, 0.14)
    m.cyl(B, "Chest", "Armor", (0, 1.255, 0), 0.05, 0.06, axis="y")

    # ---- Cloak: a mantle over the shoulders, and over it a cape that hangs to the knees and swings as the
    # ---- mech moves, with a rim of studs where it is fastened.
    m.box(P + "Cloak", "Chest", "Trim", (0, 1.215, -0.03), (0.58, 0.07, 0.36), bevel=0.025, top=(0.75, 0.8))
    cape(m, P + "Cloak", P + "Cape")

    # ---- Scythe, slung across the back under the cape: a long shaft and a blade that arcs over the shoulder.
    S = P + "Scythe"
    centre, lean = (0.0, 1.0, -0.3), (0, 0, 22)
    m.cyl(S, "Chest", "Frame", centre, 0.02, 1.75, axis="y", segments=12, rot=lean)
    m.cyl(S, "Chest", "Armor", centre, 0.03, 0.1, axis="y", segments=12, rot=lean)
    m.blade_arc(S, "Chest", "Accent", centre, (0.1, 0.25), 0.6, 102, 4, 0.18, 0.02, rot=lean)
    m.prism(S, "Chest", "Armor", centre, [(-0.04, 0.74), (0.06, 0.76), (0.07, 0.88), (-0.04, 0.88)], 0.045,
            plane="xy", bevel=0.008, rot=lean)

    # ---- Head: a skull with glowing sockets, deep in a hood.
    m.grown(NECK, HEAD_GROWTH)
    m.box(B, "Head", "Armor", (0, 1.455, 0.02), (0.34, 0.29, 0.36), bevel=0.07, seg=4, bot=(0.78, 0.85))
    m.box(B, "Head", "Armor", (0, 1.325, 0.115), (0.2, 0.075, 0.17), bevel=0.02, bot=(0.8, 0.9))
    for s in (-1, 1):
        m.box(B, "Head", "Frame", (0.08 * s, 1.475, 0.197), (0.1, 0.085, 0.02), bevel=0.008, rot=(0, 0, 12 * s))
        m.ball(B, "Head", "Visor", (0.08 * s, 1.472, 0.203), 0.022, squash=(1.0, 1.0, 0.6))
        m.box(B, "Head", "Armor", (0.135 * s, 1.4, 0.17), (0.07, 0.04, 0.07), bevel=0.014)
    m.prism(B, "Head", "Frame", (0, 1.405, 0.2), [(-0.024, -0.03), (0.024, -0.03), (0.0, 0.028)], 0.02,
            plane="xy", bevel=0.004)
    m.box(B, "Head", "Frame", (0, 1.362, 0.2), (0.19, 0.009, 0.012), bevel=0.002)
    for k in range(-2, 3):
        m.box(B, "Head", "Frame", (0.036 * k, 1.335, 0.2), (0.008, 0.05, 0.012), bevel=0.002)

    H = P + "Cloak"
    m.box(H, "Head", "Trim", (0, 1.5, -0.075), (0.48, 0.42, 0.4), bevel=0.11, seg=4, bot=(0.9, 0.9))
    m.box(H, "Head", "Trim", (0, 1.675, 0.14), (0.42, 0.075, 0.22), bevel=0.03, top=(0.7, 0.8), rot=(14, 0, 0))
    m.prism(H, "Head", "Trim", (0, 1.7, 0.2), [(-0.1, 0.0), (0.1, 0.0), (0.0, 0.11)], 0.05, plane="xz",
            bevel=0.012, rot=(14, 0, 0))
    for s in (-1, 1):
        m.box(H, "Head", "Trim", (0.212 * s, 1.47, 0.11), (0.065, 0.38, 0.16), bevel=0.025, bot=(1.0, 0.7))
    m.box(H, "Head", "Trim", (0, 1.41, -0.27), (0.26, 0.28, 0.12), bevel=0.04, bot=(0.3, 0.4), rot=(-16, 0, 0))
    m.shrink()

    # ---- Arms: cloth shoulders with bone spikes, then bare bones down to the hand.
    for s, side in SIDES:
        arm, elbow, hand = f"Arm_{side}", f"Elbow_{side}", f"Hand_{side}"
        m.box(P + "Cloak", arm, "Trim", (0.43 * s, 1.15, 0), (0.25, 0.2, 0.31), bevel=0.06, seg=3, top=(0.8, 0.85))
        rag(arm, (0.56 * s, 1.1, 0.0), 0.24, 0.3, "yz", (0, 0, 10 * s), 0.2 * s)
        for k in range(3):
            m.cyl(B, arm, "Armor", (0.46 * s, 1.3, -0.09 + 0.09 * k), 0.032, 0.16 - 0.03 * abs(k - 1), axis="y",
                  radius2=0.004, segments=10, bevel=0.0, rot=(0, 0, -16 * s))
        m.cyl(B, arm, "Armor", (0.42 * s, 0.95, 0), 0.042, 0.22, axis="y", segments=12)
        m.ball(B, arm, "Armor", (0.42 * s, 1.07, 0), 0.06)
        m.cyl(B, arm, "Frame", (0.42 * s, 0.82, 0), 0.06, 0.13)
        for z in (-0.036, 0.036):
            m.cyl(B, elbow, "Armor", (0.42 * s, 0.7, z), 0.03, 0.2, axis="y", segments=12)
        m.box(B, elbow, "Armor", (0.42 * s, 0.595, 0), (0.12, 0.04, 0.15), bevel=0.014)
        m.cyl(B, elbow, "Frame", (0.42 * s, 0.575, 0), 0.045, 0.04, axis="y")
        fist(m, B, s, hand, mat="Armor", back="Frame")

    # ---- Legs: bones, with the same feet as the armoured bodies so it stands the same.
    for s, side in SIDES:
        leg, knee, foot = f"Leg_{side}", f"Knee_{side}", f"Foot_{side}"
        x = 0.15 * s
        m.cyl(B, leg, "Armor", (x, 0.45, 0), 0.05, 0.2, axis="y", segments=12)
        m.cyl(B, leg, "Frame", (x, 0.32, 0), 0.065, 0.17)
        m.ball(B, knee, "Armor", (x, 0.325, 0.07), 0.055, squash=(1.0, 1.1, 0.7))
        for dx in (-0.034, 0.034):
            m.cyl(B, knee, "Armor", (x + dx, 0.2, 0.0), 0.032, 0.2, axis="y", segments=12)
        m.box(B, knee, "Armor", (x, 0.105, 0.0), (0.15, 0.04, 0.14), bevel=0.014)
        m.cyl(B, knee, "Frame", (x, 0.09, 0), 0.05, 0.16)
        foot_part(m, B, s, foot)


def build_ironclad(m, P):
    """A walking siege fort: a great helm with a T slit, layered pauldrons with exhaust stacks, a furnace
    glowing through the chest and a war hammer slung across the back."""
    B = P + "Body"
    hips(m, B)
    # Riveted tassets, two rows over the front skirt.
    for s in (-1, 1):
        for row in range(2):
            m.box(B, "Hips", "Armor", (0.115 * s, 0.6 - row * 0.07, 0.212 + row * 0.014), (0.16, 0.08, 0.035),
                  bevel=0.01, rot=(-14, 0, 0))
            m.ball(B, "Hips", "Frame", (0.115 * s, 0.6 - row * 0.07, 0.233 + row * 0.014), 0.011)

    torso(m, B)
    # A barrel chest: a deep breastplate with a furnace grille glowing through its middle.
    m.box(B, "Chest", "Armor", (0, 1.06, 0.17), (0.5, 0.28, 0.12), bevel=0.05, seg=3, bot=(0.82, 0.9))
    m.box(B, "Chest", "Frame", (0, 1.04, 0.232), (0.2, 0.15, 0.03), bevel=0.012)
    for row in range(4):
        m.box(B, "Chest", "Visor", (0, 0.986 + row * 0.036, 0.247), (0.16, 0.014, 0.012), bevel=0.003)
    for dy in (-0.085, 0.085):
        m.box(B, "Chest", "Trim", (0, 1.04 + dy, 0.24), (0.25, 0.024, 0.032), bevel=0.006)
    for s in (-1, 1):
        m.box(B, "Chest", "Trim", (0.113 * s, 1.04, 0.24), (0.024, 0.17, 0.032), bevel=0.006)
        for k in range(3):
            m.ball(B, "Chest", "Frame", (0.205 * s, 0.98 + k * 0.07, 0.228), 0.013)
        m.box(B, "Chest", "Armor", (0.21 * s, 1.2, 0.0), (0.15, 0.05, 0.3), bevel=0.014, rot=(0, 0, -8 * s))

    # A boiler of a backpack.
    m.box(B, "Chest", "Armor", (0, 1.06, -0.27), (0.42, 0.34, 0.18), bevel=0.035, seg=3, top=(0.85, 0.9))
    m.box(B, "Chest", "Frame", (0, 1.06, -0.364), (0.28, 0.22, 0.02), bevel=0.006)
    for row in (-1, 0, 1):
        m.box(B, "Chest", "Trim", (0, 1.06 + row * 0.06, -0.37), (0.3, 0.018, 0.02), bevel=0.004)
    thruster_pods(m, B)

    # The hammer on the back, put away while it is in the hand: the haft leans over the left shoulder.
    H = P + "Hammer"
    centre, lean = (0.0, 0.98, -0.52), (0, 0, 28)
    m.cyl(H, "Chest", "Frame", centre, 0.03, 1.3, axis="y", segments=12, rot=lean)
    m.prism(H, "Chest", "Armor", centre, [(-0.2, 0.52), (0.2, 0.52), (0.2, 0.78), (-0.2, 0.78)], 0.16,
            plane="xy", bevel=0.02, rot=lean)
    m.prism(H, "Chest", "Frame", centre, [(-0.21, 0.62), (0.21, 0.62), (0.21, 0.68), (-0.21, 0.68)], 0.17,
            plane="xy", bevel=0.006, rot=lean)
    for x in (-0.205, 0.205):
        m.prism(H, "Chest", "Trim", centre, [(x - 0.012, 0.53), (x + 0.012, 0.53), (x + 0.012, 0.77),
                                             (x - 0.012, 0.77)], 0.17, plane="xy", bevel=0.004, rot=lean)

    # A great helm: flat topped, a glowing T slit, a riveted brow band and a ridge over the top.
    m.grown(NECK, HEAD_GROWTH)
    m.box(B, "Head", "Armor", (0, 1.48, 0.0), (0.44, 0.38, 0.42), bevel=0.035, seg=2, top=(0.92, 0.92))
    m.box(B, "Head", "Frame", (0, 1.49, 0.213), (0.3, 0.05, 0.02), bevel=0.006)
    m.box(B, "Head", "Visor", (0, 1.49, 0.222), (0.26, 0.022, 0.01), bevel=0.003)
    m.box(B, "Head", "Frame", (0, 1.42, 0.213), (0.05, 0.13, 0.02), bevel=0.006)
    m.box(B, "Head", "Visor", (0, 1.425, 0.222), (0.018, 0.1, 0.01), bevel=0.003)
    for s in (-1, 1):
        for k in range(3):
            m.cyl(B, "Head", "Frame", (0.085 * s, 1.34 + k * 0.035, 0.212), 0.011, 0.02, axis="z", segments=10,
                  bevel=0.0)
    m.box(B, "Head", "Trim", (0, 1.605, 0.0), (0.46, 0.045, 0.44), bevel=0.012)
    for x in (-0.16, -0.08, 0.0, 0.08, 0.16):
        m.ball(B, "Head", "Frame", (x, 1.605, 0.222), 0.012)
    m.box(B, "Head", "Trim", (0, 1.69, 0.0), (0.06, 0.04, 0.4), bevel=0.012)
    m.box(B, "Head", "Accent", (0, 1.722, 0.0), (0.03, 0.04, 0.34), bevel=0.008)
    m.box(B, "Head", "Trim", (0, 1.31, 0.0), (0.4, 0.06, 0.4), bevel=0.02, bot=(0.9, 0.9))
    m.shrink()

    for s, side in SIDES:
        arm, elbow, hand = f"Arm_{side}", f"Elbow_{side}", f"Hand_{side}"
        # Huge square pauldrons over three hanging lames, riveted, each with a short exhaust stack.
        m.box(B, arm, "Armor", (0.46 * s, 1.16, 0), (0.34, 0.26, 0.38), bevel=0.04, seg=3, top=(0.78, 0.85))
        for k in range(3):
            m.box(B, arm, "Trim", ((0.52 + 0.025 * k) * s, 1.04 - k * 0.055, 0), (0.22, 0.05, 0.36 - 0.02 * k),
                  bevel=0.012, rot=(0, 0, -24 * s))
        for z in (-0.12, 0.0, 0.12):
            m.ball(B, arm, "Frame", (0.46 * s, 1.297, z), 0.016)
        m.cyl(B, arm, "Frame", (0.43 * s, 1.37, -0.1), 0.04, 0.2, axis="y", segments=14)
        m.cyl(B, arm, "Accent", (0.43 * s, 1.475, -0.1), 0.05, 0.035, axis="y", segments=14)
        upper_arm(m, B, s, arm)
        gauntlet(m, B, s, elbow)
        m.box(B, elbow, "Armor", (0.42 * s, 0.77, 0), (0.22, 0.09, 0.23), bevel=0.02)
        fist(m, B, s, hand)

    for s, side in SIDES:
        knee = f"Knee_{side}"
        thigh(m, B, s, f"Leg_{side}")
        shin(m, B, s, knee)
        # A heavy riveted guard over each knee.
        m.box(B, knee, "Armor", (0.15 * s, 0.34, 0.155), (0.17, 0.13, 0.06), bevel=0.02, rot=(-10, 0, 0))
        m.ball(B, knee, "Frame", (0.15 * s, 0.345, 0.19), 0.018)
        foot_part(m, B, s, f"Foot_{side}")


def build_oracle(m, P):
    """A seer: a tall mitre over one great eye, three orbs in a ring on its back, a long tabard and
    mantles with hanging strips."""
    B = P + "Body"
    hips(m, B)
    # Tabard panels down the front and the back, narrow enough to leave the legs free.
    tabard = [(-0.06, 0.0), (0.06, 0.0), (0.055, -0.3), (0.0, -0.36), (-0.055, -0.3)]
    m.prism(B, "Hips", "Trim", (0, 0.7, 0.225), tabard, 0.022, plane="xy", bevel=0.006, rot=(-6, 0, 0))
    m.prism(B, "Hips", "Trim", (0, 0.7, -0.215), tabard, 0.022, plane="xy", bevel=0.006, rot=(6, 0, 0))
    m.box(B, "Hips", "Accent", (0, 0.62, 0.24), (0.05, 0.05, 0.02), bevel=0.008, rot=(0, 0, 45))

    torso(m, B)
    m.box(B, "Chest", "Armor", (0, 1.07, 0.172), (0.4, 0.22, 0.07), bevel=0.035, seg=3, bot=(0.8, 1.0))
    # The eye: a glowing lens in a ring at the heart of the breastplate.
    m.cyl(B, "Chest", "Frame", (0, 1.06, 0.21), 0.075, 0.04, axis="z", segments=24)
    m.ring(B, "Chest", "Accent", (0, 1.06, 0.226), 0.075, 0.012, rot=(90, 0, 0))
    m.ball(B, "Chest", "Visor", (0, 1.06, 0.232), 0.05, squash=(1.0, 1.0, 0.5))
    for s in (-1, 1):
        m.box(B, "Chest", "Trim", (0.15 * s, 0.97, 0.2), (0.12, 0.026, 0.03), bevel=0.006, rot=(0, 0, -22 * s))
        m.box(B, "Chest", "Armor", (0.21 * s, 1.2, 0.0), (0.15, 0.05, 0.3), bevel=0.014, rot=(0, 0, -8 * s))

    # Three orbs in a ring on the back, held off the pack on two struts.
    m.box(B, "Chest", "Trim", (0, 1.08, -0.25), (0.3, 0.26, 0.14), bevel=0.03, seg=3, top=(0.85, 0.9))
    thruster_pods(m, B)
    m.ring(B, "Chest", "Frame", (0, 1.3, -0.42), 0.36, 0.014, segments=48, rot=(90, 0, 0))
    for s in (-1, 1):
        m.box(B, "Chest", "Frame", (0.17 * s, 1.1, -0.36), (0.03, 0.03, 0.14), bevel=0.006)
    for angle in (30, 90, 150):
        a = math.radians(angle)
        at = (0.36 * math.cos(a), 1.3 + 0.36 * math.sin(a), -0.42)
        m.ring(B, "Chest", "Accent", at, 0.072, 0.012, rot=(90, 0, 0))
        # Lit blue, and not in the visor colour, which the game reads as the front of the mech.
        m.ball(B, "Chest", "MarkShooter", at, 0.055)

    # One great eye across the face, and a tall mitre split by a glowing spine.
    m.grown(NECK, HEAD_GROWTH)
    m.box(B, "Head", "Armor", (0, 1.475, -0.01), (0.44, 0.35, 0.44), bevel=0.09, seg=4, bot=(0.92, 0.94))
    m.box(B, "Head", "Frame", (0, 1.42, 0.185), (0.31, 0.2, 0.09), bevel=0.02)
    m.box(B, "Head", "Visor", (0, 1.455, 0.232), (0.22, 0.05, 0.02), bevel=0.008)
    m.ball(B, "Head", "Accent", (0, 1.455, 0.245), 0.028, squash=(1.0, 1.0, 0.5))
    for s in (-1, 1):
        m.box(B, "Head", "Armor", (0.165 * s, 1.385, 0.185), (0.1, 0.16, 0.1), bevel=0.022, bot=(0.7, 0.9),
              rot=(0, 0, -6 * s))
    m.prism(B, "Head", "Trim", (0, 1.6, 0.12), [(-0.17, 0.0), (0.17, 0.0), (0.12, 0.22), (0.0, 0.34), (-0.12, 0.22)],
            0.05, plane="xy", bevel=0.012, rot=(-10, 0, 0))
    m.prism(B, "Head", "Accent", (0, 1.6, 0.15), [(-0.025, 0.02), (0.025, 0.02), (0.0, 0.29)], 0.016,
            plane="xy", bevel=0.004, rot=(-10, 0, 0))
    m.box(B, "Head", "Trim", (0, 1.4, -0.235), (0.36, 0.3, 0.04), bevel=0.012, bot=(1.2, 1.0), rot=(-10, 0, 0))
    m.shrink()

    for s, side in SIDES:
        arm, elbow, hand = f"Arm_{side}", f"Elbow_{side}", f"Hand_{side}"
        # Rounded shoulders under a flat mantle, with three strips hanging off the outside.
        m.box(B, arm, "Armor", (0.44 * s, 1.14, 0), (0.26, 0.22, 0.3), bevel=0.08, seg=4, top=(0.8, 0.85))
        m.cyl(B, arm, "Trim", (0.46 * s, 1.25, 0), 0.17, 0.03, axis="y", segments=24)
        m.cyl(B, arm, "Accent", (0.46 * s, 1.272, 0), 0.1, 0.022, axis="y", segments=24)
        for z in (-0.09, 0.0, 0.09):
            m.prism(B, arm, "Trim", (0.6 * s, 1.17, z),
                    [(0.0, -0.035), (0.0, 0.035), (-0.2, 0.035), (-0.25, 0.0), (-0.2, -0.035)], 0.016,
                    plane="yz", bevel=0.004, rot=(0, 0, 8 * s))
        upper_arm(m, B, s, arm)
        gauntlet(m, B, s, elbow)
        m.ring(B, elbow, "Accent", (0.42 * s, 0.645, 0), 0.105, 0.012)
        fist(m, B, s, hand)

    for s, side in SIDES:
        knee = f"Knee_{side}"
        thigh(m, B, s, f"Leg_{side}")
        shin(m, B, s, knee)
        m.box(B, knee, "Accent", (0.15 * s, 0.22, 0.14), (0.06, 0.06, 0.02), bevel=0.008, rot=(0, 0, 45))
        foot_part(m, B, s, f"Foot_{side}")


def build_magus(m, P):
    """A battle mage: a peaked cowl over a narrow glowing visor, a long split robe, bell sleeves and a ring
    of glowing runes held off its back."""
    B = P + "Body"
    hips(m, B)
    # The robe: long panels front and back and down each side, split so the legs swing free.
    front = [(-0.13, 0.0), (0.13, 0.0), (0.12, -0.44), (0.0, -0.5), (-0.12, -0.44)]
    m.prism(B, "Hips", "Trim", (0, 0.72, 0.21), front, 0.024, plane="xy", bevel=0.006, rot=(-7, 0, 0))
    m.prism(B, "Hips", "Trim", (0, 0.72, -0.2), front, 0.024, plane="xy", bevel=0.006, rot=(7, 0, 0))
    m.box(B, "Hips", "Accent", (0, 0.5, 0.235), (0.2, 0.025, 0.012), bevel=0.004, rot=(-7, 0, 0))
    for s in (-1, 1):
        m.prism(B, "Hips", "Trim", (0.27 * s, 0.72, 0.0),
                [(-0.12, 0.0), (0.12, 0.0), (0.1, -0.4), (-0.1, -0.34)], 0.022, plane="yz", bevel=0.006,
                rot=(0, 0, 7 * s))
    m.box(B, "Hips", "Accent", (0, 0.725, 0), (0.44, 0.05, 0.32), bevel=0.014)
    m.ball(B, "Hips", "MarkShooter", (0, 0.725, 0.165), 0.03, squash=(1.0, 1.0, 0.5))

    torso(m, B)
    # A narrow breastplate under a sash, with a gem at the heart.
    m.box(B, "Chest", "Armor", (0, 1.06, 0.165), (0.38, 0.26, 0.07), bevel=0.035, seg=3, bot=(0.75, 1.0))
    m.box(B, "Chest", "Trim", (0.02, 1.04, 0.205), (0.07, 0.36, 0.02), bevel=0.006, rot=(0, 0, 32))
    m.cyl(B, "Chest", "Frame", (0, 1.1, 0.205), 0.045, 0.03, axis="z", segments=20)
    m.ball(B, "Chest", "MarkShooter", (0, 1.1, 0.222), 0.032, squash=(1.0, 1.0, 0.6))
    for s in (-1, 1):
        m.box(B, "Chest", "Armor", (0.21 * s, 1.2, 0.0), (0.15, 0.05, 0.3), bevel=0.014, rot=(0, 0, -8 * s))
    # A high collar that stands up round the back of the head.
    m.box(B, "Chest", "Trim", (0, 1.33, -0.1), (0.42, 0.2, 0.05), bevel=0.012, top=(1.15, 1.0), rot=(-12, 0, 0))
    for s in (-1, 1):
        m.box(B, "Chest", "Trim", (0.2 * s, 1.32, 0.0), (0.05, 0.18, 0.2), bevel=0.012, rot=(0, 0, -10 * s))

    # A slim pack, and the rune ring on two arms behind it.
    m.box(B, "Chest", "Trim", (0, 1.06, -0.25), (0.28, 0.28, 0.13), bevel=0.03, seg=3, top=(0.85, 0.9))
    thruster_pods(m, B)
    for s in (-1, 1):
        m.box(B, "Chest", "Frame", (0.1 * s, 1.2, -0.35), (0.025, 0.025, 0.14), bevel=0.005)
    m.ring(B, "Chest", "Frame", (0, 1.28, -0.43), 0.32, 0.014, segments=48, rot=(90, 0, 0))
    m.ring(B, "Chest", "Accent", (0, 1.28, -0.43), 0.2, 0.01, segments=40, rot=(90, 0, 0))
    for k in range(8):
        a = math.radians(k * 45 + 22.5)
        at = (0.32 * math.cos(a), 1.28 + 0.32 * math.sin(a), -0.43)
        # Lit blue, and not in the visor colour, which the game reads as the front of the mech.
        m.box(B, "Chest", "MarkShooter", at, (0.05, 0.05, 0.016), bevel=0.006, rot=(0, 0, k * 45 + 22.5 + 45))
    m.ball(B, "Chest", "MarkShooter", (0, 1.28, -0.43), 0.045)

    # The cowl: a helm under a deep hood that rises to a peak and falls back over the collar.
    m.grown(NECK, HEAD_GROWTH)
    m.box(B, "Head", "Frame", (0, 1.45, 0.0), (0.36, 0.3, 0.38), bevel=0.07, seg=4)
    m.box(B, "Head", "Armor", (0, 1.43, 0.17), (0.28, 0.16, 0.06), bevel=0.02, bot=(0.8, 0.9))
    m.box(B, "Head", "Visor", (0, 1.47, 0.19), (0.2, 0.035, 0.02), bevel=0.006)
    m.box(B, "Head", "Trim", (0, 1.5, -0.02), (0.46, 0.34, 0.46), bevel=0.1, seg=4, top=(0.75, 0.85),
          bot=(1.0, 1.0))
    m.box(B, "Head", "Trim", (0, 1.63, 0.2), (0.4, 0.06, 0.08), bevel=0.02, rot=(-18, 0, 0))
    m.prism(B, "Head", "Trim", (0, 1.62, -0.06), [(-0.15, 0.0), (0.15, 0.0), (0.05, 0.18), (-0.03, 0.3)],
            0.2, plane="xy", bevel=0.03, rot=(-24, 0, 0))
    m.box(B, "Head", "Accent", (0, 1.64, 0.235), (0.08, 0.03, 0.02), bevel=0.006, rot=(-18, 0, 0))
    m.box(B, "Head", "Trim", (0, 1.38, -0.24), (0.34, 0.3, 0.05), bevel=0.012, bot=(1.25, 1.0), rot=(-8, 0, 0))
    m.shrink()

    for s, side in SIDES:
        arm, elbow, hand = f"Arm_{side}", f"Elbow_{side}", f"Hand_{side}"
        # Round shoulders with a drape, and wide bell sleeves over the forearms.
        m.ball(B, arm, "Armor", (0.44 * s, 1.14, 0), 0.16, squash=(1.0, 0.85, 1.0))
        m.box(B, arm, "Trim", (0.47 * s, 1.08, 0), (0.08, 0.18, 0.28), bevel=0.02, bot=(0.8, 1.15),
              rot=(0, 0, 10 * s))
        m.ball(B, arm, "MarkShooter", (0.6 * s, 1.17, 0), 0.025)
        upper_arm(m, B, s, arm)
        gauntlet(m, B, s, elbow)
        m.cyl(B, elbow, "Trim", (0.42 * s, 0.7, 0), 0.115, 0.2, axis="y", radius2=0.15, segments=24)
        m.cyl(B, elbow, "Accent", (0.42 * s, 0.6, 0), 0.152, 0.025, axis="y", segments=24)
        fist(m, B, s, hand)

    for s, side in SIDES:
        knee = f"Knee_{side}"
        thigh(m, B, s, f"Leg_{side}")
        shin(m, B, s, knee)
        m.box(B, knee, "Trim", (0.15 * s, 0.25, 0.14), (0.12, 0.16, 0.025), bevel=0.008, bot=(0.6, 1.0))
        foot_part(m, B, s, f"Foot_{side}")


def build_warlock(m, P):
    """A dark caster: curled horns over a slit mask, spiked pauldrons, chains across the chest, a ragged
    long coat and a lantern burning at the hip."""
    B = P + "Body"

    def tail(at, width, length, plane, rot, point=0.0):
        """A ragged length of the coat that ends in a point. point slides the point along the hem."""
        m.prism(B, "Hips", "Trim", at,
                [(-width / 2, 0.0), (width / 2, 0.0), (width / 2, -length + 0.12), (width * point, -length),
                 (-width / 2, -length + 0.06)], 0.022, plane=plane, bevel=0.006, rot=rot)

    hips(m, B)
    # The long coat: tails down the back and the sides, open at the front.
    for x, length, point in ((-0.13, 0.62, 0.3), (0.0, 0.52, -0.2), (0.13, 0.66, 0.1)):
        tail((x, 0.73, -0.19), 0.15, length, "xy", (8, 0, 0), point)
    for s in (-1, 1):
        tail((0.27 * s, 0.73, -0.05), 0.16, 0.56, "yz", (0, 0, 8 * s), -0.3)
        tail((0.2 * s, 0.73, 0.19), 0.1, 0.36, "xy", (-6, 0, 6 * s), 0.3 * s)
    m.box(B, "Hips", "Frame", (0, 0.73, 0), (0.44, 0.05, 0.33), bevel=0.012)
    m.box(B, "Hips", "Accent", (0, 0.73, 0.168), (0.07, 0.07, 0.02), bevel=0.008)
    # The lantern at the left hip: a cage round a glowing flame, on a short chain.
    L = (-0.3, 0.52, 0.12)
    m.cyl(B, "Hips", "Frame", (L[0], 0.66, L[2]), 0.008, 0.12, axis="y", segments=8)
    m.box(B, "Hips", "Frame", (L[0], 0.6, L[2]), (0.1, 0.02, 0.1), bevel=0.006)
    m.box(B, "Hips", "Frame", (L[0], 0.44, L[2]), (0.1, 0.025, 0.1), bevel=0.006)
    for dx in (-0.04, 0.04):
        for dz in (-0.04, 0.04):
            m.box(B, "Hips", "Frame", (L[0] + dx, 0.52, L[2] + dz), (0.012, 0.15, 0.012), bevel=0.002)
    m.ball(B, "Hips", "MarkMelee", L, 0.04, squash=(1.0, 1.3, 1.0))

    torso(m, B)
    m.box(B, "Chest", "Armor", (0, 1.06, 0.17), (0.42, 0.26, 0.08), bevel=0.04, seg=3, bot=(0.8, 0.95))
    m.box(B, "Chest", "Frame", (0, 1.05, 0.215), (0.12, 0.18, 0.02), bevel=0.01, bot=(0.4, 1.0))
    m.ball(B, "Chest", "MarkMelee", (0, 1.07, 0.225), 0.026, squash=(1.0, 1.0, 0.5))
    # Two chains crossing the chest.
    for s in (-1, 1):
        for k in range(6):
            t = k / 5.0
            at = (s * (-0.17 + 0.34 * t), 1.17 - 0.22 * t, 0.222 + 0.02 * math.sin(t * math.pi))
            m.ring(B, "Chest", "Frame", at, 0.022, 0.006, segments=12, sides=6,
                   rot=(90, 0, 40 * s + (90 if k % 2 else 0)))
        m.box(B, "Chest", "Armor", (0.21 * s, 1.2, 0.0), (0.15, 0.05, 0.3), bevel=0.014, rot=(0, 0, -8 * s))
    # A pack with spines, and a standing collar of spikes behind the head.
    m.box(B, "Chest", "Trim", (0, 1.06, -0.25), (0.32, 0.28, 0.14), bevel=0.03, seg=3, top=(0.85, 0.9))
    thruster_pods(m, B)
    for k, x in enumerate((-0.14, -0.05, 0.05, 0.14)):
        tall = 0.2 if k in (1, 2) else 0.15
        m.prism(B, "Chest", "Frame", (x, 1.28, -0.16), [(-0.035, 0.0), (0.035, 0.0), (0.0, tall)], 0.025,
                plane="xy", bevel=0.005, rot=(-20, 0, -10 * x / 0.05))

    # The head: a mask with two slanted eye slits, and a pair of horns curling out, back and up.
    m.grown(NECK, HEAD_GROWTH)
    m.box(B, "Head", "Armor", (0, 1.46, -0.01), (0.38, 0.32, 0.4), bevel=0.08, seg=4, bot=(0.9, 0.92))
    m.box(B, "Head", "Frame", (0, 1.42, 0.17), (0.3, 0.22, 0.08), bevel=0.02, bot=(0.6, 0.9))
    for s in (-1, 1):
        m.box(B, "Head", "Visor", (0.065 * s, 1.47, 0.212), (0.075, 0.026, 0.02), bevel=0.005,
              rot=(0, 0, -16 * s))
    m.box(B, "Head", "Trim", (0, 1.5, 0.2), (0.035, 0.12, 0.03), bevel=0.006)
    for s in (-1, 1):
        x, y, z = 0.17 * s, 1.56, -0.02
        r = 0.05
        for k, (dx, dy, dz, tilt) in enumerate(((0.07, 0.04, -0.02, 60), (0.06, 0.08, -0.05, 30),
                                                 (0.01, 0.1, -0.06, 0), (-0.03, 0.08, -0.03, -25))):
            m.cyl(B, "Head", "Frame", (x + dx * s / 2, y + dy / 2, z + dz / 2), r, 0.1, axis="y",
                  radius2=r * 0.72, segments=12, rot=(-25 * (k > 1), 0, -tilt * s))
            x, y, z = x + dx * s, y + dy, z + dz
            r *= 0.72
    m.shrink()

    for s, side in SIDES:
        arm, elbow, hand = f"Arm_{side}", f"Elbow_{side}", f"Hand_{side}"
        # Pauldrons with three spikes along the top.
        m.box(B, arm, "Armor", (0.45 * s, 1.15, 0), (0.25, 0.2, 0.3), bevel=0.05, seg=3, top=(0.85, 0.9))
        m.box(B, arm, "Trim", (0.47 * s, 1.05, 0), (0.25, 0.04, 0.3), bevel=0.01)
        for z in (-0.09, 0.0, 0.09):
            m.prism(B, arm, "Frame", (0.47 * s, 1.24, z), [(-0.035, 0.0), (0.035, 0.0), (0.0, 0.12 - abs(z) * 0.4)],
                    0.025, plane="xy", bevel=0.005, rot=(0, 0, -18 * s))
        upper_arm(m, B, s, arm)
        gauntlet(m, B, s, elbow)
        m.box(B, elbow, "Frame", (0.53 * s, 0.68, 0), (0.03, 0.18, 0.12), bevel=0.008, bot=(1.0, 0.5))
        fist(m, B, s, hand)

    for s, side in SIDES:
        knee = f"Knee_{side}"
        thigh(m, B, s, f"Leg_{side}")
        shin(m, B, s, knee)
        m.prism(B, knee, "Frame", (0.15 * s, 0.3, 0.14), [(-0.04, 0.0), (0.04, 0.0), (0.0, 0.11)], 0.025,
                plane="xy", bevel=0.005)
        foot_part(m, B, s, f"Foot_{side}")


def bell(m, obj, bone, mat, rim, glow, centre, radius, length, up=1, tilt=0.0):
    """A bell along Y, turned tilt degrees about Z: a narrow crown that flares to a lipped mouth, with a
    glowing clapper in it. up is 1 for a bell whose mouth faces along the axis, -1 for one facing back."""
    a = math.radians(tilt)
    axis = (-math.sin(a), math.cos(a))
    rot = (0, 0, tilt) if tilt else None

    def at(t):
        return (centre[0] + axis[0] * t, centre[1] + axis[1] * t, centre[2])

    crown, mouth = radius * 0.5, radius
    m.cyl(obj, bone, mat, centre, crown if up > 0 else mouth, length, axis="y",
          radius2=mouth if up > 0 else crown, segments=24, rot=rot)
    ring_rot = (0, 0, tilt) if tilt else None
    m.ring(obj, bone, rim, at(up * length / 2), mouth, radius * 0.12, segments=28, rot=ring_rot)
    m.ring(obj, bone, rim, at(-up * length * 0.15), (crown + mouth) / 2 * 0.98, radius * 0.08, segments=24,
           rot=ring_rot)
    m.ball(obj, bone, rim, at(-up * length / 2), crown * 0.75)
    m.ball(obj, bone, glow, at(up * length * 0.42), radius * 0.38)


def build_dirge(m, P):
    """A grave keeper that tolls for the fallen: a square helm with a T slit deep in a hood, a ragged robe,
    a furnace grate behind bare ribs, a soul lantern at the hip and a hammer with a bell at each end of its
    head slung across the back."""
    B = P + "Body"

    def rag(at, width, length, plane, rot, point=0.0, bone="Hips"):
        """A ragged length of the robe that ends in a point. point slides the point along the hem."""
        m.prism(B, bone, "Trim", at,
                [(-width / 2, 0.0), (width / 2, 0.0), (width / 2, -length + 0.12), (width * point, -length),
                 (-width / 2, -length + 0.07)], 0.022, plane=plane, bevel=0.006, rot=rot)

    hips(m, B)
    # The robe: long ragged lengths down the back and the sides, split at the front over a hanging tabard.
    for x, length, point in ((-0.15, 0.6, 0.3), (-0.05, 0.68, -0.2), (0.05, 0.62, 0.2), (0.15, 0.66, -0.3)):
        rag((x, 0.74, -0.2), 0.12, length, "xy", (8, 0, 0), point)
    for s in (-1, 1):
        rag((0.28 * s, 0.74, -0.06), 0.15, 0.6, "yz", (0, 0, 8 * s), -0.3)
        rag((0.28 * s, 0.74, 0.09), 0.13, 0.5, "yz", (0, 0, 8 * s), 0.3)
        rag((0.19 * s, 0.74, 0.2), 0.1, 0.42, "xy", (-7, 0, 6 * s), 0.3 * s)
    rag((0, 0.72, 0.215), 0.09, 0.5, "xy", (-6, 0, 0))
    m.box(B, "Hips", "Frame", (0, 0.735, 0), (0.45, 0.06, 0.34), bevel=0.014)
    m.box(B, "Hips", "Accent", (0, 0.735, 0.174), (0.08, 0.08, 0.02), bevel=0.008, rot=(0, 0, 45))
    # The soul lantern at the left hip: a cage round a pale flame, hung from the belt on a short chain.
    L = (-0.3, 0.5, 0.13)
    m.cyl(B, "Hips", "Frame", (L[0], 0.65, L[2]), 0.008, 0.14, axis="y", segments=8)
    m.cyl(B, "Hips", "Accent", (L[0], 0.585, L[2]), 0.03, 0.05, axis="y", radius2=0.012, segments=12)
    m.box(B, "Hips", "Frame", (L[0], 0.565, L[2]), (0.1, 0.02, 0.1), bevel=0.006)
    m.box(B, "Hips", "Frame", (L[0], 0.425, L[2]), (0.11, 0.025, 0.11), bevel=0.006)
    for dx in (-0.042, 0.042):
        for dz in (-0.042, 0.042):
            m.box(B, "Hips", "Frame", (L[0] + dx, 0.495, L[2] + dz), (0.012, 0.13, 0.012), bevel=0.002)
    m.ball(B, "Hips", "MarkSupport", L, 0.038, squash=(1.0, 1.35, 1.0))

    torso(m, B)
    # A breastplate with a furnace grate glowing through its middle, behind four bare ribs a side.
    m.box(B, "Chest", "Armor", (0, 1.06, 0.165), (0.46, 0.27, 0.1), bevel=0.045, seg=3, bot=(0.8, 0.9))
    m.box(B, "Chest", "Frame", (0, 1.04, 0.222), (0.3, 0.2, 0.03), bevel=0.012, bot=(0.7, 1.0))
    for row in range(5):
        m.box(B, "Chest", "Visor", (0, 0.97 + row * 0.036, 0.236), (0.22 - abs(row - 2) * 0.02, 0.012, 0.01),
              bevel=0.003)
    m.box(B, "Chest", "Accent", (0, 1.04, 0.25), (0.04, 0.23, 0.03), bevel=0.008)
    for s in (-1, 1):
        for k in range(4):
            wide = 0.1 + 0.02 * k
            m.box(B, "Chest", "Accent", ((0.025 + wide / 2) * s, 0.965 + 0.048 * k, 0.252), (wide, 0.022, 0.024),
                  bevel=0.008, rot=(0, 0, -15 * s))
        m.box(B, "Chest", "Armor", (0.21 * s, 1.2, 0.0), (0.15, 0.05, 0.3), bevel=0.014, rot=(0, 0, -8 * s))
    # A mantle over the shoulders, ragged down the back, over a slim pack.
    m.box(B, "Chest", "Trim", (0, 1.06, -0.25), (0.32, 0.28, 0.14), bevel=0.03, seg=3, top=(0.85, 0.9))
    thruster_pods(m, B)
    m.box(B, "Chest", "Trim", (0, 1.215, -0.03), (0.6, 0.07, 0.38), bevel=0.025, top=(0.75, 0.8))
    for i, (length, point) in enumerate(((0.5, 0.3), (0.62, -0.25), (0.56, 0.2), (0.64, -0.3))):
        k = i - 1.5
        rag((0.15 * k, 1.2, -0.22 + 0.012 * k * k), 0.17, length, "xy", (9, -6 * k, 0), point, bone="Chest")

    # The knell hammer on the back, put away while it is in the hand: the haft leans over the left shoulder
    # and the head, a bell at each end, stands over the right one.
    H = P + "Bell"
    centre, lean = (0.0, 0.98, -0.52), (0, 0, 28)
    m.cyl(H, "Chest", "Frame", centre, 0.03, 1.25, axis="y", segments=12, rot=lean)
    top = (-math.sin(math.radians(28)) * 0.62, 0.98 + math.cos(math.radians(28)) * 0.62, -0.52)
    m.box(H, "Chest", "Frame", top, (0.12, 0.12, 0.14), bevel=0.02, rot=lean)
    for up in (-1, 1):
        a = math.radians(28)
        off = (math.cos(a) * 0.15 * up, math.sin(a) * 0.15 * up)
        bell(m, H, "Chest", "Accent", "Trim", "MarkSupport", (top[0] + off[0], top[1] + off[1], top[2]), 0.11,
             0.17, up=up, tilt=28 - 90)

    # A great helm with a glowing T slit, deep in a hood that rises to a point.
    m.grown(NECK, HEAD_GROWTH)
    m.box(B, "Head", "Armor", (0, 1.46, 0.02), (0.38, 0.34, 0.38), bevel=0.035, seg=2, top=(0.92, 0.92))
    m.box(B, "Head", "Frame", (0, 1.48, 0.212), (0.27, 0.05, 0.02), bevel=0.006)
    m.box(B, "Head", "Visor", (0, 1.48, 0.221), (0.23, 0.022, 0.01), bevel=0.003)
    m.box(B, "Head", "Frame", (0, 1.415, 0.212), (0.05, 0.12, 0.02), bevel=0.006)
    m.box(B, "Head", "Visor", (0, 1.42, 0.221), (0.018, 0.09, 0.01), bevel=0.003)
    for s in (-1, 1):
        for k in range(3):
            m.cyl(B, "Head", "Frame", (0.08 * s, 1.34 + k * 0.032, 0.212), 0.01, 0.02, axis="z", segments=10,
                  bevel=0.0)
    m.box(B, "Head", "Accent", (0, 1.555, 0.2), (0.3, 0.03, 0.03), bevel=0.008)
    C = P + "Body"
    m.box(C, "Head", "Trim", (0, 1.5, -0.07), (0.5, 0.44, 0.42), bevel=0.11, seg=4, bot=(0.92, 0.92))
    m.box(C, "Head", "Trim", (0, 1.68, 0.13), (0.44, 0.075, 0.24), bevel=0.03, top=(0.7, 0.8), rot=(14, 0, 0))
    m.prism(C, "Head", "Trim", (0, 1.71, 0.19), [(-0.1, 0.0), (0.1, 0.0), (0.0, 0.12)], 0.05, plane="xz",
            bevel=0.012, rot=(14, 0, 0))
    m.prism(C, "Head", "Trim", (0, 1.7, -0.12), [(-0.14, 0.0), (0.14, 0.0), (0.03, 0.2)], 0.2, plane="xy",
            bevel=0.03, rot=(-22, 0, 0))
    for s in (-1, 1):
        m.box(C, "Head", "Trim", (0.222 * s, 1.47, 0.12), (0.065, 0.38, 0.16), bevel=0.025, bot=(1.0, 0.7))
        m.box(C, "Head", "Accent", (0.252 * s, 1.47, 0.12), (0.012, 0.34, 0.1), bevel=0.004, bot=(1.0, 0.7))
    m.box(C, "Head", "Trim", (0, 1.41, -0.27), (0.28, 0.28, 0.12), bevel=0.04, bot=(0.3, 0.4), rot=(-16, 0, 0))
    m.shrink()

    for s, side in SIDES:
        arm, elbow, hand = f"Arm_{side}", f"Elbow_{side}", f"Hand_{side}"
        # Square pauldrons under a cloth drape, over three lames, each with a bell charm hanging off the front.
        m.box(B, arm, "Armor", (0.45 * s, 1.15, 0), (0.3, 0.24, 0.34), bevel=0.04, seg=3, top=(0.8, 0.85))
        m.box(B, arm, "Trim", (0.46 * s, 1.24, -0.02), (0.32, 0.07, 0.36), bevel=0.025, top=(0.8, 0.85))
        rag((0.58 * s, 1.18, -0.02), 0.26, 0.28, "yz", (0, 0, 12 * s), 0.2 * s, bone=arm)
        for k in range(3):
            m.box(B, arm, "Frame", ((0.5 + 0.022 * k) * s, 1.03 - k * 0.05, 0), (0.2, 0.045, 0.32 - 0.02 * k),
                  bevel=0.01, rot=(0, 0, -22 * s))
        m.cyl(B, arm, "Frame", (0.5 * s, 1.08, 0.19), 0.006, 0.08, axis="y", segments=6)
        bell(m, B, arm, "Accent", "Frame", "MarkSupport", (0.5 * s, 1.02, 0.19), 0.035, 0.05, up=-1)
        upper_arm(m, B, s, arm)
        gauntlet(m, B, s, elbow)
        m.box(B, elbow, "Trim", (0.42 * s, 0.77, 0), (0.21, 0.08, 0.22), bevel=0.02)
        fist(m, B, s, hand)

    for s, side in SIDES:
        knee = f"Knee_{side}"
        thigh(m, B, s, f"Leg_{side}")
        shin(m, B, s, knee)
        # Tall greaves with a diamond stud over each knee.
        m.box(B, knee, "Armor", (0.15 * s, 0.33, 0.15), (0.15, 0.12, 0.05), bevel=0.02, rot=(-10, 0, 0))
        m.box(B, knee, "Accent", (0.15 * s, 0.335, 0.18), (0.05, 0.05, 0.02), bevel=0.006, rot=(0, 0, 45))
        foot_part(m, B, s, f"Foot_{side}")


# The bodies a mech can wear. The name is put in front of the names of that body's meshes, the standard
# body has none.
BODIES = (
    ("", "Vanguard", build_vanguard),
    ("Nocturne_", "Nocturne", build_nocturne),
    ("Seraph_", "Seraph", build_seraph),
    ("Reaper_", "Reaper", build_reaper),
    ("Ironclad_", "Ironclad", build_ironclad),
    ("Oracle_", "Oracle", build_oracle),
    ("Magus_", "Magus", build_magus),
    ("Warlock_", "Warlock", build_warlock),
    ("Dirge_", "Dirge", build_dirge),
)


# ---- Turning the parts into Blender objects ----

# ---- Gear: guns, sword hilts and type gear. Shared by every body. ----

GEAR = ("Rifle", "Sniper", "Bazooka", "Jammer", "Shotgun", "MissilePod", "HealGun", "ShieldGun", "ArcaneStaff", "HexStaff",
        "BeamGun", "HiltLong", "HiltShort",
        "HiltChain", "Scythe", "Hammer", "Knell", "MarkMelee", "MarkShooter", "MarkSupport")


def build_gear(m):
    """The guns lie along the right forearm with the grip in the fist, so raising the arm points them
    forward: down the forearm is the gun's front, the front of the forearm is the gun's top."""
    E = "Elbow_R"

    def g(along, up, side=0.0):
        """A point by the right forearm: along it from the elbow (negative is toward the muzzle), and up
        from it."""
        return (0.42 + side, 0.82 + along, up)

    def grip(obj):
        m.box(obj, E, "Frame", g(-0.31, 0.105), (0.05, 0.075, 0.1), bevel=0.012)

    # Rifle: a boxy receiver with a stock, a magazine, a shrouded barrel and a sight rail.
    grip("Rifle")
    m.box("Rifle", E, "Frame", g(-0.36, 0.19), (0.08, 0.38, 0.1), bevel=0.018)
    m.box("Rifle", E, "Trim", g(-0.12, 0.185), (0.06, 0.13, 0.085), bevel=0.016, top=(0.8, 0.8))
    m.box("Rifle", E, "Armor", g(-0.6, 0.185), (0.092, 0.15, 0.112), bevel=0.02)
    m.cyl("Rifle", E, "Frame", g(-0.75, 0.19), 0.02, 0.2, axis="y")
    m.cyl("Rifle", E, "Accent", g(-0.86, 0.19), 0.03, 0.05, axis="y")
    m.box("Rifle", E, "Trim", g(-0.46, 0.115), (0.05, 0.1, 0.075), bevel=0.012)
    m.box("Rifle", E, "Accent", g(-0.33, 0.252), (0.035, 0.18, 0.03), bevel=0.008)
    m.box("Rifle", E, "Frame", g(-0.27, 0.275), (0.02, 0.03, 0.03), bevel=0.004)
    m.box("Rifle", E, "Frame", g(-0.4, 0.275), (0.02, 0.02, 0.03), bevel=0.004)

    # Sniper: slim, with a long barrel, a muzzle brake and a scope.
    grip("Sniper")
    m.box("Sniper", E, "Frame", g(-0.34, 0.19), (0.07, 0.4, 0.09), bevel=0.016)
    m.box("Sniper", E, "Trim", g(-0.07, 0.18), (0.055, 0.17, 0.11), bevel=0.018, top=(0.8, 0.7))
    m.box("Sniper", E, "Armor", g(-0.6, 0.19), (0.06, 0.14, 0.07), bevel=0.014)
    m.cyl("Sniper", E, "Frame", g(-0.9, 0.19), 0.016, 0.5, axis="y")
    m.box("Sniper", E, "Accent", g(-1.17, 0.19), (0.065, 0.08, 0.045), bevel=0.01)
    m.cyl("Sniper", E, "Trim", g(-0.36, 0.275), 0.03, 0.26, axis="y")
    m.cyl("Sniper", E, "Trim", g(-0.5, 0.275), 0.038, 0.04, axis="y")
    m.cyl("Sniper", E, "Visor", g(-0.525, 0.275), 0.03, 0.012, axis="y", bevel=0.0)
    for along in (-0.28, -0.44):
        m.box("Sniper", E, "Frame", g(along, 0.24), (0.03, 0.03, 0.03), bevel=0.006)

    # Bazooka: a fat tube that reaches back past the elbow, with a flared mouth and the warhead showing.
    grip("Bazooka")
    m.box("Bazooka", E, "Frame", g(-0.31, 0.15), (0.06, 0.1, 0.06), bevel=0.012)
    m.cyl("Bazooka", E, "Armor", g(-0.3, 0.24), 0.085, 0.9, axis="y", segments=24)
    m.cyl("Bazooka", E, "Accent", g(-0.76, 0.24), 0.112, 0.08, axis="y", radius2=0.09, segments=24)
    m.cyl("Bazooka", E, "Frame", g(0.15, 0.24), 0.09, 0.07, axis="y", radius2=0.108, segments=24)
    for along in (-0.2, -0.52):
        m.cyl("Bazooka", E, "Trim", g(along, 0.24), 0.093, 0.05, axis="y", segments=24)
    m.cyl("Bazooka", E, "Trim", g(-0.84, 0.24), 0.012, 0.1, axis="y", radius2=0.06, segments=16, bevel=0.0)
    m.box("Bazooka", E, "Trim", g(-0.42, 0.345), (0.04, 0.12, 0.05), bevel=0.01)
    m.box("Bazooka", E, "Visor", g(-0.42, 0.375), (0.03, 0.06, 0.02), bevel=0.004)

    # Jammer: a stubby emitter with two prongs around a glowing core.
    grip("Jammer")
    m.box("Jammer", E, "Frame", g(-0.34, 0.19), (0.1, 0.3, 0.12), bevel=0.022)
    m.box("Jammer", E, "Armor", g(-0.3, 0.262), (0.07, 0.16, 0.03), bevel=0.01)
    m.ring("Jammer", E, "Accent", g(-0.51, 0.19), 0.075, 0.016)
    for side in (-0.045, 0.045):
        m.box("Jammer", E, "Trim", g(-0.64, 0.19, side), (0.03, 0.28, 0.05), bevel=0.008, bot=(0.5, 0.5))
    m.cyl("Jammer", E, "MarkSupport", g(-0.6, 0.19), 0.02, 0.16, axis="y", segments=12)
    m.ball("Jammer", E, "MarkSupport", g(-0.5, 0.19), 0.034)

    # The characters' own guns. Vanguard's shotgun: a short double barrel over a pump, with a heavy stock.
    grip("Shotgun")
    m.box("Shotgun", E, "Frame", g(-0.36, 0.19), (0.1, 0.34, 0.12), bevel=0.02)
    m.box("Shotgun", E, "Armor", g(-0.12, 0.18), (0.085, 0.16, 0.13), bevel=0.02, top=(0.85, 0.8))
    for side in (-0.026, 0.026):
        m.cyl("Shotgun", E, "Frame", g(-0.74, 0.205, side), 0.024, 0.46, axis="y", segments=16)
        m.cyl("Shotgun", E, "Trim", g(-0.96, 0.205, side), 0.03, 0.04, axis="y", segments=16)
    m.box("Shotgun", E, "Accent", g(-0.66, 0.145), (0.07, 0.2, 0.06), bevel=0.014)
    for along in (-0.6, -0.66, -0.72):
        m.box("Shotgun", E, "Trim", g(along, 0.112), (0.075, 0.018, 0.012), bevel=0.003)
    m.box("Shotgun", E, "Accent", g(-0.36, 0.255), (0.03, 0.22, 0.025), bevel=0.006)
    m.box("Shotgun", E, "Trim", g(-0.36, 0.19, 0.052), (0.008, 0.16, 0.06), bevel=0.002)

    # Nocturne's missile pod: a squat box of four tubes, each with a glowing warhead inside, and a sight.
    grip("MissilePod")
    m.box("MissilePod", E, "Armor", g(-0.43, 0.24), (0.2, 0.48, 0.2), bevel=0.026, seg=3)
    m.box("MissilePod", E, "Frame", g(-0.43, 0.24), (0.21, 0.06, 0.21), bevel=0.01)
    m.box("MissilePod", E, "Frame", g(-0.67, 0.24), (0.21, 0.03, 0.21), bevel=0.008)
    for side in (-0.05, 0.05):
        for up in (0.19, 0.29):
            m.cyl("MissilePod", E, "Frame", g(-0.69, up, side), 0.036, 0.04, axis="y", segments=16)
            m.cyl("MissilePod", E, "MarkMelee", g(-0.7, up, side), 0.024, 0.02, axis="y", segments=12, bevel=0.0)
    m.box("MissilePod", E, "Trim", g(-0.3, 0.36), (0.05, 0.16, 0.05), bevel=0.012)
    m.box("MissilePod", E, "Visor", g(-0.36, 0.38), (0.035, 0.03, 0.02), bevel=0.004)
    for side in (-0.105, 0.105):
        m.box("MissilePod", E, "Trim", g(-0.43, 0.24, side), (0.012, 0.3, 0.12), bevel=0.003)

    # Seraph's heal gun: a smooth white body, a nozzle ringed in green light and a glowing cell on top.
    grip("HealGun")
    m.box("HealGun", E, "Armor", g(-0.34, 0.19), (0.1, 0.32, 0.13), bevel=0.035, seg=3)
    m.cyl("HealGun", E, "Frame", g(-0.62, 0.19), 0.03, 0.24, axis="y", segments=16)
    m.cyl("HealGun", E, "Armor", g(-0.76, 0.19), 0.04, 0.05, axis="y", radius2=0.03, segments=16)
    for along in (-0.56, -0.68):
        m.ring("HealGun", E, "MarkSupport", g(along, 0.19), 0.048, 0.011)
    m.cyl("HealGun", E, "MarkSupport", g(-0.32, 0.278), 0.028, 0.18, axis="y", segments=12)
    m.box("HealGun", E, "Trim", g(-0.32, 0.262), (0.07, 0.2, 0.02), bevel=0.006)
    m.box("HealGun", E, "Trim", g(-0.2, 0.19, 0.052), (0.008, 0.1, 0.08), bevel=0.002)

    # Oracle's shield projector: a squat emitter, a narrow neck and a wide dish at the mouth, lit in blue.
    grip("ShieldGun")
    m.box("ShieldGun", E, "Frame", g(-0.34, 0.19), (0.11, 0.3, 0.13), bevel=0.025)
    m.box("ShieldGun", E, "Armor", g(-0.3, 0.27), (0.08, 0.2, 0.04), bevel=0.012)
    m.box("ShieldGun", E, "MarkShooter", g(-0.3, 0.292), (0.05, 0.14, 0.01), bevel=0.003)
    m.cyl("ShieldGun", E, "Frame", g(-0.53, 0.19), 0.045, 0.08, axis="y", segments=16)
    m.cyl("ShieldGun", E, "Armor", g(-0.6, 0.19), 0.12, 0.035, axis="y", segments=28)
    m.ring("ShieldGun", E, "MarkShooter", g(-0.622, 0.19), 0.095, 0.012)
    m.ball("ShieldGun", E, "MarkShooter", g(-0.62, 0.19), 0.04)
    m.box("ShieldGun", E, "Trim", g(-0.22, 0.19, 0.058), (0.008, 0.1, 0.08), bevel=0.002)

    # Beam cannon: a heavy receiver over a capacitor pack, a long barrel girdled by three glowing coils, and a
    # flared emitter with a lens at the mouth. The coils and the lens are lit in blue.
    grip("BeamGun")
    m.box("BeamGun", E, "Frame", g(-0.34, 0.19), (0.085, 0.36, 0.11), bevel=0.02)
    m.box("BeamGun", E, "Armor", g(-0.43, 0.105), (0.075, 0.22, 0.06), bevel=0.014)
    m.box("BeamGun", E, "MarkShooter", g(-0.43, 0.105, 0.039), (0.006, 0.16, 0.025), bevel=0.002)
    m.box("BeamGun", E, "Trim", g(-0.3, 0.27), (0.024, 0.24, 0.05), bevel=0.006)
    m.cyl("BeamGun", E, "Frame", g(-0.78, 0.19), 0.032, 0.5, axis="y", segments=16)
    for along in (-0.62, -0.74, -0.86):
        m.ring("BeamGun", E, "MarkShooter", g(along, 0.19), 0.047, 0.012)
    m.cyl("BeamGun", E, "Armor", g(-1.05, 0.19), 0.06, 0.07, axis="y", radius2=0.04, segments=20)
    m.ball("BeamGun", E, "MarkShooter", g(-1.085, 0.19), 0.03)

    # The mages' staffs, held through the fist and pointed down the forearm like a lance. Magus's arcane
    # staff: a straight shaft with a ring at its head round a floating crystal, held by two prongs.
    up = 0.12
    m.cyl("ArcaneStaff", E, "Frame", g(-0.38, up), 0.022, 1.3, axis="y", segments=12)
    m.cyl("ArcaneStaff", E, "Trim", g(0.28, up), 0.032, 0.06, axis="y", segments=12, radius2=0.02)
    for along in (-0.15, -0.45, -0.85):
        m.cyl("ArcaneStaff", E, "Accent", g(along, up), 0.03, 0.03, axis="y", segments=12)
    m.cyl("ArcaneStaff", E, "Trim", g(-1.02, up), 0.03, 0.06, axis="y", radius2=0.045, segments=12)
    for side in (-1, 1):
        m.box("ArcaneStaff", E, "Trim", g(-1.12, up, 0.06 * side), (0.018, 0.16, 0.03), bevel=0.005,
              rot=(0, 0, -14 * side))
    m.ring("ArcaneStaff", E, "Accent", g(-1.17, up), 0.1, 0.013, segments=32, rot=(0, 0, 90))
    m.ball("ArcaneStaff", E, "MarkShooter", g(-1.17, up), 0.05, squash=(0.8, 1.6, 0.8))

    # Warlock's hex staff: a dark shaft wound with bands, ending in a hooked crook with an orb hanging in it.
    m.cyl("HexStaff", E, "Frame", g(-0.38, up), 0.024, 1.3, axis="y", segments=10)
    m.cyl("HexStaff", E, "Frame", g(0.28, up), 0.035, 0.05, axis="y", segments=10, radius2=0.015)
    for along in (-0.1, -0.25, -0.6, -0.95):
        m.cyl("HexStaff", E, "Trim", g(along, up), 0.031, 0.025, axis="y", segments=10)
    m.box("HexStaff", E, "Frame", g(-1.07, up + 0.05), (0.035, 0.05, 0.12), bevel=0.01, rot=(30, 0, 0))
    m.box("HexStaff", E, "Frame", g(-1.13, up + 0.13), (0.035, 0.14, 0.035), bevel=0.01, rot=(-20, 0, 0))
    m.box("HexStaff", E, "Frame", g(-1.0, up + 0.17), (0.035, 0.035, 0.1), bevel=0.01, rot=(20, 0, 0))
    m.prism("HexStaff", E, "Trim", g(-1.17, up + 0.2), [(-0.02, 0.0), (0.02, 0.0), (0.0, 0.09)], 0.02,
            plane="yz", bevel=0.004, rot=(0, 0, 0))
    m.cyl("HexStaff", E, "Frame", g(-1.0, up + 0.1), 0.004, 0.08, axis="z", segments=6)
    m.ball("HexStaff", E, "MarkMelee", g(-1.0, up + 0.05), 0.045)

    # Sword hilts, gripped in the right fist the way a sword is: the handle runs through the closed hand
    # from back to front, so with the arm hanging the blade points ahead. They follow the hand joint, which
    # is the wrist that swings the blade. The beam itself is lit up by the game, from the front of the emitter.
    H = "Hand_R"

    def h(along, up=0.0):
        """A point on the line through the right fist: along it toward the blade, and up from it."""
        return (0.42, 0.515 + up, along)

    for obj, guard in (("HiltLong", 0.06), ("HiltShort", 0.045)):
        m.cyl(obj, H, "Frame", h(0.0), 0.028, 0.2, axis="z", segments=12)
        m.ball(obj, H, "Accent", h(-0.11), 0.036)
        m.cyl(obj, H, "Trim", h(0.105), guard, 0.03, axis="z", segments=16)
        m.cyl(obj, H, "Accent", h(0.14), 0.04, 0.05, axis="z", radius2=0.03, segments=16)
    m.box("HiltLong", H, "Trim", h(0.105), (0.05, 0.19, 0.022), bevel=0.008)

    # The grip of the chain blade: a thicker handle with a knuckle guard under the fist, a wide collar the
    # blade docks on, and a ring at the back that the chain runs from.
    m.cyl("HiltChain", H, "Frame", h(0.0), 0.032, 0.2, axis="z", segments=12)
    m.cyl("HiltChain", H, "Trim", h(0.1), 0.05, 0.034, axis="z", segments=16)
    m.box("HiltChain", H, "Accent", h(0.135), (0.2, 0.06, 0.05), bevel=0.012)
    m.box("HiltChain", H, "Trim", h(0.0, -0.075), (0.03, 0.022, 0.2), bevel=0.008)
    m.box("HiltChain", H, "Trim", h(0.095, -0.04), (0.03, 0.07, 0.022), bevel=0.008)
    m.box("HiltChain", H, "Trim", h(-0.095, -0.04), (0.03, 0.07, 0.022), bevel=0.008)
    m.cyl("HiltChain", H, "Frame", h(-0.13), 0.045, 0.022, axis="x", segments=16)
    m.ball("HiltChain", H, "Accent", h(-0.13), 0.024)

    # Reaper's scythe: a long shaft through the fist with a pommel behind it, and at the top a curved blade
    # that lies flat, sticking out to the left with its edge facing the wielder. The edge glows.
    TOP = 2.6
    m.cyl("Scythe", H, "Frame", h((TOP - 0.62) / 2), 0.03, TOP + 0.62, axis="z", segments=12)
    m.ball("Scythe", H, "Accent", h(-0.66), 0.045)
    for along in (-0.56, 0.12, 1.1):
        m.cyl("Scythe", H, "Trim", h(along), 0.038, 0.05, axis="z", segments=12)
    m.box("Scythe", H, "Trim", h(TOP), (0.12, 0.1, 0.13), bevel=0.016)
    m.ball("Scythe", H, "Accent", h(TOP + 0.08), 0.035)

    def arc(r, a):
        """A point of the blade, in the flat of the blade: a circle round a centre behind the top of the shaft."""
        a = math.radians(a)
        return (r * math.cos(a), -1.0 + r * math.sin(a))

    steps, start, end = 9, 90.0, 158.0
    for i in range(steps):
        t0, t1 = i / steps, (i + 1) / steps
        a0, a1 = start + (end - start) * t0, start + (end - start) * t1
        w0, w1 = 0.26 * (1 - t0), 0.26 * (1 - t1)
        body = [arc(1.0 - w0, a0), arc(1.0, a0), arc(1.0, a1)]
        if w1 > 1e-6:
            body.append(arc(1.0 - w1, a1))
        m.prism("Scythe", H, "Frame", h(TOP), body, 0.03, plane="xz", bevel=0.004, seg=1)
        # The edge: a thinner strip along the inside of the curve that stands a little proud of it.
        edge = [arc(1.0 - w0 - 0.025, a0), arc(1.0 - w0 + 0.02, a0), arc(1.0 - w1 + 0.02, a1), arc(1.0 - w1 - 0.025, a1)]
        m.prism("Scythe", H, "Visor", h(TOP), edge, 0.014, plane="xz", bevel=0.0, seg=1)

    # Ironclad's quake hammer: a thick haft through the fist, and a heavy block of a head across it whose two
    # striking faces glow.
    HT = 1.75
    m.cyl("Hammer", H, "Frame", h((HT - 0.5) / 2), 0.035, HT + 0.5, axis="z", segments=14)
    m.ball("Hammer", H, "Accent", h(-0.54), 0.05)
    for along in (-0.42, 0.15, 0.9):
        m.cyl("Hammer", H, "Trim", h(along), 0.045, 0.05, axis="z", segments=14)
    m.box("Hammer", H, "Armor", h(HT), (0.26, 0.5, 0.28), bevel=0.035, seg=3)
    m.box("Hammer", H, "Frame", h(HT), (0.28, 0.1, 0.3), bevel=0.012)
    for up in (-1, 1):
        m.box("Hammer", H, "Trim", h(HT, 0.24 * up), (0.3, 0.035, 0.32), bevel=0.01)
        m.box("Hammer", H, "MarkMelee", h(HT, 0.262 * up), (0.19, 0.012, 0.21), bevel=0.003)
    m.cyl("Hammer", H, "Frame", h(HT + 0.18), 0.04, 0.1, axis="z", radius2=0.012, segments=12)

    # Dirge's knell hammer: a haft through the fist, and across its end a collar with a bell on either side,
    # mouths turned out, each with a glowing clapper. It strikes with the rim of a bell.
    KT = 1.6
    m.cyl("Knell", H, "Frame", h((KT - 0.45) / 2), 0.032, KT + 0.45, axis="z", segments=14)
    m.ball("Knell", H, "Accent", h(-0.5), 0.05)
    for along in (-0.4, 0.15, 0.85):
        m.cyl("Knell", H, "Trim", h(along), 0.044, 0.05, axis="z", segments=14)
    m.box("Knell", H, "Frame", h(KT), (0.14, 0.14, 0.16), bevel=0.02)
    m.box("Knell", H, "Trim", h(KT), (0.16, 0.05, 0.18), bevel=0.01)
    for up in (-1, 1):
        bell(m, "Knell", H, "Accent", "Trim", "MarkSupport", h(KT, 0.2 * up), 0.17, 0.26, up=up)
    m.cyl("Knell", H, "Frame", h(KT + 0.12), 0.035, 0.09, axis="z", radius2=0.012, segments=12)

    # Type gear. Every type has a gem in its colour on the chest plate and its own gear on the backpack:
    # crossed blade racks for melee, sensor pods and a range finder for the shooter, a radar dish for support.
    C = "Chest"

    def c(x, y, z):
        return (x, 0.76 + y, z)

    for obj in ("MarkMelee", "MarkShooter", "MarkSupport"):
        m.box(obj, C, obj, c(0, 0.31, 0.236), (0.1, 0.1, 0.03), bevel=0.012, rot=(0, 0, 45))
        m.box(obj, C, "Frame", c(0, 0.31, 0.226), (0.135, 0.135, 0.02), bevel=0.008, rot=(0, 0, 45))

    for s, _ in SIDES:
        lean = (0, 0, -26 * s)
        m.box("MarkMelee", C, "Frame", c(0.2 * s, 0.44, -0.4), (0.085, 0.62, 0.07), bevel=0.016, rot=lean,
              top=(0.6, 1.0))
        m.box("MarkMelee", C, "MarkMelee", c(0.2 * s, 0.44, -0.445), (0.05, 0.54, 0.03), bevel=0.008, rot=lean)
        m.box("MarkMelee", C, "Trim", c(0.2 * s, 0.44, -0.4), (0.11, 0.07, 0.09), bevel=0.012, rot=lean)

        m.box("MarkShooter", C, "Trim", c(0.29 * s, 0.36, -0.3), (0.14, 0.3, 0.2), bevel=0.03, seg=3)
        m.box("MarkShooter", C, "Frame", c(0.29 * s, 0.3, -0.3), (0.15, 0.05, 0.21), bevel=0.01)
        m.cyl("MarkShooter", C, "MarkShooter", c(0.29 * s, 0.52, -0.3), 0.05, 0.03, axis="y")
    m.cyl("MarkShooter", C, "Frame", c(0.13, 0.66, -0.3), 0.016, 0.36, axis="y", segments=10)
    m.ball("MarkShooter", C, "MarkShooter", c(0.13, 0.86, -0.3), 0.034)

    # The dish stands off the back of the pack, clear of the big head.
    tilt = (-34, 0, 0)
    m.cyl("MarkSupport", C, "Frame", c(0, 0.5, -0.47), 0.02, 0.3, axis="y", segments=10)
    m.box("MarkSupport", C, "Trim", c(0, 0.36, -0.44), (0.1, 0.08, 0.1), bevel=0.016)
    m.cyl("MarkSupport", C, "Armor", c(0, 0.68, -0.5), 0.08, 0.06, axis="y", radius2=0.2, segments=24,
          bevel=0.004, rot=tilt)
    m.ring("MarkSupport", C, "MarkSupport", c(0, 0.706, -0.518), 0.185, 0.012, rot=tilt)
    m.cyl("MarkSupport", C, "Frame", c(0, 0.738, -0.539), 0.01, 0.12, axis="y", segments=8, bevel=0.0, rot=tilt)
    m.ball("MarkSupport", C, "MarkSupport", c(0, 0.783, -0.57), 0.022)


def make_materials():
    made = {}
    for name, (colour, metallic, roughness, glow) in MATERIALS.items():
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        shader = mat.node_tree.nodes.get("Principled BSDF")
        shader.inputs["Base Color"].default_value = (*colour, 1.0)
        shader.inputs["Metallic"].default_value = metallic
        shader.inputs["Roughness"].default_value = roughness
        if glow > 0:
            shader.inputs["Emission Color"].default_value = (*colour, 1.0)
            shader.inputs["Emission Strength"].default_value = glow
        mat.diffuse_color = (*colour, 1.0)
        made[name] = mat
    return made


def make_armature():
    data = bpy.data.armatures.new("SdMechRig")
    rig = bpy.data.objects.new("SdMech", data)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    made = {}
    for name, (parent, position) in BONES.items():
        bone = data.edit_bones.new(name)
        bone.head = to_blender(position)
        # Every bone stands straight up with no roll, so in the game every joint's axes line up with the
        # mech's own and a joint at rest has no rotation.
        bone.tail = bone.head + Vector((0, 0, 0.1))
        bone.roll = 0.0
        if parent:
            bone.parent = made[parent]
        made[name] = bone
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def make_object(name, pieces, materials, rig, collection):
    bm = bmesh.new()
    # Which bones each vertex follows, in the order the vertices are made.
    owner = []
    for verts, faces, bone in pieces:
        made = [bm.verts.new(v) for v in verts]
        owner.extend(bone if isinstance(bone, list) else [{bone: 1.0}] * len(made))
        for face in faces:
            bm.faces.new([made[i] for i in face]).smooth = True
    bm.normal_update()
    # Bevels shade smooth, real corners stay crisp.
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(38):
            e.smooth = False

    # One UV island per face direction is enough for flat paint and keeps importers quiet.
    uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        n = f.normal
        axis = max(range(3), key=lambda i: abs(n[i]))
        a, b = [i for i in range(3) if i != axis]
        for loop in f.loops:
            loop[uv].uv = (loop.vert.co[a], loop.vert.co[b])

    mesh = bpy.data.meshes.new(name)
    bm.verts.index_update()
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(materials[name.rsplit("_", 1)[1]])

    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    # Hard surface: every vertex belongs wholly to one bone, so plates never bend. Only cloth is shared out.
    groups = {}
    for index, weights in enumerate(owner):
        for bone, weight in weights.items():
            if bone not in groups:
                groups[bone] = obj.vertex_groups.new(name=bone)
            groups[bone].add([index], weight, "REPLACE")

    # Shade by the big flat faces, so the narrow bevels catch the light without bending the panels.
    weighted = obj.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
    weighted.keep_sharp = True
    weighted.weight = 80
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=weighted.name)

    obj.parent = rig
    modifier = obj.modifiers.new("Armature", "ARMATURE")
    modifier.object = rig
    return obj


def export_fbx(objects):
    os.makedirs(os.path.dirname(FBX_PATH), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        use_armature_deform_only=False,
        mesh_smooth_type="OFF",
        bake_anim=False,
    )


# ---- Preview pictures ----

def render_previews(folder, bodies, hidden):
    """One set of pictures per body. hidden are objects that are in no picture."""
    os.makedirs(folder, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 900
    scene.render.resolution_y = 900
    scene.render.film_transparent = False
    scene.view_settings.view_transform = "Standard"

    world = bpy.data.worlds.new("Studio")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.18, 0.2, 0.24, 1.0)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
    scene.world = world

    bpy.ops.mesh.primitive_plane_add(size=30)
    floor = bpy.context.object
    floor_mat = bpy.data.materials.new("Floor")
    floor_mat.use_nodes = True
    floor_mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.2, 0.22, 0.26, 1.0)
    floor_mat.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.7
    floor.data.materials.append(floor_mat)
    floor.location.z = -0.02

    def lamp(name, kind, location, energy, size=3.0, colour=(1, 1, 1)):
        data = bpy.data.lights.new(name, kind)
        data.energy = energy
        data.color = colour
        if kind == "AREA":
            data.size = size
        obj = bpy.data.objects.new(name, data)
        scene.collection.objects.link(obj)
        obj.location = location
        direction = Vector((0, 0, 0.9)) - Vector(location)
        obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        return obj

    lamp("Key", "AREA", (3.0, 4.0, 4.5), 900, 4.0, (1.0, 0.96, 0.9))
    lamp("Fill", "AREA", (-4.0, 2.5, 2.0), 260, 5.0, (0.8, 0.9, 1.0))
    lamp("Rim", "AREA", (-1.5, -4.5, 3.5), 700, 3.0, (0.7, 0.85, 1.0))

    camera_data = bpy.data.cameras.new("Camera")
    camera_data.lens = 70
    camera = bpy.data.objects.new("Camera", camera_data)
    scene.collection.objects.link(camera)
    scene.camera = camera

    def shot(name, position, look_at=(0, 0, 0.9)):
        camera.location = position
        direction = Vector(look_at) - Vector(position)
        camera.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(folder, name)
        bpy.ops.render.render(write_still=True)

    everything = [obj for objects in bodies.values() for obj in objects]
    for name, objects in bodies.items():
        for obj in everything:
            obj.hide_render = obj not in objects or obj in hidden
        # The mech looks along +Y in Blender, so its front is seen from positive Y.
        camera_data.lens = 58
        shot(f"{name}_front34.png", (2.9, 4.6, 1.9))
        shot(f"{name}_front.png", (0.0, 5.6, 1.1))
        shot(f"{name}_side.png", (5.6, 0.0, 1.1))
        shot(f"{name}_back34.png", (-3.0, -4.6, 2.0))
        camera_data.lens = 160
        shot(f"{name}_head.png", (1.6, 4.4, 1.9), (0, 0, 1.5))
    for obj in everything:
        obj.hide_render = False


def render_gear_previews(folder, body, gear, hidden):
    """One picture per piece of gear, worn by the standard body. Uses the lights render_previews set up."""
    scene = bpy.context.scene
    camera = scene.camera

    def shot(name, position, look_at, lens):
        camera.data.lens = lens
        camera.location = position
        direction = Vector(look_at) - Vector(position)
        camera.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(folder, name)
        bpy.ops.render.render(write_still=True)

    for obj in bpy.data.objects:
        if obj.type == "MESH":
            obj.hide_render = obj not in body or obj in hidden
    for kind in GEAR:
        mine = [o for o in gear if o.name.startswith(kind + "_")]
        for o in gear:
            o.hide_render = o not in mine
        if kind.startswith("Mark"):
            shot(f"Gear_{kind}_back.png", (-2.2, -3.4, 2.2), (0, 0, 1.25), 95)
            shot(f"Gear_{kind}_front.png", (1.2, 3.6, 1.6), (0, 0, 1.1), 110)
        else:
            # Seen from the mech's right, and from the front right: the guns hang down the forearm at rest.
            shot(f"Gear_{kind}_side.png", (4.2, 0.6, 0.6), (0.42, 0.1, 0.42), 130)
            shot(f"Gear_{kind}_front.png", (2.6, 3.2, 0.9), (0.42, 0.1, 0.42), 130)
    for obj in bpy.data.objects:
        if obj.type == "MESH":
            obj.hide_render = False


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    preview = args[args.index("--preview") + 1] if "--preview" in args else None

    bpy.ops.wm.read_factory_settings(use_empty=True)
    materials = make_materials()
    rig = make_armature()
    objects, bodies = [], {}
    for prefix, name, build in BODIES:
        model = Model()
        build(model, prefix)
        # One collection per body, so a body can be hidden or worked on by itself.
        collection = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(collection)
        made = [make_object(part, pieces, materials, rig, collection) for part, pieces in model.parts.items()]
        triangles = sum(len(p.vertices) - 2 for o in made for p in o.data.polygons)
        print(f"SDMECH {name} objects={[o.name for o in made]} triangles={triangles}")
        bodies[name] = made
        objects += made

    # The gear every body shares.
    gear_model = Model()
    build_gear(gear_model)
    gear_collection = bpy.data.collections.new("Gear")
    bpy.context.scene.collection.children.link(gear_collection)
    gear = [make_object(part, pieces, materials, rig, gear_collection) for part, pieces in gear_model.parts.items()]
    for kind in GEAR:
        assert any(o.name.startswith(kind + "_") for o in gear), f"There is no {kind} in the gear"
    triangles = sum(len(p.vertices) - 2 for o in gear for p in o.data.polygons)
    print(f"SDMECH Gear objects={[o.name for o in gear]} triangles={triangles}")
    objects += gear

    export_fbx([rig] + objects)
    # No SdMech.blend1 backup next to the file.
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"SDMECH saved {BLEND_PATH} and {FBX_PATH}")

    if preview:
        horns = [o for o in objects if o.name.startswith("Crest_Horns")]
        render_previews(preview, bodies, horns + gear)
        render_gear_previews(preview, bodies["Vanguard"], gear, horns)


main()
