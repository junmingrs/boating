"""Sculpts the game's models and exports them as one FBX.

blender -b --factory-startup -P rowing_models.py -- <output.fbx> [preview.png]
Coordinates here are Unity's (x right, y up, z forward, metres).
Vertex colour: r occlusion, g wind sway, b plant tone.
"""
import math, sys
import bpy, numpy as np, openvdb

args = sys.argv[sys.argv.index("--") + 1:]
rng = np.random.default_rng(7)
V = lambda *a: np.array(a, float)


def length(p): return np.sqrt((p * p).sum(-1))
def smin(a, b, k):
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)
def smax(a, b, k): return -smin(-a, -b, k)
def join(parts, k):
    d = parts[0]
    for q in parts[1:]: d = smin(d, q, k)
    return d
def capsule(p, a, b, ra, rb=None, flat=None):
    """Tapered capsule; flat squeezes it along one world axis: (axis, factor)."""
    rb = ra if rb is None else rb
    a, b = V(*a), V(*b)
    if flat:
        s = np.ones(3); s[flat[0]] = 1 / flat[1]
        p, a, b = p * s, a * s, b * s
    ab = b - a
    t = np.clip(((p - a) @ ab) / max(ab @ ab, 1e-12), 0, 1)
    d = length(p - a - t[..., None] * ab) - (ra + (rb - ra) * t)
    return d * (flat[1] if flat else 1)
def chain(p, pts, radii, k=.004):
    return join([capsule(p, pts[i], pts[i + 1], radii[i], radii[i + 1]) for i in range(len(pts) - 1)], k)
def ellipsoid(p, c, r):
    q, r = p - V(*c), V(*r)
    k0, k1 = length(q / r), length(q / (r * r))
    return k0 * (k0 - 1) / np.maximum(k1, 1e-9)
def torus(p, c, R, r, squash=1.):
    q = p - V(*c)
    return np.sqrt((np.sqrt(q[..., 0] ** 2 + (q[..., 2] / squash) ** 2) - R) ** 2 + q[..., 1] ** 2) - r

lattice = rng.random((32, 32, 32))
def noise(p):
    i = np.floor(p).astype(int); f = p - i; f = f * f * (3 - 2 * f); out = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (f[..., 0] if dx else 1 - f[..., 0]) * (f[..., 1] if dy else 1 - f[..., 1]) * (f[..., 2] if dz else 1 - f[..., 2])
                out = out + w * lattice[(i[..., 0] + dx) % 32, (i[..., 1] + dy) % 32, (i[..., 2] + dz) % 32]
    return out
def fbm(p, octaves=4):
    s, a = 0, .5
    for _ in range(octaves): s = s + a * noise(p); p = p * 2.03 + 5.1; a *= .5
    return s


