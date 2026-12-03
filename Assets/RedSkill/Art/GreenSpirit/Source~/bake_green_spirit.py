"""Bake the green guardian PNG sequence into atlas pages + a JSON layout for Unity.

usage: python -I bake_green_spirit.py <src_dir> <out_dir> [scale=0.75] [page_size=4096] [skip_from skip_to]
  e.g. python -I bake_green_spirit.py <png folder> Assets/RedSkill/Art/GreenSpirit 0.75 4096 119 225
- trims each frame to its drawn area, drops frames identical to an earlier one,
- frames skip_from..skip_to-1 are not baked (one idle cycle that the 13 s skill never shows; layout marks them -2),
- fades the alpha near the canvas top (the descent enters from the top edge, so no hard cut line shows in game),
- scales (premultiplied), bleeds edge colour into transparent pixels,
- shelf-packs into square pages, writes spirit_page_N.png + spirit_layout.json.
Canvas = the game screen, canvas centre = the core. Unity reads the result with GreenSpiritFlipbook.
"""
import sys, os, json, hashlib
import numpy as np
from PIL import Image, ImageFilter

src, out = sys.argv[1], sys.argv[2]
scale = float(sys.argv[3]) if len(sys.argv) > 3 else 0.75
page = int(sys.argv[4]) if len(sys.argv) > 4 else 4096
pad = 2
top_fade = 60  # source px
skip_from, skip_to = (int(sys.argv[5]), int(sys.argv[6])) if len(sys.argv) > 6 else (-1, -1)
os.makedirs(out, exist_ok=True)

names = sorted(f for f in os.listdir(src) if f.lower().endswith('.png'))
frames_map = []      # per source frame -> unique index (or -1 for empty)
uniques = []         # dicts with image + offsets
hash_to_unique = {}
canvas_w = canvas_h = None

