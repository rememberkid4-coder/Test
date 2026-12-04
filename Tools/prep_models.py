#!/usr/bin/env python3
"""Rebuild the Sketchfab GLBs into clean, game-ready GLBs for Unity (glTFast import).

  python3 -I Tools/prep_models.py <dir with pine.glb oldtree.glb> <out dir>

pine.glb (Scots Pine Trees Set) holds 9 trees in one file, in centimetres, Z-up under a rotated root.
Each tree becomes nodes PineN_Solid / PineN_Foliage in one Pines.glb (shared textures): node transforms baked, metres, trunk foot at the origin, trunk and
woody branches in a node named "Solid", needles in "Foliage" switched from alpha BLEND to MASK (cutout:
no sorting, far cheaper on Quest). oldtree.glb becomes OldTree.glb the same way (Tree_0 = Solid).
"""
import sys, json, struct, os
import numpy as np

CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}

def load(path):
    b = open(path, 'rb').read()
    assert b[:4] == b'glTF', path
    jl = struct.unpack('<I', b[12:16])[0]
    j = json.loads(b[20:20 + jl])
    off = 20 + jl
    bl = struct.unpack('<I', b[off:off + 4])[0]
    assert b[off + 4:off + 8] == b'BIN\x00'
    return j, b[off + 8:off + 8 + bl]

def acc(j, binb, i):
    a = j['accessors'][i]; bv = j['bufferViews'][a['bufferView']]
    dt = np.dtype(CT[a['componentType']]); n = NC[a['type']]
    start = bv.get('byteOffset', 0) + a.get('byteOffset', 0)
    stride = bv.get('byteStride', 0) or dt.itemsize * n
    raw = np.frombuffer(binb, dtype=np.uint8, count=stride * (a['count'] - 1) + dt.itemsize * n, offset=start)
    out = np.empty((a['count'], n), dtype=dt)
    for c in range(n):
        idx = np.arange(a['count']) * stride + c * dt.itemsize
        out[:, c] = np.frombuffer(raw.tobytes(), dtype=dt)[0:0] if False else np.ndarray((a['count'],), dtype=dt, buffer=raw.tobytes(), offset=c * dt.itemsize, strides=(stride,))
    if a.get('normalized'):
        out = out.astype(np.float32) / np.iinfo(dt).max
    return out

