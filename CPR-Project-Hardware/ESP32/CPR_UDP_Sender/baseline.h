#pragma once
// Keeps the "chest at rest" distance (the zero) correct without anyone pressing 'b':
//  1. power-on: average of the first 20 readings
//  2. reading > 3 mm FARTHER than the zero for 1 s: someone was pressing at power-on -> re-zero there
//  3. reading up to 3 mm FARTHER than the zero and steady (2 mm swing) for 3 s: slow drift -> re-zero there
//  A press (closer than the zero) never moves it, so leaning on the chest still shows as depth.

const int BASELINE_CAL_SAMPLES = 20;
const float BASELINE_BAND_MM = 3.0f;
const float BASELINE_STEADY_SWING_MM = 2.0f;
const unsigned long BASELINE_FAR_MS = 1000;
const unsigned long BASELINE_DRIFT_MS = 3000;

struct BaselineTracker {

  float baselineMm;
  bool ready;
  int rezeroCount;  // goes up on every automatic re-zero, for the Serial log

  void reset() {
    baselineMm = 0;
    ready = false;
    calSum = 0;
    calCount = 0;
    rezeroCount = 0;
    clearWindow();
  }

  // Returns true while still calibrating: do not send this reading.
  bool add(float mm, unsigned long ms) {
    if (!ready) {
      calSum += mm;
      if (++calCount == BASELINE_CAL_SAMPLES) {
        baselineMm = calSum / BASELINE_CAL_SAMPLES;
        ready = true;
      }
      return true;  // the 20th reading only finishes calibration, like before
    }

    float depth = depthMm(mm);
    Kind kind = depth < -BASELINE_BAND_MM ? FAR : (depth <= BASELINE_BAND_MM ? REST : PRESS);
    if (kind == PRESS) { clearWindow(); return false; }

    bool tooShaky = winN > 0 && kind == REST && (bigger(winMax, mm) - smaller(winMin, mm) > BASELINE_STEADY_SWING_MM);
    if (kind != winKind || tooShaky) startWindow(kind, ms);

    winSum += mm;
    winN++;
    if (mm < winMin) winMin = mm;
    if (mm > winMax) winMax = mm;

    // Drift may only move the zero farther: a rest reading closer than the zero is hands resting on the chest.
    bool restingHands = kind == REST && winSum / winN < baselineMm;
    if (!restingHands && ms - winStart >= (kind == FAR ? BASELINE_FAR_MS : BASELINE_DRIFT_MS)) {
      baselineMm = winSum / winN;
      rezeroCount++;
      clearWindow();
    }
    return false;
  }

  // Positive = pressed in (mm), negative = farther than the zero.
  float depthMm(float mm) const { return baselineMm - mm; }

 private:
  enum Kind { NONE, FAR, REST, PRESS };
  float calSum;
  int calCount;
  Kind winKind;
  unsigned long winStart;
  float winSum, winMin, winMax;
  int winN;

  static float bigger(float a, float b) { return a > b ? a : b; }
  static float smaller(float a, float b) { return a < b ? a : b; }

  void clearWindow() { winKind = NONE; winN = 0; winSum = 0; winMin = 1e9f; winMax = -1e9f; winStart = 0; }
  void startWindow(Kind k, unsigned long ms) { clearWindow(); winKind = k; winStart = ms; }
};
