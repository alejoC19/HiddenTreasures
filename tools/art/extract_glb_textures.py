#!/usr/bin/env python3
"""Saca de un .glb las texturas de color (baseColor / diffuse) y escribe <salida>/map.txt con lineas "material=archivo".
Motivo: en el importador de glTFast de este proyecto las texturas incrustadas llegan como 4x4 (manchas); GltfMaterials.ApplyExternalTextures
las asigna despues desde Resources/Art/ModelTex/<modelo>/. Uso: extract_glb_textures.py modelo.glb Resources/Art/ModelTex/<modelo>"""
import json, os, struct, sys
src, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
d = open(src, 'rb').read()
l = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20 + l])
off = 20 + l; bl = struct.unpack('<I', d[off:off + 4])[0]; blob = d[off + 8:off + 8 + bl]
tex = j.get('textures', []); lines = []; saved = {}
def save(ti):
    if ti in saved: return saved[ti]
    im = j['images'][tex[ti]['source']]; bv = j['bufferViews'][im['bufferView']]
    data = blob[bv.get('byteOffset', 0):bv.get('byteOffset', 0) + bv['byteLength']]
    name = 'tex_%d.%s' % (ti, 'png' if data[:4] == b'\x89PNG' else 'jpg')
    open(os.path.join(out, name), 'wb').write(data); saved[ti] = name; return name
for m in j.get('materials', []):
    pb = m.get('pbrMetallicRoughness', {}); sg = m.get('extensions', {}).get('KHR_materials_pbrSpecularGlossiness', {})
    t = (pb.get('baseColorTexture') or sg.get('diffuseTexture') or m.get('emissiveTexture'))
    if t is not None: lines.append('%s=%s' % (m.get('name', ''), save(t['index'])))
open(os.path.join(out, 'map.txt'), 'w').write('\n'.join(lines) + '\n')
print(src, '->', len(lines), 'materiales con textura,', len(saved), 'imagenes')
