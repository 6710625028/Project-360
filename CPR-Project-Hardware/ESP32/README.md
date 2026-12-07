# ESP32 — หุ่นกดหน้าอกที่ส่งข้อมูลเข้า VR

บอร์ด ESP32 ในหุ่นอ่านความลึกการกดจากเซนเซอร์ VL53L1X แล้วส่งผ่าน Wi-Fi ไปที่แอปบนแว่น PICO 4
ภาพรวมของโครงงานอยู่ใน [README หลัก](../../README.md) ส่วนการ build แอปอยู่ใน [CPR-Unity-Project/README.md](../../CPR-Unity-Project/README.md)

```
VL53L1X ──I2C──> ESP32 ──Wi-Fi UDP port 8055──> ESP32Receiver ในแอปบนแว่น PICO 4
```

| โฟลเดอร์ | คืออะไร |
|---|---|
| [`CPR_UDP_Sender/`](CPR_UDP_Sender/) | **firmware ตัวจริง** ที่อยู่ในหุ่น ([รายละเอียดทางเทคนิค](CPR_UDP_Sender/README.md)) |
| [`Test_CPR_Depth/`](Test_CPR_Depth/) | sketch เช็กเซนเซอร์และสายผ่าน USB ไม่ใช้ Wi-Fi ([วิธีใช้](Test_CPR_Depth/README.md)) |

---

## 1. ของที่ต้องมี

| ของ | หมายเหตุ |
|---|---|
| บอร์ด ESP32 (NodeMCU-32S) | |
| เซนเซอร์ VL53L1X | วัดระยะถึงแผ่นหน้าอก ติดใต้แผ่นที่ถูกกด |
| สาย micro-USB หรือ power bank | จ่ายไฟให้บอร์ด |
| มือถือเปิด hotspot **2.4 GHz** | ESP32 ไม่รองรับ 5 GHz |
| คอมที่ลง Arduino IDE 2 | เฉพาะตอนต้อง upload firmware ใหม่ |

### การต่อสาย

| VL53L1X | ESP32 |
|---|---|
| VIN | 3V3 |
| GND | GND |
| SDA | GPIO 21 |
| SCL | GPIO 22 |

---

## 2. ใช้งานปกติ (บอร์ดมี firmware แล้ว)

1. **เปิด hotspot** ตัวเดียวกับที่ตั้งไว้ใน `secrets.h` ตอน upload ครั้งล่าสุด
   - iPhone: Settings → ฮอตสปอตส่วนบุคคล → เปิด **ใช้งานร่วมกันได้มากที่สุด (Maximize Compatibility)**
     แล้ว**เปิดหน้านี้ค้างไว้**ตอนบอร์ดกำลังต่อ (iPhone ซ่อน hotspot ถ้าออกจากหน้านี้)
   - Android: Hotspot → AP Band → **2.4 GHz**
   - ชื่อ hotspot ห้ามมีภาษาไทยหรือ emoji
2. **เสียบไฟบอร์ด** แล้ว**ไม่แตะหุ่น 2–3 วินาที** บอร์ดกำลังจำระยะตอนหน้าอกปกติไว้เป็นศูนย์
   ถ้าเผลอกดอยู่ ไม่เป็นไร ปล่อยมือ 1 วินาที บอร์ดจะตั้งศูนย์ใหม่เอง
3. **ให้แว่นต่อ hotspot เดียวกัน** แล้วเปิดแอป

ใช้ hotspot ตัวอื่น → ต้อง upload firmware ใหม่ (หัวข้อ 4)

---

## 3. เช็กว่าบอร์ดส่งข้อมูล (ไม่ต้องเปิด Unity)

บน Mac ที่ต่อ hotspot เดียวกัน

```bash
nc -ul 8055
```

กดหุ่นแล้วต้องเห็นข้อความแบบ `1042,3218,20840` ไหลขึ้นมา ตัวเลข**กลาง**คือความลึก (0 = ไม่กด, 4095 = 7 ซม., 5 ซม. ≈ 2925)
หยุดด้วย `Ctrl+C` และ**ต้องปิดก่อนกด Play ใน Unity** เพราะใช้ port 8055 เหมือนกัน
ถ้า macOS ถามเรื่อง incoming connections ให้กด **Allow**

---

## 4. Upload firmware ใหม่

ทำเมื่อเปลี่ยน hotspot แก้โค้ด หรือได้บอร์ดใหม่

### ติดตั้งครั้งแรก

