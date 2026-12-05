# CPR VR Audit Fixes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** แก้ทุกข้อจากรายงานตรวจโปรเจคต์ (ponytail-audit 2026-12-05) และจัดโครงสร้างไฟล์ Unity ให้เป็นระเบียบ โดยแอปยังทำงานเหมือนเดิมทุกอย่าง: 5 ขั้น, ปุ่มถัดไปด้วยการมอง, จับย้ายจอ, รับข้อมูลจากหุ่น ESP32, ปุ่ม Mock/Auto/Manual, build ขึ้นแว่นได้

**Architecture:** โค้ดคิดคะแนนเหลือชุดเดียวใน assembly `CPRLogicCore` ซึ่งทั้งเกมและเทสต์ใช้ร่วมกัน ส่วนที่ขึ้นกับเวลา (หยุดกด, CCF, หมดเวลา) ย้ายเข้า `Tick(now, dt)` เพื่อให้เทสต์ใน EditMode ได้ ไฟล์ถูกย้ายด้วย `AssetDatabase.MoveAsset` ซึ่ง `.meta`/GUID ตามไปด้วย scene ทั้งสองจึงยังชี้ script ถูกตัว

**Tech Stack:** Unity 6000.3.23f1, C#, NUnit (Unity Test Framework, EditMode), MCP for Unity สำหรับสั่ง Editor

**Spec:** รายงาน ponytail-audit ในบทสนทนา (ข้อ 1–13) + คำสั่งผู้ใช้: "แก้ไขทั้งหมด รวมถึงโครงสร้างโปรเจคต์ … การทำงานทุกอย่างต้องเหมือนเดิม … ต้องขึ้นแว่น และใช้หน้าอกจำลองทดสอบได้เหมือนเดิม"

## Global Constraints

- ทำบน branch `sittipew` เท่านั้น **ห้าม push**
- ห้าม commit `Packages/manifest.json`, `Packages/packages-lock.json`, `secrets.h`, `Assets/Resources/ThingsBoardToken.txt`, ไฟล์ `.apk`
- ย้าย/ลบ asset ผ่าน Unity (`AssetDatabase.MoveAsset` / manage_asset) เท่านั้น ห้ามย้ายด้วย shell (GUID จะหลุด)
- GUID ที่ scene ใช้ต้องคงเดิม: `CPRLogicManager` = `81333348f084b439593edc5db8785895`, `CPRScenarioController` = `9f322ef7656c24ef6bf442ea4f9b2767`, `CPRUIDisplay` = `c7475bbe3990248b4a235f19a5ddc5a9`
- พฤติกรรมที่เปลี่ยนโดยตั้งใจมีเฉพาะบั๊กคะแนนข้อ 1, 2, 3, 7 และข้อ 9 (ไม่ทิ้ง sample) นอกนั้นต้องเหมือนเดิม
- ปุ่ม Manual / Auto / Mock ESP32 **ยังอยู่ในทุก build** (ข้อ 6 ของรายงานไม่ทำ เพราะผู้ใช้ต้องใช้ทดสอบและเป็นแผนสำรองตอนพรีเซนต์ ใส่คำเตือนใน README แทน)
- เกณฑ์: ลึกพอดี 5.0–6.0 ซม. (`5/7`–`6/7`), จังหวะ 100–120 /นาที, หยุดเกิน 2 วินาที = หัก 5 คะแนน, เป้า CCF **80%** ทุกที่ที่แสดง
- เครื่องนี้ยังไม่มี Unity Android Build Support จึง build `.apk` เพื่อตรวจไม่ได้ ตรวจได้แค่ compile และ Play mode

## Review Focus

