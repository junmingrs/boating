# Ferns, grass pictures and rocks. blender -b FILE.blend -P ground.py -- KIND OUTDIR [MODELS.fbx]
import bpy, sys, os
KIND, OUT, *more = sys.argv[sys.argv.index('--') + 1:]
here = os.path.dirname(os.path.abspath(sys.argv[sys.argv.index('-P') + 1])); D = bpy.data
src = open(here + '/nature.py').read(); import numpy as np, mathutils
SPEC = dict(leaf='leaf', tint=(1, 1, 1)); rng = np.random.default_rng(11); clusters = side = None
exec(src[src.index('nrm = lambda'):src.index('made, far, info')]); exec(open(here + '/pictures.py').read()); tex = os.path.dirname(D.filepath) + '/textures/'
made = []; mat = D.materials.new(KIND); mat.use_nodes = True
if KIND == 'Fern':
    for i, c in enumerate('abd'):
        co, t, mi, uv, _ = read(D.objects['fern_02_' + c]); co = co - (0, 0, co[:, 2].min()); P, U = co[t], uv('UVMap'); made.append(leafmesh(f'Fern {i}', P, U, 1.0, mat, True))
    rgb = load(find('_diff'))[..., :3] * (1.0, 1.05, .95); al = load(find('_alpha'))[..., 0]; n = load(find('_nor_gl'))[..., :3]
    save(f'{OUT}/Fern_Leaf.png', half(np.dstack([bleed(rgb, al), al]))); save(f'{OUT}/Fern_Leaf_N.png', half(bleed(n, al)))
elif KIND == 'Grass':
    # Four wide tufts, each a crowd of real blades seen from the side.
    s, c = stage(); have = [o for o in D.objects if o.type == 'MESH' and o.name.startswith('grass_medium') and ('LOD0' in o.name or o.name.endswith(('_geo',))) and len(o.data.polygons) > 200]
    if not have: have = [o for o in D.objects if o.type == 'MESH' and len(o.data.polygons) > 200 and 'nodes' not in o.name]
    print('NATURE grass from', [o.name for o in have][:12]); bpy.context.window.scene = s
    for k in range(2):
        objs = []
        for i in range(30):
            # Tall in the middle, low and loose at the edges, so no tuft ever ends in a straight line.
            e_ = rng.normal() * .15; x = float(np.clip(e_, -.36, .36)); o = have[rng.integers(len(have))]; e = D.objects.new('g', o.data); size = max(o.dimensions.z, .08)
            up = rng.uniform(.45, 1) * (.94 if more[0] == 'a' else .80) * (1 - (abs(x) / .42) ** 1.6 * .8); w = min(up / size, 5); wide = min(w * .55, .30 / max(o.dimensions.x, o.dimensions.y, .05))
            m = mathutils.Matrix.Translation((x, rng.uniform(-.2, .2), 0)) @ mathutils.Matrix.Rotation(rng.uniform(0, 6.28), 4, 'Z') @ mathutils.Matrix.Diagonal((wide, wide, w, 1)); lowest = min(v[2] for v in o.bound_box); m = m @ mathutils.Matrix.Translation((0, 0, -lowest)); e['pose'] = [x for r in m for x in r]; objs.append(e); s.collection.objects.link(e); e.hide_render = True
        photo(s, c, objs, (0, 0, .5), (1, 0, 0), (0, 0, 1), 1, 1, (1024, 1024), f'Grass_{more[0]}{k}')
        for e in objs: D.objects.remove(e)
else:  # rocks
    names = [o for o in D.objects if o.type == 'MESH' and ('rock' in o.name and o.name[-1].isdigit() or o.name == 'boulder_01_LOD2')]; names.sort(key=lambda o: o.name)
    for i, o in enumerate(names):
        co, t, mi, uv, _ = read(o); lo, hi = co.min(0), co.max(0); co = (co - (lo + hi) / 2) / (hi - lo).max()
        for tier, n in (('Big', 2600), ('Small', 340)):
            P, U, N = simplify(co, t, uv('UVMap'), n); k = np.ones((P.size // 3, 1)); made.append(mesh(f'{KIND} {i} {tier}', P, U, N, np.c_[k, k * .5, k * .5], mat))
    d = load(find('_diff'))[..., :3]; g = d.mean(2, keepdims=True); d = (d * .45 + g * .55 * (1.02, 1.0, .95)) * (.9 if KIND != 'Boulder' else .95); n = load(find('_nor_gl'))[..., :3]
    l = g[..., 0]; save(f'{OUT}/{KIND}.png', half(np.dstack([d, np.clip((l - l.mean()) / (l.std() * 5) + .5, 0, 1)]))); save(f'{OUT}/{KIND}_N.png', half(n))
if made:
    bpy.context.window.scene = D.scenes[0]
    for o in D.scenes[0].objects: o.select_set(False)
    for o in made: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=f'{OUT}/{KIND}.fbx', use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', colors_type='LINEAR', mesh_smooth_type='OFF', add_leaf_bones=False, bake_anim=False)
print('NATURE done', KIND, [(o.name, len(o.data.polygons)) for o in made])
