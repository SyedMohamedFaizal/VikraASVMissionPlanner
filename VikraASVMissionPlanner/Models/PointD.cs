namespace VikraASVMissionPlanner
{
    internal struct PointD
    {
        public double X;
        public double Y;
        public PointD(double x, double y) { X = x; Y = y; }
        public override string ToString() => $"({X:F2}, {Y:F2})";
    }
}