def to_object(name, verts, faces, colors, loop_uv=None, smooth=True):
    v = np.asarray(verts, float)
    mesh = bpy.data.meshes.new(name)
    # Unity mirrors X on FBX import, so this maps back to the coordinates above.
    mesh.from_pydata(np.c_[-v[:, 0], -v[:, 2], v[:, 1]].tolist(), [], [tuple(f) for f in faces])
    layer = mesh.color_attributes.new("Color", "BYTE_COLOR", "POINT")
    layer.data.foreach_set("color_srgb", np.c_[colors, np.ones(len(v))].astype(np.float32).ravel())
    uv = mesh.uv_layers.new(name="UVMap")
    if loop_uv is not None: uv.data.foreach_set("uv", np.asarray(loop_uv(mesh, v), np.float32).ravel())
    mesh.polygons.foreach_set("use_smooth", [smooth] * len(mesh.polygons))
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def sculpt(name, field, low, high, cell, triangles, occluder=None, reach=.02, uv=None, tint=None, finish=None):
    """Turns a distance function into a light, clean mesh with baked occlusion."""
    low, high = V(*low), V(*high)
    n = np.ceil((high - low) / cell).astype(int) + 1
    axes = [low[i] + np.arange(n[i]) * cell for i in range(3)]
    grid = np.stack(np.meshgrid(*axes, indexing="ij"), -1)
    values = field(grid).astype(np.float32)
    vdb = openvdb.FloatGrid(background=float(cell * 4))
    vdb.copyFromArray(np.clip(values, -cell * 4, cell * 4))
    points, quads = vdb.convertToQuads(isovalue=0)
    points = points * cell + low
    quads = quads[:, ::1]
    scratch = bpy.data.meshes.new("scratch"); scratch.from_pydata(points.tolist(), [], quads.tolist()); scratch.update()
    obj = bpy.data.objects.new("scratch", scratch); bpy.context.collection.objects.link(obj)
    count = len(quads) * 2
    if count > triangles:
        m = obj.modifiers.new("d", "DECIMATE"); m.ratio = triangles / count
    baked = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    v = np.array([q.co[:] for q in baked.vertices]); faces = [list(q.vertices) for q in baked.polygons]
    bpy.data.objects.remove(obj)
    e = cell * .7
    normal = np.stack([field(v + V(*d) * e) - field(v - V(*d) * e) for d in np.eye(3)], -1)
    normal /= np.maximum(length(normal), 1e-9)[:, None]
    # Make winding face outward in Unity space, then flip because export mirrors it.
    a, b, c = v[[f[0] for f in faces]], v[[f[1] for f in faces]], v[[f[2] for f in faces]]
    outward = (np.cross(b - a, c - a) * normal[[f[0] for f in faces]]).sum(-1).mean()
    if outward > 0: faces = [f[::-1] for f in faces]
    solid = occluder or field
    ao = np.ones(len(v))
    for step in (.35, 1.): ao -= .42 * np.clip(1 - solid(v + normal * reach * step) / (reach * step), 0, 1)
    color = np.stack([np.clip(ao, .25, 1), np.zeros(len(v)), np.full(len(v), .5)], -1)
    if tint is not None: color[:, 0] *= tint(v)
    if finish: v = finish(v)
    out = to_object(name, v, faces, color, uv)
    print(f"MODEL {name}: {sum(len(f) - 2 for f in faces)} triangles, size {np.round(v.max(0) - v.min(0), 3)}")
    return out


# ------------------------------------------------------------------ hand
def handle(p): return length(p[..., 1:]) - .0188

def hand(p):
    parts = []
    for i in range(4):  # index finger first, on the thumb side
        x, s = (i - 1.5) * .0218, (1., 1.05, 1.02, .90)[i]
        pts = [(x * .96, .036, -.022)]
        for a, out in ((72, .0325), (45, .0350), (15, .0322), (-15, .0325), (-42, .0338), (-70, .0318), (-100, .0312)):  # bend around the handle
            pts.append((x, math.sin(math.radians(a)) * out * (.5 + .5 * s), math.cos(math.radians(a)) * out * (.5 + .5 * s)))
        finger = chain(p, pts, list(np.linspace(.0122, .0098, 8) * s), .004)
        for j in (2, 5):  # leather bunches over each joint
            q = length(p - V(*pts[j])); finger = finger - .0007 * np.cos(q * 900) * np.clip(1 - q / .017, 0, 1)
        pad = ellipsoid(p, (x * .97, .0395, -.018), (.0098, .0088, .0145))
        parts.append(smin(finger, pad, .004))
    fingers = join(parts, .0022)
    palm = capsule(p, (0, .030, -.030), (0, .013, -.098), .0385, .0290, (1, .43))
    palm = smin(palm, ellipsoid(p, (.030, .012, -.055), (.014, .015, .034)), .012)
    thumb = chain(p, [(-.024, .008, -.066), (-.041, -.016, -.036), (-.037, -.036, -.006), (-.020, -.046, .014)], [.0165, .0148, .0128, .0108], .005)
    body = smin(smin(fingers, palm, .009), thumb, .008)
    for i in range(3):  # stitched lines down the back of the glove
        x = (i - 1) * .0205
        line = capsule(p, (x, .047, -.036), (x * .75, .031, -.086), .0009)
        body = smax(body, -line, .0012)
    cuff = np.maximum(np.sqrt(p[..., 0] ** 2 + ((p[..., 1] - .010) / .84) ** 2) - (.0375 + .0022 * np.exp(-((p[..., 2] + .128) / .004) ** 2)), np.abs(p[..., 2] + .114) - .017)
    strap = np.maximum(np.abs(np.sqrt(p[..., 0] ** 2 + ((p[..., 1] - .010) / .84) ** 2) - .0382) - .0022, np.abs(p[..., 2] + .107) - .0065)
    body = smin(smin(body, cuff, .008), strap, .0012)
    return np.maximum(body, -handle(p))

