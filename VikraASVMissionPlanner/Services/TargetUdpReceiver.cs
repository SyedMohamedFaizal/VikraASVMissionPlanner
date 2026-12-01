using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VikraASVMissionPlanner.Services
{
    public class TargetDataReceivedEventArgs : EventArgs
    {
        public TargetData Target { get; }
        public IPEndPoint RemoteEndPoint { get; }
        public string RawMessage { get; }

        public TargetDataReceivedEventArgs(TargetData target, IPEndPoint remoteEndPoint, string rawMessage)
        {
            Target = target;
            RemoteEndPoint = remoteEndPoint;
            RawMessage = rawMessage;
        }
    }

    /// <summary>
    /// Service responsible for receiving target detection data over UDP (port 10050).
    /// Binds to the configured local interface address, or IPAddress.Any when none is supplied,
    /// provides safe lifecycle management, cancellation, and graceful error handling.
    /// </summary>
    public sealed class TargetUdpReceiver : IDisposable
    {
        private const int MaximumPayloadBytes = 256;
        private const int MaximumFrameDimension = 16384;
        private UdpClient udpClient;
        private CancellationTokenSource cts;
        private readonly object syncRoot = new object();
        private bool isDisposed;

        public int Port { get; }
        public IPAddress LocalAddress { get; }
        private readonly IPEndPoint expectedSender;
        public IPEndPoint ExpectedSender => expectedSender == null
            ? null
            : new IPEndPoint(expectedSender.Address, expectedSender.Port);
        public bool IsRunning { get; private set; }

        public event EventHandler<TargetDataReceivedEventArgs> TargetDataReceived;
        public event EventHandler<string> DiagnosticMessageLogged;
        public event EventHandler<Exception> ErrorOccurred;

        public TargetUdpReceiver(int port = 10050, IPAddress localAddress = null, IPEndPoint expectedSender = null)
        {
            if (port < 0 || port > IPEndPoint.MaxPort)
                throw new ArgumentOutOfRangeException(nameof(port));

            Port = port;
            LocalAddress = localAddress ?? IPAddress.Any;
            this.expectedSender = expectedSender == null
                ? null
                : new IPEndPoint(expectedSender.Address, expectedSender.Port);
        }

        public void Start()
        {
            lock (syncRoot)
            {
                if (isDisposed || IsRunning)
                    return;

                try
                {
                    CancellationTokenSource receiveCancellation = new CancellationTokenSource();
                    cts = receiveCancellation;
                    IPEndPoint localEP = new IPEndPoint(LocalAddress, Port);
                    UdpClient receiveClient = new UdpClient(localEP);
                    udpClient = receiveClient;
                    IsRunning = true;

                    LogDiagnostic($"Target UDP receiver started. Listening on {LocalAddress}:{Port}");

                    Task.Run(() => ReceiveLoopAsync(receiveClient, receiveCancellation));
                }
                catch (SocketException ex)
                {
                    IsRunning = false;
                    udpClient?.Close();
                    udpClient = null;
                    cts?.Dispose();
                    cts = null;

                    string errorDetail = ex.SocketErrorCode == SocketError.AddressAlreadyInUse
                        ? $"Port {Port} is already in use by another process or application instance. Target detection reception is paused."
                        : $"Socket error on port {Port}: {ex.Message}";

                    LogDiagnostic($"[UDP_ERROR] {errorDetail} (ErrorCode: {ex.ErrorCode}, SocketError: {ex.SocketErrorCode})");
                    ErrorOccurred?.Invoke(this, ex);
                }
                catch (Exception ex)
                {
                    IsRunning = false;
                    udpClient?.Close();
                    udpClient = null;
                    cts?.Dispose();
                    cts = null;
                    LogDiagnostic($"[UDP_ERROR] Failed to start UDP receiver on port {Port}: {ex.Message}");
                    ErrorOccurred?.Invoke(this, ex);
                }
            }
        }

        private async Task ReceiveLoopAsync(UdpClient receiveClient, CancellationTokenSource receiveCancellation)
        {
            CancellationToken token = receiveCancellation.Token;
            try
            {
                using (token.Register(() =>
                {
                    try { receiveClient.Close(); } catch { }
                }))
                {
                    while (!token.IsCancellationRequested)
                    {
                        try
                        {
                            UdpReceiveResult result = await receiveClient.ReceiveAsync();
                            if (expectedSender != null &&
                                (!expectedSender.Address.Equals(result.RemoteEndPoint.Address) ||
                                 expectedSender.Port != result.RemoteEndPoint.Port))
                            {
                                LogDiagnostic($"Packet rejected from untrusted endpoint {result.RemoteEndPoint.Address}:{result.RemoteEndPoint.Port}; expected {expectedSender.Address}:{expectedSender.Port}.");
                                continue;
                            }

                            if (result.Buffer.Length > MaximumPayloadBytes)
                            {
                                LogDiagnostic($"Parsing REJECTED: UDP payload exceeds {MaximumPayloadBytes}-byte target protocol limit ({result.Buffer.Length} bytes).");
                                continue;
                            }

                            string message = Encoding.UTF8.GetString(result.Buffer);
                            IPEndPoint sender = result.RemoteEndPoint;
                            int byteCount = result.Buffer.Length;
                            LogDiagnostic($"Incoming UDP packet from {sender.Address}:{sender.Port} | Size: {byteCount} bytes | Raw: \"{message}\"");

                            if (TryParseTargetMessage(message, out TargetData target, out string rejectionReason))
                            {
                                string frameInfo = (target.FrameWidth > 0 && target.FrameHeight > 0)
                                    ? $", Frame={target.FrameWidth}x{target.FrameHeight}"
                                    : string.Empty;
                                LogDiagnostic($"Parsing SUCCESS: PixelX={target.PixelX}, PixelY={target.PixelY}, XCoord={(target.HasWorldCoordinates ? target.XCoordinate.ToString() : "N/A")}, YCoord={(target.HasWorldCoordinates ? target.YCoordinate.ToString() : "N/A")}, Width={target.Width}, Height={target.Height}{frameInfo}");
                                TargetDataReceived?.Invoke(this, new TargetDataReceivedEventArgs(target, sender, message));
                            }
                            else
                            {
                                LogDiagnostic($"Parsing REJECTED: {rejectionReason} | Raw: \"{message}\"");
                            }
                        }
                        catch (ObjectDisposedException)
                        {
                            // Expected when socket is closed on shutdown or cancellation
                            break;
                        }
                        catch (SocketException ex)
                        {
                            if (token.IsCancellationRequested || ex.SocketErrorCode == SocketError.Interrupted)
                                break;

                            LogDiagnostic($"[UDP_WARN] Transient socket error ({ex.SocketErrorCode}): {ex.Message}");
                            await Task.Delay(100);
                        }
                        catch (Exception ex)
                        {
                            if (token.IsCancellationRequested)
                                break;

                            LogDiagnostic($"[UDP_WARN] Error processing UDP packet: {ex.Message}");
                        }
                    }
                }
            }
            finally
            {
                receiveCancellation.Dispose();
            }

            lock (syncRoot)
            {
                if (ReferenceEquals(udpClient, receiveClient))
                {
                    udpClient = null;
                    cts = null;
                    IsRunning = false;
                }
            }
        }

        public static TargetData ParseTargetMessage(string message)
        {
            return TryParseTargetMessage(message, out TargetData target, out _) ? target : null;
        }

        public static bool TryParseTargetMessage(string message, out TargetData target, out string rejectionReason)
        {
            target = null;
            rejectionReason = null;

            if (string.IsNullOrWhiteSpace(message))
            {
                rejectionReason = "Message payload is null, empty, or whitespace.";
                return false;
            }

            if (Encoding.UTF8.GetByteCount(message) > MaximumPayloadBytes)
            {
                rejectionReason = $"Message exceeds the {MaximumPayloadBytes}-byte target protocol limit.";
                return false;
            }

            string[] parts = message.Trim().Split(',');

            // Kamikaze frame-aware protocol: #,FrameWidth,FrameHeight,BoxX,BoxY,BoxWidth,BoxHeight,/n
            if (parts.Length > 0 && parts[0].Trim() == "#")
            {
                if (parts.Length != 8)
                {
                    rejectionReason = $"Kamikaze framed payload expected exactly 8 comma-separated fields, but received {parts.Length}.";
                    return false;
                }

                string trailer = parts[7].Trim();
                if (trailer != "/n")
                {
                    rejectionReason = $"Expected literal Kamikaze frame trailer '/n', received '{parts[7]}'.";
                    return false;
                }

                if (!TryParseInteger(parts[1], out int fw) || fw <= 0 || fw > MaximumFrameDimension)
                {
                    rejectionReason = $"Field 1 (FrameWidth) '{parts[1]}' is not a positive supported frame dimension.";
                    return false;
                }
                if (!TryParseInteger(parts[2], out int fh) || fh <= 0 || fh > MaximumFrameDimension)
                {
                    rejectionReason = $"Field 2 (FrameHeight) '{parts[2]}' is not a positive supported frame dimension.";
                    return false;
                }
                if (!TryParseInteger(parts[3], out int rx))
                {
                    rejectionReason = $"Field 3 (PixelX) '{parts[3]}' is not a valid integer.";
                    return false;
                }
                if (!TryParseInteger(parts[4], out int ry))
                {
                    rejectionReason = $"Field 4 (PixelY) '{parts[4]}' is not a valid integer.";
                    return false;
                }
                if (!TryParseInteger(parts[5], out int rw) || rw <= 0)
                {
                    rejectionReason = $"Field 5 (Width) '{parts[5]}' is not a positive integer.";
                    return false;
                }
                if (!TryParseInteger(parts[6], out int rh) || rh <= 0)
                {
                    rejectionReason = $"Field 6 (Height) '{parts[6]}' is not a positive integer.";
                    return false;
                }

                if (rx < 0 || ry < 0)
                {
                    rejectionReason = $"Bounding-box origin ({rx},{ry}) cannot be negative.";
                    return false;
                }

                if (rx >= fw || ry >= fh || (long)rx + rw > fw || (long)ry + rh > fh)
                {
                    rejectionReason = $"Bounding box ({rx},{ry},{rw}x{rh}) exceeds declared frame bounds ({fw}x{fh}).";
                    return false;
                }

                target = new TargetData
                {
                    PixelX = rx,
                    PixelY = ry,
                    XCoordinate = 0,
                    YCoordinate = 0,
                    Width = rw,
                    Height = rh,
                    FrameWidth = fw,
                    FrameHeight = fh,
                    HasWorldCoordinates = false,
                    LastReceivedUtc = DateTime.UtcNow
                };
                return true;
            }

            // Contract A (Existing 6-field Mission Planner protocol): PixelX,PixelY,XCoordinate,YCoordinate,Width,Height
            if (parts.Length != 6)
            {
                rejectionReason = $"Expected exactly 6 comma-separated fields, but received {parts.Length}.";
                return false;
            }

            if (!TryParseInteger(parts[0], out int px) || px < 0)
            {
                rejectionReason = $"Field 0 (PixelX) '{parts[0]}' is not a non-negative integer.";
                return false;
            }
            if (!TryParseInteger(parts[1], out int py) || py < 0)
            {
                rejectionReason = $"Field 1 (PixelY) '{parts[1]}' is not a non-negative integer.";
                return false;
            }
            if (!TryParseInteger(parts[2], out int xc))
            {
                rejectionReason = $"Field 2 (XCoordinate) '{parts[2]}' is not a valid integer.";
                return false;
            }
            if (!TryParseInteger(parts[3], out int yc))
            {
                rejectionReason = $"Field 3 (YCoordinate) '{parts[3]}' is not a valid integer.";
                return false;
            }
            if (!TryParseInteger(parts[4], out int w) || w <= 0)
            {
                rejectionReason = $"Field 4 (Width) '{parts[4]}' is not a positive integer.";
                return false;
            }
            if (!TryParseInteger(parts[5], out int h) || h <= 0)
            {
                rejectionReason = $"Field 5 (Height) '{parts[5]}' is not a positive integer.";
                return false;
            }

            target = new TargetData
            {
                PixelX = px,
                PixelY = py,
                XCoordinate = xc,
                YCoordinate = yc,
                Width = w,
                Height = h,
                FrameWidth = 0,
                FrameHeight = 0,
                HasWorldCoordinates = true,
                LastReceivedUtc = DateTime.UtcNow
            };
            return true;
        }

        private static bool TryParseInteger(string value, out int parsed)
        {
            return int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed);
        }

        public void Stop()
        {
            lock (syncRoot)
            {
                if (!IsRunning && udpClient == null && cts == null)
                    return;

                UdpClient clientToStop = udpClient;
                CancellationTokenSource cancellationToStop = cts;
                udpClient = null;
                cts = null;
                IsRunning = false;

                try
                {
                    cancellationToStop?.Cancel();
                    clientToStop?.Close();
                }
                catch { }
                finally
                {
                    LogDiagnostic($"Target UDP receiver stopped on port {Port}");
                }
            }
        }

        private void LogDiagnostic(string message)
        {
            string formatted = $"[UDP_DIAGNOSTIC] {message}";
            System.Diagnostics.Debug.WriteLine(formatted);
            Console.WriteLine(formatted);
            try
            {
                DiagnosticMessageLogged?.Invoke(this, formatted);
            }
            catch { }
        }

        public void Dispose()
        {
            lock (syncRoot)
            {
                if (isDisposed)
                    return;

                isDisposed = true;
                Stop();
                cts?.Dispose();
            }
        }
    }

    /// <summary>
    /// Gates receiver startup on its configured IPv4 address being assigned locally.
    /// The form retries this check from its UI timer while the address is unavailable.
    /// </summary>
    public static class TargetReceiverAddressGate
    {
        public static bool TryStart(IPAddress localAddress, Func<IPAddress, bool> addressIsAvailable, Action startReceiver)
        {
            if (localAddress == null)
                throw new ArgumentNullException(nameof(localAddress));
            if (addressIsAvailable == null)
                throw new ArgumentNullException(nameof(addressIsAvailable));
            if (startReceiver == null)
                throw new ArgumentNullException(nameof(startReceiver));

            if (!addressIsAvailable(localAddress))
                return false;

            startReceiver();
            return true;
        }
    }
}
