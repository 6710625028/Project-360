// Host test, run from the sketch folder: g++ -std=c++11 -I. test/test_cpr_packet.cpp -o test_bin && ./test_bin
#include <assert.h>
#include <string.h>
#include "cpr_packet.h"

int main() {
  // Unity ESP32Receiver: depth_cm = raw / 4095 * 7, so 70 mm must map to 4095.
  assert(depthToRaw(0) == 0);
  assert(depthToRaw(70) == 4095);
  assert(depthToRaw(35) == 2048);   // 2047.5 rounds up
  assert(depthToRaw(55) == 3218);   // 5.5 cm, middle of the 5-6 cm target
  assert(depthToRaw(-3) == 0);      // hand lifted above baseline
  assert(depthToRaw(90) == 4095);   // deeper than scale, clamp

  char buf[48];
  formatPacket(buf, sizeof buf, 1042, 3216, 20840);
  assert(strcmp(buf, "1042,3216,20840") == 0);

  printf("all passed\n");
  return 0;
}
