# 07 — Target UDP Diagnostics

## Configured endpoints

- Vikra binds explicitly to `192.168.56.2:10050`.
- Vikra accepts detection datagrams only from `192.168.56.1:10050`.
- Kamikaze binds `192.168.56.1:10050`; its startup `Hello` and normal detection datagrams currently go to `.2:10050`. `Communication.h` has an unused `.3` `receiverAddress` member; `sendDatagram()` hardcodes `.2` instead.
- Vikra target commands go to `192.168.56.1:10050` from an OS-selected local UDP port.

The effective detection endpoints match. The unused `.3` member is a stale configuration value; the Kamikaze developer should align it with the hardcoded `.2` destination or have `sendDatagram()` use the configured member consistently. A `Hello` arriving at `.2` alone is not proof that detections were parsed.

Do not replace these addresses with `IPAddress.Any` for same-host testing: two processes on one Windows host need address-specific binds to coexist on the same port. For two-laptop operation, assign the secondary addresses to the appropriate interfaces and allow UDP/10050 through the host firewall.

## Receiver startup and lifecycle

`Form1` starts the target receiver after the form is shown. The receiver checks that the configured local address exists before starting. A missing address leaves the receiver waiting and the startup timer retries. Socket bind errors and receive errors are sent to the receiver diagnostics and error events. The receive loop is asynchronous; cancellation closes the socket to unblock `ReceiveAsync`, and form shutdown stops/disposes the receiver.

To diagnose a bind issue, check the Vikra process and the exact endpoint, not just the port:

```powershell
Get-NetUDPEndpoint -LocalPort 10050 | Select-Object LocalAddress,LocalPort,OwningProcess
```

Expected Vikra endpoint: `192.168.56.2:10050`. Confirm the owning PID before stopping any process. Do not change ports or add firewall rules as a first response.

## Datagram diagnostics

The receiver reports packet sender, byte length, raw UTF-8 text, parse success/rejection, and socket lifecycle/errors. A valid Kamikaze detection is framed as:

```text
#,640,480,320,240,100,80,/n
```

The trailer is literal `/n`. `Hello` is a startup datagram and is intentionally rejected. A valid packet must pass configured sender validation, 256-byte limit, exact framing/field count, invariant integer parsing, positive dimensions, and source-frame bounds. Rejected datagrams do not create targets.

Run the loopback UDP and parser cases in `VikraASVMissionPlanner.Tests`. For a same-laptop mock integration test, use a synthetic sender bound specifically to `192.168.56.1:10050` and send to `192.168.56.2:10050`; ensure no other sender owns that source endpoint.

## Reverse command diagnostics

Lock selection sends the selected bounding-box center as `x,y` to `192.168.56.1:10050`. The UI may show SENT only after the local socket send succeeds. Kamikaze currently has no acknowledgement protocol, so do not interpret SENT as received, accepted, or locked. There is no supported safe unlock command. Refer to [KAMIKAZE_INTEGRATION_HANDOFF.md](KAMIKAZE_INTEGRATION_HANDOFF.md) before testing against the peer.

## Limits

UDP provides no delivery guarantee, retransmission, connection state, or peer-disconnect notification. Vikra prunes targets after three seconds without updates; this is a target freshness policy, not a UDP timeout or command acknowledgement timeout. No real hardware test is implied by the synthetic tests.
