# Test_CPR_Depth — เช็กเซนเซอร์ผ่าน USB

sketch สำหรับเช็กสายและเซนเซอร์ก่อนใช้ firmware ตัวจริง ([`CPR_UDP_Sender`](../CPR_UDP_Sender/))
ไม่ใช้ Wi-Fi แสดงผลทาง Serial Monitor อย่างเดียว อ่านเซนเซอร์ 2 ตัวพร้อมกัน

- **VL53L1X** วัดระยะ แล้วคำนวณความลึกการกด
- **Load cell + HX711** วัดแรงกดโดยประมาณ (แอป VR ยังไม่ได้ใช้ค่านี้)

ใช้เมื่อ firmware ตัวจริงขึ้น `VL53L1X init failed` หรืออยากดูค่าดิบจากเซนเซอร์

## การต่อสาย

| อุปกรณ์ | ขา ESP32 |
|---|---|
| VL53L1X VIN / GND | 3V3 / GND |
| VL53L1X SDA | GPIO 21 |
| VL53L1X SCL | GPIO 22 |
| HX711 DT | GPIO 25 |
| HX711 SCK | GPIO 26 |

## ติดตั้ง

ใน Arduino IDE 2 (ตั้งบอร์ด esp32 ตาม [ESP32 README](../README.md#4-upload-firmware-ใหม่) ก่อน)
Tools → Manage Libraries → ลง

- **VL53L1X** ของ Pololu
- **HX711** (HX711 Arduino Library)

## วิธีใช้

1. เสียบ ESP32 กับคอม
2. **File → Open** → `Test_CPR_Depth/Test_CPR_Depth.ino`
3. Tools → Board → **NodeMCU-32S** → เลือก Port → **Upload**
4. เปิด Serial Monitor ที่ **115200** ต้องขึ้น `VL53L1X ready.` และ `=== CPR depth test ===`

### คำสั่งใน Serial Monitor

เอามือออกจากหุ่นก่อนพิมพ์

| คำสั่ง | หน้าที่ |
|---|---|
| `t` | ตั้งศูนย์ load cell (tare) |
| `b` | จำระยะตอนไม่กดเป็นศูนย์ของความลึก |

### ค่าที่แสดง

| ค่า | ความหมาย |
|---|---|
| Distance (mm) | ระยะจากเซนเซอร์ถึงแผ่นหน้าอก |
| Depth (mm) | ความลึกการกด = ระยะตอนไม่กด − ระยะตอนนี้ |
| Weight (g) | แรงกดโดยประมาณจาก load cell |

ถ้าขึ้น `INVALID / NO DATA` แปลว่าเซนเซอร์อ่านไม่ได้ เช็กว่าไม่มีอะไรบังและแผ่นหน้าอกอยู่ในระยะ

## การปรับเทียบ load cell

ค่า `RAW_PER_GRAM = 43.38683` ในโค้ดได้จากการชั่งขวดน้ำ 600 มล. (ประมาณ 600 กรัม) เป็นค่าโดยประมาณ
ถ้าต้องการแม่นขึ้น ให้ชั่งของที่รู้น้ำหนักแน่นอนแล้วปรับค่านี้
