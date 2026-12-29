// Fewer triangles for the same shape (meshoptimizer, MIT). Called by lighten.py with one folder of raw arrays.
// npm pack meshoptimizer, unpacked to $MESHOPT (default /tmp/meshopt)
import fs from "node:fs";
const { MeshoptSimplifier: S } = await import((process.env.MESHOPT || "/tmp/meshopt") + "/index.js");
await S.ready;
const dir = process.argv[2];
for (const j of JSON.parse(fs.readFileSync(dir + "/jobs.json"))) {
  const f32 = (n) => { const b = fs.readFileSync(`${dir}/${n}`); return new Float32Array(b.buffer, b.byteOffset, b.length / 4); };
  const V = f32(j.name + ".v"), A = f32(j.name + ".n");
  const b = fs.readFileSync(`${dir}/${j.name}.t`), T = new Uint32Array(b.buffer, b.byteOffset, b.length / 4);
  const flags = ["ErrorAbsolute"]; if (j.prune) flags.push("Prune"); if (j.even) flags.push("Regularize");
  const k = A.length / (V.length / 3);
  const [out, err] = S.simplifyWithAttributes(T, V, 3, A, k, Array(k).fill(j.weight), null, Math.min(T.length, j.target * 3), j.error, flags);
  fs.writeFileSync(`${dir}/${j.name}.o`, Buffer.from(out.buffer, out.byteOffset, out.byteLength));
  fs.writeFileSync(`${dir}/${j.name}.e`, String(err));
}
