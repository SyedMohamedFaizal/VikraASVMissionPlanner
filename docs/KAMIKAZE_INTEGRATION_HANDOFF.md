# Kamikaze Integration Handoff

This handoff is based on read-only inspection of the current Kamikaze source. No Kamikaze files were changed, built, or executed for this audit.

## Current wire contract

### Detection: Kamikaze → Vikra

`Communication::Communication` binds a `QUdpSocket` to `192.168.56.1:10050`. `Process::get_coord` formats detections and `Communication::sendDatagram` currently hardcodes destination `192.168.56.2:10050`. The constructor sends a separate hardcoded `Hello` probe to the same `.2:10050` endpoint. `Communication.h` has an unused `receiverAddress = 192.168.56.3` member; `sendDatagram()` does not reference it.

```text
#,frameWidth,frameHeight,x,y,width,height,/n
#,640,480,320,240,100,80,/n
```

Encoding is ASCII text (valid UTF-8). `x,y` are integer source-frame pixels for the rectangle top-left; width and height are pixels. The trailer is literal `/n`. The source frame currently passed is 640×480. Datagrams have no target ID, confidence, timestamp, GPS data, or ACK. Each rectangle emission is a separate UDP datagram. The constructor separately sends `Hello` to `.2:10050`; that probe is not a detection.

**Effective endpoint match:** Vikra binds `192.168.56.2:10050`; Kamikaze’s current `sendDatagram()` also targets `.2:10050`. Vikra’s receiver matches the framed payload and rejects `Hello` safely if received. It validates the sender as `192.168.56.1:10050`, payload size, field count, trailer, integers, dimensions, and bounds. The unused `.3` `receiverAddress` member in `Communication.h` is stale and should be aligned with the hardcoded destination or used consistently by the Kamikaze developer.

### Target coordinate command: Vikra → Kamikaze

Vikra sends `x,y`, where the coordinates are the selected detection box center in the same source-frame pixel space. The UTF-8 datagram contains only two decimal integers and a comma (no command header or trailing newline). Destination is `192.168.56.1:10050`.

Kamikaze’s `Communication::processResponse` reads a pending UDP datagram and emits its bytes to `Process::send_data_to_process`. That function splits on commas and reads entries 0 and 1 with `toInt()`; fewer than two fields can index out of range, and nonnumeric text converts to zero because the conversion-success result is not checked. No sender-address/port or command-semantic validation is performed.

The parser emits `Process::lock(int,int)`, but current `main.cpp` does not connect that signal to `VideoStreamer::set_lock(int,int)`. `set_lock` assigns `lockedPoint`; it does not itself acknowledge a command. No ACK, rejection, or safe unlock protocol is present in the inspected source. `VideoStreamer::set_coord` is connected for outbound detections; no corresponding lock connection is visible.

## Compatibility matrix

| Item | Kamikaze source | Vikra source | Compatibility |
|---|---|---|---|
| Detection destination/bind | Bind `.1:10050`; detections and startup `Hello` go to `.2:10050` | Bind `.2:10050` | Effective endpoints match; unused `.3` member is stale |
| Detection encoding/framing | ASCII bytes (valid UTF-8), `#,fw,fh,x,y,w,h,/n` | Parses exact 8-field framed form | Match |
| Coordinates | 640×480 source-frame box origin and size | Pixel `TargetData`, frame-bound validation | Match |
| Shared target ID | Not transmitted | Not available | No shared identity |
| Detection acknowledgement | None | None expected | No ACK |
| Reverse command | UDP receiver accepts first two comma-separated integers | Sends box-center `x,y` to `.1:10050` | Parser format matches |
| Reverse command effect | Emits `Process::lock`; signal is not connected to `VideoStreamer::set_lock` | Shows SENT after local UDP send | Effect not wired/verified |
| Rejection/ACK/UNLOCK | No defined response or safe unlock | No ACK protocol assumed | Unsupported |

## Minimum Kamikaze developer changes

1. Align/remove the unused `.3` `receiverAddress` member or make `sendDatagram()` use a single consistent configured destination. Preserve `.2:10050` for this deployment. Drain all pending datagrams in the ready-read handler and validate sender endpoint against the configured Vikra peer where deployment policy requires it.
2. Parse a command only after checking exact field count (two), strict integer conversion, and coordinate bounds for the active source frame. Reject malformed input without indexing absent fields.
3. Connect the validated lock-coordinate signal to `VideoStreamer::set_lock` (or the intended target-control operation) and confirm that the applied point is in the same pixel coordinate system and origin convention.
4. Define explicit lock and unlock commands and their safe operational semantics. Unlock must be deliberate and idempotent, must not be inferred from malformed/empty input or timeout, and must produce a response that distinguishes receipt from confirmed application. Vikra must not send an unlock command until this contract exists.
5. If Vikra must display ACKNOWLEDGED/REJECTED/TIMEOUT, define a versioned response containing at minimum a command correlation ID, result, and target/coordinate context. Define timeout/retry behavior without treating silence as success. Vikra must not display those states before the peer implements and emits the response.
6. Decide whether the protocol needs a stable target identifier. Current detection datagrams do not carry one; Vikra associates detections locally by geometry and cannot guarantee identity across crossings or multiple similar boxes.
7. Report bind/write errors, peer configuration, and command application outcome in Kamikaze diagnostics.

These are peer requirements only; Kamikaze remains read-only in this workspace.

## Safe simulation plan

1. Run Vikra’s automated suite and its loopback UDP sender/receiver tests.
2. For integration simulation, use a mock UDP peer bound to `192.168.56.1:10050`; send only the documented synthetic detection to Vikra at `.2:10050`.
3. Select the displayed box and capture the outgoing `x,y` at the mock peer. Do not launch Kamikaze or connect vehicle actuators for this simulation.
4. Test ACK state only after a documented Kamikaze response format exists. Until then, SENT is the terminal state Vikra can establish.
5. Test two-laptop networking separately with the assigned secondary addresses; a local mock test is not evidence of two-laptop or hardware operation.