1. **Script ขึ้น Missing หลังย้ายไฟล์** → ทุก component บน `CPRManager` ใน `CPR_Office` และ `SampleScene` ต้อง resolve ได้ (Task 2 Step 5)
2. **ค่าใน Inspector ของ scene ทับค่าใหม่ในโค้ด** (ตอนนี้ scene เก็บ `goodDepthMin 0.3 / goodDepthMax 0.6 / peakThreshold 0.3 / recoilThreshold 0.05 / score 100`) → ทั้งสอง scene ต้องได้ค่าใหม่ (Task 4 Step 3)
3. **ESP32 กับ Mock ส่งพร้อมกัน** → ไม่ crash, ข้อมูลถูกประมวลผลครบทุกจุด (Task 5 Step 3 เช็ก `lostPacketCount` ไม่เพิ่มตอน Mock อย่างเดียว)
4. **กด "เริ่มใหม่" จากหน้าสรุป** → กลับขั้น 1 และคะแนน/สถิติเป็น 0 (Task 3 เทสต์ `Restart_ResetsEverything`)
5. **ESP32 ส่งค่าค้างที่ระดับต่ำกว่า peak ตลอด (หุ่นกดแช่เบาๆ)** → ไม่นับเป็นครั้ง และนับเป็นการหยุดหลัง 2 วินาที (Task 3 เทสต์ `HoldingBelowThreshold_IsNotACompression`)

---

### Task 1: Checkpoint commit

**Files:** งานที่ยังไม่ได้ commit ทั้งหมด ยกเว้นไฟล์ต้องห้ามใน Global Constraints

- [ ] **Step 1:** `git status --short` แล้ว stage ทุกอย่าง ยกเว้น `CPR-Unity-Project/Packages/manifest.json` และ `packages-lock.json`
- [ ] **Step 2:** ตรวจว่าไม่มี `secrets.h`, `ThingsBoardToken.txt`, `.apk` ใน `git diff --cached --name-only`
- [ ] **Step 3:** Commit `chore: office scene, Thai dashboard, grabbable windows, headset README (checkpoint before audit fixes)`

### Task 2: โครงสร้างโฟลเดอร์ + โค้ดคิดคะแนนเหลือชุดเดียว (รายงานข้อ 5, 10)

**Files (ย้ายผ่าน `AssetDatabase.MoveAsset`):**
- `Assets/*.cs` ที่เป็น runtime → `Assets/Scripts/` (`CPRScenarioController`, `CPRUIDisplay`, `CPRSensorSimulator`, `ESP32MockSender`, `ESP32Receiver`, `HumanChestCompressor`, `UIGraphRenderer`, `VRGazeClicker`, `VRHeadSimulator`, `CPRDashboardView`, `GrabbableWindow`)
- `Assets/CPRLogicManager.cs`, `Assets/ThingsBoardBridge.cs` → `Assets/Scripts/Core/`
- `Assets/Scenes/Scripts/CPRLogicCore.asmdef` → `Assets/Scripts/Core/CPRLogicCore.asmdef`
- `Assets/Scenes/Scripts/Tests/Tests/*` → `Assets/Scripts/Core/Tests/` (`Tests.asmdef`, `CPRLogicManagerTests.cs`)
- `Assets/Editor/CPROfficeBuilder.cs` → `Assets/Scripts/Editor/CPROfficeBuilder.cs`
- ลบ: `Assets/Scenes/Scripts/CPRLogicManager.cs`, `CPRScenarioController.cs`, `CPRUIDisplay.cs` (ชุดซ้ำ) แล้วลบโฟลเดอร์ `Assets/Scenes/Scripts` ที่ว่าง, ลบ `Assets/CPRTelemetryDisplay.cs` (ไม่มีใครใช้)

**Interfaces:**
- Produces: assembly `CPRLogicCore` มี `CPRLogicManager` และ `ThingsBoardBridge`, `autoReferenced: true` เพื่อให้ Assembly-CSharp ใช้ได้

- [ ] **Step 1:** ลบไฟล์ชุดซ้ำใน `Assets/Scenes/Scripts` ก่อน (กัน class ซ้ำตอนย้าย) แล้วลบ `CPRTelemetryDisplay.cs`
- [ ] **Step 2:** ย้ายไฟล์ตามรายการด้วย `AssetDatabase.MoveAsset` แต่ละไฟล์ต้องคืนค่า `""` (สำเร็จ)
- [ ] **Step 3:** `refresh_unity` แล้ว `read_console` ต้องไม่มี error และ warning `CS0436` ต้องหายหมด
- [ ] **Step 4:** รัน EditMode tests ต้องมีผลรัน (ตัวไหนผ่าน/ไม่ผ่านยังไม่สำคัญ Task 3 จะแก้) แปลว่าเทสต์เห็น `CPRLogicManager` ตัวจริงแล้ว
- [ ] **Step 5:** เปิด `CPR_Office` และ `SampleScene` ทีละอัน ทุก component บน `CPRManager` ต้องไม่ null (ไม่ Missing) และ `CPRScenarioController.cprManager` ไม่ null
- [ ] **Step 6:** Commit `refactor: one copy of the scoring code in Scripts/Core, scripts under Assets/Scripts`

