# Turns one Poly Haven tree file into light game trees: near, mid and far versions that share pictures.
# blender -b FILE.blend -P nature.py -- KIND OUTDIR
import bpy, sys, os, json, numpy as np, mathutils
KIND, OUT = sys.argv[sys.argv.index('--') + 1:][:2]
rng = np.random.default_rng(7)
D = bpy.data
SPEC = {  # source meshes, final height in metres, share of twigs kept near / mid, bark triangles near / mid, first far picture
 'Fir': dict(src=['fir_tree_01_a_LOD2', 'fir_tree_01_b_LOD2', 'fir_tree_01_c_LOD2'], h=[13.0, 10.6, 10.4], keep=[(.62, .13), (.8, .2), (1, .5)], bark=[(6500, 900), (5000, 800), (4500, 700)], leaf='twig', cell=0, wide=1.18, tint=(1.10, 1.12, 1.0)),
 'Young': dict(src=['fir_sapling_medium_a_LOD2', 'fir_sapling_medium_b_LOD2', 'fir_sapling_medium_c_LOD2'], h=[7.6, 6.2, 4.6], keep=[(1, .45)] * 3, bark=[(3200, 500), (1800, 350), (1800, 350)], leaf='twigs', cell=6, wide=1.10, tint=(1.10, 1.12, 1.0)),
 'Pine': dict(src=['pine_tree_01_a_LOD2', 'pine_tree_01_b_LOD2'], h=[13.4, 10.4], keep=[(1, .30)] * 2, bark=[(7000, 1100), (6000, 1000)], leaf='twig', cell=12, wide=1.12, tint=(.86, 1.16, .92),
   clusters=[(f'pine_tree_01_twig_{c}_LOD2', f'pine_tree_01_twig_{c}') for c in 'abcdefg']),
 'Leafy': dict(src=['tree_small_02_LOD1'], h=[8.6], keep=[(1, .28)], bark=[(9000, 1500)], leaf='leaves', cell=16, wide=1.05, tint=(1, 1, 1),
   clusters=[(f'tree_small_02_leaves_{c}_LOD1', f'tree_small_02_leaves_{c}_LOD0') for c in 'abcd']),
 'Gnarled': dict(src=['island_tree_01_LOD1'], h=[7.2], keep=[(1, .30)], bark=[(6000, 1500)], leaf='leaves', cell=18, wide=1.05, tint=(1, 1.04, 1),
   clusters=[(f'island_tree_01_{p}_{c}_LOD1', f'island_tree_01_{p}_{c}_LOD0') for p, s in (('leaves', 'abc'), ('branches', 'abcd')) for c in s]),
}[KIND]
nrm = lambda a: a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)

def read(o):
    m = o.data; m.calc_loop_triangles(); n = len(m.loop_triangles)
    co = np.empty(len(m.vertices) * 3, 'f'); m.attributes['position'].data.foreach_get('vector', co); co = co.reshape(-1, 3).astype('d')
    vi = np.empty(n * 3, 'i'); m.loop_triangles.foreach_get('vertices', vi); li = np.empty(n * 3, 'i'); m.loop_triangles.foreach_get('loops', li)
    mi = np.empty(n, 'i'); m.loop_triangles.foreach_get('material_index', mi)
    def uv(name):
        a = m.attributes[name]; k = 3 if a.data_type == 'FLOAT_VECTOR' else 2
        u = np.empty(len(a.data) * k, 'f'); a.data.foreach_get('vector', u); return u.reshape(-1, k)[li, :2].reshape(n, 3, 2)
    return co, vi.reshape(n, 3), mi, uv, [x.name for x in m.materials]

def parts(tris, n):
    e = np.concatenate([tris[:, :2], tris[:, 1:]]); p = np.arange(n)
    while True:
        a = np.minimum(p[e[:, 0]], p[e[:, 1]]); q = p.copy(); np.minimum.at(q, e[:, 0], a); np.minimum.at(q, e[:, 1], a); q = q[q]
        if (q == p).all(): return p
        p = q

# ---------------------------------------------------------------- pictures
def image(mat, *words):
    for n in mat.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image and any(w in n.image.name for w in words) and 'dry' not in n.image.name: return n