sculpt("Hand", hand, (-.075, -.075, -.145), (.075, .070, .065), .0014, 7000, lambda p: np.minimum(hand(p), handle(p)), .011)


# ------------------------------------------------------------------ rower, origin at the hips
def mirror(p):
    q = p.copy(); q[..., 0] = np.abs(q[..., 0]); return q

def torso(p):
    q = mirror(p)
    body = join([ellipsoid(q, (0, .03, -.01), (.172, .13, .135)), ellipsoid(q, (0, .18, .0), (.148, .13, .110)), ellipsoid(q, (0, .325, .03), (.172, .155, .115)),
                 capsule(q, (0, .40, .045), (.155, .415, .068), .068, .066), ellipsoid(q, (.075, .36, -.03), (.085, .09, .06))], .055)
    return body

def jacket(p):
    q = mirror(p)
    folds = .006 * np.sin(p[..., 1] * 75 + 3 * np.sin(p[..., 0] * 14) + 2 * np.sin(p[..., 2] * 17)) * np.clip(1 - np.abs(p[..., 1] - .12) / .16, 0, 1)
    body = torso(p) - .008 - folds
    collar = smin(torus(p, (0, .475, .040), .066, .016, .95), torus(p, (0, .498, .036), .063, .013, .95), .01)
    body = smin(body, collar, .018)
    cap = capsule(q, (.16, .415, .068), (.215, .395, .072), .066, .060)
    body = smin(body, cap, .03)
    return np.maximum(body, -(ellipsoid(p, (0, .53, .03), (.050, .09, .050))))

def vest(p):
    q = mirror(p)
    y = p[..., 1]
    panels = .0055 * np.abs(np.sin((y - .055) * math.pi / .092)) ** .35
    shell = torso(p) - .024 - panels
    shell = smax(shell, np.abs(y - .275) - .220, .016)
    shell = smax(shell, -(capsule(q, (.222, .47, .06), (.235, .27, .055), .062, .068)), .014)   # arm holes
    shell = smax(shell, -ellipsoid(p, (0, .480, .060), (.076, .13, .100)), .014)              # neck
    zip_line = np.maximum(np.abs(p[..., 0]) - .004, -p[..., 2])
    shell = smax(shell, -np.maximum(zip_line, -(torso(p) - .022)), .003)
    belts = np.minimum(np.abs(y - .135), np.abs(y - .262)) - .012
    belt = np.maximum(torso(p) - .036, belts)
    return smin(shell, belt, .003)

def seat_head(p): return (p - V(0, .395, .030)) / 1.08 + V(0, .460, .026)  # lowers and enlarges the head on its neck

def head(p):
    p = seat_head(p); q = mirror(p)
    skull = join([ellipsoid(p, (0, .738, .022), (.077, .092, .096)), ellipsoid(p, (0, .675, .055), (.055, .060, .062)), capsule(q, (0, .628, .088), (.036, .655, .045), .020, .024)], .035)
    nose = chain(p, [(0, .728, .117), (0, .700, .134), (0, .690, .126)], [.008, .0125, .012], .008)
    brow = capsule(q, (.006, .742, .108), (.045, .744, .092), .009, .008)
    face = smin(smin(skull, nose, .012), brow, .012)
    face = smax(face, -ellipsoid(q, (.029, .726, .121), (.015, .010, .014)), .010)
    face = smin(face, ellipsoid(q, (.029, .726, .101), (.0125, .0115, .0125)), .002)
    face = smin(face, chain(q, [(0, .660, .117), (.022, .661, .108)], [.007, .004], .004), .007)
    ear = smax(ellipsoid(q, (.080, .712, .018), (.012, .031, .019)), -ellipsoid(q, (.092, .712, .022), (.008, .019, .010)), .004)
    neck = capsule(p, (0, .46, .026), (0, .65, .020), .056, .052)
    return smin(smin(face, ear, .006), neck, .025)

def hat(p):
    p = seat_head(p)
    around = np.arctan2(p[..., 0], p[..., 2] - .022)
    rib = .0016 * np.cos(around * 46)
    dome = ellipsoid(p, (0, .744, .020), (.086, .112, .104)) - rib
    dome = smax(dome, .752 - p[..., 1] - .012 * np.cos(around), .006)
    dome = np.maximum(dome, -(ellipsoid(p, (0, .740, .021), (.079, .098, .098))))
    fold = smax(np.abs(ellipsoid(p, (0, .744, .020), (.089, .112, .107))) - .0065 - rib, np.abs(p[..., 1] - .768 + .012 * np.cos(around)) - .020, .006)
    return smin(smin(dome, fold, .003), length(p - V(0, .868, .012)) - .021 - .004 * fbm(p * 160, 2), .004)