def node_mat(n):
    if 'matrix' in n:
        return np.array(n['matrix'], dtype=np.float64).reshape(4, 4).T
    t = np.array(n.get('translation', [0, 0, 0]), dtype=np.float64)
    x, y, z, w = n.get('rotation', [0, 0, 0, 1]); s = np.array(n.get('scale', [1, 1, 1]), dtype=np.float64)
    R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                  [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                  [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    M = np.eye(4); M[:3, :3] = R * s; M[:3, 3] = t
    return M

def world_mats(j):
    W = {}; parent = {}
    for i, n in enumerate(j['nodes']):
        for c in n.get('children', []): parent[c] = i
    def wm(i):
        if i in W: return W[i]
        M = node_mat(j['nodes'][i]); W[i] = (wm(parent[i]) @ M) if i in parent else M
        return W[i]
    for i in range(len(j['nodes'])): wm(i)
    return W

def gather(j, binb, pick):
    """pick(mesh_name, material_name) -> group name or None. Returns {group: [(pos,nrm,uv,idx,mat)]} in world space."""
    W = world_mats(j); groups = {}
    for ni, n in enumerate(j['nodes']):
        if 'mesh' not in n: continue
        m = j['meshes'][n['mesh']]
        for p in m['primitives']:
            mat = p.get('material'); mname = j['materials'][mat].get('name', '') if mat is not None else ''
            g = pick(m.get('name', '') + '|' + n.get('name', ''), mname)
            if not g: continue
            A = p['attributes']; M = W[ni]
            pos = acc(j, binb, A['POSITION']).astype(np.float64)
            pos = (np.c_[pos, np.ones(len(pos))] @ M.T)[:, :3]
            N = np.linalg.inv(M[:3, :3]).T
            nrm = acc(j, binb, A['NORMAL']).astype(np.float64) @ N.T if 'NORMAL' in A else np.zeros_like(pos)
            ln = np.linalg.norm(nrm, axis=1, keepdims=True); ln[ln == 0] = 1; nrm /= ln
            uv = acc(j, binb, A['TEXCOORD_0']).astype(np.float32) if 'TEXCOORD_0' in A else np.zeros((len(pos), 2), np.float32)
            idx = acc(j, binb, p['indices']).reshape(-1).astype(np.uint32) if 'indices' in p else np.arange(len(pos), dtype=np.uint32)
            if np.linalg.det(M[:3, :3]) < 0: idx = idx.reshape(-1, 3)[:, [0, 2, 1]].reshape(-1)
            groups.setdefault(g, []).append((pos, nrm, uv, idx, mat))
    return groups

def write(path, j, binb, items, mat_patch):
    """items: [(node name, [(pos,nrm,uv,idx,mat)...], offset, scale)]"""
    out = {'asset': {'version': '2.0', 'generator': 'GAPE prep_models.py'}, 'scene': 0, 'scenes': [{'nodes': []}],
           'nodes': [], 'meshes': [], 'accessors': [], 'bufferViews': [], 'buffers': [], 'materials': [],
           'textures': [], 'images': [], 'samplers': [{'magFilter': 9729, 'minFilter': 9987, 'wrapS': 10497, 'wrapT': 10497}]}
    blob = bytearray(); matmap = {}; imgmap = {}; texmap = {}
    def bv(data, target=None):
        while len(blob) % 4: blob.append(0)
        o = len(blob); blob.extend(data); v = {'buffer': 0, 'byteOffset': o, 'byteLength': len(data)}
        if target: v['target'] = target
        out['bufferViews'].append(v); return len(out['bufferViews']) - 1
    def accessor(arr, ctype, typ, target, minmax=False):
        a = {'bufferView': bv(arr.tobytes(), target), 'componentType': ctype, 'count': len(arr), 'type': typ}
        if minmax: a['min'] = arr.min(axis=0).tolist(); a['max'] = arr.max(axis=0).tolist()
        out['accessors'].append(a); return len(out['accessors']) - 1
    def image(i):
        if i in imgmap: return imgmap[i]
        im = j['images'][i]; v = j['bufferViews'][im['bufferView']]
        data = binb[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']]
        out['images'].append({'bufferView': bv(data), 'mimeType': im['mimeType']}); imgmap[i] = len(out['images']) - 1; return imgmap[i]
    def tex(ti):
        if ti in texmap: return texmap[ti]
        out['textures'].append({'source': image(j['textures'][ti]['source']), 'sampler': 0}); texmap[ti] = len(out['textures']) - 1; return texmap[ti]
    def remap_tex(o):
        if isinstance(o, dict):
            r = {}
            for k, v in o.items():
                if k == 'extensions': continue
                if k in ('baseColorTexture', 'normalTexture', 'occlusionTexture', 'metallicRoughnessTexture', 'emissiveTexture'):
                    v = dict(v); v['index'] = tex(v['index']); v.pop('texCoord', None); r[k] = v
                else: r[k] = remap_tex(v)
            return r
        return o
    def material(mi):
        if mi in matmap: return matmap[mi]
        m = remap_tex(j['materials'][mi]); mat_patch(m)
        out['materials'].append(m); matmap[mi] = len(out['materials']) - 1; return matmap[mi]
    for gname, parts, offset, scale in items:
        prims = []
        for pos, nrm, uv, idx, mat in parts:
            P = ((pos - offset) * scale).astype(np.float32)
            p = {'attributes': {'POSITION': accessor(P, 5126, 'VEC3', 34962, True),
                                'NORMAL': accessor(nrm.astype(np.float32), 5126, 'VEC3', 34962),
                                'TEXCOORD_0': accessor(uv, 5126, 'VEC2', 34962)},
                 'indices': accessor(idx.astype(np.uint32), 5125, 'SCALAR', 34963), 'mode': 4}
            if mat is not None: p['material'] = material(mat)
            prims.append(p)
        out['meshes'].append({'name': gname, 'primitives': prims})
        out['nodes'].append({'name': gname, 'mesh': len(out['meshes']) - 1})
        out['scenes'][0]['nodes'].append(len(out['nodes']) - 1)
    while len(blob) % 4: blob.append(0)
    out['buffers'].append({'byteLength': len(blob)})
    js = json.dumps(out, separators=(',', ':')).encode()
    while len(js) % 4: js += b' '
    with open(path, 'wb') as f:
        f.write(struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(js) + 8 + len(blob)))
        f.write(struct.pack('<I', len(js)) + b'JSON' + js)
        f.write(struct.pack('<I', len(blob)) + b'BIN\x00' + bytes(blob))
    tris = sum(len(i) // 3 for _, parts, _, _ in items for _, _, _, i, _ in parts)
    print(f'{path}: {len(out["meshes"])} nodes, {tris} tris, {len(blob) // 1024} KB')

def cutout(m):
    if m.get('alphaMode') == 'BLEND':
        m['alphaMode'] = 'MASK'; m['alphaCutoff'] = 0.5
    pb = m.get('pbrMetallicRoughness', {})
    if 'baseColorFactor' in pb: pb['baseColorFactor'][3] = 1.0

def foot(groups):
    """centre of the trunk at its lowest point (x,z) and its lowest y"""
    P = np.vstack([p for p, *_ in groups.get('Solid', [])])
    y0 = P[:, 1].min(); low = P[P[:, 1] < y0 + 0.15 * (P[:, 1].max() - y0)]
    return np.array([(low[:, 0].min() + low[:, 0].max()) / 2, y0, (low[:, 2].min() + low[:, 2].max()) / 2]), P[:, 1].max() - y0

def main(src, dst):
    os.makedirs(dst, exist_ok=True)
    j, b = load(os.path.join(src, 'pine.glb'))
    items = []
    for k in range(1, 10):
        def pick(name, mat, k=k):
            if not name.startswith(f'{k}_'): return None
            return 'Solid' if 'Trunk' in mat else 'Foliage'
        g = gather(j, b, pick)
        if 'Solid' not in g: continue
        # the trunk alone decides where the foot is (branches can hang lower than the trunk base)
        trunk = gather(j, b, lambda name, mat, k=k: 'Solid' if name.startswith(f'{k}_Trunk') else None)
        o, h = foot(trunk)
        for gname in sorted(g):  # unit height: the game scales each to 12-18 m
            items.append((f'Pine{k}_{gname}', g[gname], o, 1.0 / h))
        print(f'pine {k}: height {h:.1f} file units')
    write(os.path.join(dst, 'Pines.glb'), j, b, items, cutout)
    j, b = load(os.path.join(src, 'oldtree.glb'))
    g = gather(j, b, lambda name, mat: 'Solid' if 'Tree_0' in mat else ('Foliage' if 'Tree_2' in mat else 'Detail'))
    o, h = foot(g)
    o[1] = 0.0  # the old tree is modelled standing on y=0 with roots below; keep its own ground line
    print(f'old tree: height {h:.2f} m')
    write(os.path.join(dst, 'OldTree.glb'), j, b, [(f'OldTree_{n}', g[n], o, 1.0) for n in sorted(g)], cutout)

if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
