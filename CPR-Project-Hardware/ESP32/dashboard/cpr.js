// Port of CPRLogicManager.ProcessSensorSample (Unity) so the web dashboard counts compressions the same way.
// If you change thresholds or logic in Unity, change them here too.
// Thresholds = C# field defaults (5–6 cm good depth). The scene currently overrides them (see team doc, item 3).

export function createDetector(o = {}) {
  const peakThreshold = o.peakThreshold ?? 0.35;
  const recoilThreshold = o.recoilThreshold ?? 0.08;
  const goodDepthMin = o.goodDepthMin ?? 0.71; // 5.0 / 7
  const goodDepthMax = o.goodDepthMax ?? 0.86; // 6.0 / 7

  let phase = "idle"; // idle -> pressing -> releasing
  let peak = 0;
  let lowest = 999;
  const times = [];

  const d = { count: 0, bpm: 0, goodDepth: 0, fullRecoil: 0, push };

  function register(depth, t, fullRecoil) {
    d.count++;
    times.push(t);
    if (times.length > 6) times.shift();
    if (times.length >= 2) d.bpm = 60 / ((times[times.length - 1] - times[0]) / (times.length - 1));
    const good = depth >= goodDepthMin && depth <= goodDepthMax;
    if (good) d.goodDepth++;
    if (fullRecoil) d.fullRecoil++;
    return { depthCm: depth * 7, goodDepth: good, fullRecoil, t };
  }

  // depth: normalized 0..1 (raw/4095), t: seconds. Returns a compression event or null.
  function push(depth, t) {
    if (phase === "idle") {
      if (depth >= peakThreshold) { phase = "pressing"; peak = depth; }
    } else if (phase === "pressing") {
      if (depth > peak) peak = depth;
      else if (depth < peak - 0.04) { phase = "releasing"; lowest = depth; }
    } else {
      if (depth < lowest) lowest = depth;
      if (depth <= recoilThreshold) {
        const e = register(peak, t, true);
        phase = "idle"; peak = 0;
        return e;
      }
      if (depth - lowest > 0.10 && peak >= peakThreshold) {
        const e = register(peak, t, false);
        phase = "pressing"; peak = depth;
        return e;
      }
    }
    return null;
  }

  return d;
}
