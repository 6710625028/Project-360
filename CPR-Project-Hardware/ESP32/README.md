# ESP32: หุ่นกดหน้าอกส่งข้อมูลเข้า VR

หุ่นวัดความลึกการกดด้วยเซนเซอร์ VL53L1X แล้ว ESP32 ส่งค่าผ่าน Wi-Fi (UDP port 8055) ไปให้ Unity
ทดสอบหุ่นได้โดยไม่ต้องเปิด Unity หรือใส่แว่น ผ่านหน้าเว็บใน `dashboard/`

```
VL53L1X ──I2C──> ESP32 ──Wi-Fi UDP 8055──> Unity (ESP32Receiver) บนแว่น PICO 4
                                      └──> dashboard/serve.py บนคอม (ใช้ทดสอบ)
```

| โฟลเดอร์ | คืออะไร |
|---|---|
| [`CPR_UDP_Sender/`](CPR_UDP_Sender/) | firmware ตัวจริง ส่งข้อมูลเข้า Unity |
| [`dashboard/`](dashboard/) | หน้าเว็บทดสอบหุ่น บันทึก log ทุกรอบ |
| [`Test_CPR_Depth/`](Test_CPR_Depth/) | โค้ดทดสอบเซนเซอร์ผ่าน USB (ไม่ใช้ Wi-Fi) ใช้เช็กสายไฟ |

## วิธีรัน (ทดสอบหุ่นผ่านหน้าเว็บ)

### 0. ดึงโค้ด (ครั้งแรกครั้งเดียว)

```bash
git fetch
git checkout sittipew
```

### 1. เปิด hotspot

ESP32 ใช้ได้แค่ Wi-Fi **2.4 GHz**

- **iPhone:** Settings → ฮอตสปอตส่วนบุคคล → เปิด **"ใช้งานร่วมกันได้มากที่สุด"** (Maximize Compatibility)
  และเปิดหน้านี้ค้างไว้ตอนบอร์ดกำลังต่อ (iPhone ซ่อน hotspot ถ้าออกจากหน้านี้)
- **Android:** Hotspot → AP Band → **2.4 GHz**
- ชื่อ hotspot ไม่ควรมีภาษาไทยหรือ emoji
- คอมต้องต่อ hotspot ตัวเดียวกัน

### 2. เปิดบอร์ด

- บอร์ดในหุ่นถูก upload ไว้ให้ต่อ hotspot ที่ตั้งไว้ใน `secrets.h` ของคนที่ upload ล่าสุด
  ถ้าใช้ hotspot ตัวนั้น แค่เสียบ USB ให้มีไฟก็พอ
- พยายามไม่แตะหุ่น 2–3 วินาทีแรกหลังเสียบ บอร์ดกำลังตั้งค่าศูนย์ (baseline)
  ถ้าเผลอกดอยู่ ไม่เป็นไร พอปล่อยมือ 1 วินาที บอร์ดจะตั้งศูนย์ใหม่เอง
- ใช้ hotspot ตัวอื่น → ต้อง upload firmware ใหม่ (ดูหัวข้อถัดไป)

### 3. รันหน้าเว็บบนคอม

ต้องมี Python 3 (Mac มีอยู่แล้ว ไม่ต้องลงอะไรเพิ่ม)

```bash
cd CPR-Project-Hardware/ESP32/dashboard
python3 serve.py "หมายเหตุว่าทดสอบอะไร"
```

เปิด http://localhost:8000 ถ้าจุดหัวเว็บเป็น**สีเขียว** แปลว่ารับข้อมูลได้แล้ว กดหุ่นได้เลย

- หยุดด้วย `Ctrl+C`
- log ของแต่ละรอบอยู่ใน `dashboard/logs/` (รายละเอียดใน [dashboard/README.md](dashboard/README.md))
- ⚠️ ห้ามรันพร้อมกับ Unity Play mode เพราะใช้ port 8055 เดียวกัน
- ถ้า macOS ถามเรื่อง incoming connections ให้กด **Allow**

## ถ้าต้อง upload firmware ใหม่

เช่น เปลี่ยน hotspot หรือแก้โค้ด