def glow(mat, mode, axes, tint=(1, 1, 1)):
    """Make a material show only its colour, or only which way it faces."""
    t = mat.node_tree; N, L = t.nodes, t.links
    out = next(n for n in N if n.type == 'OUTPUT_MATERIAL' and n.is_active_output)
    for l in list(L):
        if l.to_node == out and l.to_socket.name == 'Displacement': L.remove(l)
    em = N.new('ShaderNodeEmission')
    if mode == 'colour':
        src = image(mat, '_diff').outputs[0]
        mul = N.new('ShaderNodeMix'); mul.data_type = 'RGBA'; mul.blend_type = 'MULTIPLY'; s = [i for i in mul.inputs if i.enabled]
        s[0].default_value = 1; L.new(src, s[1]); s[2].default_value = (*tint, 1); col = next(o for o in mul.outputs if o.enabled)
        ao = N.new('ShaderNodeAttribute'); ao.attribute_name = 'Shade'
        if mat.get('shade'):
            m2 = N.new('ShaderNodeVectorMath'); m2.operation = 'MULTIPLY'; L.new(col, m2.inputs[0]); L.new(ao.outputs['Color'], m2.inputs[1]); col = m2.outputs[0]
        L.new(col, em.inputs[0])
    else:
        g = N.new('ShaderNodeNewGeometry'); src = g.outputs['Normal']; comb = N.new('ShaderNodeCombineXYZ')
        for i, ax in enumerate(axes):
            d = N.new('ShaderNodeVectorMath'); d.operation = 'DOT_PRODUCT'; L.new(src, d.inputs[0]); d.inputs[1].default_value = ax
            h = N.new('ShaderNodeMath'); h.operation = 'MULTIPLY_ADD'; L.new(d.outputs['Value'], h.inputs[0]); h.inputs[1].default_value = .5; h.inputs[2].default_value = .5; L.new(h.outputs[0], comb.inputs[i])
        L.new(comb.outputs[0], em.inputs[0])
    a = image(mat, '_alpha'); last = em.outputs[0]
    if a:
        tr = N.new('ShaderNodeBsdfTransparent'); mx = N.new('ShaderNodeMixShader'); L.new(a.outputs[0], mx.inputs[0]); L.new(tr.outputs[0], mx.inputs[1]); L.new(em.outputs[0], mx.inputs[2]); last = mx.outputs[0]
    L.new(last, out.inputs['Surface'])

def stage():
    s = D.scenes.new('Stage'); bpy.context.window.scene = s; s.render.engine = 'CYCLES'
    p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'OPTIX'; p.refresh_devices()
    for d in p.devices: d.use = d.type == 'OPTIX'
    s.cycles.device = 'GPU'; s.cycles.samples = 48; s.cycles.use_denoising = False; s.cycles.transparent_max_bounces = 64; s.cycles.max_bounces = 0
    s.render.film_transparent = True; s.render.image_settings.file_format = 'PNG'; s.render.image_settings.color_mode = 'RGBA'
    w = D.worlds.new('Dark'); s.world = w; w.use_nodes = True; next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND').inputs[1].default_value = 0
    c = D.objects.new('Eye', D.cameras.new('Eye')); s.collection.objects.link(c); s.camera = c; c.data.type = 'ORTHO'; c.data.clip_end = 500
    return s, c
