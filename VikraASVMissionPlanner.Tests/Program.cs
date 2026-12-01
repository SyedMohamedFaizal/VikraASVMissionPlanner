using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using VikraASVMissionPlanner;
using VikraASVMissionPlanner.Managers;
using VikraASVMissionPlanner.Services;
using VikraASVMissionPlanner.UI;
using System.Windows.Forms;

internal static class Program
{
    private static int assertions;

    [STAThread]
    private static int Main()
    {
        var tests = new Action[]
        {
            TestValidKamikazePayload,
            TestInvalidPayloads,
            TestTargetTrackingAndCapacity,
            TestReceiverStartupFailureAndRetry,
            TestUdpReceiveValidationAndShutdown,
            TestOverlayZoomAndHitTesting,
            TestOutgoingCommandSerializationAndDestination
        };

        int failed = 0;
        foreach (Action test in tests)
        {
            try
            {
                test();
                Console.WriteLine("PASS " + test.Method.Name);
            }
            catch (Exception ex)
            {
                failed++;
                Console.Error.WriteLine("FAIL " + test.Method.Name + ": " + ex.Message);
            }
        }

        Console.WriteLine($"{tests.Length - failed}/{tests.Length} test groups passed; {assertions} assertions.");
        return failed == 0 ? 0 : 1;
    }

    private static void TestValidKamikazePayload()
    {
        TargetData target;
        string reason;
        Assert(TargetUdpReceiver.TryParseTargetMessage("#,640,480,320,240,100,80,/n", out target, out reason), reason);
        Equal(320, target.PixelX, "box x");
        Equal(240, target.PixelY, "box y");
        Equal(100, target.Width, "box width");
        Equal(80, target.Height, "box height");
        Equal(640, target.FrameWidth, "frame width");
        Equal(480, target.FrameHeight, "frame height");
        Assert(!target.HasWorldCoordinates, "pixel-only Kamikaze data must not claim world coordinates");
        Assert(target.LastReceivedUtc.HasValue, "receive timestamp should be recorded");
    }

    private static void TestInvalidPayloads()
    {
        string[] invalid =
        {
            "Hello",
            "",
            "#,640,480,1,2,3,/n",
            "#,640,480,1,2,3,4,/n,extra",
            "#,640,480,x,2,3,4,/n",
            "#,640,480,-1,2,3,4,/n",
            "#,640,480,1,2,0,4,/n",
            "#,640,480,630,470,20,20,/n",
            "#,640,480,1,2,3,4",
            "#,640,480,1,2,3,4,\\n",
            "1,2,3,4,5,6,unexpected",
            new string('x', 257)
        };

        foreach (string message in invalid)
        {
            TargetData target;
            string reason;
            Assert(!TargetUdpReceiver.TryParseTargetMessage(message, out target, out reason), "invalid payload accepted: " + message);
            Assert(target == null, "rejected payload created a target");
        }
    }

    private static void TestTargetTrackingAndCapacity()
    {
        TargetTracker tracker = new TargetTracker { StaleTimeout = TimeSpan.FromMinutes(1) };
        IPEndPoint sender = new IPEndPoint(IPAddress.Loopback, 10050);
        TargetData first = MakeTarget(20, 20, 40, 30);
        TargetData second = MakeTarget(400, 300, 40, 30);

        Assert(tracker.ProcessIncomingTarget(first, sender) != null, "first target not registered");
        Assert(tracker.ProcessIncomingTarget(second, sender) != null, "second target not registered");
        tracker.ProcessIncomingTarget(MakeTarget(22, 21, 40, 30), sender);
        Equal(2, tracker.Targets.Count, "repeat detection should update, not duplicate");
        Equal(22, tracker.Targets[0].PixelX, "matched target should update its box");

        tracker.StaleTimeout = TimeSpan.FromMilliseconds(20);
        Thread.Sleep(60);
        tracker.PruneStaleTargets();
        Equal(0, tracker.Targets.Count, "stale targets should be pruned");

        tracker.StaleTimeout = TimeSpan.FromMinutes(1);
        for (int i = 0; i < 80; i++)
            tracker.ProcessIncomingTarget(MakeTarget(i * 1000, 0, 20, 20), sender);
        Equal(64, tracker.Targets.Count, "tracker capacity should remain bounded");
    }