1. ลง [Arduino IDE 2](https://www.arduino.cc/en/software)
2. เพิ่มบอร์ด ESP32: Settings → *Additional boards manager URLs* ใส่
   `https://espressif.github.io/arduino-esp32/package_esp32_index.json`
   แล้ว Tools → Board → Boards Manager → ลง **esp32** ของ Espressif Systems
3. Tools → Manage Libraries → ลง **VL53L1X ของ Pololu** (ห้ามลงของ SparkFun หรือ Adafruit เพราะ compile ไม่ผ่าน)
4. ในโฟลเดอร์ `CPR_UDP_Sender/` copy `secrets.example.h` เป็น `secrets.h` แล้วใส่ชื่อกับรหัส hotspot
   (`secrets.h` ถูก git ignore ไว้ ห้าม commit)
5. **File → Open** แล้วเลือก `CPR_UDP_Sender/CPR_UDP_Sender.ino` จากโฟลเดอร์นี้โดยตรง (เปิดไฟล์เดียวพอ)
   Arduino IDE จะเปิดไฟล์อื่นในโฟลเดอร์เดียวกันเป็น tab ให้เอง ต้องเห็นครบ:
   `CPR_UDP_Sender.ino` · `cpr_packet.h` · `secrets.example.h` · `secrets.h`
   ถ้าเห็นแค่ tab เดียว = เปิดผิดที่ หรือยังไม่ได้สร้าง `secrets.h`
   ⚠️ ห้าม copy โค้ดจาก `.ino` ไปวางใน sketch อื่น เพราะ Arduino compile เฉพาะไฟล์ในโฟลเดอร์ของ sketch
   โฟลเดอร์อื่นไม่มี `secrets.h` กับ `cpr_packet.h` จะ error ว่า `No such file`
6. Tools → Board → **NodeMCU-32S**, Tools → Port → `/dev/cu.usbserial-…` (Windows: `COMx`) แล้วกด Upload
   ถ้าค้างที่ `Connecting....` ให้กดปุ่ม **BOOT** บนบอร์ดค้างไว้
7. เปิด Serial Monitor ที่ **115200** ต้องขึ้น

   ```
   Connecting to Wi-Fi.... connected, ESP32 IP: 172.20.10.3
   Sending UDP to 255.255.255.255:8055
   Calibrating baseline: keep hands off the chest...
   Baseline set: 84.3 mm. Streaming.
   ```

### การต่อสายเซนเซอร์

| VL53L1X | ESP32 |
|---|---|
| VIN | 3V3 |
| GND | GND |
| SDA | GPIO 21 |
| SCL | GPIO 22 |

## ถ้ามีปัญหา

| อาการ | วิธีแก้ |
|---|---|
| compile error `secrets.h: No such file` | ยังไม่ได้สร้าง `secrets.h` หรือเปิด sketch ผิดโฟลเดอร์ (ขั้น 4–5) |
| compile error ที่ `VL53L1X.h` | ยังไม่ได้ลง library ของ Pololu |
| `VL53L1X init failed` | สายหลวมหรือ SDA/SCL สลับ ลองกับ `Test_CPR_Depth/` ก่อน |
| `Connecting to Wi-Fi....` ไม่จบ | รอ 10 วินาที บอร์ดจะพิมพ์สาเหตุและรายชื่อ Wi-Fi ที่เห็น ถ้าไม่มีชื่อ hotspot ในรายชื่อ = ยังเป็น 5 GHz หรือถูกซ่อน |
| หน้าเว็บค้างที่ "รอข้อมูลจาก ESP32" | คอมไม่ได้ต่อ hotspot เดียวกัน, เปิด Unity Play mode ค้าง, หรือกด Deny ที่ firewall |
| ยังไม่ได้รับข้อมูลอีก | hotspot บางตัวบล็อก broadcast: ใส่ IP คอม (Mac: `ipconfig getifaddr en0`) ใน `TARGET_IP` ของ `secrets.h` แล้ว upload ใหม่ |
| ปล่อยมือแล้วค่าไม่กลับ 0 | เอามือออกนิ่งๆ 3 วินาที บอร์ดจะตั้งศูนย์ใหม่เอง (Serial ขึ้น `Baseline re-zeroed automatically`) ถ้ายังค้างเป็นค่าบวก (ฐานหุ่นขยับเข้ามาหลังเปิดเครื่อง) เอามือออกแล้วพิมพ์ `b` ใน Serial Monitor |
| `serve.py` ขึ้น `Address already in use` | มี `serve.py` หรือ Unity อีกตัวเปิดอยู่ ปิดก่อน |

## ใช้กับ VR

ฝั่ง Unity ไม่ต้องแก้โค้ด: firmware ส่งรูปแบบเดียวกับ `ESP32MockSender` (`packetId,raw,timestampMs`, raw 0–4095 = 0–70 mm)
แค่ปิด `ESP32MockSender` ตอนใช้หุ่นจริง และให้แว่นต่อ hotspot เดียวกัน
ถ้าแว่นไม่ได้รับข้อมูล ให้ใส่ IP ของแว่น (PICO: Settings → Wi-Fi) ใน `TARGET_IP` แล้ว upload ใหม่
