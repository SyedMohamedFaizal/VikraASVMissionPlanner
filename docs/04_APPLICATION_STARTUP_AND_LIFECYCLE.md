# 04 — Application Startup & Lifecycle

This document traces the complete execution lifecycle of Vikra ASV Mission Planner from process launch to clean shutdown, detailing every step in the initialization sequence, thread boundaries, and resource cleanup.

---

## 1. Complete Startup Sequence

```
[Operating System: Windows]
        │
        ▼ (Launch executable: VikraASVMissionPlanner.exe)
  ┌────────────────────────────────────────────────────────┐
  │ Program.Main()                                         │
  │ - Application.EnableVisualStyles()                     │
  │ - Application.SetCompatibleTextRenderingDefault(false) │
  │ - Application.Run(new SplashScreen())                  │
  └──────────────────────────┬─────────────────────────────┘
                             │
                             ▼
  ┌────────────────────────────────────────────────────────┐
  │ SplashScreen Constructor & Shown Event                 │
  │ - Loads mpdesktop.ico & splashdark.jpg                 │
  │ - Starts 1800ms Splash Timer                           │
  └──────────────────────────┬─────────────────────────────┘
                             │ (Timer Ticks after 1.8 seconds)
                             ▼
  ┌────────────────────────────────────────────────────────┐
  │ SplashScreen.Timer_Tick()                              │
  │ - timer.Stop()                                         │
  │ - SplashScreen.Hide()                                  │
  │ - using (Form1 mainForm = new Form1())                 │
  └──────────────────────────┬─────────────────────────────┘
                             │
                             ▼
  ┌────────────────────────────────────────────────────────┐
  │ Form1 Constructor Execution                            │
  │ 1. InitializeComponent()                               │
  │ 2. missionManager.MissionChanged += Handler            │
  │ 3. BuildUi() (Constructs Mission, Data, Simulation,   │
  │               Target Mode, and Help Pages)             │
  │ 4. InitializeMap() (Configures GMap.NET provider)      │
  │ 5. BuildWaypointActionMenu(), RefreshGrid(),           │
  │    RefreshMapFromMission()                             │
  │ 6. LoadSettings() (Reads AppSettings from disk)        │
  │ 7. ApplyTheme() and wire Form Shown startup handler    │
  └──────────────────────────┬─────────────────────────────┘
                             │
                             ▼
  ┌────────────────────────────────────────────────────────┐
  │ Form1 Display & Run                                    │
  │ - mainForm.ShowDialog(this)                            │
  │ - Top-level window shown to user; normal operation     │
  └──────────────────────────┬─────────────────────────────┘
                             │
                             ▼ (User closes window / Alt+F4)
  ┌────────────────────────────────────────────────────────┐
  │ Form1 Shutdown & Cleanup                               │
  │ - Form1.OnFormClosing() fires                          │
  │ - targetUdpReceiver.Stop() & Dispose() (releases 10050)│
  │ - cameraManager.Stop() & Dispose() (releases webcam)   │
  │ - mainForm disposes                                    │
  │ - SplashScreen.Close() fires                           │
  │ - Process terminates cleanly                           │
  └────────────────────────────────────────────────────────┘
```

---

## 2. Step-by-Step Execution Analysis

### Phase 1: Entry Point (`Program.cs`)
```csharp
[STAThread]
private static void Main()
{
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    Application.Run(new SplashScreen());
}
```
The thread is designated `[STAThread]` as required for Windows Forms COM interoperability (critical for clipboard, file dialogs, and native control wrappers). `Application.Run(new SplashScreen())` creates the application message pump with `SplashScreen` as the root form.

### Phase 2: Splash Screen Display (`Forms/SplashScreen.cs`)
The splash window is borderless (`FormBorderStyle = FormBorderStyle.None`), centered on the primary monitor (`StartPosition = FormStartPosition.CenterScreen`), with dimensions $960 \times 540$.
- Assets `mpdesktop.ico` and `splashdark.jpg` are loaded safely from the application startup path.
- In `SplashScreen_Shown`, an internal `System.Windows.Forms.Timer` is started with an interval of `1800` ms (1.8s).
- When the timer ticks, it stops the timer, hides the splash window, and constructs `Form1`.

### Phase 3: Main Window Construction (`Form1.cs`)
Inside `Form1()`:
1. **Collections & State**: Initializes dictionaries for tabs, stages, and theme-aware controls.
2. **`BuildUi()`**: Builds the persistent shell:
   - Header panel with brand logo, UTC clock, Pixhawk connect button, and stage status chips.
   - Left navigation rail with buttons for **Mission**, **Data**, **Simulation**, **Target Mode**, and **Help**.
   - Content host containing the modular page panels.
3. **`InitializeMap()`**: Configures GMap.NET:
   - Sets map provider (BingSatelliteMap or OpenStreetMap).
   - Sets drag button to `MouseButtons.Left`.
   - Centers map on default coordinate $(13.0827, 80.2707)$ (Chennai coast default).
   - Configures marker overlays and polygon route overlays.
4. **`LoadSettings()`**: Reads `settings.json` or loads default settings (`AppSettings`).
5. **Theme setup and `Shown` handler registration**: The form applies the active theme and registers one `Shown` handler.
6. **Form `Shown` event and `StartTargetReceiver()`**:
   - **Critical Design-Time Check**: Evaluates `LicenseManager.UsageMode == LicenseUsageMode.Designtime || DesignMode`. In Visual Studio Designer, it exits immediately, preventing port binding in `devenv.exe`.
   - Receiver startup occurs after the form is shown, not during `Form1` construction.
   - Disposes any pre-existing receiver.
   - Checks that `192.168.56.2` is assigned locally, then instantiates `TargetUdpReceiver` for `192.168.56.2:10050` and validates sender `192.168.56.1:10050`.
   - Hooks `TargetDataReceived` to update `TargetTracker`.
   - Hooks `ErrorOccurred` to capture socket exceptions non-blockingly.
   - Calls `targetUdpReceiver.Start()`, launching asynchronous reception. If the address is absent or bind fails because it is not yet available, a timer retries startup.
   - The handler starts the receiver and target stale timer, then optionally connects Pixhawk when `AutoConnectPixhawk` is enabled.

---

## 3. Shutdown & Resource Cleanup Sequence

Clean resource disposal is vital in an application utilizing native OpenCV handles, background MAVLink serial streaming, and UDP sockets.

When the user closes `Form1`:
```csharp
protected override void OnFormClosing(FormClosingEventArgs e)
{
    try
    {
        targetUdpReceiver?.Stop();
        targetUdpReceiver?.Dispose();
        targetUdpReceiver = null;
    }
    catch { }

    try
    {
        StopCamera();
        cameraManager?.Dispose();
    }
    catch { }

    base.OnFormClosing(e);
}
```

### What Happens During Disposal:
1. **Target UDP Receiver**:
   - `cts.Cancel()` signals the asynchronous receive loop.
   - `udpClient.Close()` forcibly unblocks any pending `ReceiveAsync()` call.
   - Socket handle for UDP/10050 is released to the Windows operating system.
2. **Camera Manager**:
   - Frame timer is stopped and disposed.
   - OpenCV `VideoCapture.Release()` and `Dispose()` release native webcam DirectShow filters / FFMPEG pipelines.
   - Native `Mat` memory buffers are released.
   - PictureBox GDI+ images are disposed.
3. **Splash Screen Termination**:
   - `mainForm.ShowDialog(this)` returns.
   - `SplashScreen.Close()` is called.
   - With no lingering non-background threads or unmanaged handles, the process exits with exit code `0`.
