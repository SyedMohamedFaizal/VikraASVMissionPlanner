# 07 — UDP Diagnostics & Socket Conflict Post-Mortem

## 1. Problem Statement

During application launch from Visual Studio or after rapid application restarts, a modal Windows Forms popup appeared before the main application window opened:

> **Popup Title**: `UDP Error`
> **Message**: `Only one usage of each socket address (protocol/network address/port) is normally permitted.`

This error is the standard Windows Sockets error text for WinSock error code `10048` (`WSAEADDRINUSE`).

---

## 2. Technical Investigation & Demonstrated Root Causes

A systematic trace from `Program.cs` through `SplashScreen.cs` and `Form1.cs` confirmed the exact execution chain:

### Root Cause 1: Parameterless Constructor Execution in Visual Studio WinForms Designer
In Windows Forms, whenever a form (`Form1.cs`) is opened in the Visual Studio Designer, the Visual Studio design-time host process (`devenv.exe`) executes the parameterless `Form1()` constructor to render the design surface.
- `Form1()` constructor contained an unconditional call to `StartTargetReceiver()`.
- `StartTargetReceiver()` immediately executed `targetUdp = new UdpClient(5005);`.
- Consequently, `devenv.exe` acquired an exclusive socket bind on UDP port `5005` inside Visual Studio.
- When the developer clicked **Start** (F5), `VikraASVMissionPlanner.exe` was launched. When its `Form1()` constructor ran, calling `new UdpClient(5005)` failed immediately with `WSAEADDRINUSE` because Visual Studio was already holding the port!

### Root Cause 2: Missing Shutdown Lifecycle & Lingering Process Sockets
In the pre-existing code, `Form1` did not implement any `FormClosing`, `FormClosed`, or `Dispose` cleanup for the UDP receiver:
- `targetUdp` was never closed or disposed.
- The asynchronous receive loop (`await targetUdp.ReceiveAsync()`) had no cancellation mechanism and remained blocked on the socket.
- If the application was closed and quickly restarted, or if background threads kept the previous process alive as a zombie process, port 5005 remained bound.

### Root Cause 3: Timing and Display of the Error Popup
In `SplashScreen.cs`, when the 1.8-second splash timer completed:
```csharp
private void Timer_Tick(object sender, EventArgs e)
{
    timer.Stop();
    Hide(); // <-- Splash screen hidden here
    using (Form1 mainForm = new Form1()) // <-- Form1 constructor runs here
    {
        mainForm.ShowDialog(this);
    }
    Close();
}
```
Because `SplashScreen.Hide()` was called before `new Form1()`, when `new UdpClient(5005)` threw in `Form1()` constructor, the catch block:
```csharp
catch (Exception ex)
{
    MessageBox.Show(ex.Message, "UDP Error");
}
```
displayed a blocking modal dialog on the screen before `mainForm.ShowDialog(this)` could even be called. To the user, the splash screen vanished and an error dialog appeared in an empty window.

---

## 3. Implemented Solution & Architectural Fix

The UDP reception subsystem was refactored with the following architectural safeguards:

### 1. Dedicated Service (`Services/TargetUdpReceiver.cs`)
All UDP socket handling was extracted out of `Form1.cs` into `TargetUdpReceiver`:
- **Port**: `5005` (UDP)
- **Local Address**: `0.0.0.0:5005` (`IPAddress.Any`)
- **Single-Listener Guard**: Thread-safe lock (`syncRoot`) ensures calling `Start()` when already running is an immediate no-op.
- **Cancellation**: Integrated with `CancellationTokenSource`. Token cancellation unblocks `ReceiveAsync()` cleanly.

### 2. Design-Time Execution Guard (`Form1.cs`)
```csharp
private void StartTargetReceiver()
{
    if (LicenseManager.UsageMode == LicenseUsageMode.Designtime || DesignMode)
        return;
    ...
}
```
Visual Studio's `devenv.exe` will never bind port 5005 when opening `Form1.cs` in the designer.

### 3. Graceful, Non-Blocking Socket Conflict Handling
Instead of throwing a blocking modal `MessageBox.Show` before the main form is displayed:
```csharp
catch (SocketException ex)
{
    IsRunning = false;
    udpClient?.Close();
    udpClient = null;

    string errorDetail = ex.SocketErrorCode == SocketError.AddressAlreadyInUse
        ? $"Port {Port} is already in use by another process or application instance. Target detection reception is paused."
        : $"Socket error on port {Port}: {ex.Message}";

    LogDiagnostic($"[UDP_ERROR] {errorDetail} (ErrorCode: {ex.ErrorCode})");
    ErrorOccurred?.Invoke(this, ex);
}
```
When port 5005 is occupied by an external process:
- The error is logged to debug output.
- The UI status label updates gracefully: `"TARGET DATA RECEIVER ERROR: Port 5005 is already in use by another application..."`.
- **The application continues to launch normally without crashing or displaying modal popups.**

### 4. Deterministic Shutdown in `OnFormClosing`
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
    ...
    base.OnFormClosing(e);
}
```
Closing the window immediately closes the socket and unbinds port 5005.

---

## 4. Verification Evidence

### Test 1: Normal Launch
- Launch `VikraASVMissionPlanner.exe` with port 5005 available.
- Outcome: Starts cleanly, splash screen displays, Form1 opens with PID active, 0 errors.

### Test 2: Port Conflict Simulation
- In PowerShell, an independent process bound UDP port 5005:
  ```powershell
  $testUdp = New-Object System.Net.Sockets.UdpClient(5005)
  ```
- `VikraASVMissionPlanner.exe` was launched while port 5005 was held.
- **Result**: The application launched smoothly, no popup appeared, splash screen transitioned to Form1, and the target panel reported the status gracefully.
