using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using VikraASVMissionPlanner.Services;

namespace VikraASVMissionPlanner.Managers
{
    /// <summary>
    /// Manages the state, tracking, IoU matching, stale timeout pruning,
    /// selection, and command transmission for detected targets.
    /// </summary>
    public sealed class TargetTracker
    {
        private const int MaximumTrackedTargets = 64;
        private readonly List<TargetData> targets = new List<TargetData>();
        private readonly Dictionary<TargetData, DateTime> targetLastUpdated = new Dictionary<TargetData, DateTime>();
        private TargetData selectedTarget;

        public TimeSpan StaleTimeout { get; set; } = TimeSpan.FromSeconds(3);
        public IPEndPoint LastSenderEndpoint { get; set; }

        public IReadOnlyList<TargetData> Targets => targets;
        public TargetData SelectedTarget
        {
            get => selectedTarget;
            set
            {
                if (selectedTarget != value)
                {
                    selectedTarget = value;
                    TargetSelectionChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public event EventHandler<TargetData> TargetUpdated;
        public event EventHandler TargetSelectionChanged;
        public event EventHandler TargetsPruned;

        public TargetData ProcessIncomingTarget(TargetData incoming, IPEndPoint senderEndpoint)
        {
            if (incoming == null || incoming.PixelX < 0 || incoming.PixelY < 0 || incoming.Width <= 0 || incoming.Height <= 0)
                return null;

            LastSenderEndpoint = senderEndpoint;
            TargetData matchedTarget = null;

            if (targets.Count > 0)
            {
                double inCenterX = (long)incoming.PixelX + incoming.Width / 2.0;
                double inCenterY = (long)incoming.PixelY + incoming.Height / 2.0;

                double minNormDistSq = double.MaxValue;
                TargetData bestMatch = null;

                foreach (var existing in targets)
                {
                    // 1. Size compatibility check
                    double wRatio = (double)incoming.Width / Math.Max(1, existing.Width);
                    double hRatio = (double)incoming.Height / Math.Max(1, existing.Height);
                    if (wRatio < 0.5f || wRatio > 2.0f || hRatio < 0.5f || hRatio > 2.0f)
                        continue;

                    // 2. Exact Intersection-over-Union (IoU) with integer overlap math
                    long xOverlap = Math.Max(0L, Math.Min((long)incoming.PixelX + incoming.Width, (long)existing.PixelX + existing.Width) - Math.Max(incoming.PixelX, existing.PixelX));
                    long yOverlap = Math.Max(0L, Math.Min((long)incoming.PixelY + incoming.Height, (long)existing.PixelY + existing.Height) - Math.Max(incoming.PixelY, existing.PixelY));
                    double interArea = (double)xOverlap * yOverlap;
                    double unionArea = ((double)incoming.Width * incoming.Height) + ((double)existing.Width * existing.Height) - interArea;
                    double iou = (unionArea > 0.0) ? (interArea / unionArea) : 0.0;

                    // 3. Dimension-relative normalized center distance squared
                    double exCenterX = (long)existing.PixelX + existing.Width / 2.0;
                    double exCenterY = (long)existing.PixelY + existing.Height / 2.0;
                    double dx = inCenterX - exCenterX;
                    double dy = inCenterY - exCenterY;

                    double avgW = ((double)incoming.Width + existing.Width) / 2.0;
                    double avgH = ((double)incoming.Height + existing.Height) / 2.0;
                    double normDx = dx / Math.Max(1.0, avgW);
                    double normDy = dy / Math.Max(1.0, avgH);
                    double normDistSq = (normDx * normDx) + (normDy * normDy);

                    // 4. Hierarchical match condition & tie-breaking by smallest normalized distance
                    if (iou >= 0.25f || normDistSq <= 0.36f)
                    {
                        if (normDistSq < minNormDistSq)
                        {
                            minNormDistSq = normDistSq;
                            bestMatch = existing;
                        }
                    }
                }

                matchedTarget = bestMatch;
            }

            if (matchedTarget != null)
            {
                int matchIndex = targets.IndexOf(matchedTarget);
                matchedTarget.PixelX = incoming.PixelX;
                matchedTarget.PixelY = incoming.PixelY;
                matchedTarget.XCoordinate = incoming.XCoordinate;
                matchedTarget.YCoordinate = incoming.YCoordinate;
                matchedTarget.Width = incoming.Width;
                matchedTarget.Height = incoming.Height;
                matchedTarget.FrameWidth = incoming.FrameWidth;
                matchedTarget.FrameHeight = incoming.FrameHeight;
                matchedTarget.HasWorldCoordinates = incoming.HasWorldCoordinates;
                matchedTarget.LastReceivedUtc = incoming.LastReceivedUtc ?? DateTime.UtcNow;
                targetLastUpdated[matchedTarget] = DateTime.UtcNow;

                string t0 = targets.Count > 0 ? $"({targets[0].PixelX},{targets[0].PixelY})" : "none";
                string t1 = targets.Count > 1 ? $"({targets[1].PixelX},{targets[1].PixelY})" : "none";
                System.Diagnostics.Debug.WriteLine($"[TARGET_DATA_LAYER] Incoming: ({incoming.PixelX},{incoming.PixelY}) MATCHED targets[{matchIndex}] | TargetsCount: {targets.Count} | T0: {t0} | T1: {t1}");
            }
            else
            {
                if (targets.Count >= MaximumTrackedTargets)
                    EvictOldestTarget();

                incoming.LastReceivedUtc = incoming.LastReceivedUtc ?? DateTime.UtcNow;
                targets.Add(incoming);
                targetLastUpdated[incoming] = DateTime.UtcNow;
                matchedTarget = incoming;

                string t0 = targets.Count > 0 ? $"({targets[0].PixelX},{targets[0].PixelY})" : "none";
                string t1 = targets.Count > 1 ? $"({targets[1].PixelX},{targets[1].PixelY})" : "none";
                System.Diagnostics.Debug.WriteLine($"[TARGET_DATA_LAYER] Incoming: ({incoming.PixelX},{incoming.PixelY}) ADDED NEW (index {targets.Count - 1}) | TargetsCount: {targets.Count} | T0: {t0} | T1: {t1}");
            }

            PruneStaleTargets();
            TargetUpdated?.Invoke(this, matchedTarget);
            return matchedTarget;
        }

        private void EvictOldestTarget()
        {
            TargetData oldestTarget = null;
            DateTime oldestTimestamp = DateTime.MaxValue;
            foreach (TargetData candidate in targets)
            {
                if (targetLastUpdated.TryGetValue(candidate, out DateTime updatedAt) && updatedAt < oldestTimestamp)
                {
                    oldestTarget = candidate;
                    oldestTimestamp = updatedAt;
                }
            }

            if (oldestTarget == null)
                return;

            if (selectedTarget == oldestTarget)
                SelectedTarget = null;

            targets.Remove(oldestTarget);
            targetLastUpdated.Remove(oldestTarget);
            TargetsPruned?.Invoke(this, EventArgs.Empty);
        }

        public void PruneStaleTargets()
        {
            DateTime now = DateTime.UtcNow;
            bool pruned = false;

            for (int i = targets.Count - 1; i >= 0; i--)
            {
                TargetData t = targets[i];
                if (targetLastUpdated.TryGetValue(t, out DateTime lastSeen))
                {
                    if (now - lastSeen > StaleTimeout)
                    {
                        if (selectedTarget == t)
                        {
                            selectedTarget = null;
                            TargetSelectionChanged?.Invoke(this, EventArgs.Empty);
                        }

                        targets.RemoveAt(i);
                        targetLastUpdated.Remove(t);
                        pruned = true;
                    }
                }
            }

            if (pruned)
            {
                TargetsPruned?.Invoke(this, EventArgs.Empty);
            }
        }

        public void AddTestTarget(TargetData testTarget)
        {
            if (testTarget == null) return;
            if (targets.Count >= MaximumTrackedTargets)
                EvictOldestTarget();
            targets.Add(testTarget);
            testTarget.LastReceivedUtc = testTarget.LastReceivedUtc ?? DateTime.UtcNow;
            targetLastUpdated[testTarget] = DateTime.UtcNow;
            TargetUpdated?.Invoke(this, testTarget);
        }

        public void Clear()
        {
            targets.Clear();
            targetLastUpdated.Clear();
            SelectedTarget = null;
            TargetsPruned?.Invoke(this, EventArgs.Empty);
        }

        public async Task<bool> SendLockCommandAsync(TargetData target, string host = "192.168.56.1", int port = 10050)
        {
            if (target == null) return false;

            try
            {
                var endpoint = new System.Net.IPEndPoint(System.Net.IPAddress.Parse(host), port);
                await new TargetCoordinateCommandSender(endpoint).SendAsync(target).ConfigureAwait(false);
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TARGET_COMMAND_ERROR] Lock command failed: {ex.Message}");
                return false;
            }
        }

        public Task<bool> SendUnlockCommandAsync(string host = "192.168.56.1", int port = 10050)
        {
            System.Diagnostics.Debug.WriteLine("[TARGET_COMMAND] Kamikaze has no supported safe unlock command; no datagram was sent.");
            return Task.FromResult(false);
        }
    }
}
