# 06 — Data Flows & Communication

This document details the external and internal communication protocols, message formats, threading models, and cross-thread synchronization mechanisms implemented in Vikra ASV Mission Planner.

---

## 1. UDP Target Detection Pipeline

The target tracking pipeline receives object detection data over UDP from an onboard edge companion computer (e.g., Jetson running YOLO) and transmits operator lock commands back to the edge system.

```
 [Edge Companion Computer / YOLO]
                │
                │ UDP Port 5005 (CSV: "px,py,xc,yc,w,h")
                ▼
  ┌────────────────────────────────────────────────────────┐
  │ TargetUdpReceiver (Background Task)                    │
  │ - udpClient.ReceiveAsync()                             │
  │ - ParseTargetMessage() -> Validates 6 integer tokens   │
  │ - Fires TargetDataReceived event                       │
  └──────────────────────────┬─────────────────────────────┘
                             │
                             ▼ (BeginInvoke to UI Thread)
  ┌────────────────────────────────────────────────────────┐
  │ TargetTracker (Managers/TargetTracker.cs)              │
  │ - IoU overlap calculation                              │
  │ - Normalized distance tiebreak (normDistSq <= 0.36)    │
  │ - Updates existing TargetData or appends new track     │
  │ - Prunes tracks unobserved for >3 seconds              │
  └──────────────────────────┬─────────────────────────────┘
                             │
                             ▼
  ┌────────────────────────────────────────────────────────┐
  │ Form1 UI Update                                        │
  │ - Updates lblTargetData text label                     │
  │ - targetCameraPictureBox.Invalidate()                  │
  │ - TargetOverlayRenderer.RenderTargets() paints boxes   │
  └──────────────────────────┬─────────────────────────────┘
                             │
                             ▼ (Operator clicks "LOCK TARGET")
  ┌────────────────────────────────────────────────────────┐
  │ TargetTracker.SendLockCommandAsync()                   │
  │ - Formats: "LOCK,px,py,xc,yc,w,h"                      │
  │ - Transmits UDP datagram to Sender:Port (5006)         │
  │ - Sets runtimeTargetLocked = true                      │
  │ - Breaks off circular survey towards target coordinate │
  └────────────────────────────────────────────────────────┘
```

### Packet Specifications

#### Inbound Detection Datagram (Port 5005)
- **Transport**: UDP
- **Encoding**: UTF-8 String
- **Format**: `px, py, xc, yc, w, h`
  - `px`: Bounding box top-left X coordinate in camera sensor pixels.
  - `py`: Bounding box top-left Y coordinate in camera sensor pixels.
  - `xc`: Target center X coordinate.
  - `yc`: Target center Y coordinate.
  - `w`: Bounding box width in pixels.
  - `h`: Bounding box height in pixels.
- **Validation**:
  - Minimum 6 comma-separated tokens.
  - All tokens must parse successfully into 32-bit signed integers.
  - Malformed or partial datagrams are discarded without halting the receiver.

#### Outbound Lock Command (Port 5006)
- **Format**: `LOCK,px,py,xc,yc,w,h`
- **Trigger**: Operator clicking `btnLockTarget` on a selected target.

#### Outbound Unlock Command (Port 5006)
- **Format**: `UNLOCK`
- **Trigger**: Operator clicking `btnUnlockTarget`.

---

## 2. OpenCV Camera Video Pipeline

The video acquisition pipeline captures frames from a local USB webcam or RTSP network stream and renders them across multiple UI viewports.

