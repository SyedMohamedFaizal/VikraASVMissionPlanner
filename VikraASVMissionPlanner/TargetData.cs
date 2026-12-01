using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace VikraASVMissionPlanner
{
    public class TargetData
    {
        public int PixelX { get; set; }

        public int PixelY { get; set; }

        public int XCoordinate { get; set; }

        public int YCoordinate { get; set; }

        public int Width { get; set; }

        public int Height { get; set; }

        public int FrameWidth { get; set; }

        public int FrameHeight { get; set; }

        public bool HasWorldCoordinates { get; set; } = true;

        public DateTime? LastReceivedUtc { get; set; }
    }
}