    private static void TestReceiverStartupFailureAndRetry()
    {
        IPAddress unavailableAddress = IPAddress.Parse("198.51.100.254");
        bool addressIsAssigned = NetworkInterface.GetAllNetworkInterfaces()
            .Any(adapter => adapter.GetIPProperties().UnicastAddresses.Any(item => item.Address.Equals(unavailableAddress)));
        Assert(!addressIsAssigned, "reserved test address unexpectedly assigned; choose another unavailable address");

        SocketException startupError = null;
        using (TargetUdpReceiver missingAddressReceiver = new TargetUdpReceiver(0, unavailableAddress))
        {
            missingAddressReceiver.ErrorOccurred += (s, e) => startupError = e as SocketException;
            missingAddressReceiver.Start();
            Assert(!missingAddressReceiver.IsRunning, "receiver bound to an unassigned address");
            Assert(startupError != null && startupError.SocketErrorCode == SocketError.AddressNotAvailable,
                "missing local address should surface AddressNotAvailable");
        }

        bool[] addressStates = { false, false, true };
        int probeIndex = 0;
        int startCount = 0;
        Func<IPAddress, bool> addressProbe = address => addressStates[Math.Min(probeIndex++, addressStates.Length - 1)];
        Action startAction = () => startCount++;
        Assert(!TargetReceiverAddressGate.TryStart(IPAddress.Loopback, addressProbe, startAction),
            "retry gate should wait while the address is unavailable");
        Assert(!TargetReceiverAddressGate.TryStart(IPAddress.Loopback, addressProbe, startAction),
            "retry gate should remain waiting on the second unavailable probe");
        Assert(TargetReceiverAddressGate.TryStart(IPAddress.Loopback, addressProbe, startAction),
            "retry gate should start when a later address probe succeeds");
        Equal(1, startCount, "receiver startup callback should run only after address becomes available");

        // The form's retry creates a fresh receiver after its local-address probe turns true.
        using (TargetUdpReceiver availableAddressReceiver = new TargetUdpReceiver(AvailableUdpPort(), IPAddress.Loopback))
        {
            availableAddressReceiver.Start();
            Assert(availableAddressReceiver.IsRunning, "receiver retry could not bind after an available local address was supplied");
            availableAddressReceiver.Stop();
            Assert(!availableAddressReceiver.IsRunning, "Stop did not clear the running state");
        }
    }

    private static void TestUdpReceiveValidationAndShutdown()
    {
        IPAddress loopback = IPAddress.Loopback;
        int port = AvailableUdpPort();
        using (UdpClient trustedSender = new UdpClient(new IPEndPoint(loopback, 0)))
        using (UdpClient untrustedSender = new UdpClient(new IPEndPoint(loopback, 0)))
        using (TargetUdpReceiver receiver = new TargetUdpReceiver(
            port,
            loopback,
            (IPEndPoint)trustedSender.Client.LocalEndPoint))
        using (ManualResetEventSlim rejectedSender = new ManualResetEventSlim(false))
        {
            List<TargetData> targets = new List<TargetData>();
            TargetTracker tracker = new TargetTracker();
            int validEventCount = 0;
            receiver.TargetDataReceived += (s, e) =>
            {
                validEventCount++;
                targets.Add(e.Target);
                tracker.ProcessIncomingTarget(e.Target, e.RemoteEndPoint);
            };
            receiver.DiagnosticMessageLogged += (s, message) =>
            {
                if (message.Contains("untrusted endpoint")) rejectedSender.Set();
            };

            receiver.Start();
            receiver.Start();
            Assert(receiver.IsRunning, "receiver failed to bind loopback test endpoint");

            Send(trustedSender, port, "#,640,480,320,240,100,80,/n");
            WaitUntil(() => validEventCount == 1, "first valid UDP detection not delivered");
            Send(trustedSender, port, "#,640,480,20,20,40,30,/n");
            WaitUntil(() => validEventCount == 2, "second UDP datagram not delivered");
            Send(trustedSender, port, "#,640,480,322,241,100,80,/n");
            WaitUntil(() => validEventCount == 3, "repeated UDP detection not delivered");
            Equal(2, tracker.Targets.Count, "repeated detection created a duplicate tracker entry");

            Send(trustedSender, port, "Hello");
            trustedSender.Send(new byte[0], 0, new IPEndPoint(loopback, port));
            Send(trustedSender, port, "#,640,480,20,20,30,/n");
            Send(trustedSender, port, new string('z', 300));
            Send(untrustedSender, port, "#,640,480,20,20,40,30,/n");
            Assert(rejectedSender.Wait(2000), "untrusted source endpoint was not rejected");
            Thread.Sleep(100);
            Equal(3, validEventCount, "invalid, oversized, or untrusted datagram created a target");

            receiver.Stop();
            Assert(!receiver.IsRunning, "receiver did not stop");
            Send(trustedSender, port, "#,640,480,20,20,40,30,/n");
            Thread.Sleep(100);
            Equal(3, validEventCount, "packet was delivered after receiver shutdown");
        }
    }

