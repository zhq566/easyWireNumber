using System;
using System.Collections.Generic;
using System.Linq;

namespace EasyWireNumber
{
    // Alignment core deliberately free of EPLAN types so it can be regression
    // tested outside the host. The form translates real placements to this data.
    internal sealed class ArrangePoint
    {
        internal double ExitDistance;
        internal string Key;
        internal double X, Y;
        // Straight segment the placement currently sits on. A placement may only
        // travel inside this segment; it never jumps to another wire.
        internal WireSegment Segment;
    }

    // A straight, orthogonal segment. Min/Max bound the axis the segment runs
    // along, so they also bound how far a placement may travel on it.
    internal sealed class WireSegment
    {
        internal bool Valid;
        internal bool IsHorizontal;
        internal double Min, Max;

        internal bool Contains(double coordinate, double eps)
        {
            return Valid && coordinate >= Min - eps && coordinate <= Max + eps;
        }
    }

    internal sealed class ArrangeOutcome
    {
        internal string Key;
        internal double X, Y;
        internal bool Move;
        internal string Reason;
    }

    internal static class Arrangement
    {
        internal const string ManualKept = "手动放置，保留";
        internal const string AlreadyAligned = "已对齐";
        internal const string NoSegment = "所属线段不是唯一正交直线，未对齐";
        internal const string MixedGroup = "同组线段方向不一致，未对齐";
        internal const string AmbiguousBaseline = "同组基准并列，未对齐";
        internal const string NoBaseline = "同组没有形成两个点的对齐线，未对齐";
        internal const string Unreachable = "基准位置不在本点所在直线段内，未对齐";
        internal const string Conflict = "目标位置与其他定义点重合，未对齐";

        // Diagonal, zero-length or ambiguous segments are rejected instead of being
        // snapped to the nearest axis.
        internal static WireSegment FromTwoPoints(double x1, double y1, double x2, double y2, double eps)
        {
            bool horizontal = Math.Abs(y1 - y2) <= eps;
            bool vertical = Math.Abs(x1 - x2) <= eps;
            if (horizontal == vertical) return new WireSegment { Valid = false };
            if (horizontal)
                return new WireSegment { Valid = true, IsHorizontal = true, Min = Math.Min(x1, x2), Max = Math.Max(x1, x2) };
            return new WireSegment { Valid = true, IsHorizontal = false, Min = Math.Min(y1, y2), Max = Math.Max(y1, y2) };
        }

        // Parallel horizontal wires line up in a column, so they share X. Parallel
        // vertical wires line up in a row, so they share Y. This is also the axis
        // each placement travels along, which keeps the check against Min/Max valid.
        internal static double BaselineOf(WireSegment segment, ArrangePoint point)
        {
            return segment.IsHorizontal ? point.X : point.Y;
        }

        // Groups are supplied by the caller: all points sharing one device symbol,
        // one exit side and one parallel direction. Group membership is never derived
        // from numbering text or global sheet order.
        internal static ArrangeOutcome[] Align(IEnumerable<IEnumerable<ArrangePoint>> groups, Func<ArrangePoint, bool> isProtected, double eps)
        {
            var results = new List<ArrangeOutcome>();
            foreach (var group in groups)
            {
                var all = group.Where(p => p != null).ToArray();
                if (all.Length == 0) continue;

                var usable = all.Where(p => p.Segment != null && p.Segment.Valid).ToArray();
                foreach (var point in all.Where(p => p.Segment == null || !p.Segment.Valid))
                    results.Add(Keep(point, NoSegment));
                if (usable.Length == 0) continue;

                if (usable.Select(p => p.Segment.IsHorizontal).Distinct().Count() != 1)
                {
                    foreach (var point in usable) results.Add(Keep(point, MixedGroup));
                    continue;
                }

                bool horizontal = usable[0].Segment.IsHorizontal;
                var nearest=usable.OrderBy(p=>p.ExitDistance).ThenBy(p=>p.Key,StringComparer.Ordinal).First();
                double target=BaselineOf(nearest.Segment,nearest);
                var order = usable
                    .OrderBy(p => isProtected != null && isProtected(p) ? 0 : 1)
                    .ThenBy(p => Math.Abs(BaselineOf(p.Segment, p) - target))
                    .ThenBy(p => p.Key, StringComparer.Ordinal)
                    .ToArray();
                var occupied = new HashSet<string>();
                foreach (var point in usable) occupied.Add(Cell(point.X, eps) + "|" + Cell(point.Y, eps));

                foreach (var point in order)
                {
                    if (isProtected != null && isProtected(point))
                    {
                        results.Add(Keep(point, ManualKept));
                        continue;
                    }
                    if (Math.Abs(BaselineOf(point.Segment, point) - target) <= eps)
                    {
                        results.Add(Keep(point, AlreadyAligned));
                        continue;
                    }
                    if (!point.Segment.Contains(target, eps))
                    {
                        results.Add(Keep(point, Unreachable));
                        continue;
                    }

                    double nextX = horizontal ? target : point.X;
                    double nextY = horizontal ? point.Y : target;
                    string nextCell = Cell(nextX, eps) + "|" + Cell(nextY, eps);
                    string hereCell = Cell(point.X, eps) + "|" + Cell(point.Y, eps);
                    if (nextCell != hereCell && occupied.Contains(nextCell))
                    {
                        results.Add(Keep(point, Conflict));
                        continue;
                    }
                    occupied.Remove(hereCell);
                    occupied.Add(nextCell);
                    results.Add(new ArrangeOutcome { Key = point.Key, X = nextX, Y = nextY, Move = true });
                }
            }
            return results.ToArray();
        }

        static ArrangeOutcome Keep(ArrangePoint point, string reason)
        {
            return new ArrangeOutcome { Key = point.Key, X = point.X, Y = point.Y, Reason = reason };
        }
        static double Cell(double value, double eps) { return Math.Round(value / eps); }
    }
}
