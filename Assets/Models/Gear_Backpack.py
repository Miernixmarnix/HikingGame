# Builds the hiking backpack: body, lid, and the picture with its colors. Run with:
# blender -b --python bag.py -- <folder for the fbx files> <png of the colors> <blend file> [preview folder]
import bpy, bmesh, math, random, sys, os
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
args = sys.argv[sys.argv.index('--') + 1:]
OUT, PNG, BLEND = args[:3]
PREVIEW = args[3] if len(args) > 3 else None
random.seed(7)
bpy.ops.wm.read_factory_settings(use_empty=True)

COLORS = ['D8641E', 'A8431A', '3A4A58', 'EE8A3E', '2C3136', '6E3019', '4C403C', '7A5236', 'D9C4A8', '843615']
ORANGE, RUST, SLATE, LIGHT, DARK, INSIDE, PAD, LEATHER, CORD, DEEP = range(10)

class Part:
    def __init__(self): self.bm = bmesh.new(); self.col = self.bm.faces.layers.int.new('col')
    def add(self, verts, faces, colors, wobble=0.0):
        """One closed shape. Its faces are turned outwards."""
        bm = bmesh.new(); col = bm.faces.layers.int.new('col')
        vs = [bm.verts.new(Vector(v) + Vector([random.uniform(-wobble, wobble) for _ in range(3)])) for v in verts]
        for f, c in zip(faces, colors):
            face = bm.faces.new([vs[i] for i in f]); face[col] = c
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        me = bpy.data.meshes.new('t'); bm.to_mesh(me); bm.free()
        self.bm.from_mesh(me); bpy.data.meshes.remove(me)

def loft(part, rings, colors, wobble=0.0):
    """rings: lists of the same number of points, joined one after the other, with the first and last closed."""
    n = len(rings[0]); verts = [p for r in rings for p in r]; faces = [list(range(n))]; cols = [colors(-1, 0)]
    for k in range(len(rings) - 1):
        for i in range(n):
            j = (i + 1) % n
            faces.append([k * n + i, k * n + j, (k + 1) * n + j, (k + 1) * n + i]); cols.append(colors(k, i))
    faces.append(list(range((len(rings) - 1) * n, len(rings) * n))); cols.append(colors(len(rings) - 1, 0))
    part.add(verts, faces, cols, wobble)

def band(part, points, side, width, thick, color, taper=None):
    """A flat strap along a line. 'side' is the direction of its width."""
    pts = [Vector(p) for p in points]; s = Vector(side).normalized(); rings = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        n = t.cross(s).normalized(); w = width * (taper[i] if taper else 1) * 0.5
        rings.append([p + s * w + n * thick / 2, p - s * w + n * thick / 2, p - s * w - n * thick / 2, p + s * w - n * thick / 2])
    loft(part, rings, lambda k, i: color)

def box(part, center, size, color, turn=0.0, bevel=0.0, front=None):
    m = Matrix.Rotation(turn, 3, 'Z'); x, y, z = [v / 2 for v in size]; c = Vector(center); b = bevel
    ring = lambda zz, k: [c + m @ Vector(p) for p in [(-x + b + k, -y + k, zz), (x - b - k, -y + k, zz), (x - k, -y + b + k, zz), (x - k, y - b - k, zz), (x - b - k, y - k, zz), (-x + b + k, y - k, zz), (-x + k, y - b - k, zz), (-x + k, -y + b + k, zz)]]
    b = max(b, 0.001)
    rings = [ring(-z, b * 0.6), ring(-z + b, 0), ring(z - b, 0), ring(z, b * 0.6)]
    loft(part, rings, lambda k, i: color if front is None or i != 0 else front)

# ---------------------------------------------------------------- body
RINGS = [(.03, .165, .105, 0), (.065, .215, .145, .01), (.20, .243, .165, .02), (.42, .25, .172, .026), (.64, .25, .168, .026), (.80, .242, .162, .02), (.885, .236, .156, .014)]
def shape(z):
    for (z0, *p), (z1, *q) in zip(RINGS, RINGS[1:]):
        if z <= z1: t = max(0, (z - z0) / (z1 - z0)); return [u + (v - u) * t for u, v in zip(p, q)]
    return RINGS[-1][1:]