### Task 3: แก้บั๊กคะแนนด้วยเทสต์ (รายงานข้อ 1, 2, 3, 7, 11, 12)

**Files:**
- Modify: `Assets/Scripts/Core/CPRLogicManager.cs`
- Modify: `Assets/Scripts/Core/Tests/CPRLogicManagerTests.cs`

**Interfaces:**
- Produces: `public void Tick(float now, float deltaTime)` — `Update()` เรียก `Tick(Time.time, Time.deltaTime)` เฉพาะตอน state เป็น Compressions; รวมงานของ `UpdateCycleTimers`, `CheckForPause`, `SyncToThingsBoard`
- ค่าเริ่มต้นใหม่ในโค้ด: `score = 0f`, `peakThreshold = 0.15f`, `recoilThreshold = 0.08f`, `goodDepthMin = 5f/7f`, `goodDepthMax = 6f/7f`

- [ ] **Step 1: แก้ helper และเทสต์เดิมให้ใช้สเกลปัจจุบัน**
  - `SimulateCompression(mgr, peak, t)` ส่ง 3 จุด: `(peak, t)`, `(0f, t + 0.01f)`, `(0f, t + 0.02f)`
  - ทุกที่ที่ใช้ `0.45f` เป็น "ลึกดี" เปลี่ยนเป็น `GoodDepth = 5.5f / 7f`
  - ลบเทสต์ `Pause_LongerThanThreshold_ReducesScore` ที่ถูก Ignore (แทนด้วยเทสต์ใหม่ใน Step 2)
  - `Compression_WithoutFullRecoil_IsNotCountedUntilRecoil`: ใช้ peak `GoodDepth`, กลาง `0.5f`, แล้ว `0f` สองครั้ง → ต้องเป็น 0 ก่อนจุดสุดท้าย และ 1 หลังจุดสุดท้าย
- [ ] **Step 2: เขียนเทสต์ใหม่ (ต้องไม่ผ่านก่อนแก้)**

  ```csharp
  [Test] public void NoCompressions_ScoreIsZero()
  { manager.Tick(1f, 1f); Assert.AreEqual(0f, manager.GetSummary().finalScore); }

  [Test] public void ShallowPress_IsCountedAsBadDepth()
  { SimulateCompression(manager, 2f / 7f, 0f);
    var s = manager.GetSummary();
    Assert.AreEqual(1, s.totalCompressions); Assert.AreEqual(0f, s.depthPercentage); }

  [Test] public void HoldingBelowThreshold_IsNotACompression()
  { for (int i = 0; i < 50; i++) manager.ProcessSensorSample(0.1f, i * 0.02f);
    Assert.AreEqual(0, manager.GetSummary().totalCompressions); }

  [Test] public void SamplesOutsideCompressions_AreIgnored()
  { manager.AdvanceState(); // Compressions -> Summary
    SimulateCompression(manager, GoodDepth, 5f);
    Assert.AreEqual(0, manager.GetSummary().totalCompressions); }

  [Test] public void Pause_IsCountedOncePerStop()
  { SimulateCompression(manager, GoodDepth, 0f);
    manager.Tick(5f, 0.1f); manager.Tick(10f, 0.1f);
    Assert.AreEqual(1, manager.GetSummary().pauseCount);
    SimulateCompression(manager, GoodDepth, 11f); manager.Tick(20f, 0.1f);
    Assert.AreEqual(2, manager.GetSummary().pauseCount); }

  [Test] public void Ccf_IsFullDuringSteadyCompressions()
  { float t = 0f, step = 0.02f, interval = 60f / 110f;
    for (int i = 0; i < 20; i++) { SimulateCompression(manager, GoodDepth, t);
      for (float k = 0; k < interval; k += step) manager.Tick(t + k, step); t += interval; }
    Assert.GreaterOrEqual(manager.CurrentCCF, 95f); }

  [Test] public void CycleEnds_AfterDuration()
  { manager.Tick(1f, manager.cprCycleDuration + 0.1f);
    Assert.AreEqual(CPRLogicManager.ScenarioState.Summary, manager.currentState); }

  [Test] public void Restart_ResetsEverything()
  { SimulateCompression(manager, GoodDepth, 0f); manager.ResetCompressionStats();
    var s = manager.GetSummary();
    Assert.AreEqual(0, s.totalCompressions); Assert.AreEqual(0f, s.finalScore); Assert.AreEqual(0, s.pauseCount); }
  ```

  `Score_WithGoodDepthAndRate_StaysHigh` คงเดิม (≥ 90) และ `Score_WithBadDepth_IsLowerThanGoodDepth` ใช้ `2f/7f` เป็นค่าตื้น