def legs(p):
    q = mirror(p)
    leg = chain(q, [(.085, .0, .0), (.112, .012, .20), (.140, .030, .405), (.136, -.13, .515), (.132, -.300, .640)], [.092, .082, .064, .058, .047], .03)
    wrinkle = .004 * np.sin(length(q - V(.14, .03, .405)) * 130) * np.clip(1 - length(q - V(.14, .0, .43)) / .13, 0, 1)
    seat = ellipsoid(p, (0, .0, -.015), (.165, .100, .135))
    return smin(leg - wrinkle, seat, .04)

def boots(p):
    q = mirror(p)
    boot = join([capsule(q, (.132, -.27, .620), (.133, -.350, .672), .056, .050), capsule(q, (.133, -.365, .665), (.150, -.372, .815), .040, .036, (1, .80))], .03)
    sole = smax(capsule(q, (.133, -.383, .650), (.151, -.383, .820), .046, .043, (1, .55)), -(q[..., 1] + .404), .004)
    return smax(smin(boot, sole, .003), -(q[..., 1] + .407), .003)

def person(p): return np.minimum.reduce([jacket(p), vest(p), head(p), hat(p), legs(p), boots(p)])
sculpt("Jacket", jacket, (-.31, -.13, -.18), (.31, .54, .21), .0065, 7000, person, .045)
sculpt("Vest", vest, (-.26, .02, -.21), (.26, .53, .25), .0045, 9000, person, .03)
sculpt("Head", head, (-.12, .37, -.11), (.12, .82, .17), .003, 6000, person, .02)
sculpt("Hat", hat, (-.13, .64, -.13), (.13, .89, .17), .0026, 6000, person, .015)
sculpt("Trousers", legs, (-.26, -.38, -.18), (.26, .14, .73), .0065, 5000, person, .04)
sculpt("Boots", boots, (-.22, -.43, .54), (.22, -.19, .89), .004, 4000, person, .025)

# Second rowers rest their free hand on a knee.
def rest_arm(p):
    a = chain(p, [(.185, .405, .072), (.225, .165, .035), (.165, .125, .265)], [.066, .056, .044], .02)
    return a - .0035 * np.sin(p[..., 1] * 60 + p[..., 2] * 70)
def rest_hand(p):
    palm = capsule(p, (.163, .123, .275), (.150, .118, .345), .030, .036, (1, .55))
    fingers = join([chain(p, [(.150 + (i - 1.5) * .019, .124, .345), (.149 + (i - 1.5) * .021, .115, .392), (.148 + (i - 1.5) * .021, .083, .420)], [.0125, .0115, .010], .003) for i in range(4)], .002)
    thumb = chain(p, [(.128, .118, .300), (.108, .104, .335), (.102, .086, .360)], [.015, .0125, .0108], .003)
    return smin(smin(palm, fingers, .008), thumb, .008)
# Sleeves of the rowing arms along z, stored one metre long and stretched between the joints by the game.
def sleeve(long, thick, thin, elbow, cuff):
    def f(p):
        z, turn = p[..., 2], np.arctan2(p[..., 1], p[..., 0]); t = np.clip(z / long, 0, 1)
        near = np.exp(-((t - elbow) / .30) ** 2)  # cloth bunches up beside the elbow
        wave = z * 150 + 1.5 * np.sin(turn + z * 20) + .8 * np.sin(turn * 2 - z * 31 + 1)
        crease = np.abs(np.sin(wave * .5)) ** .6 - .6
        long_fold = np.sin(turn * 3 + z * 26 + 1.2 * np.sin(z * 40)) * np.sin(z * 17 + 1)
        radius = thick + (thin - thick) * t + (.0062 * near + .0012) * crease * (.62 + .38 * np.sin(turn - 1.2)) + .0032 * long_fold
        if cuff:  # a ribbed band that the sleeve puffs out over
            band = np.clip((t - .86) * 60, 0, 1); puff = np.exp(-((t - .80) / .055) ** 2)
            radius = (radius + .0055 * puff) * (1 - band) + (thin * .90 + .0011 * np.cos(turn * 34)) * band
        else: radius = radius + .0016 * np.exp(-((t - .12) / .018) ** 2)  # shoulder seam
        return np.maximum((np.hypot(p[..., 0], p[..., 1]) - radius) * .8, np.abs(z - long / 2) - long / 2)
    return f
