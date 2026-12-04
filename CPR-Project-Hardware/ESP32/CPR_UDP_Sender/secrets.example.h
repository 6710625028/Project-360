// Copy this file to secrets.h (git ignores secrets.h) and fill in your values.
#pragma once

// 2.4 GHz network that both the ESP32 and the PICO 4 join (ESP32 has no 5 GHz)
#define WIFI_SSID "your-hotspot-name"
#define WIFI_PASS "your-hotspot-password"

// "255.255.255.255" = broadcast to every device on the network.
// If the headset receives nothing, put the PICO 4's IP here instead (Settings > Wi-Fi).
#define TARGET_IP "255.255.255.255"
