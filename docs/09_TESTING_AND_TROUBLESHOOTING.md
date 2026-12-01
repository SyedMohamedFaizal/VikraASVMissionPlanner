# 09 — Testing & Troubleshooting

This guide records the current verification scope. A successful build or synthetic test does not establish live Kamikaze or vehicle integration.

## Automated verification

Build and execute the existing Windows test project from the repository root:

```powershell
MSBuild .\VikraASVMissionPlanner.Tests\VikraASVMissionPlanner.Tests.csproj /t:Build /p:Configuration=Debug /p:Platform=AnyCPU
.\VikraASVMissionPlanner.Tests\bin\Debug\VikraASVMissionPlanner.Tests.exe
```

The suite covers receiver startup failure/retry, Kamikaze framed-payload parsing and rejection cases, synthetic loopback UDP reception, target tracking, Zoom/letterbox overlay mapping and hit-testing, outgoing coordinate serialization, and sending to a mock UDP endpoint. The latest recorded run passed **7/7 test groups and 69/69 assertions**. This is automated/synthetic evidence; it does not inspect the live WinForms UI or run Kamikaze.

## Verified scope and limitations

| Component | Evidence | Not established |
| --- | --- | --- |
| Vikra build | Debug AnyCPU MSBuild succeeded | Hardware or peer compatibility at runtime |
| UDP parser/receiver | Automated parser and loopback UDP tests | Live two-laptop delivery |
| Target tracker | Automated matching and stale-pruning tests | Stable cross-application identity; the wire format has no target ID |
| Overlay geometry | Automated Zoom/letterbox transform and hit-testing tests | Runtime visual inspection of every display size |
| Coordinate command | Serialization and mock-endpoint UDP tests | Kamikaze acceptance or target-lock application |
| Kamikaze protocol | Read-only source inspection | Kamikaze build, execution, or live exchange |
| Camera/MAVLink/MOOS | Not part of this synthetic suite | Physical camera, Pixhawk, or MOOS operation |

Kamikaze’s current detection datagram is `#,frameWidth,frameHeight,x,y,width,height,/n`; `/n` is literal framing. The source emits individual detection datagrams. `Hello` is a separate startup message. Both `Hello` and detection sends currently target `.2:10050`; the `.3` `receiverAddress` member in `Communication.h` is unused by the hardcoded `sendDatagram()` implementation. Vikra binds `192.168.56.2:10050` and validates sender `192.168.56.1:10050`. See [06 — Data Flows and Kamikaze UDP Protocol](06_DATA_FLOWS_AND_COMMUNICATION.md) for details.

## Safe synthetic UDP check

Use only a mock sender in an isolated simulation environment. Do not connect this test to vehicle actuators. The mock must be able to bind `192.168.56.1:10050`; Vikra must be listening at `192.168.56.2:10050`. It sends one documented synthetic rectangle:

```python
import socket

sender = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
sender.bind(("192.168.56.1", 10050))
sender.sendto(b"#,640,480,320,240,100,80,/n", ("192.168.56.2", 10050))
sender.close()
```

Confirm reception from Vikra diagnostics and the rectangle in Target Mode. Click the rendered rectangle once to check selection highlighting and the selected-target information. These runtime UI observations must be performed and reported separately; they are not implied by the automated tests. A target command is `x,y` (selected rectangle center) sent to `192.168.56.1:10050`. A successful local send is only **SENT**; Kamikaze defines no ACK/rejection response and its parsed lock signal is not connected to the video stream lock operation. Do not report target lock confirmation.

This same-subnet/synthetic test does not prove two-laptop operation. Verify the assigned `.1` and `.2` addresses, exact socket endpoints, diagnostics, and mock-peer receipt in a separate controlled test. The integration handoff lists the peer-side work required before testing commands against Kamikaze.

## Existing hardware checks

Camera, Pixhawk/MAVLink, and MOOS checks require their respective systems and are outside the automated synthetic suite. Execute them only in the appropriate controlled environment, following their normal operating procedures. No physical hardware result is claimed by this guide.