def ring(z, a, b, f, lean=0.0):
    ca, cb = a * .3, b * .38
    return [(x, y, z + lean * (-y / b)) for x, y in [(-a + ca, -b), (0, -b - f), (a - ca, -b), (a, -b + cb), (a, b - cb), (a - ca, b), (0, b), (-a + ca, b), (-a, b - cb), (-a, -b + cb)]]
body = Part()
R = [ring(*r) for r in RINGS]
R += [ring(.89, .247, .167, .014), ring(.912, .247, .167, .014), ring(.918, .236, .156, .012), ring(.915, .213, .134, .006), ring(.84, .208, .13, .004), ring(.765, .195, .12, .0)]
def bodycolor(k, i):
    if k >= 9: return INSIDE
    if k >= 6: return DEEP
    if k <= 0: return DEEP
    if i in (5, 6): return PAD
    if i in (3, 4, 7, 8): return RUST
    return ORANGE
loft(body, R, bodycolor, .0035)

def pocket_out(z):
    P = [(.115, .150, .005), (.16, .176, .05), (.34, .182, .068), (.50, .176, .058), (.56, .172, .046)]
    if z < P[0][0] or z > P[-1][0] + .001: return None
    for p, q in zip(P, P[1:]):
        if z <= q[0] + .001: t = (z - p[0]) / (q[0] - p[0]); return [p[1] + (q[1] - p[1]) * t, p[2] + (q[2] - p[2]) * t]
def front(z, x=0.0):
    a, b, f = shape(z); y = -b - f * max(0, 1 - abs(x) / (a * .7)); p = pocket_out(z)
    return y - (p[1] if p else 0)

# The big stretch pocket on the front, open at the top.
def pring(z, inset=0.0, deep=0.0):
    w, d = pocket_out(z); a, b, f = shape(z); base = -b + .03; w -= inset; o = -b - f * .5 - d + inset
    return [(-w, base, z - deep), (-w, -b - f * .3 - d * .35 + inset, z - deep), (-w + .035, o, z - deep), (0, o - .012, z - deep + .012), (w - .035, o, z - deep), (w, -b - f * .3 - d * .35 + inset, z - deep), (w, base, z - deep)]
P = [pring(z) for z in (.115, .16, .34, .50, .535, .56)] + [pring(.56, .012), pring(.56, .016, .05)]
loft(body, P, lambda k, i: INSIDE if k >= 6 else (LIGHT if k in (4, 5) else RUST), .002)

def pouch(sx, y, z0, z1, half, out, color, rim, floor=.03, tip=.75):
    """An open pocket on the side of the bag. sx = -1 left, 1 right."""
    rings = []
    for z, w, o in [(z0, half * tip, out * .55), (z0 + (z1 - z0) * .18, half, out), (z0 + (z1 - z0) * .85, half, out), (z1 - .0, half * 1.02, out * 1.03), (z1, half * 1.02 - .009, out * 1.03 - .009), (z0 + floor, half - .013, out - .013)]:
        x0 = shape(z)[0] - (.02 if len(rings) < 4 else -.002)
        x1 = shape(z)[0] + o; c = min(w, o) * .45
        r = [(x0, -w), (x1 - c, -w), (x1, -w + c), (x1, w - c), (x1 - c, w), (x0, w)]
        rings.append([(sx * px, y + py, z) for px, py in r])
    loft(body, rings, lambda k, i: INSIDE if k >= 4 else (rim if k in (2, 3) else color), .0015)
pouch(-1, .0, .185, .52, .078, .088, RUST, LIGHT)              # the walking stick
pouch(1, -.01, .33, .575, .046, .046, LEATHER, DEEP, .02, .45)  # the knife

# The strap that holds the stick, and one over the sheath.
a = shape(.735)[0]
band(body, [(-a + .01, -.05, .735), (-a - .075, -.043, .735), (-a - .088, 0, .735), (-a - .075, .043, .735), (-a + .01, .05, .735)], (0, 0, 1), .032, .007, SLATE)
box(body, (-a - .092, 0, .735), (.014, .034, .042), DARK, 0, .003)
a = shape(.53)[0]
band(body, [(a - .01, -.062, .53), (a + .05, -.056, .53), (a + .053, .036, .53), (a - .01, .042, .53)], (0, 0, 1), .024, .006, SLATE)
box(body, (a + .056, -.01, .53), (.01, .022, .03), CORD, 0, .003)

