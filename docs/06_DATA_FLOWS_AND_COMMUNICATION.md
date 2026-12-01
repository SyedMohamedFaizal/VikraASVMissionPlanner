# 06 — Data Flows and Kamikaze UDP Protocol

This document records the protocol visible in the current Vikra and Kamikaze source. It is not evidence of a live two-computer test.

## Network endpoints

| Flow | Source endpoint | Destination / receiving endpoint | Purpose |
|---|---|---|---|
| Kamikaze startup probe | `192.168.56.1:10050` | `192.168.56.2:10050` (hardcoded `Hello`) | Startup datagram, not a detection |
| Kamikaze detection (current source) | `192.168.56.1:10050` | `192.168.56.2:10050` (hardcoded in `sendDatagram`) | ASCII bytes, valid UTF-8 |
| Vikra detection receiver | `192.168.56.2:10050` | Accepts expected sender `192.168.56.1:10050` | Receives only when datagram is routed to `.2` |
| Vikra target command | OS-selected local UDP source port | Kamikaze `192.168.56.1:10050` | Two decimal integers, `x,y` |

Kamikaze’s `Communication` socket binds `192.168.56.1:10050`. Its constructor sends a separate `Hello` probe to `.2:10050`; normal `sendDatagram()` also currently hardcodes `.2:10050`, so the effective detection destination matches Vikra’s bind. `Communication.h` contains an unused `receiverAddress = .3` member; `Communication.cc::sendDatagram()` does not use it. That stale field should be aligned or removed by the Kamikaze developer to avoid future configuration confusion.

## Detection protocol confirmed in Kamikaze source

`Process::get_coord` builds and sends this ASCII datagram (also valid UTF-8) through `Communication::sendDatagram`:

```text
#,frameWidth,frameHeight,x,y,width,height,/n
#,640,480,320,240,100,80,/n
```

The frame is declared as 640×480. Kamikaze passes rectangle `x`, `y`, `width`, and `height` from `QRectF` through an integer-valued Qt signal, so these values are integer pixel geometry. In the current rectangle path, `x,y` are the rectangle origin (top-left), not GPS coordinates. The trailer is the literal two-character sequence `/n`; it is not a newline. Source emits one `sendDatagram` per rectangle update; no multi-record framing within one datagram is defined.

The datagram has no target identifier, confidence, timestamp, geographic position, or acknowledgement. The separate Kamikaze vision tracker has local track IDs, but those IDs are not included in this UDP message.

## Vikra receive path

`TargetUdpReceiver` binds `192.168.56.2:10050`, validates the expected sender endpoint `192.168.56.1:10050`, limits datagrams to 256 bytes, and decodes UTF-8. It supports the Kamikaze eight-field framed form above and a legacy six-integer form. For the framed form it requires the `#` header, exact field count, literal `/n` trailer, positive frame and box dimensions, non-negative origin, and a box fully contained by the declared frame. `Hello`, empty packets, malformed fields, oversized payloads, and untrusted endpoints are rejected without creating targets.

Valid pixel detections are converted to `TargetData` with world coordinates unavailable. `TargetTracker` associates repeated detections by box overlap/normalized proximity, caps retained targets at 64, and prunes detections after a configurable three-second stale timeout. It does not receive a Kamikaze track ID, so its association is Vikra-local, not an identity shared between applications.

`TargetOverlayRenderer` maps source-frame coordinates into the PictureBox Zoom image rectangle, including letterbox offsets. Mouse selection uses the same PictureBox-local display rectangle as rendering. Camera frames may be a different size; when present, the renderer maps the declared source frame to the camera image before Zoom scaling.

## Reverse command protocol and its limits

`TargetCoordinateCommandSender` serializes the selected box center as two invariant-culture integers:

```text
x,y
370,280
```

The sender encodes `x,y` as UTF-8 (ASCII digits and comma), with no header or trailing newline, and targets `192.168.56.1:10050`. It validates target geometry and reports successful local datagram transmission. **SENT means only that the local UDP send completed. It does not mean Kamikaze received, parsed, applied, or locked the target.** No command acknowledgement or rejection message is defined in the inspected Kamikaze code; Vikra must not display ACKNOWLEDGED or LOCK CONFIRMED.

Kamikaze’s current `Process::send_data_to_process` splits incoming bytes on commas and reads indexes 0 and 1 as integers. It has no minimum-field check, numeric validation, source endpoint check, command type, target ID, or response. A malformed or short message can access a missing array element. The emitted `Process::lock(int,int)` signal is not connected in `main.cpp` to `VideoStreamer::set_lock(int,int)`. `set_lock` only assigns the internal `lockedPoint`. Therefore actual target-lock application is not wired end-to-end. No safe unlock command exists.

## Error, timeout, and simulation behavior

UDP has no connection handshake. Receiver startup errors and receive-loop errors are surfaced through diagnostic/error events; the form retries startup when the configured interface address is unavailable. Packet loss is not retransmitted. The three-second tracker timeout removes stale detections; it is not a command acknowledgement timeout. Vikra has no command ACK timer because the peer has no ACK protocol.

The automated suite uses loopback UDP sockets and synthetic payloads. It does not execute Kamikaze or contact vehicle hardware. Consult [KAMIKAZE_INTEGRATION_HANDOFF.md](KAMIKAZE_INTEGRATION_HANDOFF.md) for the minimum peer changes and integration sequence.
