# Shared by nature.py: packs pictures with numpy (Blender has no PIL).
def load(path):
    i = D.images.load(path, check_existing=False); i.colorspace_settings.name = 'Non-Color'; i.alpha_mode = 'CHANNEL_PACKED'; a = np.empty(len(i.pixels), 'f'); i.pixels.foreach_get(a); a = a.reshape(i.size[1], i.size[0], -1); D.images.remove(i); return a
def save(path, a):
    a = np.clip(a, 0, 1); a = a if a.shape[2] == 4 else np.dstack([a[..., :3], np.ones(a.shape[:2], 'f')]); i = D.images.new('o', a.shape[1], a.shape[0], alpha=True, float_buffer=False); i.colorspace_settings.name = 'Non-Color'; i.alpha_mode = 'CHANNEL_PACKED'
    i.pixels.foreach_set(a.astype('f').reshape(-1)); i.filepath_raw = path; i.file_format = 'PNG'; i.save(); D.images.remove(i)
def half(a): return (a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]) / 4
def bleed(rgb, al):
    """Fill see-through areas with nearby leaf colour, so edges never turn dark or white."""
    c = np.dstack([rgb * al[..., None], al]); st = [c]
    while min(st[-1].shape[:2]) > 1 and st[-1].shape[0] % 2 == 0 and st[-1].shape[1] % 2 == 0: st.append(half(st[-1]))
    f = st[-1][..., :3] / np.maximum(st[-1][..., 3:], 1e-4)
    for s in st[-2::-1]: f = f.repeat(2, 0).repeat(2, 1); k = np.clip(s[..., 3:] * 1.5, 0, 1); f = f * (1 - k) + k * s[..., :3] / np.maximum(s[..., 3:], 1e-4)
    return f
def find(*words):
    import glob
    for f in sorted(glob.glob(tex + '*')):
        if all(w in os.path.basename(f) for w in words): return f
def solid(name, base, tint=(1, 1, 1)):
    d = load(find(base + '_diff'))[..., :3] * np.array(tint); n = load(find(base + '_nor_gl'))[..., :3]
    if d.shape[0] > 1024: d = half(d)
    if n.shape[0] > 1024: n = half(n)
    l = d.mean(2); k = np.clip((l - l.mean()) / (l.std() * 5 + 1e-4) + .5, 0, 1); save(f'{OUT}/{name}.png', np.dstack([d, k])); save(f'{OUT}/{name}_N.png', n)
def make_pictures():
    t = np.array(SPEC['tint'])
    if clusters:
        px = 2048 // side; W = np.zeros((2048, 2048, 4), 'f'); F = np.full((2048, 2048, 3), (.5, .5, 1), 'f')
        for k in range(len(clusters) * 2):
            x, y = k % side * px, k // side * px; W[y:y + px, x:x + px] = load(f'{OUT}/{KIND}_t{k}_colour.png'); F[y:y + px, x:x + px] = load(f'{OUT}/{KIND}_t{k}_facing.png')[..., :3]
        rgb, al, n = W[..., :3], W[..., 3], F
    else:
        g = 'twigs' if KIND == 'Young' else 'twig'; rgb = load(find(g + '_diff'))[..., :3] * t; al = load(find(g + '_alpha'))[..., 0]; n = load(find(g + '_nor_gl'))[..., :3]
    save(f'{OUT}/{KIND}_Leaf.png', np.dstack([bleed(rgb, al), al])); save(f'{OUT}/{KIND}_Leaf_A.png', np.dstack([al] * 3)); save(f'{OUT}/{KIND}_Leaf_N.png', half(bleed(n, al)))
    if KIND in ('Fir', 'Pine'): solid(KIND + '_Bark', 'bark')
    if KIND == 'Young': solid('Young_Bark', 'branches')
    if KIND == 'Leafy': solid('Leafy_Bark', 'branch'); solid('Leafy_Trunk', 'tree_small_02')
    if KIND == 'Gnarled': solid('Gnarled_Bark', 'branches'); solid('Gnarled_Trunk', 'island_tree_01')
