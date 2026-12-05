// Host test, run from the sketch folder: g++ -std=c++11 -I. test/test_baseline.cpp -o test_bin && ./test_bin
#include <assert.h>
#include <math.h>
#include <stdio.h>
#include "baseline.h"

static unsigned long now = 0;

// Feeds one reading every 20 ms (the sensor's ~50 Hz) for `ms` milliseconds.
static void feed(BaselineTracker& b, float mm, unsigned long ms) {
  for (unsigned long end = now + ms; now < end; now += 20) b.add(mm, now);
}

static bool near(float a, float b) { return fabsf(a - b) < 0.2f; }

static BaselineTracker calibrated(float mm) {
  BaselineTracker b;
  b.reset();
  for (int i = 0; i < 20; i++, now += 20) assert(b.add(mm, now));   // nothing is sent while calibrating
  return b;
}

int main() {
  // Power-on: 20 readings set the zero.
  BaselineTracker b = calibrated(84);
  assert(b.ready && near(b.baselineMm, 84));
  assert(near(b.depthMm(70), 14));

  // Holding a press (14 mm deep) for 10 s never moves the zero: leaning must still show.
  feed(b, 70, 10000);
  assert(near(b.baselineMm, 84));

  // Someone was pressing at power-on (zero 74); after release the chest reads 84 mm.
  BaselineTracker c = calibrated(74);
  feed(c, 84, 900);
  assert(near(c.baselineMm, 74));   // not yet: 1 s rule
  feed(c, 84, 200);
  assert(near(c.baselineMm, 84));   // re-zeroed
  assert(near(c.depthMm(84), 0));

  // Slow drift: resting at 85.5 mm (1.5 mm off) and still for 3 s moves the zero there.
  BaselineTracker d = calibrated(84);
  feed(d, 85.5f, 2900);
  assert(near(d.baselineMm, 84));
  feed(d, 85.5f, 200);
  assert(near(d.baselineMm, 85.5f));

  // Hands resting on the chest (2 mm in) for 3 s before starting must not become the zero.
  BaselineTracker r = calibrated(84);
  feed(r, 82, 3200);
  assert(near(r.baselineMm, 84));

  // A shaky signal (+/-4 mm) is never mistaken for a new rest position.
  BaselineTracker e = calibrated(84);
  for (int i = 0; i < 250; i++, now += 20) e.add(i % 2 ? 80 : 88, now);
  assert(near(e.baselineMm, 84));

  // Normal CPR at 110/min (press to 55 mm deep, brief release) keeps the zero.
  BaselineTracker f = calibrated(84);
  for (int i = 0; i < 60; i++) { feed(f, 29, 300); feed(f, 84, 245); }
  assert(near(f.baselineMm, 84));

  // 'b' over Serial still restarts calibration.
  f.reset();
  assert(!f.ready && f.add(90, now));

  printf("all passed\n");
  return 0;
}