- [ ] **Step 3:** รันเทสต์ ต้องเห็นตัวใหม่ไม่ผ่าน
- [ ] **Step 4: แก้ `CPRLogicManager.cs`**
  - ค่าเริ่มต้นตาม Interfaces
  - `ProcessSensorSample`: เก็บ `currentSampleDepth` ก่อน แล้ว `return` ถ้า state ไม่ใช่ Compressions
  - `Tick`: เวลา/หมดเวลาเหมือนเดิม; CCF นับเวลาเมื่อ `cyclePhase != Idle || (lastCompressionTime > 0 && now - lastCompressionTime < pauseThresholdSeconds)`; หยุดกดใช้ flag `pauseOpen` นับครั้งเดียวต่อการหยุด (ล้างใน `RegisterCompression` และ `ResetCompressionStats`) และ**ไม่**ไปแก้ `lastCompressionTime`; ส่ง ThingsBoard ทุก Tick (ลบ `tbTimer`/`TB_SEND_RATE` เพราะ bridge คุมจังหวะเอง)
  - `ResetCompressionStats`: `score = 0f`, `pauseOpen = false`
  - ลบ block mock ที่ comment ทิ้งท้ายไฟล์
- [ ] **Step 5:** รันเทสต์ EditMode ทั้งหมด ต้องผ่านทุกตัว ไม่มีตัวถูกข้าม
- [ ] **Step 6:** Commit `fix: score 0 without compressions, count shallow presses, CCF over compression time, one pause per stop, ignore samples outside step 4`

### Task 4: ค่าใน scene และ simulator (รายงานข้อ 2 เป้า CCF, 8, 11)

**Files:**
- Modify: `Assets/Scripts/CPRSensorSimulator.cs` — ลบ `CalibrateManagerThresholds()` และทุกจุดที่เรียก, แก้ `if (cprManager != null)` ที่ไม่มีคำสั่งของตัวเองใน `StopAllSimulations`
- Modify: `Assets/Scripts/CPRScenarioController.cs` — ข้อความ `Target > 60%` ทั้ง 2 จุดเป็น `Target ≥ 80%`
- Modify: `Assets/Scenes/CPR_Office.unity`, `Assets/Scenes/SampleScene.unity` — ค่า serialized ของ `CPRLogicManager` (เฉพาะ 5 ฟิลด์)
- Modify: `Assets/Scripts/Editor/CPROfficeBuilder.cs` — `BuildUI` ไม่ต้องแก้ (ค่าเกณฑ์ไม่ใช่งานของ builder)

- [ ] **Step 1:** แก้ 2 ไฟล์ .cs แล้ว compile ต้องไม่มี error
- [ ] **Step 2:** `grep -rn "CalibrateManagerThresholds\|60%" Assets/Scripts` ต้องไม่เจอ
- [ ] **Step 3:** ทั้ง 2 scene ตั้งค่าผ่าน `SerializedObject`: `peakThreshold 0.15`, `recoilThreshold 0.08`, `goodDepthMin 0.7142857`, `goodDepthMax 0.8571429`, `score 0` แล้วเซฟ จากนั้น `grep` ค่าใน `.unity` ทั้งสองไฟล์ต้องตรง
- [ ] **Step 4:** Commit `fix: scene thresholds match 5-6 cm without the start-up override; CCF target 80% everywhere`

### Task 5: ESP32Receiver ไม่ทิ้ง sample (รายงานข้อ 9)

**Files:** Modify `Assets/Scripts/ESP32Receiver.cs`

