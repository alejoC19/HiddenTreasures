// Prepara un vehiculo (.glb de Sketchfab con las ruedas como nodos separados) para el juego:
//  - orienta el frente hacia +Z (el frente es el lado de la cabina: el centro del vidrio queda hacia delante),
//  - escala al largo real, centra en XZ y apoya las llantas en y=0,
//  - escribe <salida>/<nombre>_body_norm.glb (sin ruedas) y <nombre>_wheel_norm.glb (una rueda) para pasar por prep.mjs,
//  - escribe <salida>/<nombre>_vehicle.json con posiciones de las ruedas y medidas (en metros, en ese marco).
// Uso: node prep_vehicle.mjs <entrada.glb> <salida_dir> <nombre> <largo_m> [regex_ruedas=^Cylinder]
import { NodeIO } from '@gltf-transform/core';
import { ALL_EXTENSIONS } from '@gltf-transform/extensions';
import { MeshoptDecoder } from 'meshoptimizer';
import fs from 'fs';
import path from 'path';

const [input, outDir, name, lengthArg, wheelReArg] = process.argv.slice(2);
const targetLength = parseFloat(lengthArg); const wheelRe = new RegExp(wheelReArg || '^Cylinder');
await MeshoptDecoder.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ 'meshopt.decoder': MeshoptDecoder });
fs.mkdirSync(outDir, { recursive: true });

function mul(m, v) { return [m[0]*v[0]+m[4]*v[1]+m[8]*v[2]+m[12], m[1]*v[0]+m[5]*v[1]+m[9]*v[2]+m[13], m[2]*v[0]+m[6]*v[1]+m[10]*v[2]+m[14]]; }
function verts(node) { // posiciones en mundo de un nodo con malla
  const out = []; const w = node.getWorldMatrix(); const v = [0, 0, 0];
  for (const prim of node.getMesh().listPrimitives()) { const P = prim.getAttribute('POSITION'); for (let i = 0; i < P.getCount(); i++) { P.getElement(i, v); out.push(mul(w, v)); } }
  return out;
}
function bbox(pts) { const mn = [1e12,1e12,1e12], mx = [-1e12,-1e12,-1e12]; for (const p of pts) for (let a = 0; a < 3; a++) { mn[a] = Math.min(mn[a], p[a]); mx[a] = Math.max(mx[a], p[a]); } return { mn, mx, c: [0,1,2].map(a => (mn[a]+mx[a])/2), size: [0,1,2].map(a => mx[a]-mn[a]) }; }

const doc = await io.read(input);
function isWheel(n) { for (let t = n; t; t = (t.getParentNode ? t.getParentNode() : null)) if (wheelRe.test(t.getName())) return true; return false; }
const nodes = doc.getRoot().listNodes().filter(n => n.getMesh());
const tires = nodes.filter(isWheel); const bodies = nodes.filter(n => !isWheel(n));
if (tires.length !== 4) { console.error('se esperaban 4 ruedas, hay', tires.length); process.exit(2); }

const bodyPts = bodies.flatMap(verts), tirePts = tires.map(verts);
const bb = bbox(bodyPts);
const longAxis = bb.size[0] > bb.size[2] ? 0 : 2;                    // eje del largo (X o Z); Y es arriba
// frente = lado donde esta el vidrio (la cabina esta mas adelante que el centro de la caja)
const glass = bodies.filter(n => n.getMesh().listPrimitives().some(p => /glass/i.test(p.getMaterial()?.getName() || ''))).flatMap(verts);
const gc = glass.length ? bbox(glass).c : bb.c;
const sign = gc[longAxis] >= bb.c[longAxis] ? 1 : -1;
const f = longAxis === 0 ? [sign, 0, 0] : [0, 0, sign];
const cosT = f[2], sinT = -f[0];
const s = targetLength / bb.size[longAxis];
const rot = p => [s * (p[0]*cosT + p[2]*sinT), s * p[1], s * (-p[0]*sinT + p[2]*cosT)];
const bodyR = bodies.flatMap(verts).map(rot), bbR = bbox(bodyR);
const tireR = tirePts.map(t => bbox(t.map(rot)));
const groundY = Math.min(...tireR.map(t => t.mn[1]));
const T = [-bbR.c[0], -groundY, -bbR.c[2]];
const wheels = tireR.map(t => [t.c[0] + T[0], t.c[1] + T[1], t.c[2] + T[2]]);
const radius = Math.max(...tireR.map(t => t.size[1])) / 2, width = Math.max(...tireR.map(t => Math.min(t.size[0], t.size[2])));
const bodyBottom = bbR.mn[1] + T[1], bodyTop = bbR.mx[1] + T[1];

function matrix() { return [s*cosT,0,-s*sinT,0, 0,s,0,0, s*sinT,0,s*cosT,0, T[0],T[1],T[2],1]; }
async function writeVariant(file, keep) {
  const d = await io.read(input);
  const ns = d.getRoot().listNodes().filter(n => n.getMesh());
  ns.forEach((n, i) => { if (!keep(n, i)) n.getMesh().listPrimitives().forEach(p => n.getMesh().removePrimitive(p)); });
  const scene = d.getRoot().listScenes()[0]; const root = d.createNode('norm');
  for (const c of scene.listChildren()) { scene.removeChild(c); root.addChild(c); }
  scene.addChild(root); root.setMatrix(matrix());
  await io.write(path.join(outDir, file), d);
}
// root.matrix = T * S * R (ver matrix()). Las mallas sin primitivas no aportan geometria.
const tireIdx = nodes.indexOf(tires[0]);
await writeVariant(`${name}_body_norm.glb`, n => !isWheel(n));
await writeVariant(`${name}_wheel_norm.glb`, (n, i) => i === tireIdx);
// Cristales (parabrisas y ventanas): su caja en el marco final sirve para poner la camara del conductor en la cabina
const glassR = glass.map(rot); const gb = glassR.length ? bbox(glassR) : null;
const glassBox = gb ? { min: gb.mn.map((v, a) => +(v + T[a]).toFixed(4)), max: gb.mx.map((v, a) => +(v + T[a]).toFixed(4)) } : null;
const info = { name, length: targetLength, glass: glassBox, width: bbR.size[0], height: bbR.size[1] + 0, bodyBottom, bodyTop, wheelRadius: radius, wheelWidth: width,
  wheels: { FL: null, FR: null, RL: null, RR: null }, frontAxis: f, scale: s };
for (const w of wheels) { const key = (w[2] > 0 ? 'F' : 'R') + (w[0] < 0 ? 'L' : 'R'); info.wheels[key] = w.map(v => +v.toFixed(4)); }
fs.writeFileSync(path.join(outDir, `${name}_vehicle.json`), JSON.stringify(info, null, 1));
console.log(JSON.stringify({ length: targetLength, width: +bbR.size[0].toFixed(2), height: +bbR.size[1].toFixed(2), radius: +radius.toFixed(3), wheelWidth: +width.toFixed(3), bodyBottom: +bodyBottom.toFixed(3), wheels: info.wheels, front: f }));