for name, long, args4 in (("Upper Sleeve", .33, (.068, .059, 1., False)), ("Lower Sleeve", .30, (.061, .043, .0, True))):
    sculpt(name, sleeve(long, *args4), (-.085, -.085, -.01), (.085, .085, long + .01), .0026, 6000, None, .014, finish=lambda v, long=long: v / V(1, 1, long))
sculpt("Rest Arm", rest_arm, (.07, .04, -.06), (.32, .49, .34), .005, 2500, None, .03)
sculpt("Rest Hand", rest_hand, (.08, .05, .22), (.22, .18, .45), .0022, 3500, None, .012)


# ------------------------------------------------------------------ rocks, about one metre across
def rock_field(seed):
    r = np.random.default_rng(seed)
    n = r.normal(size=(16, 3)); n[:, 1] *= .8; n /= length(n)[:, None]
    cut = r.uniform(.29, .43, 16); shift = r.uniform(0, 30, 3)
    tilt = V(r.uniform(-.35, .35), 1, r.uniform(-.35, .35)); tilt /= np.linalg.norm(tilt)
    def f(p):
        warp = p + (fbm(p * 2.6 + shift, 3)[..., None] - .45) * .16
        d = length(warp) - .50
        for a, c in zip(n, cut): d = smax(d, warp @ a - c, .020)
        layer = (p @ tilt) * 9 + 2.2 * fbm(p * 2 + shift, 2)
        d = d + .012 * np.clip(np.abs(layer - np.round(layer)) * -9 + 1, 0, 1)               # bedding cracks
        crack = np.abs(fbm(p * 3.1 + shift + 9, 3) - .44)
        d = d + .022 * np.clip(1 - crack / .012, 0, 1)
        return d + .050 * (fbm(p * 7 + shift, 4) - .47)
    return f
for k in range(4):
    f = rock_field(20 + k * 3)
    def level(v):
        # Centred and as wide as the old rock, so what you see is what the hull hits.
        low, high = v.min(0), v.max(0)
        v = v - (low + high) / 2 * V(1, 0, 1)
        return v * V(.90 / (high - low)[0], .42 / length(v[np.abs(v[:, 1]) < .12][:, [0, 2]]).mean(), .90 / (high - low)[2])
    sculpt(f"Rock {k}", f, (-.62,) * 3, (.62,) * 3, .013, 3600, None, .09, finish=level)
    sculpt(f"Pebble {k}", f, (-.62,) * 3, (.62,) * 3, .03, 420, None, .09, finish=level)


# ------------------------------------------------------------------ wood
def around_y(repeat, along):
    def uv(mesh, v):
        loop = np.empty(len(mesh.loops), int); mesh.loops.foreach_get("vertex_index", loop)
        turn = np.arctan2(v[:, 2], v[:, 0]) / (2 * math.pi) + .5
        out = np.c_[v[loop, 1] * along, turn[loop] * repeat]
        for poly in mesh.polygons:  # keep faces on the join from smearing the whole texture
            s = slice(poly.loop_start, poly.loop_start + poly.loop_total); t = out[s, 1]
            if t.max() - t.min() > repeat * .5: out[s, 1] = np.where(t < repeat * .5, t + repeat, t)
        return out
    return uv

def log(p):
    around = np.arctan2(p[..., 2], p[..., 0]); y = p[..., 1]; r = np.sqrt(p[..., 0] ** 2 + p[..., 2] ** 2)
    ridge = .020 * np.abs(np.sin(around * 11 + 1.4 * np.sin(y * 5) + 1.2 * np.sin(y * 13)))
    d = r - (.475 + .025 * np.sin(y * 3.1 + around) - ridge)
    ends = np.abs(y + .02 * np.sin(around * 5)) - (.975 - .010 * np.cos(r * 60) * (r < .43))
    knots = join([capsule(p, (0, a, 0), (math.cos(b) * .53, a + .05, math.sin(b) * .53), .11, .07) for a, b in ((-.45, .6), (.2, 2.9), (.55, 5.0))], .03)
    return np.maximum(smin(d, knots, .05) * .8, ends)