```
 [Camera Device / RTSP Network Stream]
                │
                ▼
  ┌────────────────────────────────────────────────────────┐
  │ CameraManager (Services/CameraManager.cs)              │
  │ - VideoCapture (DirectShow index or FFMPEG RTSP)       │
  │ - frameTimer (Interval = 33ms, ~30 FPS)                │
  │ - capture.Read(currentMat)                             │
  │ - BitmapConverter.ToBitmap(currentMat)                 │
  │ - Fires FrameAcquired event with GDI+ Bitmap           │
  └──────────────────────────┬─────────────────────────────┘
                             │
                             ▼ (BeginInvoke to UI Thread)
  ┌────────────────────────────────────────────────────────┐
  │ Form1.CameraManager_FrameAcquired()                    │
  │ 1. cameraPictureBox.Image?.Dispose()                   │
  │ 2. cameraPictureBox.Image = (Bitmap)frame.Clone()      │
  │ 3. targetCameraPictureBox.Image?.Dispose()             │
  │ 4. targetCameraPictureBox.Image = (Bitmap)frame.Clone()│
  └────────────────────────────────────────────────────────┘
```

### Aspect Ratio & Letterbox Scaling (`TargetOverlayRenderer`)
When target bounding boxes $(px, py, w, h)$ are drawn over the `targetCameraPictureBox`, the camera frame may not match the aspect ratio of the PictureBox control.

`TargetOverlayRenderer.GetTargetDisplayRectangle` performs exact letterbox coordinate transformation:
$$\text{scale} = \min\left(\frac{W_{\text{box}}}{W_{\text{img}}}, \frac{H_{\text{box}}}{H_{\text{img}}}\right)$$
$$\text{offset}_X = \frac{W_{\text{box}} - (W_{\text{img}} \times \text{scale})}{2}$$
$$\text{offset}_Y = \frac{H_{\text{box}} - (H_{\text{img}} \times \text{scale})}{2}$$
$$\text{draw}_X = \text{offset}_X + (px \times \text{scale})$$
$$\text{draw}_Y = \text{offset}_Y + (py \times \text{scale})$$
$$\text{draw}_W = w \times \text{scale}$$
$$\text{draw}_H = h \times \text{scale}$$

---

## 3. MAVLink Telemetry & Mission Upload Pipeline

The autopilot communication pipeline interfaces with the Pixhawk flight controller via serial COM port.

```
 [Pixhawk Autopilot (ArduPilot / ArduBoat)]
                │
                │ Serial COM Port (115200 Baud)
                ▼
  ┌────────────────────────────────────────────────────────┐
  │ MissionPlanner.Comms.SerialPort                        │
  │ - MainV2.comPort.Open(false, true, false)              │
  └──────────────────────────┬─────────────────────────────┘
                             │
                             ▼ (Background Telemetry Loop)
  ┌────────────────────────────────────────────────────────┐
  │ MissionPlannerAdapter.StartTelemetryLoop()             │
  │ - Task.Run(async () => { ... readPacketAsync() ... })  │
  │ - Pushes raw packets into MainV2.comPort.MAV.cs        │
  └──────────────────────────┬─────────────────────────────┘
                             │
                             ▼ (10 Hz HUD Timer in Form1)
  ┌────────────────────────────────────────────────────────┐
  │ Form1.HudTimer_Tick()                                  │
  │ - Reads roll, pitch, yaw from MainV2.comPort.MAV.cs    │
  │ - Reads GPS fix status, satellites, battery voltage     │
  │ - Updates telemetry labels and artificial horizon HUD  │
  └────────────────────────────────────────────────────────┘
```

### Waypoint Synchronization Sequence:
1. Operator creates/optimizes mission in `MissionManager`.
2. Operator clicks **Upload Mission**.
3. `MissionPlannerAdapter.UploadMissionAsync(missionPlan)`:
   - Sets `missionTransferInProgress = true` to pause background packet polling.
   - Calls `MainV2.comPort.setWPTotal(count)`.
   - Iterates through all stages in `missionPlan.Stages`.
   - Sends each waypoint via `MainV2.comPort.setWP(loc, index, ...)`.
   - Awaits ACK via `MainV2.comPort.setWPACK()`.
   - Sets `missionTransferInProgress = false`.