def photo(s, c, objs, mid, right, up, w, h, px, name, tint=(1, 1, 1)):
    """Straight-on picture of w by h metres: colour with cut-out, and the direction each spot faces."""
    right, up = mathutils.Vector(right), mathutils.Vector(up); to = right.cross(up)
    c.matrix_world = mathutils.Matrix((right, up, to)).transposed().to_4x4(); c.location = mathutils.Vector(mid) + to * 60
    c.data.ortho_scale = 1; s.render.resolution_x, s.render.resolution_y = px
    # The camera frame is square to its longer side; pixel shape makes up the rest.
    c.data.sensor_fit = 'HORIZONTAL'; c.data.ortho_scale = w
    s.render.pixel_aspect_x, s.render.pixel_aspect_y = (1, 1)
    ratio = (h / px[1]) / (w / px[0])
    if ratio >= 1: s.render.pixel_aspect_y = ratio
    else: s.render.pixel_aspect_x = 1 / ratio
    for mode in ('colour', 'facing'):
        keep = {}
        done = []
        for o in objs:
            e = D.objects.new('shot', D.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()), depsgraph=bpy.context.evaluated_depsgraph_get()))
            e.matrix_world = o.get('pose') and mathutils.Matrix([o['pose'][i:i + 4] for i in range(0, 16, 4)]) or mathutils.Matrix()
            for k, m in enumerate(e.data.materials):
                if not m: continue
                if m.name not in keep: keep[m.name] = m.copy(); glow(keep[m.name], mode, (right, up, to), tint)
                e.data.materials[k] = keep[m.name]
            s.collection.objects.link(e); done.append(e)
        s.view_settings.view_transform = 'Standard' if mode == 'colour' else 'Raw'
        s.render.filepath = f'{OUT}/{name}_{mode}.png'; bpy.ops.render.render(write_still=True)
        for e in done: D.objects.remove(e)

# ---------------------------------------------------------------- twigs
stagescene = None
def cards():
    """Photograph each original twig from two sides. Returns, per twig, its two bent cards."""
    global stagescene
    names = SPEC['clusters']; side = 4 if len(names) * 2 > 9 else 3; res = []
    s, c = stagescene = stage()
    for k, (light, full) in enumerate(names):
        co = read(D.objects[light])[0]; lo, hi = co.min(0), co.max(0); mid, size = (lo + hi) / 2, (hi - lo) * 1.04
        thin, mid_ax, long_ax = np.argsort(size); E = np.eye(3); pair = []
        src = D.objects[full]; s.collection.objects.link(src) if src.name not in s.collection.objects else None; bpy.context.view_layer.update()
        src.hide_render = True  # only its copy is photographed
        for j, across in enumerate((mid_ax, thin)):
            r, u = E[across], E[long_ax]; w, h = size[across], size[long_ax]; cell = k * 2 + j
            photo(s, c, [src], mid, r, u, w, h, (int(2048 / side),) * 2, f'{KIND}_t{cell}', SPEC['tint'])
            x, y = cell % side, cell // side; pad = .003
            P, U = [], []
            t = np.cross(r, u)
            for a in (-1, 0, 1):
                for b in (-1, 1): P.append(mid + r * a * w / 2 + u * b * h / 2 - t * (abs(a) - .5) * w * .16); U.append(((x + pad + (a + 1) / 2 * (1 - 2 * pad)) / side, (y + pad + (b + 1) / 2 * (1 - 2 * pad)) / side))
            T = [(0, 1, 3), (0, 3, 2), (2, 3, 5), (2, 5, 4)]
            pair.append((np.array(P)[T], np.array(U)[T]))
        s.collection.objects.unlink(src)
        res.append(pair)
    return res, side