# The lighter has a little pouch on the front pocket.
y = front(.21) + .01
L = []
for z, w, o in [(.165, .038, .025), (.18, .052, .05), (.235, .053, .054), (.245, .053, .054), (.245, .046, .047), (.185, .044, .044)]:
    y0 = y + (.0 if len(L) < 4 else -.004)
    L.append([(-w, y0, z), (-w, y - o + .012, z), (-w + .014, y - o, z), (w - .014, y - o, z), (w, y - o + .012, z), (w, y0, z)])
loft(body, L, lambda k, i: INSIDE if k >= 4 else (LIGHT if k in (2, 3) else DEEP), .001)

# The two straps down the front with their buckles and loose ends.
for x, color, lace in [(-.112, SLATE, -.02), (.112, LIGHT, .025)]:
    zs = [.835, .80, .72, .64, .58, .565, .53, .50, .42, .34, .25, .16, .12, .09, .06]
    pts = [(x, front(z, x) - (.012 if z > .565 or z < .115 else .013), z) for z in zs] + [(x, -.10, .024), (x, -.02, .022)]
    band(body, pts, (1, 0, 0), .036, .008, color)
    y = front(.77, x) - .02
    box(body, (x, y, .775), (.056, .018, .05), DARK, 0, .005)
    box(body, (x, y - .008, .775), (.03, .012, .022), SLATE if color == LIGHT else LIGHT, 0, .003)
    band(body, [(x + lace * .2, y - .006, .752), (x + lace * .6, y - .020, .71), (x + lace, y - .022, .665), (x + lace * 1.2, y - .012, .625)], (1, 0, 0), .022, .005, color)

# A thin elastic cord, zigzag above the pocket.
zig = [(-.075, .60), (.07, .635), (-.07, .675), (.07, .715), (-.065, .75)]
for (x0, z0), (x1, z1) in zip(zig, zig[1:]):
    m = ((x0 + x1) / 2, front((z0 + z1) / 2, 0) - .008, (z0 + z1) / 2)
    band(body, [(x0, front(z0, x0) - .006, z0), m, (x1, front(z1, x1) - .006, z1)], (0, 0, 1), .009, .008, DARK)

# Straps across the sides.
for s in (-1, 1):
    for z in (.635, .27):
        if s < 0 and z < .5: continue
        a, b, f = shape(z)
        band(body, [(s * a * .62, -b - .012, z), (s * (a * .7), -b - .010, z), (s * (a + .007), -b * .62, z), (s * (a + .007), b * .62, z), (s * a * .7, b + .006, z)], (0, 0, 1), .022, .006, SLATE)

# The padded hip belt, closed at the front.
for s in (-1, 1):
    path = [(s * .13, .165, .115), (s * .235, .155, .115), (s * .295, .075, .112), (s * .305, -.03, .108), (s * .275, -.125, .104), (s * .205, -.192, .10)]
    band(body, path, (0, 0, 1), .125, .036, PAD, [1, 1, .98, .92, .78, .55])
    band(body, [(px * 1.035, py * 1.07 - (.004 if py < 0 else -.004), pz) for px, py, pz in path[1:]], (0, 0, 1), .07, .014, RUST, [1, 1, .95, .82, .6])
    band(body, [(s * .215, -.19, .10), (s * .12, -.232, .10), (s * .02, -.243, .10)], (0, 0, 1), .028, .007, SLATE)
    c = Vector((s * .33, -.012, .115)); box(body, c, (.036, .115, .082), ORANGE, s * .07, .012)
    box(body, c + Vector((s * .019, 0, .017)), (.004, .085, .007), CORD, s * .07, .001)
box(body, (0, -.246, .10), (.075, .02, .046), DARK, 0, .006)
band(body, [(.045, -.25, .092), (.085, -.262, .072), (.105, -.258, .035)], (.35, 0, 1), .02, .005, SLATE)

