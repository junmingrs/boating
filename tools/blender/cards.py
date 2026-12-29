"""Models twigs, grass and splashing water in 3D and photographs them as picture cards.

blender -b --factory-startup -P cards.py -- <spruce|leaves|grass|splash> <output.png>
Plant pictures hold four different plants in a 2 x 2 grid; splash writes three stages, <output>_0..2.png.
"""
import math, sys
import bpy, numpy as np

kind, target = sys.argv[sys.argv.index("--") + 1:]
r = np.random.default_rng(5)
A = lambda *a: np.array(a, float)
scene = bpy.context.scene
for o in list(bpy.data.objects): bpy.data.objects.remove(o)


class Shape:
    def __init__(self): self.v, self.f, self.c = [], [], []
    def add(self, points, faces, colour):
        s = len(self.v); self.v += [tuple(p) for p in points]; self.f += [tuple(s + i for i in f) for f in faces]; self.c += [(*colour, 1)] * len(points)
    def strip(self, a, b, wa, wb, colour):  # flat ribbon facing the camera
        d = b - a; s = A(-d[1], d[0], 0); s /= max(np.linalg.norm(s), 1e-9)
        self.add([a - s * wa, a + s * wa, b + s * wb, b - s * wb], [(0, 1, 2, 3)], colour)
    def build(self, material):
        m = bpy.data.meshes.new(kind); m.from_pydata(self.v, [], self.f)
        m.color_attributes.new("Col", "FLOAT_COLOR", "POINT").data.foreach_set("color", np.asarray(self.c, np.float32).ravel())
        m.materials.append(material); o = bpy.data.objects.new(kind, m); scene.collection.objects.link(o); return o


def plant_material():
    m = bpy.data.materials.new("plant"); m.use_nodes = True; t = m.node_tree
    p = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED"); p.inputs["Roughness"].default_value = .9
    c = t.nodes.new("ShaderNodeVertexColor"); c.layer_name = "Col"; t.links.new(c.outputs[0], p.inputs["Base Color"]); return m

def photograph(path, size, scale, samples, x=.0, y=.0, tilt=None):
    scene.render.engine = "CYCLES"; scene.cycles.samples = samples; scene.cycles.use_denoising = False
    scene.render.film_transparent = True; scene.render.resolution_x = scene.render.resolution_y = size
    scene.view_settings.view_transform = "Standard"; scene.render.image_settings.color_mode = "RGBA"
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); scene.collection.objects.link(cam); scene.camera = cam
    cam.data.type = "ORTHO"; cam.data.ortho_scale = scale; cam.location = tilt[0] if tilt else (x, y, 5)
    if tilt: cam.rotation_euler = tilt[1]
    scene.render.filepath = path; bpy.ops.render.render(write_still=True)

def sky(strength, top=(1, 1, 1), bottom=(1, 1, 1)):
    w = bpy.data.worlds.new("w"); scene.world = w; w.use_nodes = True; t = w.node_tree
    b = next(n for n in t.nodes if n.type == "BACKGROUND"); b.inputs[1].default_value = strength
    g = t.nodes.new("ShaderNodeTexCoord"); s = t.nodes.new("ShaderNodeSeparateXYZ"); k = t.nodes.new("ShaderNodeValToRGB")
    k.color_ramp.elements[0].color, k.color_ramp.elements[1].color = (*bottom, 1), (*top, 1); k.color_ramp.elements[0].position = .0; k.color_ramp.elements[1].position = .6
    t.links.new(g.outputs["Generated"], s.inputs[0]); t.links.new(s.outputs[2], k.inputs[0]); t.links.new(k.outputs[0], b.inputs[0])


