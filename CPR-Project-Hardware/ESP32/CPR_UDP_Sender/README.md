# CPR_UDP_Sender — ส่งค่าความลึกการกดจาก ESP32 เข้า Unity

อ่านระยะจาก VL53L1X แล้วส่งความลึกการกดผ่าน Wi-Fi (UDP) ไปให้ `ESP32Receiver.cs` ใน Unity
ประมาณ 50 ครั้งต่อวินาที

## รูปแบบข้อมูล (ต้องตรงกับ ESP32Receiver)

| หัวข้อ | ค่า |
|---|---|
| โปรโตคอล / port | UDP / 8055 |
| ข้อความ | `packetId,raw,timestampMs` เช่น `1042,3218,20840` |
| raw | 0–4095 โดย 4095 = ลึก 70 mm (Unity แปลงเป็น `raw / 4095 × 7` cm) |

## การต่อสาย

| VL53L1X | ESP32 |
|---|---|
| SDA | GPIO 21 |
| SCL | GPIO 22 |

## วิธีใช้

1. ติดตั้ง library **VL53L1X** (ของ Pololu) ผ่าน Arduino IDE Library Manager
2. คัดลอก `secrets.example.h` เป็น `secrets.h` แล้วใส่ชื่อและรหัส Wi-Fi (2.4 GHz)
   `secrets.h` ถูก git ignore ไว้ ห้าม commit
3. Upload แล้วเปิด Serial Monitor ที่ 115200 **ห้ามแตะหุ่นตอนเปิดเครื่อง**
   บอร์ดจะตั้ง baseline เองจากค่าเฉลี่ย 20 ค่าแรก
4. ถ้าต้องการตั้ง baseline ใหม่ ให้เอามือออกแล้วพิมพ์ `b` ใน Serial Monitor

## ทดสอบ

- **ฝั่งส่ง (ไม่ต้องใช้ Unity):** บน Mac หรือคอมที่อยู่ Wi-Fi เดียวกัน รัน `nc -ul 8055`
  เมื่อกดหุ่นต้องเห็นตัวเลขกลางขึ้นตามความลึก
- **ทั้งระบบ:** ปิด `ESP32MockSender` ใน Unity แล้วกด Play ใน Console ต้องขึ้น `[ESP32 Live] ... Depth: x.x cm`
- **ฟังก์ชันแปลงค่า:** `g++ -std=c++11 -I. test/test_cpr_packet.cpp -o test_bin && ./test_bin`

## ถ้าแว่นไม่ได้รับข้อมูล

Broadcast (`255.255.255.255`) อาจถูกบล็อกโดย Android หรือ hotspot บางรุ่น
ให้แก้ `TARGET_IP` ใน `secrets.h` เป็น IP ของ PICO 4 (Settings → Wi-Fi)

Load cell (HX711) ยังไม่ได้ส่ง เพราะฝั่ง Unity ยังไม่ได้ใช้ค่านี้ ถ้าจะทดสอบ load cell ใช้ `Test_CPR_Depth/` แทน