**Interfaces:**
- Consumes: `CPRLogicManager.ProcessSensorSample(float, float)`, `UIGraphRenderer.AddPoint(float)`, `HumanChestCompressor.SetDepth(float)`

- [ ] **Step 1:** แทน `latestNormalizedDepth`/`hasNewPacket` ด้วย `ConcurrentQueue<float>` ฝั่ง thread ใส่ทุกค่า; `Update` ดึงออกทั้งหมด ส่ง `ProcessSensorSample` และ `AddPoint` ทุกค่า ส่วนหุ่น/ข้อความ/slider ใช้ค่าสุดท้าย; ตัวนับ packet loss และ log ทุก 0.5 วินาทีคงเดิม
- [ ] **Step 2:** compile ไม่มี error
- [ ] **Step 3:** Play `CPR_Office` → ไปขั้น 4 → เปิด Mock ESP32 10 วินาที: `totalCompressions` 17–20, `lostPacketCount` = 0, HUD ความลึกขยับ, หน้าอกโจ้ยุบ
- [ ] **Step 4:** Commit `fix: process every UDP sample, not only the newest per frame`

### Task 6: ESP32 dashboard log (รายงานข้อ 13)

**Files:**
- Modify: `CPR-Project-Hardware/ESP32/dashboard/serve.py` — `Handler` ตอบ 404 ทุก path ที่ขึ้นต้นด้วย `/logs`
- Modify: `CPR-Project-Hardware/ESP32/.gitignore` — เพิ่ม `dashboard/logs/`
- `git rm --cached` ไฟล์ log ที่เคย commit (ไฟล์ในเครื่องยังอยู่)

- [ ] **Step 1:** แก้ตามรายการ
- [ ] **Step 2:** `node --test CPR-Project-Hardware/ESP32/dashboard/cpr.test.mjs` ผ่าน; รัน `serve.py` แล้ว `curl -s -o /dev/null -w "%{http_code}" localhost:8000/logs/` ได้ `404` และ `localhost:8000/` ได้ `200`
- [ ] **Step 3:** Commit `chore: keep dashboard session logs local and unserved`

### Task 7: ตรวจทั้งระบบ + README

**Files:** Modify `CPR-Unity-Project/README.md` หัวข้อ 14 (path ใหม่ `Assets/Scripts/...`, ลบรายการบั๊กที่แก้แล้ว, ลบคำเตือนเรื่องโค้ดซ้ำ) และ `docs` ไม่ต้องแก้

- [ ] **Step 1:** EditMode tests ผ่านทั้งหมด
- [ ] **Step 2:** Play `CPR_Office` เช็กตามลำดับ: ปุ่มถัดไป (มองค้าง) ผ่าน 5 ขั้นและวนกลับ; ขั้น 4 กด Auto Simulation → คะแนนขึ้นและ CCF ≥ 80%; หยุด Auto 5 วินาที → หยุดกดนับ 1 ครั้ง; Manual Simulation + slider ทำงาน; Mock ESP32 ทำงาน; ปุ่มทั้ง 3 ยังอยู่; ยืนเฉยจนหมดเวลา (ลด `cprCycleDuration` ชั่วคราวใน Play mode) → หน้าสรุปคะแนน 0 "ยังไม่ผ่าน"; จับย้ายจอยัง grab ได้ (มี `XRGrabInteractable` + collider)
- [ ] **Step 3:** Play `SampleScene` → ปุ่ม Next ผ่าน 5 ขั้น และ Auto Simulation นับการกดได้ (scene ของเพื่อนยังทำงาน)
- [ ] **Step 4:** Console ไม่มี error และไม่มี warning `CS0436`
- [ ] **Step 5:** แก้ README หัวข้อ 14 แล้ว Commit `docs: update paths and known issues after audit fixes`
- [ ] **Step 6:** `git log --oneline -8` และ `git status` ให้ผู้ใช้ดู ห้าม push

### Task 8: ESP32 ตั้งศูนย์ใหม่เองระหว่างใช้งาน (ไม่ต้องกด `b`)

ตอนนี้บอร์ดตั้งศูนย์ (baseline) จากค่าเฉลี่ย 20 ค่าแรกตอนเปิดเครื่อง ถ้ามีคนแตะหุ่นตอนเปิด หรือระยะค่อยๆ เลื่อน ต้องพิมพ์ `b` ใน Serial Monitor ซึ่งใช้ไม่ได้ตอนหุ่นอยู่กับแว่น