1. ลง [Arduino IDE 2](https://www.arduino.cc/en/software)
2. เพิ่มบอร์ด ESP32: Settings → *Additional boards manager URLs* ใส่
   `https://espressif.github.io/arduino-esp32/package_esp32_index.json`
   แล้ว Tools → Board → Boards Manager → ลง **esp32** ของ Espressif Systems
3. Tools → Manage Libraries → ลง **VL53L1X ของ Pololu**
   (ห้ามใช้ของ SparkFun หรือ Adafruit ชื่อฟังก์ชันต่างกัน compile ไม่ผ่าน)

<details>
<summary>ใช้ arduino-cli แทน IDE</summary>

```bash
brew install arduino-cli
arduino-cli config init
arduino-cli config add board_manager.additional_urls https://espressif.github.io/arduino-esp32/package_esp32_index.json
arduino-cli core update-index
arduino-cli core install esp32:esp32
arduino-cli lib install "VL53L1X"

cd CPR-Project-Hardware/ESP32/CPR_UDP_Sender
arduino-cli board list                                   # หาพอร์ต
arduino-cli compile --fqbn esp32:esp32:nodemcu-32s .
arduino-cli upload  --fqbn esp32:esp32:nodemcu-32s -p /dev/cu.usbserial-XXXX .
arduino-cli monitor -p /dev/cu.usbserial-XXXX -c baudrate=115200
```
</details>

### ใส่ชื่อและรหัส hotspot

ในโฟลเดอร์ `CPR_UDP_Sender/` คัดลอก `secrets.example.h` เป็น `secrets.h` แล้วแก้

```c
#define WIFI_SSID "ชื่อ hotspot"
#define WIFI_PASS "รหัส hotspot"
#define TARGET_IP "255.255.255.255"   // ส่งถึงทุกเครื่องใน Wi-Fi นี้ ไม่ต้องรู้ IP แว่น
```

`secrets.h` อยู่ใน `.gitignore` **ห้าม commit**

### Upload

1. **File → Open** → เลือก `CPR_UDP_Sender/CPR_UDP_Sender.ino` (เปิดไฟล์เดียวพอ)
   IDE จะเปิดไฟล์อื่นในโฟลเดอร์เป็น tab ให้เอง ต้องเห็นครบ
   `CPR_UDP_Sender.ino` · `baseline.h` · `cpr_packet.h` · `secrets.example.h` · `secrets.h`
   ⚠️ ห้าม copy โค้ดไปวางใน sketch อื่น Arduino compile เฉพาะไฟล์ในโฟลเดอร์ของ sketch
2. Tools → Board → **NodeMCU-32S**, Tools → Port → `/dev/cu.usbserial-…` (Windows: `COMx`) → **Upload**
   ถ้าค้างที่ `Connecting....` ให้กดปุ่ม **BOOT** บนบอร์ดค้างไว้จนขึ้นเปอร์เซ็นต์
3. เปิด Serial Monitor ที่ **115200** ต้องขึ้น

   ```
   Connecting to Wi-Fi.... connected, ESP32 IP: 172.20.10.4
   Sending UDP to 255.255.255.255:8055
   Calibrating baseline: keep hands off the chest...
   Baseline set: 103.9 mm. Streaming.
   ```

---

## 5. การตั้งศูนย์ (baseline)

บอร์ดหาจุดศูนย์เอง ไม่ต้องกดอะไร

| สถานการณ์ | บอร์ดทำอะไร |
|---|---|
| เปิดเครื่อง | เฉลี่ย 20 ค่าแรกเป็นศูนย์ |
| เปิดเครื่องตอนมีคนกดอยู่ | พอปล่อยมือ 1 วินาที ตั้งศูนย์ใหม่ |
| ระยะห่างออกไปเล็กน้อย (≤ 3 มม.) และนิ่ง 3 วินาที | ขยับศูนย์ตาม (แก้ค่าเลื่อน) |
| กดค้างหรือวางมือพักบนหน้าอก | ศูนย์ไม่เปลี่ยน (ยังนับว่าปล่อยไม่สุด) |
| พิมพ์ `b` ใน Serial Monitor | ตั้งศูนย์ใหม่ทันที |

แอปบนแว่นตั้งศูนย์อีกชั้นตอนเข้าขั้นกดหน้าอก จึงไม่ต้องห่วงหน้าอกหุ่นที่ยุบค้างเล็กน้อย

---

## 6. แก้ปัญหา

| อาการ | วิธีแก้ |
|---|---|
| compile error `secrets.h: No such file` | ยังไม่ได้สร้าง `secrets.h` หรือเปิด sketch ผิดโฟลเดอร์ |
| compile error ที่ `VL53L1X.h` | ยังไม่ได้ลง library ของ Pololu |
| Serial ขึ้น `VL53L1X init failed: check wiring.` | สายเซนเซอร์หลวมหรือ SDA/SCL สลับ บอร์ดจะหยุดตรงนี้และไม่ส่งข้อมูล ตรวจสาย 4 เส้นแล้วกดปุ่ม **EN** ถ้ายังไม่ได้ ลองกับ `Test_CPR_Depth/` |
| Serial ค้างที่ `Connecting to Wi-Fi....` | รอ 10 วินาที บอร์ดพิมพ์สาเหตุและรายชื่อ Wi-Fi ที่เห็น ถ้าไม่มีชื่อ hotspot = ยังเป็น 5 GHz หรือ iPhone ซ่อน hotspot (เปิดหน้า hotspot ค้างไว้) |
| `nc -ul 8055` ไม่มีข้อความ | คอมไม่ได้ต่อ hotspot เดียวกัน, Unity Play เปิดค้าง (แย่ง port), หรือกด Deny ที่ firewall |
| `nc` ได้ แต่แว่นไม่ได้ | hotspot บางรุ่นกรอง broadcast: ใส่ IP แว่น (PICO: Settings → Wi-Fi) ใน `TARGET_IP` แล้ว upload ใหม่ IP แว่นอาจเปลี่ยนทุกครั้งที่ต่อใหม่ |
| ปล่อยมือแล้วค่าไม่กลับ 0 | เอามือออกนิ่ง 3 วินาที ถ้ายังค้าง พิมพ์ `b` หรือถอดเสียบไฟโดยไม่แตะหุ่น |