# ------------------------------------------------------------------ plants, each in its own unit square
def spruce(s, at):
    wood, z = (.13, .085, .055), lambda: r.normal(0, .004)
    def twig(a, heading, long, level, bend):
        n = max(3, int(long / .022)); p = a.copy(); d = heading; step = long / n; side = r.choice([-1, 1])
        for i in range(n):
            t = i / n; q = p + A(math.cos(d), math.sin(d), 0) * step + A(0, 0, z() * .4)
            thick = (.0062, .0032, .0018)[level] * (1 - .75 * t); s.strip(p, q, thick, thick * .93, wood)
            young = .25 + .75 * t if level else .3
            for k in range(int(step / (.0021 if level else .0040))):
                f = r.random(); b = p + (q - p) * f + A(0, 0, .002); lift = r.uniform(-.9, 1.); out = r.choice([-1, 1]) * r.uniform(.55, 1.15)
                l = r.uniform(.017, .027) * (1 - .3 * t); e = b + A(math.cos(d + out), math.sin(d + out), lift * .6) * l
                g = r.uniform(.65, 1.2) * (.75 + .5 * young); s.strip(b, e, .0021, .0008, (.062 * g, .112 * g * (.9 + .15 * young), .050 * g))
            if level < 2 and t > (.05 if level else .07) and r.random() < (.92 if level else .62):
                side = -side if r.random() < .85 else side
                if level == 0: reach = .50 * (1 - t) ** .60 * min(1, .62 + t * 3.) * r.uniform(.66, 1.1) + .03
                else: reach = long * .42 * (1 - t) * r.uniform(.5, 1.1) + .012
                twig(q, d + side * r.uniform(.82, 1.12), reach, level + 1, -side * r.uniform(.10, .40))
            d += bend * step / long + r.normal(0, .035); p = q
    twig(at + A(.5, .004, 0), math.pi / 2 + r.normal(0, .03), .93, 0, r.normal(0, .12))

def leaf(s, base, d, size, tone):
    side, n = np.cross(d, r.normal(size=3) * .55 + A(0, 0, 1)), None; side /= np.linalg.norm(side); n = np.cross(side, d)
    w = size * r.uniform(.27, .36); fold = r.uniform(.05, .28)
    ring = [(0, 0), (.2, .72), (.45, 1), (.75, .62), (1, 0)]
    pts = [base + d * size * t - n * size * .12 * t * t for t, _ in ring] + [base + d * size * t + side * w * k * q + n * w * fold * k - n * size * .12 * t * t for q in (1, -1) for t, k in ring[1:4]]
    s.add(pts, [(0, 1, 5), (1, 2, 6, 5), (2, 3, 7, 6), (3, 4, 7), (0, 8, 1), (1, 8, 9, 2), (2, 9, 10, 3), (3, 10, 4)], tone)

def leaves(s, at):
    c = at + A(.5, .5, 0); start = r.uniform(0, 6.283); arms = r.integers(9, 12)
    for i in range(arms):
        h = start + i * 6.283 / arms + r.normal(0, .3); long = r.uniform(.20, .43); p = c + A(r.normal(0, .03), r.normal(0, .03), r.uniform(-.1, .1)); n = 11
        for k in range(n):
            q = p + A(math.cos(h), math.sin(h), r.normal(0, .2)) * long / n; s.strip(p, q, .0038 * (1.15 - k / n), .0036 * (1.05 - k / n), (.10, .075, .05))
            for side in (-1, 1) if r.random() < .75 else (r.choice([-1, 1]),):
                a = h + side * r.uniform(.45, 1.25); d = A(math.cos(a), math.sin(a), r.uniform(-.75, .75)); d /= np.linalg.norm(d); g = r.uniform(.6, 1.25)
                b = q + d * r.uniform(.004, .05); size = r.uniform(.055, .092)
                if np.abs(b + d * size - c)[:2].max() < .485: leaf(s, b, d, size, (.115 * g * r.uniform(.8, 1.25), .165 * g, .045 * g))
            h += r.normal(0, .13); p = q

def grass(s, at):
    for i in range(74):
        x = .5 + np.clip(r.normal(0, .085), -.16, .16); lean = r.normal(0, .20) + (x - .5) * 1.1; tall = r.uniform(.30, .95) * r.uniform(.6, 1); w = r.uniform(.0042, .0085); dry = r.random() < .24; g = r.uniform(.65, 1.2)
        tone = (.32 * g, .265 * g, .135 * g) if dry else (.115 * g, .175 * g, .050 * g); p = None; z = r.uniform(-.2, .2)
        curl = r.uniform(.05, .32)
        for k in range(10):
            t = k / 9; q = at + A(min(.985, max(.015, x + lean * t ** 1.8)), .001 + tall * t * (1 - curl * t * t), z)
            if p is not None: s.strip(p, q, w * (1 - (t - .11) ** 2.2), w * (1.001 - t ** 2.2), tuple(np.array(tone) * (.45 + .75 * t)))
            p = q
        if dry and tall > .6:
            for k in range(9): b = p + A(r.normal(0, .004), -.010 * k, .01); s.strip(b, b + A(r.choice([-1, 1]) * .009, .017, 0), .0025, .0012, (.36 * g, .29 * g, .17 * g))


