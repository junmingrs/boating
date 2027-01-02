# Bush, nettles, dandelions, stump and fallen trunk. blender -b FILE.blend -P plants.py -- KIND OUTDIR
# blender -b --factory-startup -P plants.py -- Check OUTDIR   re-imports the finished files, checks them and draws preview.png
import bpy, sys, os, numpy as np, mathutils
from mathutils.bvhtree import BVHTree
KIND, OUT = sys.argv[sys.argv.index('--') + 1:][:2]; D = bpy.data
here = 'C:/Users/Leroy/AppData/Local/Temp/claude/s/337621891591/scratchpad/tp/tools/blender'
src = open(here + '/nature.py').read(); SPEC = dict(leaf='leaf', tint=(1, 1, 1)); rng = np.random.default_rng(11); clusters = side = None
exec(src[src.index('nrm = lambda'):src.index('made, far, info')]); exec(open(here + '/pictures.py').read()); tex = os.path.dirname(D.filepath) + '/textures/'
LIMIT = {'Shrub': (3, 2200), 'Nettle': (3, 450), 'Dandelion': (3, 350), 'Stump': (1, 1800), 'DeadTrunk': (1, 2600)}; WOOD = ('Stump', 'DeadTrunk')

def split(P):
    """Which connected piece every loose triangle belongs to."""
    k = np.unique(np.round(P.reshape(-1, 3), 6), axis=0, return_inverse=True)[1].reshape(-1, 3); return np.unique(parts(k, k.max() + 1)[k[:, 0]], return_inverse=True)[1]
def flat(P): return nrm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])).repeat(3, 0).reshape(-1, 3, 3)
def plant(name, stem, leaf, height, mat):
    """One mesh from stems and leaves, each (P, U, N, piece), standing on its root and scaled to height."""
    n = len(stem[0]); P, U, N = (np.concatenate(x) for x in list(zip(stem, leaf))[:3]); q = np.r_[stem[3], leaf[3] + stem[3].max() + 1]
    base = stem[0].reshape(-1, 3); z = base[:, 2]; root = base[z < z.min() + np.ptp(P[..., 2]) * .03].mean(0); root[2] = P[..., 2].min()
    P = (P - root) * height / np.ptp(P[..., 2]); L = P[n:]; pts = P.reshape(-1, 3); mid = L.mean((0, 1)); out = nrm((pts - mid) / np.maximum(np.ptp(pts, 0), .1 * height)).reshape(-1, 3, 3)
    turn = (N * out).sum((1, 2)) < 0; turn[:n] = False; N = np.where(turn[:, None, None], -N, N); N[n:] = nrm(N[n:] * .6 + out[n:] * .6 + (0, 0, .25))
    for a in (P, U, N): a[turn] = a[turn][:, ::-1]  # the front of a leaf is the side its light comes from
    pts = P.reshape(-1, 3); far = np.linalg.norm(pts, axis=1); tone = rng.uniform(.3, .7, q.max() + 1); tone[:stem[3].max() + 1] = .5
    C = np.c_[np.clip(shade(pts, P[n:], height / 32), .3, 1), np.clip(far / far.max(), 0, 1) ** 1.4, tone[q].repeat(3)]
    made.append(mesh(name, P, U, N.reshape(-1, 3), C, mat))
def sky(P, N, ground):
    """How much open sky each corner of a solid sees."""
    pts = P.reshape(-1, 3); tree = BVHTree.FromPolygons(pts.tolist(), np.arange(len(pts)).reshape(-1, 3).tolist()); size = np.ptp(pts, 0).max(); at, inv = np.unique(np.round(np.c_[pts, N], 4), axis=0, return_inverse=True); res = []
    for p in at:
        n = mathutils.Vector(p[3:]); o = mathutils.Vector(p[:3]) + n * size * .004; hit = w = 0
        for i in range(48):
            z = 1 - (i + .5) / 24; d = mathutils.Vector((np.sqrt(1 - z * z) * np.cos(i * 2.39996), np.sqrt(1 - z * z) * np.sin(i * 2.39996), z)); c = d.dot(n)
            if c > .05: w += c; hit += c * (tree.ray_cast(o, d, size * .3)[0] is None and (z > 0 or o.z + d.z * size * .3 > ground))
        res.append(hit / max(w, 1e-6))
    return np.clip(.3 + .7 * np.array(res)[inv.reshape(-1)], .3, 1)
