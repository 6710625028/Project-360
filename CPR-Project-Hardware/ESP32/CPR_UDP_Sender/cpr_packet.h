#pragma once
#include <stdio.h>

// Unity ESP32Receiver reads raw 0..4095 and shows depth_cm = raw / 4095 * 7.
const float FULL_SCALE_MM = 70.0f;

inline int depthToRaw(float depthMm) {
  if (depthMm <= 0) return 0;
  if (depthMm >= FULL_SCALE_MM) return 4095;
  return (int)(depthMm / FULL_SCALE_MM * 4095.0f + 0.5f);
}

// Packet format expected by ESP32Receiver: "packetId,raw,timestampMs"
inline int formatPacket(char* buf, size_t len, unsigned long id, int raw, unsigned long ms) {
  return snprintf(buf, len, "%lu,%d,%lu", id, raw, ms);
}