sculpt("Log", log, (-.62, -1.05, -.62), (.62, 1.05, .62), .017, 5000, None, .06, around_y(3, 1.4))

def snag(p):  # a fallen tree, trunk along y, about four metres
    around = np.arctan2(p[..., 2], p[..., 0])
    spine = p - np.stack([.10 * np.sin(p[..., 1] * 1.3), 0 * p[..., 1], .07 * np.cos(p[..., 1] * 1.7)], -1)
    trunk = capsule(spine, (0, -1.6, 0), (0, 2.1, 0), .19, .075) + .012 * np.abs(np.sin(around * 8 + p[..., 1] * 3))
    limbs = [chain(spine, pts, rad, .03) for pts, rad in (
        ([(0, .2, 0), (.35, .55, .15), (.52, 1.0, .20)], [.075, .05, .02]), ([(0, .9, 0), (-.30, 1.15, .22), (-.42, 1.55, .42)], [.06, .04, .015]),
        ([(0, 1.4, 0), (.10, 1.65, .30), (.20, 2.05, .46)], [.045, .03, .012]), ([(0, -.4, 0), (-.28, -.18, .10)], [.07, .045]))]
    roots = [chain(p, [(0, -1.45, 0), (math.cos(a) * .32, -1.72, math.sin(a) * .32), (math.cos(a + .2) * .62, -1.72 + .22 * math.sin(a * 3), math.sin(a + .2) * .62)], [.13, .075, .018], .04) for a in np.arange(7) * .9]
    return join([trunk] + limbs + roots, .05)
sculpt("Snag", snag, (-.75, -2.05, -.75), (.75, 2.25, .75), .022, 6000, None, .08, around_y(2, 1.))


# ------------------------------------------------------------------ channel buoy, 2 m tall and 1 m wide
def buoy(p):
    r = np.sqrt(p[..., 0] ** 2 + p[..., 2] ** 2); y = p[..., 1]
    drum = smax(r - .50, np.abs(y + .70) - .27, .05)
    for h in (-.86, -.55): drum = smin(drum, torus(p, (0, h, 0), .50, .022), .015)
    deck = smax(r - (.40 - (y + .42) * .8), np.abs(y + .38) - .07, .03)
    legs4 = [capsule(p, (math.cos(a) * .27, -.36, math.sin(a) * .27), (math.cos(a) * .085, .52, math.sin(a) * .085), .024, .020) for a in np.arange(4) * math.pi / 2 + .785]
    rings = [torus(p, (0, h, 0), rr, .013) for h, rr in ((-.05, .205), (.25, .145))]
    lamp = smax(r - .125, np.abs(y - .57) - .055, .012)
    globe = ellipsoid(p, (0, .66, 0), (.085, .075, .085))
    cone = np.maximum((r - (.98 - y) * .50) * .88, .76 - y)
    post = capsule(p, (0, .6, 0), (0, .97, 0), .016)
    lift = np.maximum(torus(p[..., [0, 2, 1]] - V(.34, 0, -.33), (0, 0, 0), .06, .013), -1)
    return join([drum, deck] + legs4 + rings + [lamp, globe, cone, post, lift], .012)
sculpt("Buoy", buoy, (-.58, -1.04, -.58), (.58, 1.04, .58), .012, 8000, None, .06,
       tint=lambda v: np.where((v[:, 1] > -.76) & (v[:, 1] < -.62), .34, 1.))


# ------------------------------------------------------------------ plants
class Leafy:
    def __init__(self): self.v, self.f, self.c = [], [], []
    def ribbon(self, points, widths, side, tone, dark=.4, sway=1.):
        start = len(self.v); n = len(points)
        for i, (p, w) in enumerate(zip(points, widths)):
            t = i / (n - 1)
            for s in (-1, 1):
                self.v.append(np.asarray(p) + np.asarray(side) * w * s); self.c.append((dark + (1 - dark) * min(1, t * 1.6), sway * t * t, tone))
        for i in range(n - 1): a = start + i * 2; self.f.append((a, a + 1, a + 3, a + 2))
    def tube(self, points, radii, tone, shade, sway, sides=6):
        start = len(self.v)
        for i, (p, r) in enumerate(zip(points, radii)):
            for s in range(sides):
                a = s * 2 * math.pi / sides; self.v.append(np.asarray(p) + V(math.cos(a) * r, 0, math.sin(a) * r)); self.c.append((shade, sway, tone))
        for i in range(len(points) - 1):
            for s in range(sides):
                a, b = start + i * sides + s, start + i * sides + (s + 1) % sides; self.f.append((a, b, b + sides, a + sides))
    def done(self, name):
        to_object(name, self.v, self.f, self.c); print(f"MODEL {name}: {sum(len(f) - 2 for f in self.f)} triangles")

