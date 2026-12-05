// Reads chest depth from VL53L1X and streams it to Unity (ESP32Receiver) over UDP.
// Packet: "packetId,raw,timestampMs", raw 0..4095 = 0..70 mm, ~50 packets/s.
#include <WiFi.h>
#include <WiFiUdp.h>
#include <Wire.h>
#include <VL53L1X.h>
#include "secrets.h"  // copy secrets.example.h to secrets.h and fill it in
#include "cpr_packet.h"
#include "baseline.h"

const uint16_t UDP_PORT = 8055;

VL53L1X sensor;
WiFiUDP udp;
IPAddress target;

BaselineTracker baseline;  // sets the zero at power-on and fixes it by itself afterwards
int lastRezeroCount = 0;
unsigned long packetId = 0;

void startBaseline() {
  baseline.reset();
  lastRezeroCount = 0;
  Serial.println("Calibrating baseline: keep hands off the chest...");
}

// Prints the failure reason and every network the ESP32 can see, then retries.
void reportWifiProblem() {
  wl_status_t s = WiFi.status();
  Serial.printf("\nNot connected, status=%d (%s)\n", s,
                s == WL_NO_SSID_AVAIL  ? "SSID not found: wrong name or 5 GHz only"
                : s == WL_CONNECT_FAILED ? "wrong password"
                                         : "still trying");
  WiFi.disconnect();
  int n = WiFi.scanNetworks();
  Serial.printf("Networks seen (%d):\n", n);
  for (int i = 0; i < n; i++)
    Serial.printf("  \"%s\"  ch %d  %d dBm\n", WiFi.SSID(i).c_str(), WiFi.channel(i), WiFi.RSSI(i));
  Serial.printf("Looking for: \"%s\"\n", WIFI_SSID);
  WiFi.begin(WIFI_SSID, WIFI_PASS);
}

void setup() {
  Serial.begin(115200);
  Wire.begin(21, 22);  // SDA, SCL

  sensor.setTimeout(500);
  if (!sensor.init()) {
    Serial.println("VL53L1X init failed: check wiring.");
    while (true) delay(1000);
  }
  sensor.setDistanceMode(VL53L1X::Short);
  sensor.setMeasurementTimingBudget(20000);  // 20 ms per reading -> ~50 Hz
  sensor.startContinuous(20);

  WiFi.mode(WIFI_STA);
  WiFi.begin(WIFI_SSID, WIFI_PASS);
  Serial.print("Connecting to Wi-Fi");
  int tries = 0;
  while (WiFi.status() != WL_CONNECTED) {
    delay(500);
    Serial.print('.');
    if (++tries % 20 == 0) reportWifiProblem();  // every 10 s, say why instead of dots forever
  }
  Serial.print(" connected, ESP32 IP: ");
  Serial.println(WiFi.localIP());

  target.fromString(TARGET_IP);
  Serial.print("Sending UDP to ");
  Serial.print(target);
  Serial.print(':');
  Serial.println(UDP_PORT);

  startBaseline();  // nobody is pressing at power-on
}

void loop() {
  if (Serial.available() && Serial.read() == 'b') startBaseline();  // optional: the zero also fixes itself

  if (!sensor.dataReady()) return;
  uint16_t distanceMM = sensor.read(false);
  // Skip bad readings: sending 0 would look like a full release to the CPR logic.
  if (sensor.ranging_data.range_status != VL53L1X::RangeValid) return;

  if (baseline.add(distanceMM, millis())) {
    if (baseline.ready) {
      Serial.print("Baseline set: ");
      Serial.print(baseline.baselineMm, 1);
      Serial.println(" mm. Streaming.");
    }
    return;
  }
  if (baseline.rezeroCount != lastRezeroCount) {
    lastRezeroCount = baseline.rezeroCount;
    Serial.print("Baseline re-zeroed automatically: ");
    Serial.print(baseline.baselineMm, 1);
    Serial.println(" mm");
  }

  char packet[32];
  formatPacket(packet, sizeof packet, packetId++, depthToRaw(baseline.depthMm(distanceMM)), millis());
  udp.beginPacket(target, UDP_PORT);
  udp.print(packet);
  udp.endPacket();
}
