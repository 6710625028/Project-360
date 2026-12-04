// Run: node cpr.test.mjs
import assert from "node:assert/strict";
import { createDetector } from "./cpr.js";

const cm = (x) => x / 7; // normalized depth, same as Unity (raw/4095)

// Feed a list of [depthCm, t] samples, return the compressions detected
function run(samples) {
  const d = createDetector();
  const hits = [];
  for (const [c, t] of samples) { const e = d.push(cm(c), t); if (e) hits.push(e); }
  return { d, hits };
}

// 1. press to 5.5 cm then fully release -> 1 good compression with full recoil
{
  const { hits } = run([[0, 0], [3, 0.1], [5.5, 0.2], [3, 0.3], [0, 0.4]]);
  assert.equal(hits.length, 1);
  assert.ok(Math.abs(hits[0].depthCm - 5.5) < 0.01);
  assert.equal(hits[0].fullRecoil, true);
  assert.equal(hits[0].goodDepth, true);
}

// 2. shallow 2 cm press (below peakThreshold 0.35 = 2.45 cm) -> not counted
{
  const { hits } = run([[0, 0], [2, 0.1], [0, 0.2]]);
  assert.equal(hits.length, 0);
}

// 3. leaning: release only to 2 cm then press again -> counted, but no full recoil
{
  const { hits } = run([[0, 0], [5.5, 0.1], [4, 0.2], [2, 0.3], [5, 0.4]]);
  assert.equal(hits.length, 1);
  assert.equal(hits[0].fullRecoil, false);
}

// 4. too deep (6.8 cm) -> counted, goodDepth false
{
  const { hits } = run([[0, 0], [6.8, 0.1], [3, 0.2], [0, 0.3]]);
  assert.equal(hits[0].goodDepth, false);
}

// 5. one compression every 60/110 s -> rate ~110 per minute
{
  const s = []; const p = 60 / 110;
  for (let i = 0; i < 8; i++) s.push([0, i * p], [5.5, i * p + 0.15], [3, i * p + 0.25], [0, i * p + 0.35]);
  const { d } = run(s);
  assert.equal(d.count, 8);
  assert.ok(Math.abs(d.bpm - 110) < 1, `bpm ${d.bpm}`);
}

console.log("all passed");
