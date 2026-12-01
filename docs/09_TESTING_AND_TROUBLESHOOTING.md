# 09 — Testing & Troubleshooting Guide

This document outlines practical testing strategies for Vikra ASV Mission Planner, categorizing test procedures based on required hardware and providing automated verification scripts.

---

## 1. Test Verification Matrix

Every feature in the application is tracked by its verification level:

| Feature / Component | Verification Level | Verification Evidence |
| :--- | :--- | :--- |
| **Debug\|x64 Build** | Build Verified | MSBuild completed with 0 errors. Output binary produced. |
| **Splash Screen Transition** | Simulated / Manual Test | Verified process start, 1.8s timer completion, and main window display. |
| **UDP Socket Conflict Guard** | Automated Test | Simulated port 5005 occupancy with PowerShell UdpClient. Form1 launched cleanly with 0 popups. |
| **UDP Packet Parsing** | Automated Test | Reflection unit test verified valid CSV parsing and rejection of malformed tokens. |
| **Target IoU & State Tracking** | Automated Test | Reflection unit test verified IoU track updates vs. new track additions. |
| **Stale Target Pruning** | Automated Test | Reflection unit test verified 50ms simulated timeout pruned unobserved targets. |
| **Synthetic Target UI Mode** | Simulated / Manual Test | Verified `BtnTestTarget_Click` generates visible bounding boxes on target canvas. |
| **Target Overlay Math** | Automated Test | Letterbox aspect-ratio scaling verified across different client rectangle ratios. |
| **Kinematic Simulation Mode** | Simulated / Manual Test | Verified 10Hz physics loop moves boat marker along waypoints. |
| **Circular Survey Interruption**| Static / Code Inspection | Verified dynamic exit calculation and burst line insertion on target lock. |
| **OpenCV Camera Pipeline** | Not Tested (Hardware) | Physical webcam / RTSP stream unavailable in headless test environment. Code path verified. |
| **Pixhawk MAVLink Telemetry** | Not Tested (Hardware) | Physical Pixhawk serial tether unavailable in headless test environment. Code path verified. |
| **MOOS Integration** | Not Tested | MOOSDB server unavailable; stub class intact. |

---

## 2. Software-Only Automated Test Suite

A lightweight PowerShell test harness can be executed directly against the compiled executable to verify core algorithms without running the GUI.

```powershell
# ==========================================================
# Automated Unit Test Harness for Vikra ASV Mission Planner
# ==========================================================

$binPath = "D:\Projects\VikraASVMissionPlanner\VikraASVMissionPlanner\bin\x64\Debug\VikraASVMissionPlanner.exe"
$bytes = [System.IO.File]::ReadAllBytes($binPath)
$asm = [System.Reflection.Assembly]::Load($bytes)

# Test 1: UDP CSV Parser
$receiverType = $asm.GetType("VikraASVMissionPlanner.Services.TargetUdpReceiver")
$parseMethod = $receiverType.GetMethod("ParseTargetMessage", [System.Reflection.BindingFlags]"Public,Static")

$tValid = $parseMethod.Invoke($null, @("100, 200, 15, 25, 60, 80"))
if ($tValid.PixelX -eq 100 -and $tValid.Width -eq 60) {
    Write-Host "[PASS] Test 1: Valid CSV packet parsed correctly." -ForegroundColor Green
} else {
    Write-Host "[FAIL] Test 1: Valid CSV packet parsing failed." -ForegroundColor Red
}

$tInvalid = $parseMethod.Invoke($null, @("invalid,data,test"))
if ($tInvalid -eq $null) {
    Write-Host "[PASS] Test 2: Malformed packet rejected safely." -ForegroundColor Green
} else {
    Write-Host "[FAIL] Test 2: Malformed packet was not rejected." -ForegroundColor Red
}

# Test 2: TargetTracker IoU & Tracking
$trackerType = $asm.GetType("VikraASVMissionPlanner.Managers.TargetTracker")
$tracker = [System.Activator]::CreateInstance($trackerType)
$processMethod = $trackerType.GetMethod("ProcessIncomingTarget")
$ep = [System.Net.IPEndPoint]::new([System.Net.IPAddress]::Loopback, 5005)

$res1 = $processMethod.Invoke($tracker, [object[]]@($tValid, $ep.PSObject.BaseObject))
$tJitter = $parseMethod.Invoke($null, @("102, 201, 15, 25, 60, 80"))
$res2 = $processMethod.Invoke($tracker, [object[]]@($tJitter, $ep.PSObject.BaseObject))

if ($tracker.Targets.Count -eq 1 -and $res2.PixelX -eq 102) {
    Write-Host "[PASS] Test 3: IoU tracker matched and updated existing target." -ForegroundColor Green
} else {
    Write-Host "[FAIL] Test 3: IoU tracker failed to match target." -ForegroundColor Red
}

# Test 3: Target Pruning on Stale Timeout
$tracker.StaleTimeout = [System.TimeSpan]::FromMilliseconds(50)
Start-Sleep -Milliseconds 70
$trackerType.GetMethod("PruneStaleTargets").Invoke($tracker, $null)

if ($tracker.Targets.Count -eq 0) {
    Write-Host "[PASS] Test 4: Stale targets pruned correctly after timeout." -ForegroundColor Green
} else {
    Write-Host "[FAIL] Test 4: Stale targets were not pruned." -ForegroundColor Red
}
```

---

## 3. Hardware Test Procedures (When Hardware is Available)

### 3.1 Testing with Physical USB Webcam
1. Plug in USB camera to PC.
2. In Vikra ASV Mission Planner, navigate to **Data** page.
3. Click **Webcam** button.
4. Verify:
   - Status changes to `Connected`.
   - Live video displays in the camera viewport.
   - Output log displays: `[CAMERA_DIAGNOSTIC] Resolution: <width>x<height>`.
5. Click **Webcam** again to disconnect; verify camera unbinds cleanly.

### 3.2 Testing with Pixhawk Autopilot
1. Connect Pixhawk via USB or Telemetry Radio (SiK / RFD900).
2. Note the virtual COM port assigned in Windows Device Manager (e.g. `COM4`).
3. In Vikra ASV Mission Planner, click **CONNECT** in the top header.
4. Verify:
   - System auto-detects COM port and connects at 115200 baud.
   - Header status chips show `READY` and battery voltage.
   - Moving the physical Pixhawk updates artificial horizon HUD attitude (`Roll`, `Pitch`, `Yaw`).
5. Create a 3-point mission and click **UPLOAD MISSION**.
6. Verify Pixhawk buzzer beeps or Mission Planner logs confirmation ACK.

### 3.3 Testing with Real UDP Target Detector (e.g. YOLO Python script)
Run a synthetic Python emitter:
```python
import socket, time
sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
while True:
    payload = "320, 240, 15, 25, 120, 90"
    sock.sendto(payload.encode('utf-8'), ("127.0.0.1", 5005))
    time.sleep(0.1)
```
1. In Vikra ASV Mission Planner, navigate to **Target Mode**.
2. Verify:
   - Red target rectangle appears on camera display around $(320, 240)$.
   - `RECEIVED TARGET DATA` label populates with sender IP and coordinates.
   - Double-clicking the box turns it Lime Green (`SELECTED`).
   - Clicking **LOCK TARGET** displays confirmation and sends lock datagram.