for fi, name in enumerate(names):
    if skip_from <= fi < skip_to:
        frames_map.append(-2)  # not baked (cut cycle)
        continue
    im = Image.open(os.path.join(src, name)).convert('RGBA')
    canvas_w, canvas_h = im.size
    a = np.asarray(im)
    h = hashlib.sha1(a.tobytes()).hexdigest()
    if h in hash_to_unique:
        frames_map.append(hash_to_unique[h])
        continue
    bbox = im.getchannel('A').getbbox()
    if bbox is None:
        hash_to_unique[h] = -1
        frames_map.append(-1)
        continue
    x0, y0, x1, y1 = bbox
    x0, y0 = max(0, x0 - pad), max(0, y0 - pad)
    x1, y1 = min(canvas_w, x1 + pad), min(canvas_h, y1 + pad)
    crop = im.crop((x0, y0, x1, y1))
    if y0 < top_fade:
        ca = np.asarray(crop).copy()
        ramp = np.clip(np.arange(y0, y1, dtype=np.float32)[:, None] / top_fade, 0.0, 1.0)
        ramp = ramp * ramp * (3.0 - 2.0 * ramp)
        ca[..., 3] = (ca[..., 3].astype(np.float32) * ramp).astype(np.uint8)
        crop = Image.fromarray(ca, 'RGBA')
    w = max(1, round((x1 - x0) * scale))
    hh = max(1, round((y1 - y0) * scale))
    crop = crop.convert('RGBa').resize((w, hh), Image.LANCZOS).convert('RGBA')
    # bleed colour into fully transparent pixels (avoids dark fringes with filtering / compression)
    arr = np.asarray(crop).astype(np.float32)
    alpha = arr[..., 3:4] / 255.0
    prem = arr[..., :3] * alpha
    acc_c = prem.copy(); acc_a = alpha.copy()
    for r in (2, 6, 16):
        pc = Image.fromarray(np.clip(prem, 0, 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(r))
        pa = Image.fromarray(np.clip(alpha[..., 0] * 255, 0, 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(r))
        pcn = np.asarray(pc).astype(np.float32); pan = np.asarray(pa).astype(np.float32)[..., None] / 255.0
        fill = (acc_a <= 0.001) & (pan > 0.001)
        col = pcn / np.maximum(pan, 1e-4)
        acc_c = np.where(fill, col, acc_c)  # straight colour for empty pixels
        acc_a = np.where(fill, 0.0011, acc_a)
    straight = np.where(alpha > 0.001, arr[..., :3], acc_c)
    outarr = np.concatenate([np.clip(straight, 0, 255), arr[..., 3:4]], axis=-1).astype(np.uint8)
    crop = Image.fromarray(outarr, 'RGBA')
    u = len(uniques)
    hash_to_unique[h] = u
    frames_map.append(u)
    uniques.append({
        'img': crop,
        # offset of the rect's bottom-left corner from the canvas centre, in source pixels (y up)
        'ox': x0 - canvas_w / 2.0,
        'oy': (canvas_h - y1) - canvas_h / 2.0,
        'sw': x1 - x0, 'sh': y1 - y0,
    })

# shelf packing (tallest first)
order = sorted(range(len(uniques)), key=lambda i: -uniques[i]['img'].size[1])
pages = []
cur = None
for i in order:
    w, h = uniques[i]['img'].size
    if w + 2 > page or h + 2 > page:
        raise SystemExit(f'frame too big for page: {w}x{h}')
    if cur is None or (cur['x'] + w + 2 > page and cur['y'] + cur['row'] + h + 2 > page):
        cur = {'img': Image.new('RGBA', (page, page), (0, 0, 0, 0)), 'x': 0, 'y': 0, 'row': 0}
        pages.append(cur)
    if cur['x'] + w + 2 > page:
        cur['x'] = 0; cur['y'] += cur['row'] + 2; cur['row'] = 0
    if cur['y'] + h + 2 > page:
        cur = {'img': Image.new('RGBA', (page, page), (0, 0, 0, 0)), 'x': 0, 'y': 0, 'row': 0}
        pages.append(cur)
    x, y = cur['x'] + 1, cur['y'] + 1
    cur['img'].paste(uniques[i]['img'], (x, y))
    uniques[i]['page'] = len(pages) - 1
    # Unity texture rects are bottom-up
    uniques[i]['rect'] = [x, page - y - h, w, h]
    cur['x'] += w + 2
    cur['row'] = max(cur['row'], h)

# trim last page height to a power of two that still fits
for n, p in enumerate(pages):
    used = p['y'] + p['row'] + 2
    hgt = page
    while hgt // 2 >= used and hgt > 256:
        hgt //= 2
    img = p['img']
    if hgt != page:
        img = img.crop((0, 0, page, hgt))
        for u in uniques:
            if u['page'] == n:
                u['rect'][1] -= (page - hgt)
    p['h'] = hgt
    img.save(os.path.join(out, f'spirit_page_{n}.png'), optimize=True)

layout = {
    'canvasWidth': canvas_w, 'canvasHeight': canvas_h, 'scale': scale, 'fps': 30,
    'frames': frames_map,
    'pageHeights': [p['h'] for p in pages],
    'pageWidth': page,
    'uniques': [{'page': u['page'], 'x': u['rect'][0], 'y': u['rect'][1], 'w': u['rect'][2], 'h': u['rect'][3],
                 'ox': u['ox'], 'oy': u['oy'], 'sw': u['sw'], 'sh': u['sh']} for u in uniques],
}
with open(os.path.join(out, 'spirit_layout.json'), 'w', encoding='utf-8') as f:
    json.dump(layout, f, separators=(',', ':'))

area = sum(u['img'].size[0] * u['img'].size[1] for u in uniques)
print('frames', len(frames_map), 'uniques', len(uniques), 'pages', len(pages), [p['h'] for p in pages])
print('packed px', area, 'page px', sum(page * p['h'] for p in pages))