def splash(stage):
    """Water thrown up by a blade: a torn sheet with fingers that break into beads. One metre box, y up."""
    import openvdb
    size = 200; field = np.zeros((size, size, size), np.float32); to = lambda p: (np.asarray(p) + A(.5, 0, .5)) * size
    def blob(p, radius, stretch=None):
        c = to(p); rad = radius * size; w = int(rad * 2.6) + 2; lo = np.maximum(c.astype(int) - w, 0); hi = np.minimum(c.astype(int) + w, size)
        if (hi <= lo).any(): return
        g = np.stack(np.meshgrid(*[np.arange(lo[i], hi[i]) for i in range(3)], indexing="ij"), -1) - c; d = np.sqrt((g * g).sum(-1)) / rad
        view = field[lo[0]:hi[0], lo[1]:hi[1], lo[2]:hi[2]]; view += np.exp(2.2 * (1 - d * d)).clip(0, 6)
    age = (.42, .74, 1.05)[stage]; q = np.random.default_rng(40 + stage)
    for i in range(46):
        a = i * 2.399; out = q.uniform(.10, .34); up = q.uniform(.55, 1.25) * (1 - .35 * (out - .1) / .24); rim = A(math.cos(a) * .075, 0, math.sin(a) * .055)
        path = lambda t: rim + A(math.cos(a) * out * t, max(0, up * t - .82 * t * t), math.sin(a) * out * t)
        low = 0 if stage == 0 else (.10, .22)[stage - 1]; n = 26
        for k in range(n):
            t = age * (low + (1 - low) * k / (n - 1)) * .72; thin = .0105 * (1.15 - .75 * k / n) * (1, .82, .60)[stage]
            broken = stage and math.sin(k * (1.1 + .5 * stage) + a * 3) < (-.55, -.05)[stage - 1]
            if not broken: blob(path(t) + q.normal(0, .0016, 3), thin)
        blob(path(age * .74), q.uniform(.010, .017) * (1, .95, .8)[stage])
        for k in range((2, 6, 9)[stage]): blob(path(age * q.uniform(.55, 1.05)) + q.normal(0, .022, 3), q.uniform(.0035, .0085))
    if stage < 2:
        for i in range(420):  # the sheet between the fingers
            a, h = q.uniform(0, 6.283), q.random() ** 1.6 * (.17, .10)[stage]; blob(A(math.cos(a) * (.078 + h * .42), h, math.sin(a) * (.058 + h * .42)), .0105 * (1 - h * 2.6))
    grid = openvdb.FloatGrid(background=0.); grid.copyFromArray(field); pts, quads = grid.convertToQuads(isovalue=1.0)
    pts = pts / size - A(.5, 0, .5); m = bpy.data.meshes.new("water"); m.from_pydata(pts.tolist(), [], quads.tolist()); m.polygons.foreach_set("use_smooth", [True] * len(quads))
    o = bpy.data.objects.new("water", m); scene.collection.objects.link(o); return o

if kind == "splash":
    m = bpy.data.materials.new("water"); m.use_nodes = True; t = m.node_tree; out = next(n for n in t.nodes if n.type == "OUTPUT_MATERIAL")
    shine, clear, blend, edge, foam, add = [t.nodes.new(k) for k in ("ShaderNodeBsdfAnisotropic", "ShaderNodeBsdfTransparent", "ShaderNodeMixShader", "ShaderNodeLayerWeight", "ShaderNodeBsdfDiffuse", "ShaderNodeMixShader")]
    shine.inputs["Roughness"].default_value = .12; edge.inputs[0].default_value = .62; add.inputs[0].default_value = .30
    t.links.new(foam.outputs[0], add.inputs[2]); t.links.new(shine.outputs[0], add.inputs[1]); t.links.new(edge.outputs["Facing"], blend.inputs[0])
    t.links.new(clear.outputs[0], blend.inputs[1]); t.links.new(add.outputs[0], blend.inputs[2]); t.links.new(blend.outputs[0], out.inputs[0])
    sky(1., (1.25, 1.25, 1.25), (.10, .11, .12))
    for stage in range(3):
        o = splash(stage); o.data.materials.append(m); o.rotation_euler = (math.pi / 2, 0, 0)
        photograph(f"{target[:-4]}_{stage}.png", 512, .78, 48, tilt=((0, -4, .372), (math.pi / 2 - .05, 0, 0))); bpy.data.objects.remove(o)
else:
    s = Shape()
    for i in range(4): {"spruce": spruce, "leaves": leaves, "grass": grass}[kind](s, A(i % 2, i // 2, 0))
    s.build(plant_material()); sky(1.); photograph(target, 2048, 2, 24, 1, 1); print("FACES", len(s.f))