**Files:**
- Create: `CPR-Project-Hardware/ESP32/CPR_UDP_Sender/baseline.h` — ตัวติดตามศูนย์แบบ pure C++ ไม่พึ่ง Arduino
- Modify: `CPR-Project-Hardware/ESP32/CPR_UDP_Sender/CPR_UDP_Sender.ino` — ใช้ตัวติดตามนี้ (`b` ยังใช้ได้)
- Test: `CPR-Project-Hardware/ESP32/CPR_UDP_Sender/test/test_baseline.cpp`
- Modify: READMEs ของ ESP32 (`b` ไม่จำเป็นแล้ว)

**Interfaces:**
- Produces: `struct BaselineTracker { float baselineMm; bool ready; void reset(); bool add(float mm, unsigned long ms); /* true while calibrating */ float depthMm(float mm) const; }`

**กติกา (ตัวเลขที่ต้องใช้):**
1. เริ่มต้น: เฉลี่ย 20 ค่าแรก (เหมือนเดิม)
2. **ศูนย์ผิดเพราะมีคนกดตอนเปิดเครื่อง:** ถ้าความลึกติดลบเกิน 3 mm (ระยะไกลกว่าศูนย์ = เป็นไปไม่ได้ทางกายภาพ) ต่อเนื่อง 1,000 ms → ตั้งศูนย์ใหม่ที่ค่าเฉลี่ยของช่วงนั้น
3. **ระยะเลื่อนช้าๆ:** ถ้าความลึกอยู่ในช่วง ±3 mm ของศูนย์ และค่าแกว่งไม่เกิน 2 mm ต่อเนื่อง 3,000 ms → ขยับศูนย์ไปที่ค่าเฉลี่ยช่วงนั้น
4. **ห้ามตั้งศูนย์ตอนกดค้าง:** ความลึกเกิน +3 mm ไม่ทำให้ศูนย์เปลี่ยนไม่ว่าจะนานเท่าไร (คนกดแช่ต้องยังเห็นว่าปล่อยไม่สุด)

- [ ] **Step 1:** เขียน `test_baseline.cpp` (assert-based แบบเดียวกับ `test_cpr_packet.cpp`): 20 ค่า 84 mm → `ready`, `baselineMm`≈84; กดที่ 70 mm (ลึก 14) 10 วินาที → ศูนย์ยังเป็น 84; เปิดเครื่องตอนกดอยู่ (ศูนย์ 74) แล้วปล่อยเป็น 84 นาน 1.1 วินาที → ศูนย์≈84; ค่าเลื่อนเป็น 85.5 นิ่ง 3.1 วินาที → ศูนย์≈85.5; ค่าเลื่อนแต่แกว่ง ±4 mm → ศูนย์ไม่เปลี่ยน
- [ ] **Step 2:** `g++ -std=c++11 -I. test/test_baseline.cpp -o test_bin && ./test_bin` ต้อง compile ไม่ผ่าน (ยังไม่มี `baseline.h`)
- [ ] **Step 3:** เขียน `baseline.h`
- [ ] **Step 4:** รันซ้ำ ผ่าน และ `test_cpr_packet.cpp` ยังผ่าน
- [ ] **Step 5:** แก้ `.ino` ใช้ `BaselineTracker` (ส่ง packet เหมือนเดิม), แก้ README; ถ้ามี `arduino-cli` ให้ compile เช็ก ไม่มีก็บันทึกว่าไม่ได้ compile บนบอร์ด
- [ ] **Step 6:** Commit `feat(esp32): re-zero automatically when the chest is released or the distance drifts`

### งานที่ต้องให้ผู้ใช้ตัดสินใจ (ไม่อยู่ในแผน)

- `Packages/manifest.json` ใน git ชี้ PICO SDK ไปที่ `F:/...` บนเครื่องเพื่อน คนอื่นเปิดโปรเจคต์ไม่ได้ แก้เป็น git URL ได้บรรทัดเดียว แต่เป็นไฟล์ที่ทั้งทีมใช้ร่วม ต้องคุยกับทีมก่อน
- Build `.apk` จริงต้องติดตั้ง Android Build Support ก่อน
