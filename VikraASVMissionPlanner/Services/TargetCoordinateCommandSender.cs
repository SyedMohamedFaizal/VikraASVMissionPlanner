using System;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace VikraASVMissionPlanner.Services
{
    /// <summary>
    /// Sends the x,y pixel-coordinate command accepted by Kamikaze's current UDP parser.
    /// A successful send only means the datagram left Vikra; Kamikaze has no acknowledgement.
    /// </summary>
    public sealed class TargetCoordinateCommandSender
    {
        public const int KamikazePort = 10050;
        public static readonly IPAddress KamikazeAddress = IPAddress.Parse("192.168.56.1");

        private readonly IPEndPoint remoteEndpoint;

        public IPEndPoint RemoteEndpoint => new IPEndPoint(remoteEndpoint.Address, remoteEndpoint.Port);

        public TargetCoordinateCommandSender(IPEndPoint remoteEndpoint)
        {
            if (remoteEndpoint == null)
                throw new ArgumentNullException(nameof(remoteEndpoint));
            if (remoteEndpoint.Address.AddressFamily != AddressFamily.InterNetwork)
                throw new ArgumentException("Kamikaze peer must be an IPv4 endpoint.", nameof(remoteEndpoint));
            byte firstAddressByte = remoteEndpoint.Address.GetAddressBytes()[0];
            if (remoteEndpoint.Port < 1 || remoteEndpoint.Address.Equals(IPAddress.Any) ||
                remoteEndpoint.Address.Equals(IPAddress.Broadcast) || firstAddressByte >= 224)
            {
                throw new ArgumentException("Kamikaze peer must be a unicast IPv4 endpoint with a valid destination port.", nameof(remoteEndpoint));
            }

            this.remoteEndpoint = new IPEndPoint(remoteEndpoint.Address, remoteEndpoint.Port);
        }

        public static IPEndPoint CreateDefaultEndpoint()
        {
            return new IPEndPoint(KamikazeAddress, KamikazePort);
        }

        public static string Serialize(TargetData target)
        {
            if (target == null)
                throw new ArgumentNullException(nameof(target));
            if (target.PixelX < 0 || target.PixelY < 0 || target.Width <= 0 || target.Height <= 0)
                throw new ArgumentException("Target box coordinates and dimensions are invalid.", nameof(target));

            long centerX = (long)target.PixelX + target.Width / 2;
            long centerY = (long)target.PixelY + target.Height / 2;
            if (centerX > int.MaxValue || centerY > int.MaxValue)
                throw new ArgumentException("Target center is outside the supported integer coordinate range.", nameof(target));

            if (target.FrameWidth > 0 && target.FrameHeight > 0 &&
                (centerX >= target.FrameWidth || centerY >= target.FrameHeight ||
                 (long)target.PixelX + target.Width > target.FrameWidth ||
                 (long)target.PixelY + target.Height > target.FrameHeight))
            {
                throw new ArgumentException("Target box exceeds its source frame bounds.", nameof(target));
            }

            return centerX.ToString(CultureInfo.InvariantCulture) + "," +
                   centerY.ToString(CultureInfo.InvariantCulture);
        }

        public async Task SendAsync(TargetData target)
        {
            string command = Serialize(target);
            byte[] payload = Encoding.UTF8.GetBytes(command);
            IPEndPoint endpoint = RemoteEndpoint;
            string attempt = $"[UDP_TARGET_COMMAND] Sending '{command}' to {endpoint.Address}:{endpoint.Port}";
            Debug.WriteLine(attempt);
            Console.WriteLine(attempt);

            try
            {
                using (UdpClient udp = new UdpClient(AddressFamily.InterNetwork))
                    await udp.SendAsync(payload, payload.Length, endpoint).ConfigureAwait(false);

                const string sent = "[UDP_TARGET_COMMAND] Datagram sent; Kamikaze acknowledgement is unavailable.";
                Debug.WriteLine(sent);
                Console.WriteLine(sent);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[UDP_TARGET_COMMAND_ERROR] {ex}");
                Console.WriteLine($"[UDP_TARGET_COMMAND_ERROR] {ex.Message}");
                throw;
            }
        }
    }
}