# The back: pads, a channel for air, shoulder straps and a loop to lift it by.
for s in (-1, 1):
    band(body, [(s * .082, .160, .24), (s * .084, .180, .30), (s * .084, .184, .50), (s * .082, .178, .72), (s * .078, .166, .79)], (1, 0, 0), .115, .03, PAD, [.85, 1, 1, 1, .8])
    sh = [(s * .070, .165, .855), (s * .085, .222, .835), (s * .103, .262, .74), (s * .118, .268, .60), (s * .13, .246, .47), (s * .14, .216, .37)]
    band(body, sh, (1, 0, 0), .072, .028, RUST, [.8, .95, 1, 1, .92, .7])
    band(body, [(x, y + .015, z) for x, y, z in sh[1:]], (1, 0, 0), .03, .008, ORANGE)
    band(body, [(s * .14, .216, .38), (s * .150, .196, .28), (s * .16, .176, .20)], (1, 0, 0), .024, .007, SLATE)
    box(body, (s * .141, .216, .365), (.042, .018, .034), DARK, 0, .004)
band(body, [(-.088, .272, .665), (0, .280, .66), (.088, .272, .665)], (0, 0, 1), .02, .007, SLATE)
box(body, (0, .284, .66), (.036, .014, .03), DARK, 0, .004)
band(body, [(-.04, .158, .85), (-.035, .185, .885), (0, .196, .90), (.035, .185, .885), (.04, .158, .85)], (0, .3, 1), .022, .008, SLATE)

# ---------------------------------------------------------------- lid, with its hinge at the origin
HINGE = Vector((0, .16, .915))
lid = Part()
def lring(z, a, b, f, lean): return [(x, y - .012, z) for x, y, z in ring(z, a, b, f, lean)]
T = [lring(.895, .258, .178, .02, -.018), lring(.925, .270, .19, .024, -.02), lring(.985, .264, .184, .022, -.016), lring(1.035, .222, .152, .014, -.012), lring(1.058, .14, .092, .006, -.008)]
T = [T[0]] + T[1:]
under = [lring(.96, .225, .148, .004, -.012), lring(.90, .238, .160, .012, -.018)]
loft(lid, under + T, lambda k, i: INSIDE if k <= 0 else (DEEP if k in (1, 2) else (RUST if k == 3 and i in (3, 4, 7, 8, 5, 6) else ORANGE)), .003)
def lfront(z, x):
    k = 0
    for A, B in zip(T, T[1:]):
        za, zb = A[1][2], B[1][2]
        if z <= zb: break
    t = min(1, max(0, (z - za) / (zb - za))); g = lambda r: r[0][1] + (r[1][1] - r[0][1]) * max(0, 1 - abs(x) / -r[0][0])
    return g(A) + (g(B) - g(A)) * t
# A long zip across the front, and the upper halves of the two straps.
zz = [(x, lfront(.965, x) - .003, .953) for x in (-.17, -.09, 0, .09, .17)]
band(lid, zz, (0, 0, 1), .012, .007, CORD)
band(lid, [(.17, zz[-1][1] - .004, .953), (.182, zz[-1][1] - .010, .93), (.186, zz[-1][1] - .010, .905)], (1, 0, 0), .01, .005, LIGHT)
for x, color in [(-.112, SLATE), (.112, LIGHT)]:
    tree = BVHTree.FromBMesh(lid.bm)
    top = lambda y: (x, y, tree.ray_cast(Vector((x, y, 2)), Vector((0, 0, -1)))[0].z + .006)
    face = lambda z: (x, tree.ray_cast(Vector((x, -2, z)), Vector((0, 1, 0)))[0].y - .006, z)
    pts = [top(.03), top(-.03), top(-.085), top(-.125), face(1.02), face(.99), face(.96), (x, lfront(.92, x) - .012, .915), (x, lfront(.89, x) - .008, .868), (x, lfront(.89, x) + .012, .81)]
    band(lid, pts, (1, 0, 0), .036, .008, color)
band(lid, [(-.05, -.0, 1.052), (-.04, -.0, 1.078), (.04, -.0, 1.078), (.05, -.0, 1.052)], (0, 1, 0), .02, .007, SLATE)

