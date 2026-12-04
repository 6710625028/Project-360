
#include <Wire.h>
#include <VL53L1X.h>
#include "HX711.h"

VL53L1X sensor;
HX711 scale;

// Approximate calibration: reference bottle assumed to be 600 g
const float RAW_PER_GRAM = 43.38683;
float zeroRaw = 114089.7;

float grams = 0;
uint16_t distanceMM = 0;

float baselineMM = 0;
bool baselineSet = false;

bool tofStarted = false;
bool distanceValid = false;
bool weightValid = false;

unsigned long lastDistance = 0;
unsigned long lastWeight = 0;
unsigned long lastPrint = 0;

void tareScale() {
  Serial.println("Zeroing... keep hands off the platform.");
  double total = 0;

  for (int i = 0; i < 20; i++) {
    if (!scale.wait_ready_timeout(1000)) {
      Serial.println("Zero failed: HX711 not ready.");
      return;
    }
    total += scale.read();
  }

  zeroRaw = total / 20.0;
  weightValid = false;
  Serial.println("Zero set.");
}

void setup() {
  Serial.begin(115200);
  delay(1000);

  scale.begin(25, 26);  // DT, SCK
  Wire.begin(21, 22);   // SDA, SCL

  sensor.setTimeout(500);
  tofStarted = sensor.init();

  if (tofStarted) {
    sensor.setDistanceMode(VL53L1X::Short);
    sensor.setMeasurementTimingBudget(50000);
    sensor.startContinuous(50);
    Serial.println("VL53L1X ready.");
  } else {
    Serial.println("VL53L1X init failed: check wiring.");
  }

  Serial.println("=== CPR depth test ===");
  Serial.println("t = zero load cell");
  Serial.println("b = set resting distance");
  Serial.println("Keep hands off when sending t or b.");
}

void loop() {
  if (scale.is_ready()) {
    long raw = scale.read();
    grams = (raw - zeroRaw) / RAW_PER_GRAM;
    lastWeight = millis();
    weightValid = true;
  }

  if (tofStarted && sensor.dataReady()) {
    distanceMM = sensor.read(false);
    distanceValid =
      sensor.ranging_data.range_status == VL53L1X::RangeValid;
    lastDistance = millis();
  }

  if (Serial.available()) {
    char command = Serial.read();

    if (command == 't') tareScale();

    if (command == 'b') {
      if (distanceValid && millis() - lastDistance < 500) {
        baselineMM = distanceMM;
        baselineSet = true;
        Serial.print("Baseline set: ");
        Serial.print(baselineMM, 1);
        Serial.println(" mm");
      } else {
        Serial.println("Baseline failed: no valid distance.");
      }
    }
  }

  if (millis() - lastPrint >= 200) {
    lastPrint = millis();

    bool distanceFresh =
      distanceValid && millis() - lastDistance < 500;
    bool weightFresh =
      weightValid && millis() - lastWeight < 1000;

    Serial.print("Distance: ");

    if (distanceFresh) {
      Serial.print(distanceMM);
      Serial.print(" mm");
    } else {
      Serial.print("INVALID / NO DATA");
    }

    Serial.print(" | Depth: ");

    if (baselineSet && distanceFresh) {
      float depthMM = baselineMM - distanceMM;
      Serial.print(depthMM, 1);
      Serial.print(" mm");
    } else {
      Serial.print("NOT SET / INVALID");
    }

    Serial.print(" | Weight (approx): ");

    if (weightFresh) {
      Serial.print(grams, 1);
      Serial.println(" g");
    } else {
      Serial.println("HX711 NO DATA");
    }
  }
}