def wood(name, P, U, N, mat, ground):
    k = np.ones(P.size // 3); made.append(mesh(name, P, U, N, np.c_[sky(P, N, ground), k * 0, k * .5], mat))
def greens(name, small):
    rgb = load(find('_diff_2k.jpg'))[..., :3]; al = load(find('_alpha'))[..., 0]; n = load(find('_nor_gl'))[..., :3]
    if small: rgb, al = half(rgb * al[..., None]) / np.maximum(half(al[..., None]), 1e-3), half(al[..., None])[..., 0]; n = half(n); al = al * big(al > .3, 900)
    return rgb, al, n
def big(on, least):
    """Only the pieces of a cut-out with at least this many pixels: drops stray scratches."""
    i = np.where(on, np.arange(on.size).reshape(on.shape), 0); a, b, c = i[:-1, :-1], i[:-1, 1:], i[1:, :-1]; a, b, c = (x.reshape(-1) for x in (a, b, c)); k = a > 0; a, b, c = a[k], b[k], c[k]
    p = parts(np.c_[np.where(b > 0, b, a), a, np.where(c > 0, c, a)], on.size); return (np.bincount(p[i.reshape(-1)], minlength=on.size)[p[i]] >= least) & on
def spread(rgb, al):
    """Bleed from inside the outline only: the source has a dark rim on its cut-outs."""
    w = al.copy()
    for _ in range(3 if len(al) > 1024 else 1):
        for ax in (0, 1): w = np.minimum(w, np.minimum(np.roll(w, 1, ax), np.roll(w, -1, ax)))
    thin_ = (al > .3) & ~(sum(np.roll(np.roll(w, i, 0), j, 1) for i in (-4, 0, 4) for j in (-4, 0, 4)) > 0); return bleed(rgb, np.where(thin_, al, w))

# ---------------------------------------------------------------- bush: twigs photographed into the unused part of the leaf picture
def bunch(at, n):
    """Sort points into n even bunches."""
    c = at[rng.permutation(len(at))[:n]]
    for _ in range(12):
        q = np.argmin(((at[:, None] - c[None]) ** 2).sum(2), 1); k = np.bincount(q, minlength=n); s = np.zeros((n, 3)); np.add.at(s, q, at); c = np.where(k[:, None] > 0, s / np.maximum(k, 1)[:, None], c)
    return q, c
def leaves(o):
    co, t, mi, uv, mats = read(o); is_ = np.array([m.endswith('_leaves') for m in mats])[mi]; P, U = co[t], uv('UVMap'); p = np.unique(parts(t, len(co))[t[:, 0]], return_inverse=True)[1]
    LP, LU, q = P[is_], U[is_], np.unique(p[is_], return_inverse=True)[1]; at = np.zeros((q.max() + 1, 3)); np.add.at(at, q, LP.mean(1)); at /= np.bincount(q)[:, None]
    face = np.cross(LP[:, 1] - LP[:, 0], LP[:, 2] - LP[:, 0]); n = np.zeros_like(at); np.add.at(n, q, face); return P, U, mi, mats, is_, p, LP, LU, q, at, n
def frame(mid, normals, heart):
    """Which way a bunch of leaves looks and grows."""
    out = mid - heart; normals = normals * np.where((normals * (out + (0, 0, .3))).sum(1) < 0, -1, 1)[:, None]; to = nrm(nrm(normals.sum(0)) + nrm(out * (1, 1, .3)) * 1.3) * (1, 1, .6); to = nrm(to)
    up = nrm(out * (1, 1, .6)) + (0, 0, .7); up = nrm(up - to * (up @ to)); return np.cross(up, to), up, to
CELL = 3; ROOM = .56  # nine pictures in the lower left of the leaf picture
def sprigs():
    P, U, mi, mats, is_, p, LP, LU, q, at, n = leaves(D.objects['searsia_lucida_c_LOD0']); heart = np.array([0, 0, at[:, 2].mean() * .6]); b, c = bunch(at, len(at) // 26)
    size = np.linalg.norm(np.array([np.ptp(P[p == i].reshape(-1, 3), axis=0) for i in range(p.max() + 1)]), axis=1); mids = P.mean(1); near = np.argmin(((mids[:, None] - c[None]) ** 2).sum(2), 1); near[is_] = b[q]; near[(size > .35)[p]] = -1
    pick = []
    for i in range(len(c)):
        k = b == i
        if k.sum() < 14: continue
        r, u, to = frame(c[i], n[k], heart); a = LP[np.isin(q, np.flatnonzero(k))].reshape(-1, 3) @ np.stack([r, u], 1); w = np.ptp(a, 0).max(); pick.append((np.abs(n[k] @ to).sum() / 2 / w ** 2, i, r, u, to, w * 1.04, (a.min(0) + a.max(0)) / 2))
    pick.sort(key=lambda x: -x[0]); s, cam = stage(); res = []; print('PLANTS sprigs cover', [(round(x[0], 2), round(x[5], 2), int((b == x[1]).sum())) for x in pick[:9]])
    for k, (_, i, r, u, to, w, m) in enumerate(pick[:CELL ** 2]):
        f = near == i; Q = P[f]; d = Q.mean(1) @ to; f2 = np.ptp(d); d = np.clip((d - d.min()) / f2 * 1.2, 0, 1)
        me = D.meshes.new('sprig'); me.from_pydata(Q.reshape(-1, 3).tolist(), [], np.arange(len(Q) * 3).reshape(-1, 3).tolist()); me.uv_layers.new(name='UVMap').data.foreach_set('uv', U[f].reshape(-1).astype('f'))
        for x in mats: M = D.materials[x]; M['shade'] = 1; me.materials.append(M)
        me.polygons.foreach_set('material_index', mi[f]); a = me.attributes.new('Shade', 'FLOAT_COLOR', 'POINT'); v = (.5 + .5 * d).repeat(3); a.data.foreach_set('color', np.c_[v, v, v, v * 0 + 1].reshape(-1).astype('f')); me.update()
        e = D.objects.new('sprig', me); s.collection.objects.link(e); e.hide_render = True
        photo(s, cam, [e], r * m[0] + u * m[1] + to * (c[i] @ to), r, u, w, w, (400, 400), f'_sprig{k}'); res.append(w)
    bpy.context.window.scene = D.scenes[0]; return res
def card(k, w, mid, r, u, to, U0=None):
    P, U = [], []; x, y = k % CELL, k // CELL; pad = .004
    for a in (-1, 0, 1):
        for b in (-1, 1): P.append(mid + (r * a + u * b) * w / 2 - to * (abs(a) - .5) * w * .2); U.append(((x + pad + (a + 1) / 2 * (1 - 2 * pad)) * ROOM / CELL, (y + pad + (b + 1) / 2 * (1 - 2 * pad)) * ROOM / CELL))
    T = [(0, 1, 3), (0, 3, 2), (2, 3, 5), (2, 5, 4)]; T = [t[::-1] for t in T]; P, U = np.array(P), np.array(U); N = np.array([nrm(to + r * a * .4) for a in (-1, 0, 1) for _ in (0, 1)]); return P[T], U[T], N[T]

def finished(o):
    """The mesh as the file shows it, with its modifiers."""
    dg = bpy.context.evaluated_depsgraph_get(); return D.objects.new('x', D.meshes.new_from_object(o.evaluated_get(dg), depsgraph=dg))
made = []; mat = D.materials.new(KIND)
if KIND == 'Shrub':
    wide = sprigs()
    for v, (s, cards, loose, sticks, grow) in enumerate((('c', 330, 90, 550, 1.5), ('d', 300, 150, 560, 1.4), ('e', 200, 340, 620, 1.15))):
        o = D.objects[f'searsia_lucida_{s}_LOD2']; P, U, mi, mats, is_, p, LP, LU, q, at, n = leaves(o); assert LU[..., 1].min() > ROOM, LU[..., 1].min(); heart = np.array([0, 0, at[:, 2].mean() * .6]); b, c = bunch(at, cards); got = []
        for i in range(cards):
            if (b == i).any(): k = rng.integers(CELL ** 2); got.append(card(k, wide[k] * grow * rng.uniform(.85, 1.1), c[i], *frame(c[i], n[b == i], heart)))
        for i in rng.permutation(np.flatnonzero(c[:, 2] < np.percentile(c[:, 2], 40)))[:cards // 9]:  # leaves lower down, so the bush does not stand on bare legs
            k = rng.integers(CELL ** 2); m = c[i] * (.8, .8, .45); got.append(card(k, wide[k] * grow * rng.uniform(.85, 1.1), m, *frame(m, n[b == i], heart * (1, 1, .3))))
        CP, CU, CN = (np.concatenate(x) for x in zip(*got)); CQ = np.arange(len(got)).repeat(4)
        edge = np.linalg.norm((at - heart) / np.ptp(at, axis=0), axis=1); one = rng.permutation(np.flatnonzero(edge > np.percentile(edge, 55)))[:loose]; f = np.isin(q, one); w = at[q[f]][:, None]; OP = w + (LP[f] - w) * 1.3
        co, t, _, uv, _ = read(o); f = ~is_; SP, SU, SN = simplify(co, t[f], uv('UVMap')[f], sticks, True, .3); OQ = np.unique(q[np.isin(q, one)], return_inverse=True)[1]
        assert not ((SU < ROOM).all(2)).any(), 'stem picture under the twig photographs'
        plant(f'Shrub {v}', (SP, SU, SN.reshape(-1, 3, 3), split(SP)), (np.concatenate([CP, OP]), np.concatenate([CU, LU[np.isin(q, one)]]), np.concatenate([CN, flat(OP)]), np.r_[CQ, OQ + CQ.max() + 1]), (1.68, 1.42, 1.02)[v], mat)
    rgb, al, n = greens('Shrub', False); px = int(2048 * ROOM / CELL); at = int(2048 * ROOM); al[:at, :at] = 0
    for k in range(CELL ** 2):
        x, y = k % CELL * 2048 * ROOM / CELL, k // CELL * 2048 * ROOM / CELL; g = ((np.arange(px) + .5) / px * 400).astype(int); x, y = round(x), round(y); a = load(f'{OUT}/_sprig{k}_colour.png')[g][:, g]; f = load(f'{OUT}/_sprig{k}_facing.png')[g][:, g]
        rgb[y:y + px, x:x + px] = a[..., :3]; al[y:y + px, x:x + px] = a[..., 3]; n[y:y + px, x:x + px] = nrm((f[..., :3] - .5) * (.55, .55, 1)) * .5 + .5  # leaves lean less than photographed, or the bush glitters
        for m in ('colour', 'facing'): os.remove(f'{OUT}/_sprig{k}_{m}.png')
    save(f'{OUT}/Shrub_Leaf.png', np.dstack([spread(rgb, al), al])); save(f'{OUT}/Shrub_Leaf_N.png', half(spread(n, al)))
elif KIND in ('Nettle', 'Dandelion'):
    for v, (s, h) in enumerate((('tall_a_LOD3', .86), ('tall_b_LOD3', .72), ('medium_a_LOD3', .56)) if KIND == 'Nettle' else (('a_LOD3', 0), ('b_LOD3', 0), ('c_LOD2', 0))):
        co, t, _, uv, _ = read(D.objects['nettle_plant_' + s] if KIND == 'Nettle' else finished(D.objects['dandelion_01_' + s])); U = uv('UVMap'); p = np.unique(parts(t, len(co))[t[:, 0]], return_inverse=True)[1]; count = np.bincount(p); got = []
        if KIND == 'Nettle':
            stem = count == count.max(); goal = np.where(stem, 40, count); P = co[t]; size = np.bincount(p, np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1)); keep = np.ones(len(count), bool)
            tip = max(np.flatnonzero(~stem), key=lambda i: P[p == i][..., 2].min()); goal[tip] = min(goal[tip], 26)
            for i in np.argsort(size / count):  # rather a few small leaves less than every leaf cruder
                if goal[keep].sum() > 448 and not stem[i] and i != tip: keep[i] = False
            f = keep[p]; t, U, p = t[f], U[f], (np.cumsum(keep) - 1)[p[f]]; stem, goal, count = stem[keep], goal[keep], count[keep]
        else: stem = np.array([np.ptp(U[p == i], (0, 1)).max() > 3 * np.ptp(U[p == i], (0, 1)).min() and co[t[p == i]][..., 2].max() > .05 for i in range(len(count))]); goal = count
        for i in range(len(count)): P, W, N = simplify(co, t[p == i], U[p == i], goal[i]); got.append((P, W, N.reshape(-1, 3, 3), np.full(len(P), i)))
        if s == 'c_LOD2':  # its flower stems are flat ribbons that vanish from the side: take round ones
            slim = lambda U, p: [i for i in range(p.max() + 1) if U[p == i][..., 0].min() > .35 and U[p == i][..., 0].max() < .5 and U[p == i][..., 1].max() < .6]
            for i in slim(U, p)[::-1]: del got[i]; stem = np.delete(stem, i)
            co, t, _, uv, _ = read(finished(D.objects['dandelion_01_c_LOD1'])); U = uv('UVMap'); p = np.unique(parts(t, len(co))[t[:, 0]], return_inverse=True)[1]
            for i in slim(U, p): P, W, N = simplify(co, t[p == i], U[p == i], 24); print('PLANTS stem', (p == i).sum(), len(P)); got.append((P, W, N.reshape(-1, 3, 3), np.full(len(P), 99 + i))); stem = np.r_[stem, True]
        if s in ('a_LOD3', 'b_LOD3'):  # the lightest version lost the green cups under its flowers
            co, t, _, uv, _ = read(finished(D.objects['dandelion_01_' + s.replace('3', '2')])); U = uv('UVMap'); p = np.unique(parts(t, len(co))[t[:, 0]], return_inverse=True)[1]
            for i in range(p.max() + 1):
                a = U[p == i]
                if a[..., 0].max() < .08 and a[..., 1].min() > .17: P, W, N = simplify(co, t[p == i], a, 22); got.append((P, W, N.reshape(-1, 3, 3), np.full(len(P), len(got)))); stem = np.r_[stem, False]
        pick = lambda k: [np.concatenate(x) for x in zip(*[g for g, w in zip(got, stem) if w == k])]; a, b = pick(True), pick(False); plant(f'{KIND} {v}', a, b, h or np.ptp(np.concatenate([a[0], b[0]])[..., 2]), mat)
    rgb, al, n = greens(KIND, True); save(f'{OUT}/{KIND}_Leaf.png', np.dstack([spread(rgb, al), al])); save(f'{OUT}/{KIND}_Leaf_N.png', spread(n, al))
elif KIND in WOOD:
    o = D.objects['tree_stump_01' if KIND == 'Stump' else 'dead_tree_trunk_02_LOD3']; co, t, _, uv, _ = read(o); U = uv('UVMap')
    if KIND == 'Stump':
        p = parts(t, len(co))[t[:, 0]]; f = p == np.bincount(p).argmax(); t, U = t[f], U[f]
        e = np.sort(np.concatenate([t[:, :2], t[:, 1:], t[:, ::2]]), axis=1); e, k = np.unique(e, axis=0, return_counts=True); z = co[e[k == 1].reshape(-1)]; print('PLANTS stump open edge z', np.percentile(z[:, 2], (0, 25, 50, 75, 100)).round(3), 'reach', np.linalg.norm(z[:, :2], axis=1).min().round(2))
        print('PLANTS stump holes at', np.unique(z[z[:, 2] > -.1].round(2), axis=0).tolist()); f = co[t][..., 2].max(1) > -.13; t, U = t[f], U[f]; P, W, N = simplify(co, t, U, 1790); q = P.reshape(-1, 3); q = np.linalg.norm(q[abs(q[:, 2]) < .03][:, :2], axis=1); print('PLANTS stump radius at ground', np.percentile(q, (5, 50, 95)).round(2)); wood('Stump 0', P, W, N, mat, 0)
    else:
        co = np.c_[-co[:, 1], co[:, 0], co[:, 2]]; lo, hi = co.min(0), co.max(0); co = co - ((lo + hi) / 2 * (1, 1, 0) + (0, 0, 1) * lo); P, W, N = simplify(co, t, U, 2590); P -= ((P.min((0, 1)) + P.max((0, 1))) / 2 * (1, 1, 0) + (0, 0, 1) * P.min((0, 1))); wood('DeadTrunk 0', P, W, N, mat, 0); print('PLANTS trunk underside along its length', [(round(float(y), 1), round(float(P[abs(P[..., 1] - y) < .15][:, 2].min()), 2)) for y in np.arange(-1.9, 2, .3)])
    d = load(find('_diff'))[..., :3]; l = d.mean(2); save(f'{OUT}/{KIND}.png', np.dstack([d, np.clip((l - l.mean()) / (l.std() * 5) + .5, 0, 1)])); save(f'{OUT}/{KIND}_N.png', half(load(find('_nor_gl'))[..., :3]))
else:  # Check
    rows = []; s = bpy.context.scene; bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(); s.render.engine = 'CYCLES'; s.cycles.samples = 64; s.cycles.transparent_max_bounces = 32; s.view_settings.view_transform = 'Standard'; s.render.resolution_x, s.render.resolution_y = 1800, 800
    s.world.use_nodes = True; b = next(n for n in s.world.node_tree.nodes if n.type == 'BACKGROUND'); b.inputs[0].default_value = (.75, .8, .85, 1); b.inputs[1].default_value = .8
    sun = D.objects.new('Sun', D.lights.new('Sun', 'SUN')); sun.data.energy = 2.8; sun.rotation_euler = (.8, .2, .5); eye = D.objects.new('Eye', D.cameras.new('Eye')); eye.data.type = 'ORTHO'; eye.data.clip_start = .01; s.collection.objects.link(sun); s.collection.objects.link(eye); s.camera = eye
    for kind, (many, most) in LIMIT.items():
        have = set(D.objects); bpy.ops.import_scene.fbx(filepath=f'{OUT}/{kind}.fbx', colors_type='LINEAR'); new = sorted(set(D.objects) - have, key=lambda o: o.name); assert [o.name for o in new] == [f'{kind} {i}' for i in range(many)], [o.name for o in new]
        m = D.materials.new('look'); m.use_nodes = True; T = m.node_tree; N, L = T.nodes, T.links; b = next(n for n in N if n.type == 'BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value = .8; pic = kind + ('' if kind in WOOD else '_Leaf')
        c = N.new('ShaderNodeTexImage'); c.image = D.images.load(f'{OUT}/{pic}.png'); c.image.alpha_mode = 'CHANNEL_PACKED'; nt = N.new('ShaderNodeTexImage'); nt.image = D.images.load(f'{OUT}/{pic}_N.png'); nt.image.colorspace_settings.name = 'Non-Color'; nm = N.new('ShaderNodeNormalMap'); L.new(nt.outputs[0], nm.inputs['Color']); L.new(nm.outputs[0], b.inputs['Normal'])
        v = N.new('ShaderNodeAttribute'); v.attribute_name = 'Col'; r = N.new('ShaderNodeSeparateColor'); L.new(v.outputs['Color'], r.inputs[0]); x = N.new('ShaderNodeVectorMath'); x.operation = 'SCALE'; L.new(c.outputs[0], x.inputs[0]); L.new(r.outputs[0], x.inputs['Scale']); L.new(x.outputs[0], b.inputs['Base Color'])
        if kind not in WOOD: g = N.new('ShaderNodeMath'); g.operation = 'GREATER_THAN'; g.inputs[1].default_value = .45; L.new(c.outputs[1], g.inputs[0]); L.new(g.outputs[0], b.inputs['Alpha'])
        run = tall = 0; bpy.context.view_layer.update()
        for o in new:
            k = len(o.data.vertices); W = np.array([o.matrix_world @ q.co for q in o.data.vertices]); lo, hi = W.min(0), W.max(0); o.data.calc_loop_triangles(); tris = len(o.data.loop_triangles); u = np.empty(len(o.data.loops) * 2, 'f'); o.data.uv_layers[0].data.foreach_get('uv', u); u = u.reshape(-1, 2)
            a = o.data.color_attributes[0]; col = np.empty(len(a.data) * 4, 'f'); a.data.foreach_get('color', col); col = col.reshape(-1, 4)[:, :3]
            print('PLANTS check', o.name, 'triangles', tris, 'size', (hi - lo).round(3), 'low', lo.round(3), 'high', hi.round(3), 'uv', u.min(0).round(3), u.max(0).round(3), 'colour', a.name, col.min(0).round(2), col.mean(0).round(2), col.max(0).round(2), 'materials', len(o.data.materials), 'px', c.image.size[:], nt.image.size[:])
            assert tris <= most and len(o.data.materials) == 1 and u.min() >= 0 and u.max() <= 1 and col[:, 0].min() > .28 and col[:, 2].min() > .28 and col[:, 2].max() < .72 and abs(col[:, 1].max() - (kind not in WOOD)) < .01 and col[:, 1].min() < .01
            assert kind == 'Stump' or abs(lo[2]) < .002; assert kind != 'DeadTrunk' or (hi - lo).argmax() == 1 and abs(lo + hi)[:2].max() < .002
            o.data.materials[0] = m; turn = kind in WOOD; o.rotation_mode = 'XYZ'; wide = (hi - lo)[1 if turn else 0]
            if turn: o.matrix_world = mathutils.Matrix.Rotation(-1.5708, 4, 'Z') @ o.matrix_world
            o.matrix_world = mathutils.Matrix.Translation((run - (lo[1] if turn else lo[0]), 0, 0)) @ o.matrix_world; run += wide * 1.08; tall = max(tall, hi[2])
        if kind == 'Stump':  # and once from its other side
            o = D.objects.new('back', new[0].data); s.collection.objects.link(o); o.matrix_world = mathutils.Matrix.Translation((run * 1.5, 0, 0)) @ mathutils.Matrix.Rotation(3.1416, 4, 'Z') @ mathutils.Matrix.Translation((-run / 2, 0, 0)) @ new[0].matrix_world; new.append(o); run *= 2
        e = {'Dandelion': .6, 'Stump': .5, 'DeadTrunk': .45}.get(kind, .15); eye.data.ortho_scale = max(run * 1.03, tall * 2.5); eye.rotation_euler = (1.5708 - e, 0, 0); eye.location = (run / 2, -30 * np.cos(e), tall * .48 + 30 * np.sin(e)); s.render.filepath = f'{OUT}/_row_{kind}.png'; bpy.ops.render.render(write_still=True); rows.append(load(s.render.filepath)[..., :3]); os.remove(s.render.filepath)
        for o in new: D.objects.remove(o)
    save(f'{OUT}/preview.png', np.vstack(rows[::-1]))
if made:
    bpy.context.window.scene = D.scenes[0]
    for o in D.scenes[0].objects: o.select_set(False)
    for o in made: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=f'{OUT}/{KIND}.fbx', use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', colors_type='LINEAR', mesh_smooth_type='OFF', add_leaf_bones=False, bake_anim=False)
print('PLANTS done', KIND, [(o.name, len(o.data.polygons)) for o in made])