FAR = lambda n: [n // 6, n * 2 // 5, n * 5 // 7]
FAR0 = lambda n: [0, n // 10, n // 4]
def locate(co):
    """Find where every original twig was stamped onto the tree. Stems and leaves may be stored apart."""
    src = []
    for k, (l, _) in enumerate(SPEC['clusters']):
        a, t, mi, _, mats = read(D.objects[l]); groups = [np.unique(t[mi == i]) for i in np.unique(mi)]; groups.sort(key=lambda g: not any('_' + SPEC['leaf'] == m[-len(SPEC['leaf']) - 1:] for m in [mats[mi[np.isin(t[:, 0], g)][0]]]))
        src.append((k, a, True))
        if len(groups) > 1: src += [(k, a[g], i == 0) for i, g in enumerate(groups)]
    src.sort(key=lambda x: -len(x[1])); pick = [np.unique(np.linspace(0, len(a) - 1, 48).astype(int)) for _, a, _ in src]
    A = [np.c_[a[p], np.ones(len(p))] for (_, a, _), p in zip(src, pick)]; inv = [np.linalg.pinv(a) for a in A]
    # Stretching is the same everywhere in a stamped copy, so two pairs of points rule most places out at once.
    d = [np.linalg.norm(a[pick[i][FAR(len(pick[i]))]] - a[pick[i][FAR0(len(pick[i]))]], axis=1) for i, (_, a, _) in enumerate(src)]
    found, i, covered = [], 0, np.zeros(len(co), bool)
    while i < len(co):
        for j, (k, a, card) in enumerate(src):
            if i + len(a) > len(co): continue
            r = np.linalg.norm(co[i + pick[j][FAR(len(pick[j]))]] - co[i + pick[j][FAR0(len(pick[j]))]], axis=1) / np.maximum(d[j], 1e-9)
            if r.min() < .05 or r.max() > r.min() * 1.02: continue
            q = co[i + pick[j]]; M = inv[j] @ q
            if np.abs(A[j] @ M - q).max() < 2e-3:
                if card: found.append((k, M))
                covered[i:i + len(a)] = True; i += len(a); break
        else: i += 1
    print('NATURE', KIND, 'twigs found', len(found), 'vertices not in a twig', (~covered).sum(), 'of', len(co)); return found, covered

# ---------------------------------------------------------------- building
def shade(pts, leaf, cell):
    """How much sky each point sees through the leaves around it."""
    ctr = leaf.mean(1); area = np.linalg.norm(np.cross(leaf[:, 1] - leaf[:, 0], leaf[:, 2] - leaf[:, 0]), axis=1) / 2
    lo = ctr.min(0) - cell; dim = np.ceil((ctr.max(0) + cell - lo) / cell).astype(int) + 1; g = np.zeros(dim); np.add.at(g, tuple(((ctr - lo) / cell).astype(int).T), area / cell ** 3)
    acc = np.zeros(len(pts)); dirs = []
    for i in range(18):
        z = 1 - (i + .5) / 18 * 1.35; a = i * 2.39996; dirs.append((np.sqrt(max(0, 1 - z * z)) * np.cos(a), np.sqrt(max(0, 1 - z * z)) * np.sin(a), z))
    for d in np.array(dirs):
        tau = np.zeros(len(pts))
        for t in np.arange(1, 9):
            q = ((pts + d * cell * t - lo) / cell).astype(int); ok = ((q >= 0) & (q < dim)).all(1); tau[ok] += g[tuple(q[ok].T)] * cell
        acc += np.exp(-tau * .55)
    acc /= len(dirs); return np.clip((acc / np.percentile(acc, 96)) ** 1.15, .16, 1)
def mesh(name, P, U, N, C, mat, smooth_from=None):
    n = len(P); m = D.meshes.new(name); m.vertices.add(n * 3); m.vertices.foreach_set('co', P.reshape(-1).astype('f'))
    m.loops.add(n * 3); m.loops.foreach_set('vertex_index', np.arange(n * 3)); m.polygons.add(n); m.polygons.foreach_set('loop_start', np.arange(0, n * 3, 3))
    m.uv_layers.new(name='UVMap').data.foreach_set('uv', U.reshape(-1).astype('f'))
    c = m.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT'); c.data.foreach_set('color', np.c_[C, np.ones(n * 3)].reshape(-1).astype('f'))
    s = m.attributes.new('Shade', 'FLOAT_COLOR', 'POINT'); a = C[:, :1]; s.data.foreach_set('color', np.c_[a, a, a, np.ones(n * 3)].reshape(-1).astype('f'))
    m.materials.append(mat); m.update(); m.polygons.foreach_set('use_smooth', np.ones(n, bool)); m.normals_split_custom_set_from_vertices(N.astype('f'))
    m.color_attributes.active_color = m.color_attributes['Col']; m.color_attributes.render_color_index = 0
    o = D.objects.new(name, m); D.scenes[0].collection.objects.link(o); return o
def simplify(co, tris, uv, target, big=False, thick=9):
    """Fewer triangles for bark, keeping its picture in place."""
    if big:
        q = np.unique(parts(tris, len(co))[tris[:, 0]], return_inverse=True)[1]; size = np.zeros(q.max() + 1); lo, hi = np.full((len(size), 3), 1e9), np.full((len(size), 3), -1e9)
        for c in range(3): np.minimum.at(lo, q, co[tris[:, c]]); np.maximum.at(hi, q, co[tris[:, c]])
        size = np.linalg.norm(hi - lo, axis=1); keep = np.isin(q, np.argsort(-size)[:max(1, min(len(size), int(target // 14)))]); tris, uv = tris[keep], uv[keep]
    used, idx = np.unique(tris, return_inverse=True); idx = idx.reshape(-1, 3); m = D.meshes.new('tmp'); m.from_pydata(co[used], [], idx.tolist()); m.uv_layers.new(name='UVMap').data.foreach_set('uv', uv.reshape(-1).astype('f')); m.update()
    o = D.objects.new('tmp', m); D.scenes[0].collection.objects.link(o); d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, target / len(tris))
    bpy.context.window.scene = D.scenes[0]; dg = bpy.context.evaluated_depsgraph_get(); e = o.evaluated_get(dg); r = D.meshes.new_from_object(e, depsgraph=dg); D.objects.remove(o)
    r.calc_loop_triangles(); n = len(r.loop_triangles); v = np.empty(n * 3, 'i'); r.loop_triangles.foreach_get('vertices', v); l = np.empty(n * 3, 'i'); r.loop_triangles.foreach_get('loops', l)
    c = np.empty(len(r.vertices) * 3, 'f'); r.vertices.foreach_get('co', c); c = c.reshape(-1, 3); u = np.empty(len(r.loops) * 2, 'f'); r.uv_layers[0].data.foreach_get('uv', u); u = u.reshape(-1, 2)
    P = c[v].reshape(n, 3, 3); f = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); vn = np.zeros_like(c); [np.add.at(vn, v.reshape(-1, 3)[:, k], f) for k in range(3)]
    long = np.max([np.linalg.norm(P[:, a] - P[:, (a + 1) % 3], axis=1) for a in range(3)], 0); ok = np.linalg.norm(f, axis=1) / np.maximum(long, 1e-9) < thick  # no flaps between neighbouring branches
    return P[ok], u[l].reshape(n, 3, 2)[ok], nrm(vn)[v].reshape(n, 3, 3)[ok].reshape(-1, 3)
def thin(P, U, part, keep, grow):
    ids = np.unique(part); chosen = ids[rng.permutation(len(ids))[:max(1, round(len(ids) * keep))]]; ok = np.isin(part, chosen); P, U, q = P[ok], U[ok], np.unique(part[ok], return_inverse=True)[1]
    n = q.max() + 1; mid = np.zeros((n, 3)); np.add.at(mid, q, P.mean(1)); mid = (mid / np.bincount(q)[:, None])[q][:, None]
    return mid + (P - mid) * grow / np.sqrt(keep), U
def leafmesh(name, P, U, top, mat, conifer):
    pts = P.reshape(-1, 3); mid = P.mean((0, 1)); g = nrm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])).repeat(3, 0)
    if conifer: out = nrm(np.c_[pts[:, :2] - mid[:2], np.full(len(pts), .35)])
    else: out = nrm((pts - mid) / np.maximum(np.ptp(pts, 0), .1))
    g *= np.where((g * out).sum(1) < 0, -1, 1)[:, None]; N = nrm(g * .6 + out * .6 + np.array([0, 0, .25]))
    ao = shade(pts, P, top / 32); h = pts[:, 2] / top; r = np.linalg.norm(pts[:, :2] - mid[:2], axis=1) / top
    tone = np.repeat(rng.uniform(.3, .7, len(P) // 2 + 1), 2)[:len(P)].repeat(3)
    return mesh(name, P, U, N, np.c_[ao, np.clip(h * .7 + r, 0, 1), tone], mat)

made, far, info = [], [], {}
clusters = side = None
if 'clusters' in SPEC: clusters, side = cards()
leafmat = D.materials.new(KIND + ' Leaf'); leafmat.use_nodes = True
def picture(mat, path, alpha=None):
    t = mat.node_tree
    n = t.nodes.new('ShaderNodeTexImage'); n.image = D.images.load(path); n.image.name = 'x_diff'
    if alpha: a = t.nodes.new('ShaderNodeTexImage'); a.image = D.images.load(alpha); a.image.colorspace_settings.name = 'Non-Color'; a.image.name = 'x_alpha'
    mat['shade'] = 1
for v, name in enumerate(SPEC['src']):
    co, tris, mi, uv, mats = read(D.objects[name]); H = co[:, 2].max(); up = SPEC['h'][v] / H; S = np.array([up * SPEC['wide'], up * SPEC['wide'], up])
    isleaf = np.array(['_' + SPEC['leaf'] in m.replace(KIND, '') and m.endswith(SPEC['leaf']) for m in mats])[mi]
    if clusters:
        found, covered = locate(co); LP, LU, LQ = [], [], []
        for q, (k, M) in enumerate(found):
            for P, U in clusters[k]: LP.append(np.c_[P.reshape(-1, 3), np.ones(P.size // 3)] @ M); LU.append(U); LQ += [q] * len(P)
        LP, LU, LQ = np.concatenate(LP).reshape(-1, 3, 3), np.concatenate(LU), np.array(LQ); wood = (~isleaf) & ~covered[tris[:, 0]]; print('NATURE leaf triangles missed', (isleaf & ~covered[tris[:, 0]]).sum())
        grow = 1.12
    else:
        LP, LU = co[tris[isleaf]], uv('UVMap')[isleaf]; LQ = parts(tris, len(co))[tris[isleaf][:, 0]]; wood = ~isleaf; grow = 1.05
    LP = LP * S
    # Bark: smooth trunks get a wrapped picture; branches keep theirs, scaled the way the original material does.
    base = uv('UVMap'); groups = {}
    for k, m in enumerate(mats):
        f = wood & (mi == k)
        if not f.any(): continue
        if KIND in ('Fir', 'Pine', 'Young'):
            u = base[f] * (1.2, .1); label = 'Bark'
            if KIND == 'Young': u = base[f] * (1.2, .1)
            if 'dead' in m: u = base[f]
            if 'trunk' in m:
                P = co[tris[f]]; z = P[..., 2]; bins = np.clip((z / H * 40).astype(int), 0, 40); cx = np.zeros((41, 2)); cnt = np.maximum(np.bincount(bins.reshape(-1), minlength=41), 1)
                for a in (0, 1): cx[:, a] = np.bincount(bins.reshape(-1), P[..., a].reshape(-1), 41) / cnt
                a = np.arctan2(P[..., 1] - cx[bins][..., 1], P[..., 0] - cx[bins][..., 0]) / 6.28318; a = np.where((a.max(1) - a.min(1) > .5)[:, None] & (a < 0), a + 1, a); u = np.stack([a * 2, z * .7], -1)
        elif KIND == 'Leafy': label, u = ('Bark', uv('UV_map_01')[f] * (3, .6)) if 'branches' in m else ('Trunk', base[f])
        else: label, u = ('Bark', base[f] * (15, 3.4)) if 'branches' in m else ('Trunk', base[f])
        groups.setdefault(label, []).append((tris[f], u, 'trunk' in m or label == 'Trunk'))
    total = sum(len(t) for g in groups.values() for t, _, k in g if not k) or 1; objs = []
    for tier, near in (('Near', True), ('Mid', False)):
        P, U = thin(LP, LU, LQ, SPEC['keep'][v][0 if near else 1], grow * (1 if near else .92))
        o = leafmesh(f'{KIND} {v} {tier} Leaf', P, U, SPEC['h'][v], leafmat, KIND in ('Fir', 'Pine', 'Young')); made.append(o); leaves = P
        if near: objs.append(o)
        for label, g in groups.items():
            got = []
            for t, u, trunk in g:  # a trunk keeps its own share, so thousands of thin branches never eat into it
                goal = (1400 if near else 260) if trunk else SPEC['bark'][v][0 if near else 1] * len(t) / total
                got.append(simplify(co, t, u, goal, not near and not trunk, 9 if trunk else .09))
            P, U, N = (np.concatenate(x) for x in zip(*got)); P = P * S
            mat = D.materials.get(f'{KIND} {label}') or D.materials.new(f'{KIND} {label}'); mat.use_nodes = True
            C = np.c_[shade(P.reshape(-1, 3), leaves, SPEC['h'][v] / 32), np.clip(P.reshape(-1, 3)[:, 2] / SPEC['h'][v], 0, 1) * .7, np.full(P.size // 3, .5)]
            b = mesh(f'{KIND} {v} {tier} {label}', P, U, N, C, mat); made.append(b)
            if near: objs.append(b)
    far.append(objs); print('NATURE', KIND, v, {o.name: len(o.data.polygons) for o in made if o.name.startswith(f'{KIND} {v} ')})
if KIND == 'Gnarled':  # bushes: the same leaves on a low dome
    for b in range(3):
        P, U = [], []
        for i in range(120):
            d = nrm(rng.normal(size=3) + (0, 0, .5)); d[2] = abs(d[2]); at = d * (1.0, 1.0, .85) * np.sqrt(rng.uniform(.12, .85)); y = nrm(d + rng.normal(size=3) * .5 + (0, 0, .4)); x = nrm(np.cross(y, rng.normal(size=3))); R = np.stack([x, y, np.cross(x, y)]) * rng.uniform(1.6, 2.4)
            for p, u in clusters[rng.integers(3)]: P.append((p.reshape(-1, 3) @ R + at).reshape(p.shape)); U.append(u)
        made.append(leafmesh(f'Bush {b}', np.concatenate(P), np.concatenate(U), 1.2, leafmat, False))
# ---------------------------------------------------------------- far pictures, taken of the finished near trees
tex = os.path.dirname(bpy.data.filepath) + '/textures/'
exec(open(os.path.dirname(os.path.abspath(sys.argv[sys.argv.index('-P') + 1])) + '/pictures.py').read())
make_pictures()
picture(leafmat, f'{OUT}/{KIND}_Leaf.png', f'{OUT}/{KIND}_Leaf_A.png')
for label in ('Bark', 'Trunk'):
    if D.materials.get(f'{KIND} {label}'): picture(D.materials[f'{KIND} {label}'], f'{OUT}/{KIND}_{label}.png')
if not stagescene: stagescene = stage()
s, c = stagescene; bpy.context.window.scene = s
for v, objs in enumerate(far):
    pts = np.concatenate([np.array([x.co for x in o.data.vertices]) for o in objs]); h = pts[:, 2].max() * 1.01; w = np.abs(pts[:, :2]).max() * 2.02; P, U, N, C = [], [], [], []
    for j, r in enumerate(((1, 0, 0), (0, 1, 0))):
        photo(s, c, objs, (0, 0, h / 2), r, (0, 0, 1), w, h, (256, 512), f'Far_{SPEC["cell"] + v * 2 + j:02d}')
        cell = SPEC['cell'] + v * 2 + j; x, y = cell % 8, cell // 8; r = np.array(r); q = [r * a * w / 2 + (0, 0, b * h) for a, b in ((-1, 0), (1, 0), (1, 1), (-1, 1))]; k = [((x + a) / 8, (y + b) / 4) for a, b in ((.01, .005), (.99, .005), (.99, .995), (.01, .995))]
        for t in ((0, 1, 2), (0, 2, 3)): P.append([q[i] for i in t]); U.append([k[i] for i in t]); N += [np.cross(r, (0, 0, 1))] * 3; C += [(1, .6 * (i > 1), .5) for i in t]
    made.append(mesh(f'{KIND} {v} Far', np.array(P), np.array(U), np.array(N), np.array(C), leafmat))
bpy.context.window.scene = D.scenes[0]
for o in D.scenes[0].objects: o.select_set(False)
for o in made: o.hide_viewport = False; o.select_set(True)
bpy.ops.export_scene.fbx(filepath=f'{OUT}/{KIND}.fbx', use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', colors_type='LINEAR', mesh_smooth_type='OFF', add_leaf_bones=False, bake_anim=False)
bpy.ops.wm.save_as_mainfile(filepath=f'{OUT}/{KIND}.blend', copy=True)
print('NATURE done', KIND)