for k in range(3):  # reeds, one metre tall, spread about half a metre
    r = np.random.default_rng(50 + k); plant = Leafy()
    for i in range(15):
        yaw, lean, tall = r.uniform(0, 6.283), r.uniform(.05, .34), r.uniform(.55, 1.05)
        base = V(r.uniform(-.3, .3), -.06, r.uniform(-.3, .3)); out = V(math.cos(yaw), 0, math.sin(yaw)); side = V(-out[2], 0, out[0])
        path = [base + V(0, tall * t, 0) * (1 - .22 * lean * t * t) + out * lean * t ** 2.2 for t in (0, .35, .7, 1)]
        plant.ribbon(path, [.011, .013, .009, .0008], side, r.uniform(.3, .7))
    for i in range(2 if k else 3):  # cattails
        b = V(r.uniform(-.2, .2), -.05, r.uniform(-.2, .2)); d = V(r.uniform(-.09, .09), 0, r.uniform(-.09, .09)); h = r.uniform(.86, 1.08)
        at = lambda t: b + V(0, h * t, 0) + d * t * t
        plant.tube([at(0), at(.5), at(.99)], [.0055, .0045, .0035], .5, .8, .5, 4)
        plant.tube([at(.78), at(.79), at(.93), at(.945)], [.004, .0155, .0145, .002], .95, .16, .5, 7)
    plant.done(f"Reeds {k}")

for k in range(2):  # lily pads around one plant, plus flowers in a second mesh
    r = np.random.default_rng(80 + k); pads, flowers = Leafy(), Leafy(); placed = []
    while len(placed) < 9:
        c, size = V(r.uniform(-.8, .8), 0, r.uniform(-.8, .8)), r.uniform(.11, .20)
        if any(np.linalg.norm(c - q) < size + s for q, s in placed): continue
        placed.append((c, size)); yaw, tone = r.uniform(0, 6.283), r.uniform(.25, .7); start = len(pads.v)
        pads.v.append(c + V(0, .004, 0)); pads.c.append((.8, 0, tone)); n = 15
        for ring, y in ((.55, .003), (1., .011)):
            for i in range(n + 1):
                a = yaw + .22 + i * (6.283 - .44) / n
                pads.v.append(c + V(math.cos(a) * size * ring, y + .005 * math.sin(a * 3), math.sin(a) * size * ring)); pads.c.append((.86 if ring < 1 else 1., 0, tone))
        for i in range(n):
            a = start + 1 + i; pads.f += [(start, a + 1, a), (a, a + 1, a + n + 2, a + n + 1)]
    for c, size in placed[:2 + k]:
        c = c + V(size * .9, .012, 0)
        for ring, count, tilt, long in ((0, 8, .35, .075), (1, 7, .85, .062), (2, 5, 1.25, .045)):
            for i in range(count):
                a = (i + ring * .5) * 6.283 / count; out = V(math.cos(a), 0, math.sin(a)); side = V(-out[2], 0, out[0])
                path = [c + out * long * t * math.cos(tilt) * (1 - .1 * t) + V(0, long * math.sin(tilt) * t ** 1.4 + .004 * ring, 0) for t in (.05, .55, 1)]
                flowers.ribbon(path, [.006, .015, .0015], side, .5, .62, 0)
    pads.done(f"Lily Pads {k}"); flowers.done(f"Lily Flowers {k}")


# ------------------------------------------------------------------ export
for o in list(bpy.data.objects):
    if o.type != "MESH" or o.name in ("Cube",): bpy.data.objects.remove(o)
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=args[0], use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                         apply_scale_options="FBX_SCALE_ALL", colors_type="LINEAR", mesh_smooth_type="OFF", add_leaf_bones=False, bake_anim=False)
if len(args) > 1:
    bpy.ops.wm.save_as_mainfile(filepath=args[1])