    private static void TestOverlayZoomAndHitTesting()
    {
        TargetData target = new TargetData
        {
            PixelX = 320,
            PixelY = 240,
            Width = 100,
            Height = 80,
            FrameWidth = 640,
            FrameHeight = 480,
            HasWorldCoordinates = false
        };

        using (PictureBox pictureBox = new PictureBox { ClientSize = new Size(800, 800), SizeMode = PictureBoxSizeMode.Zoom })
        using (Bitmap image = new Bitmap(640, 480))
        {
            pictureBox.Image = image;
            RectangleF rect = TargetOverlayRenderer.GetTargetDisplayRectangle(target, pictureBox);
            Near(400, rect.X, "zoomed X including horizontal offset");
            Near(400, rect.Y, "zoomed Y including letterbox offset");
            Near(125, rect.Width, "zoomed box width");
            Near(100, rect.Height, "zoomed box height");
            Assert(TargetOverlayRenderer.HitTest(new Point(450, 450), new[] { target }, pictureBox) == target,
                "hit test missed the scaled target");
            Assert(TargetOverlayRenderer.HitTest(new Point(10, 10), new[] { target }, pictureBox) == null,
                "hit test accepted a point outside the scaled target");
        }
    }

    private static void TestOutgoingCommandSerializationAndDestination()
    {
        TargetData target = new TargetData
        {
            PixelX = 320,
            PixelY = 240,
            Width = 100,
            Height = 80,
            FrameWidth = 640,
            FrameHeight = 480,
            HasWorldCoordinates = false
        };
        Equal("370,280", TargetCoordinateCommandSender.Serialize(target), "box center command");
        Equal(IPAddress.Parse("192.168.56.1"), TargetCoordinateCommandSender.CreateDefaultEndpoint().Address, "Kamikaze peer IP");
        Equal(10050, TargetCoordinateCommandSender.CreateDefaultEndpoint().Port, "Kamikaze peer port");
        Throws<ArgumentException>(() => new TargetCoordinateCommandSender(new IPEndPoint(IPAddress.Any, 10050)),
            "unspecified peer address rejected");
        Throws<ArgumentException>(() => new TargetCoordinateCommandSender(new IPEndPoint(IPAddress.Loopback, 0)),
            "zero destination port rejected");

        int port = AvailableUdpPort();
        using (UdpClient sink = new UdpClient(new IPEndPoint(IPAddress.Loopback, port)))
        {
            TargetCoordinateCommandSender commandSender = new TargetCoordinateCommandSender(
                new IPEndPoint(IPAddress.Loopback, port));
            commandSender.SendAsync(target).GetAwaiter().GetResult();
            UdpReceiveResult datagram = sink.ReceiveAsync().GetAwaiter().GetResult();
            Equal("370,280", Encoding.UTF8.GetString(datagram.Buffer), "transmitted command bytes");
            Equal(IPAddress.Loopback, datagram.RemoteEndPoint.Address, "command source address");
            Assert(datagram.RemoteEndPoint.Port > 0, "command sender must use a valid UDP source port");
        }

        TargetData invalid = MakeTarget(630, 470, 20, 20);
        invalid.FrameWidth = 640;
        invalid.FrameHeight = 480;
        Throws<ArgumentException>(() => TargetCoordinateCommandSender.Serialize(invalid), "out-of-frame command rejected");
    }

    private static TargetData MakeTarget(int x, int y, int width, int height)
    {
        return new TargetData
        {
            PixelX = x,
            PixelY = y,
            Width = width,
            Height = height,
            HasWorldCoordinates = false,
            LastReceivedUtc = DateTime.UtcNow
        };
    }

    private static int AvailableUdpPort()
    {
        using (UdpClient socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            return ((IPEndPoint)socket.Client.LocalEndPoint).Port;
    }

    private static void Send(UdpClient sender, int port, string message)
    {
        byte[] data = Encoding.UTF8.GetBytes(message);
        sender.Send(data, data.Length, new IPEndPoint(IPAddress.Loopback, port));
    }

    private static void WaitUntil(Func<bool> condition, string failure)
    {
        if (!SpinWait.SpinUntil(condition, 3000))
            throw new Exception(failure);
    }

    private static void Assert(bool condition, string message)
    {
        assertions++;
        if (!condition) throw new Exception(message);
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        assertions++;
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"{message}: expected {expected}, got {actual}");
    }

    private static void Near(float expected, float actual, string message)
    {
        assertions++;
        if (Math.Abs(expected - actual) > 0.01f)
            throw new Exception($"{message}: expected {expected}, got {actual}");
    }

    private static void Throws<TException>(Action action, string message) where TException : Exception
    {
        assertions++;
        try { action(); }
        catch (TException) { return; }
        throw new Exception(message);
    }
}