# ---------------------------------------------------------------- shade in the corners, then colors
def finish(part, name, origin):
    bm = part.bm; bmesh.ops.translate(bm, verts=bm.verts, vec=-Vector(origin))
    bmesh.ops.triangulate(bm, faces=bm.faces)
    tree = BVHTree.FromBMesh(bm, epsilon=0); uv = bm.loops.layers.uv.new('UVMap'); n = len(COLORS)
    dirs = []
    for i in range(72):
        z = 1 - (i + .5) / 72; r = math.sqrt(1 - z * z); p = i * 2.39996; dirs.append(Vector((r * math.cos(p), r * math.sin(p), z)))
    for f in bm.faces:
        turn = f.normal.to_track_quat('Z', 'Y'); mid = f.calc_center_median(); c = f[part.col]
        for l in f.loops:
            open_ = tot = 0
            for near in (.1, .35, .6): # from a few places, so a thin strap over a corner doesn't darken a whole side
                p = l.vert.co.lerp(mid, near) + f.normal * .003
                for d in dirs[::2]:
                    w = d.z; h = tree.ray_cast(p, turn @ d, .2)
                    tot += w; open_ += w * (1 if h[0] is None else min(1, h[3] / .2) ** .7 * .85)
            t = open_ / tot; t = t if c == INSIDE else .3 + .7 * t
            l[uv].uv = ((c + .5) / n, .03 + .94 * min(1, t * 1.04))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    for p in me.polygons: p.use_smooth = False
    me.materials.append(MAT); print(name, len(me.polygons), 'faces'); return ob

W, H = 16, 64
img = bpy.data.images.new('T_Backpack', W * len(COLORS), H); px = []
for y in range(H):
    t = y / (H - 1)
    for c in COLORS:
        rgb = [int(c[i:i + 2], 16) / 255 for i in (0, 2, 4)]
        low = [.22, .19, .24]
        px += [v for _ in range(W) for v in ([min(1, k * (l + (1 - l) * t)) for k, l in zip(rgb, low)] + [1])]
img.pixels = px; img.filepath_raw = PNG; img.file_format = 'PNG'; img.save()
MAT = bpy.data.materials.new('M_Backpack'); MAT.use_nodes = True; nt = MAT.node_tree; bs = nt.nodes['Principled BSDF']; bs.inputs['Roughness'].default_value = .95
tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = img; tx.extension = 'EXTEND'; nt.links.new(tx.outputs[0], bs.inputs[0]); MAT.use_backface_culling = True

obs = [finish(body, 'SM_Backpack_A', (0, 0, 0)), finish(lid, 'SM_BackpackLid_A', HINGE)]
for ob in obs:
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, ob.name + '.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', add_leaf_bones=False)
obs[1].location = HINGE
bpy.ops.wm.save_as_mainfile(filepath=BLEND)

if PREVIEW:
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE' if bpy.app.version >= (5, 0) else 'BLENDER_EEVEE_NEXT'
    sc.view_settings.view_transform = 'Standard'; sc.render.resolution_x = 560; sc.render.resolution_y = 760
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.32, .36, .42, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 1
    su = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); su.data.energy = 3; su.rotation_euler = (math.radians(48), 0, math.radians(-35)); sc.collection.objects.link(su)
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); cam.data.lens = 85; cam.data.sensor_fit = 'VERTICAL'; sc.collection.objects.link(cam); sc.camera = cam
    for name, yaw, pitch, op in [('front', 0, 6, 0), ('q', -32, 14, 0), ('left', -90, 6, 0), ('right', 90, 6, 0), ('back', 180, 6, 0), ('open', -28, 32, 105)]:
        obs[1].rotation_euler = (math.radians(-op), 0, 0)
        d = Vector((0, -1, 0)); d.rotate(Matrix.Rotation(-math.radians(pitch), 3, 'X')); d.rotate(Matrix.Rotation(math.radians(yaw), 3, 'Z'))
        cam.location = Vector((0, 0, .56)) + d * 4.6; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); su.rotation_euler[2] = math.radians(yaw - 35)
        sc.render.filepath = os.path.join(PREVIEW, name + '.png'); bpy.ops.render.render(write_still=True)
