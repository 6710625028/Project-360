# CPR-Unity-Project — แอป VR CPR บนแว่น PICO 4

คู่มือนี้พาตั้งแต่ศูนย์: ติดตั้ง Unity → เปิดโปรเจคต์ → ลองบนคอม → build ลงแว่น → กดหุ่นจริงแล้วเห็นผลในแว่น
ทำตามทีละหัวข้อ อย่าข้าม ภาพรวมของโครงงานอยู่ใน [README หลัก](../README.md)

---

## สารบัญ

1. [ของที่ต้องมี](#1-ของที่ต้องมี)
2. [ติดตั้ง Unity](#2-ติดตั้ง-unity)
3. [เปิดโปรเจคต์ครั้งแรก](#3-เปิดโปรเจคต์ครั้งแรก)
4. [ลองเล่นบนคอม (ไม่ต้องมีแว่นและหุ่น)](#4-ลองเล่นบนคอม-ไม่ต้องมีแว่นและหุ่น)
5. [ทดสอบหุ่นจริงกับ Unity บนคอม](#5-ทดสอบหุ่นจริงกับ-unity-บนคอม)
6. [เตรียมแว่น PICO 4](#6-เตรียมแว่น-pico-4)
7. [Build ลงแว่น](#7-build-ลงแว่น)
8. [ใช้งานบนแว่น](#8-ใช้งานบนแว่น)
9. [ThingsBoard: ส่งผลขึ้นเว็บ (ไม่บังคับ)](#9-thingsboard-ส่งผลขึ้นเว็บ-ไม่บังคับ)
10. [แก้ปัญหา](#10-แก้ปัญหา)
11. [สำหรับคนพัฒนาต่อ](#11-สำหรับคนพัฒนาต่อ)

---

## 1. ของที่ต้องมี

| ของ | ใช้ทำอะไร |
|---|---|
| แว่น PICO 4 (ชาร์จเต็ม) | แสดงผล VR |
| สาย USB-C **ที่ส่งข้อมูลได้** | ติดตั้งแอปลงแว่น (สายชาร์จอย่างเดียวใช้ไม่ได้) |
| หุ่นกดหน้าอกที่มี ESP32 + VL53L1X | วัดการกด ดู [ESP32 README](../CPR-Project-Hardware/ESP32/README.md) |
| มือถือเปิด hotspot **2.4 GHz** | ให้แว่นกับ ESP32 อยู่ Wi-Fi เดียวกัน |
| คอม Mac หรือ Windows ที่ดิสก์ว่าง **อย่างน้อย 25 GB** | Unity + Android module ~15 GB, build แต่ละครั้งใช้อีก ~8 GB |

> **ใช้ hotspot มือถือเสมอ** Wi-Fi มหาวิทยาลัยหรือบริษัทมักบล็อกไม่ให้อุปกรณ์คุยกันเอง และ ESP32 ใช้ได้แค่ 2.4 GHz
> - iPhone: Settings → ฮอตสปอตส่วนบุคคล → เปิด **ใช้งานร่วมกันได้มากที่สุด (Maximize Compatibility)** และเปิดหน้านี้ค้างไว้ตอนอุปกรณ์กำลังต่อ
> - Android: Hotspot → AP Band → **2.4 GHz**
> - ชื่อ hotspot ห้ามมีภาษาไทยหรือ emoji

---

## 2. ติดตั้ง Unity

1. โหลด **Unity Hub** จาก https://unity.com/download แล้วล็อกอิน (Unity ID ฟรี, Personal license)
2. Unity Hub → **Installs** → **Install Editor** → เลือก **6000.3.23f1**
   ถ้าไม่มีในรายการ ไปที่ https://unity.com/releases/editor/archive แล้วกด Install ของเวอร์ชันนี้
3. หน้าเลือก modules ติ๊กให้ครบ
   - ☑ **Android Build Support**
     - ☑ OpenJDK
     - ☑ Android SDK & NDK Tools
4. กด Install แล้วรอ (10–30 นาที)

> ลืมติ๊ก Android: Installs → เฟือง ⚙ ของ 6000.3.23f1 → **Add modules** → ติ๊ก 3 ข้อข้างบน

---

## 3. เปิดโปรเจคต์ครั้งแรก

1. Unity Hub → **Projects** → **Add** → **Add project from disk** → เลือกโฟลเดอร์ `Project-360/CPR-Unity-Project`
2. กดชื่อโปรเจคต์เพื่อเปิด **ครั้งแรกช้ามาก (10–30 นาที)** Unity กำลังสร้าง cache รอจนเสร็จ
3. ถ้าถามเรื่อง Safe Mode ให้กด **Ignore** แล้วดู error ใน Console (Window → General → Console)
4. Unity จะเปิด scene **`CPR_Office`** ให้เอง (อยู่ที่ `Assets/Scenes/`) ต้องเห็นห้องออฟฟิศที่มีหุ่นนอนกลางห้อง

PICO SDK อยู่ใน `Packages/com.unity.xr.openxr.picoxr/` แล้ว ไม่ต้องโหลดเพิ่ม

---

## 4. ลองเล่นบนคอม (ไม่ต้องมีแว่นและหุ่น)

1. กด ▶️ (Play) ด้านบนกลางจอ
2. **หันหัว:** คลิกขวาค้างในหน้าเกมแล้วลากเมาส์
3. **กดปุ่ม:** หันให้กลางจออยู่บนปุ่ม **ถัดไป** แล้วค้าง 1 วินาที (แอปนี้กดปุ่มด้วยการมอง)
4. ถึงขั้น 4 กดหน้าอก มองปุ่ม **Mock ESP32** ค้าง 1 วินาที ระบบจะส่งการกดปลอมมา
   ต้องเห็นเข็มจังหวะขยับ ความลึก ~5.5 ซม. กราฟวิ่ง หน้าอกหุ่นยุบ
5. รอครบ 2 นาที (หรือมองปุ่ม **จบการฝึก**) จะเห็นหน้าสรุปผล
6. กด ▶️ อีกครั้งเพื่อหยุด

---

## 5. ทดสอบหุ่นจริงกับ Unity บนคอม

ทดสอบ "หุ่น → Unity" ก่อนขึ้นแว่น ถ้าผ่าน ปัญหาที่เหลือจะมีแค่เรื่อง Wi-Fi กับแว่น

1. เปิดหุ่นตาม [ESP32 README](../CPR-Project-Hardware/ESP32/README.md) และให้คอมต่อ hotspot เดียวกัน
2. กด ▶️ แล้วไปขั้น 4 **ห้ามกด Mock ESP32** และอย่าวางมือบนหุ่นตอนเข้าขั้น 4 (แอปตั้งศูนย์ตอนนั้น)
3. กดหุ่นจริง ตัวเลขความลึกต้องขยับตามมือ
4. Console ต้องมี `UDP Socket opened on port 8055` และ `[ESP32 Live] ... Depth: x.x cm`
5. ถ้า macOS ถามเรื่อง incoming connections ให้กด **Allow**

---

## 6. เตรียมแว่น PICO 4

ทำครั้งเดียวต่อแว่นหนึ่งเครื่อง

1. **เปิดโหมดนักพัฒนา:** Settings → General → About → กด **Software Version** รัวๆ ~7 ครั้ง
   แล้วกลับไป Settings → **Developer** → เปิด **USB Debugging**
2. **ต่อ Wi-Fi:** Settings → Wi-Fi → hotspot เดียวกับ ESP32
3. **จด IP แว่น** (ใช้ตอนแก้ปัญหา): Settings → Wi-Fi → แตะชื่อ hotspot → IP address

---

## 7. Build ลงแว่น

แว่น PICO เป็นระบบ Android เปิดโปรเจคต์ Unity ตรงๆ ไม่ได้ ต้องแปลงเป็นไฟล์แอป `.apk` แล้วติดตั้งผ่านสาย USB
**แก้อะไรในโปรเจคต์ ต้อง build ใหม่ทุกครั้ง**

### ก่อน build (ครั้งแรก)

- **Mac ที่ตั้งภาษา/ภูมิภาคเป็นไทย** ต้องทำข้อนี้ ไม่งั้น build ล้มที่ Gradle (`VerifyException`) เพราะ Java ใช้ปี พ.ศ.
  ```bash
  launchctl setenv JAVA_TOOL_OPTIONS "-Duser.language=en -Duser.country=US"
  ```
  แล้วปิด Unity และ Unity Hub (Cmd+Q) เปิดใหม่ ค่านี้หายเมื่อรีสตาร์ท Mac ต้องรันใหม่
- ดิสก์ว่าง **อย่างน้อย 8 GB**

### ขั้นตอน

1. เสียบแว่นกับคอม ใส่แว่น กด **Allow** ที่ "Allow USB debugging?" (ติ๊ก Always allow)
2. Unity → **File → Build Profiles** → เลือก **Android** → **Switch Platform** (ครั้งแรก 5–20 นาที)
3. **Keystore:** โปรเจคต์ตั้งให้เซ็นแอปด้วย `user12.keystore` ซึ่ง**ไม่อยู่ใน git** เลือกทางใดทางหนึ่ง
   - **ทดสอบเอง (ง่ายสุด):** **Player Settings** → Android → **Publishing Settings** → **เอาติ๊ก Custom Keystore ออก**
     ⚠️ อย่า commit `ProjectSettings/ProjectSettings.asset` ที่เปลี่ยนจากข้อนี้
   - **ใช้ของทีม:** ขอ `user12.keystore` กับรหัสจากเพื่อน วางไว้ใน `CPR-Unity-Project/` แล้วใส่รหัสใน `.env` (คัดลอกจาก `.env.example`) Unity จะใส่ให้เองตอนเปิดโปรเจคต์
4. **Run Device** → Refresh → เลือกแว่น (ชื่อประมาณ `Pico A8110`)
5. กด **Build And Run**
   - ถ้าถาม **Missing Project ID** กด **Yes** (แอปไม่ได้ใช้บริการออนไลน์ของ Unity)
   - เซฟเป็น `Builds/CPR.apk` โดยโฟลเดอร์ `Builds` อยู่**ข้าง** `Assets` ไม่ใช่ข้างใน
6. รอ 10–20 นาที Unity จะติดตั้งลงแว่นและเปิดแอปให้เอง

ทางลัด: เมนู **CPR → Build PICO 4 APK** build ไฟล์ apk ให้ทีเดียว (ยังไม่ติดตั้งลงแว่น)

### ติดตั้งไม่ผ่านเพราะแอปเก่าเซ็นคนละคีย์

ถ้าขึ้น `INSTALL_FAILED_UPDATE_INCOMPATIBLE` ให้ลบแอปเก่าในแว่นก่อน แล้ว Build And Run ใหม่

```bash
/Applications/Unity/Hub/Editor/6000.3.23f1/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb uninstall com.TU.VRCPRTraining
```

หรือในแว่น: Library → แอป CPR → **⋯** → Uninstall

### ครั้งต่อไป

- **แค่เปิดแอป:** ในแว่นไปที่ **Library → Unknown Sources** → แอป CPR (ไม่ต้องเสียบสาย)
- **แก้โปรเจคต์แล้ว:** เสียบสาย → File → Build Profiles → **Build And Run** (ข้ามข้อ 2–4 ได้)

---

## 8. ใช้งานบนแว่น

**ลำดับเปิดเครื่อง**
1. เปิด hotspot มือถือ
2. เสียบไฟ ESP32 **โดยไม่แตะหุ่น** 3 วินาที
3. ใส่แว่น เช็กว่าต่อ hotspot ตัวเดียวกัน
4. เปิดแอป

**ควบคุม**

| ทำอะไร | ทำยังไง |
|---|---|
| กดปุ่ม | มองให้จุดกลางสายตาอยู่บนปุ่ม ค้าง 1 วินาที หรือจีบนิ้วโป้งกับนิ้วชี้ |
| ย้ายจอ | จีบนิ้วที่**แถบเล็กใต้จอ**แล้วลาก จอจะหันหาผู้ใช้เอง |
| ตั้งศูนย์ความลึก | แอปตั้งให้เองตอนเข้าขั้น 4 ถ้าค่าไม่เริ่มที่ 0 ให้เอามือออกแล้วมองปุ่ม **ตั้งศูนย์** |
| ดูเกณฑ์คะแนน | มองปุ่ม **i** มุมขวาบนจอใหญ่ |
| ถ่ายรูป / อัดวิดีโอ | ปุ่มกล้อง / ปุ่มอัด บนแถบบนจอใหญ่ |
| เริ่มใหม่ | หน้าสรุปผล มองปุ่ม **เริ่มใหม่** |

**บนจอ**
- **จอใหญ่:** ขั้นที่อยู่ คำแนะนำ และตอนกดหน้าอกมีเข็มจังหวะ หลอดความลึก ช่องปล่อยคืนสุดกับ CCF กราฟคลื่นการกด และแถบคำแนะนำสด (เช่น "กดเบาลง 6.3 → 6 ซม.")
- **จอเล็ก:** อยู่ข้างหุ่น มีหลอดความลึกกับตัวเลขความลึกและจังหวะ ไว้ดูตอนก้มกด
- สีเขียว = ดี, เหลือง/ส้ม = ต้องปรับ, แดง = หยุดกด

**ไฟล์รูปและวิดีโอ** อยู่ในแว่นที่ `Pictures/VR_CPR` และ `Movies/VR_CPR` ดึงมาที่คอม (แว่นเสียบสายอยู่)

```bash
/Applications/Unity/Hub/Editor/6000.3.23f1/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb pull /sdcard/Movies/VR_CPR ~/Desktop/VR_CPR_Videos
```

วิดีโอที่อัดในแอปได้ประมาณ 7–8 เฟรม/วินาที ถ้าต้องการคลิปลื่นสำหรับนำเสนอ ใช้ปุ่มอัดหน้าจอของ PICO เอง

> ⚠️ ระหว่างใช้หุ่นจริง **อย่ามองปุ่ม Manual / Auto / Mock ESP32 ค้าง** (แถบเครื่องมือผู้ทดสอบใต้จอ) ข้อมูลปลอมจะปนกับหุ่นจนคะแนนเพี้ยน
> ถ้าวันนำเสนอหุ่นมีปัญหา ใช้ **Mock ESP32** สาธิตแทนได้

---

## 9. ThingsBoard: ส่งผลขึ้นเว็บ (ไม่บังคับ)

แอปส่งความลึก จังหวะ คะแนน และ CCF ขึ้น ThingsBoard ทุก 0.25 วินาที (เฉพาะตอนกดหน้าอก) ให้ผู้สอนดูบนคอมหรือมือถือได้
**ไม่ใส่ token แอปก็ทำงานปกติ** แค่ไม่ส่งขึ้นเว็บ

1. สมัครฟรีที่ https://thingsboard.cloud (หรือ https://eu.thingsboard.cloud)
2. Entities → Devices → **+** สร้าง device เช่น `CPR-PICO` → เปิด device → **Copy access token**
3. ใส่ token วิธีใดวิธีหนึ่ง
   - คัดลอก `.env.example` เป็น `.env` (ข้าง `Assets`) แล้วแก้ `THINGSBOARD_DEVICE_TOKEN=...`
     และแก้ `THINGSBOARD_HOST` ให้ตรงกับเว็บที่สมัคร (`https://thingsboard.cloud` หรือ `https://eu.thingsboard.cloud`)
   - หรือสร้างไฟล์ `Assets/Resources/ThingsBoardToken.txt` ใส่ URL เต็ม
     `https://thingsboard.cloud/api/v1/<token>/telemetry`
     (ใส่ token อย่างเดียวได้ถ้าสมัครที่ `eu.thingsboard.cloud` เพราะแอปจะเติม host `eu.` ให้)
4. เปิด Unity ใหม่ แล้ว build ลงแว่นใหม่
5. ระหว่างกดหน้าอก เปิดแท็บ **Latest telemetry** ของ device ต้องเห็น `depth`, `bpm`, `score`, `ccf` ขยับ
6. ทำกราฟ: Dashboards → สร้างใหม่ → เพิ่ม widget → เลือก device นี้

`.env`, `ThingsBoardToken.txt` และ `thingsboard_config.json` อยู่ใน `.gitignore` **ห้าม commit token**

---

## 10. แก้ปัญหา

### build / ติดตั้ง

| อาการ | วิธีแก้ |
|---|---|
| `Can not sign the application` / error เรื่อง keystore | หัวข้อ 7 ข้อ 3 |
| Gradle ล้มด้วย `VerifyException` (`mergeReleaseJavaResource`) | Mac ตั้งภาษาไทย: หัวข้อ 7 "ก่อน build" |
| `No space left on device` | ดิสก์ว่างไม่พอ เคลียร์ให้ว่าง 8 GB ลบ `Library/Bee` แล้ว build ใหม่ |
| `Could not download ... dl.google.com` | เน็ตหลุดตอน Gradle โหลดไฟล์ ต่อเน็ตแล้ว build ใหม่ |
| `INSTALL_FAILED_UPDATE_INCOMPATIBLE` | หัวข้อ 7 "ติดตั้งไม่ผ่าน" |
| ไม่มี Android ใน Build Profiles | ติดตั้ง Android Build Support (หัวข้อ 2) |
| Build And Run ไม่เจอแว่น | สายต้องส่งข้อมูลได้, เปิด USB Debugging, กด Allow ในแว่น, ถอดเสียบใหม่ |
| build ได้แอป Mac แทน apk | ยังไม่ได้ Switch Platform เป็น Android (หัวข้อ 7 ข้อ 2) |

### แอปเปิดได้แต่ไม่มีข้อมูลจากหุ่น

ดู log ของแว่น (เสียบสายอยู่)

```bash
# Mac
/Applications/Unity/Hub/Editor/6000.3.23f1/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb logcat -s Unity
# Windows
"C:\Program Files\Unity\Hub\Editor\6000.3.23f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe" logcat -s Unity
```

| อาการ | สาเหตุ / วิธีแก้ |
|---|---|
| มี `UDP Socket opened on port 8055` แต่ไม่มี `[ESP32 Live]` | ESP32 ไม่ได้ส่ง: ดู Serial Monitor ของ ESP32 (เช่น `VL53L1X init failed` = สายเซนเซอร์หลวม) หรือแว่นกับ ESP32 อยู่คนละ Wi-Fi ถ้ายังไม่ได้ ใส่ IP แว่นใน `TARGET_IP` ของ `secrets.h` แล้ว upload ใหม่ (hotspot บางรุ่นกรอง broadcast) |
| เข้าขั้น 4 แล้วความลึกไม่เริ่มที่ 0 | เอามือออกจากหุ่น แล้วมองปุ่ม **ตั้งศูนย์** |
| กดสุดแล้วความลึกไม่ถึง 5 ซม. | หุ่นยุบได้ไม่ถึง ตั้ง **Depth Scale Multiplier** ของ `ESP32Receiver` ใน scene เป็น 6 ÷ ระยะที่ยุบได้สุด (ค่าปัจจุบัน 1 = ความลึกจริง) |
| `Loss:` ใน log เพิ่มเร็ว | สัญญาณอ่อน วาง hotspot ใกล้หุ่นกับแว่นขึ้น |
| `[ThingsBoard] ... 401` | token ผิด หรือ host ไม่ตรงกับเว็บที่สมัคร (หัวข้อ 9) |

---

## 11. สำหรับคนพัฒนาต่อ

### ไฟล์สำคัญ

| ไฟล์ | หน้าที่ |
|---|---|
| `Assets/Scenes/CPR_Office.unity` | scene เดียวของแอป |
| `Assets/Scripts/CPRLogicManager.cs` | หัวใจของระบบ: ตรวจจับการกด คิดความลึก จังหวะ ปล่อยคืนสุด CCF คะแนน |
| `Assets/Scripts/CPRScenarioController.cs` | ลำดับ 5 ขั้น ปุ่มถัดไป ตั้งศูนย์ ถ่ายรูป หน้าคำอธิบาย |
| `Assets/Scripts/CPRDashboardView.cs` | อัปเดตจอใหญ่และจอเล็ก (ข้อความภาษาไทยทั้งหมดอยู่ที่นี่) |
| `Assets/Scripts/ESP32Receiver.cs` | รับ UDP จาก ESP32 แปลงเวลาของบอร์ดเป็นเวลาของ Unity |
| `Assets/Scripts/ESP32MockSender.cs`, `CPRSensorSimulator.cs` | ปุ่ม Mock ESP32 / Auto / Manual สำหรับทดสอบโดยไม่มีหุ่น |
| `Assets/Scripts/ThingsBoardBridge.cs` | ส่งข้อมูลขึ้น ThingsBoard (ทีละไม่เกิน 20 จุด ลองซ้ำเมื่อ server ตอบ 500/429) |
| `Assets/Scripts/UIGraphRenderer.cs` | กราฟคลื่นการกด |
| `Assets/Scripts/ThaiLineBreaker.cs` | ตัดคำภาษาไทยไม่ให้ขึ้นบรรทัดใหม่กลางคำ |
| `Assets/Scripts/HumanChestCompressor.cs` | ทำให้หน้าอกหุ่นเสมือนยุบตามความลึก |
| `Assets/Scripts/GrabbableWindow.cs` | จับย้ายจอด้วยการจีบนิ้ว |
| `Assets/Scripts/VRHandTrackingController.cs`, `VRButtonRaycaster.cs`, `VRGazeClicker.cs`, `VRControllerVisualSync.cs` | hand tracking การมองกดปุ่ม และ controller |
| `Assets/Scripts/VRScreenshotCapture.cs`, `VRVideoRecorder.cs`, `VRCaptureUtility.cs` | ถ่ายรูป / อัดวิดีโอในแว่น |
| `Assets/Editor/CPROfficeBuilder.cs` | เมนู CPR สร้างห้องและจอใหม่ทั้งหมด |
| `Assets/Editor/EnvConfigSync.cs` | อ่าน `.env` (ThingsBoard, keystore) ใส่ให้ Unity เอง |
| `Assets/Tests/` | เทสต์ EditMode ของการคิดคะแนน การรับ UDP และ ThingsBoard |
| `Assets/nappin/` | โมเดลเฟอร์นิเจอร์ (Office Essentials Pack, ฟรีจาก Asset Store) |
| `Assets/Fonts/` | ฟอนต์ IBM Plex Sans Thai (OFL) |

### เมนู CPR (แถบเมนูบนสุดของ Unity)

| เมนู | ทำอะไร |
|---|---|
| **Build Office Room** | สร้างห้อง เฟอร์นิเจอร์ แสง ใหม่ทั้งหมด |
| **Build Dashboard UI** | สร้างจอใหญ่และจอเล็กใหม่ทั้งหมด |
| **Integrate VR Features into CPR_Office** | ใส่ hand tracking ปุ่ม controller ถ่ายรูป-อัดวิดีโอ และตั้ง Build Settings |
| **Build PICO 4 APK** | build `.apk` ทีเดียว |

เมนูพวกนี้เขียนทับ scene ค่าที่ลากแก้ด้วยมือใน scene จะหาย ถ้าจะแก้ตำแหน่งหรือขนาดให้แก้ในโค้ด builder แล้วกดเมนูซ้ำ

### รันเทสต์

Window → General → **Test Runner** → **EditMode** → **Run All** (ต้องผ่านทั้งหมด)

### ค่าที่ปรับได้ (component บน GameObject ใน scene)

| ค่า | อยู่ที่ | ค่าปัจจุบัน |
|---|---|---|
| ความลึกที่ดี | `CPRLogicManager` (`goodDepthMin/Max`) | 5–6 ซม. |
| จังหวะที่ดี | `CPRLogicManager` (`targetBpmMin/Max`) | 100–120 ครั้ง/นาที |
| ถือว่าหยุดกด | `CPRLogicManager` (`pauseThresholdSeconds`, `pausePenalty`) | เกิน 2 วินาที หัก 5 คะแนน |
| เวลากดหน้าอก | `CPRLogicManager` (`cprCycleDuration`) | 120 วินาที |
| ตัวคูณความลึก | `ESP32Receiver` (`depthScaleMultiplier`) | 1 (ความลึกจริง) |
| พอร์ต UDP | `ESP32Receiver` (`listenPort`) | 8055 |

### ข้อควรระวัง

- **ห้าม commit:** `secrets.h` (ESP32), `.env`, `*.keystore`, `ThingsBoardToken.txt`, `Builds/`, ไฟล์ `.apk`
  และ `ProjectSettings/ProjectSettings.asset` ที่เปลี่ยนเพราะเอาติ๊ก Custom Keystore ออก
- ย้ายหรือเปลี่ยนชื่อไฟล์ใน `Assets/` ให้ทำใน Unity (หน้าต่าง Project) เท่านั้น ถ้าทำใน Finder ไฟล์ `.meta` อาจหลุด scene จะขึ้น Missing Script
- ปุ่ม Auto / Manual / Mock ESP32 ติดไปกับแอปบนแว่นด้วย ใช้เป็นแผนสำรองได้ แต่คะแนนจากปุ่มพวกนี้ไม่ใช่ของคนกดจริง
