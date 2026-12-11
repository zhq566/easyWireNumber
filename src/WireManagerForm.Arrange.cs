using System;
using System.Collections.Generic;
using System.Linq;
using Eplan.EplApi.Base;
using Eplan.EplApi.DataModel;
using Eplan.EplApi.HEServices;

namespace EasyWireNumber
{
    internal sealed partial class WireManagerForm
    {
        // EPLAN property 31046: "manually set". The host's own designate/realign/
        // format actions exclude points carrying it, so they are never moved here.
        const int ManualPlacement = 31046;
        // Drawing units are millimetres; one hundredth of a millimetre absorbs
        // rounding without merging genuinely different grid rows.
        const double ArrangeEps = 0.01;

        sealed class ArrangeTarget
        {
            internal ConnectionDefinitionPoint Point;
            internal WireSegment Segment;
            internal ArrangePoint Model;
            internal Function Device;
            internal string Group;
            internal string GroupReason;
            internal bool Protected;
        }

        bool TryReadManual(ConnectionDefinitionPoint point, out bool manual)
        {
            manual = false;
            try
            {
                var value = point.Properties[ManualPlacement];
                if (ReferenceEquals(value, null) || value.IsEmpty) return true;
                manual = value.ToBool();
                return true;
            }
            catch (Exception) { return false; }
        }

        // A point is only moved along the unique straight segment it already sits
        // on. Diagonal, T-node and ambiguous geometry is rejected, never snapped.
        static WireSegment DetectSegment(ConnectionDefinitionPoint point)
        {
            var invalid = new WireSegment { Valid = false };
            var graphical = point.GraphicalConnections;
            if (graphical == null || graphical.Length == 0) return invalid;

            WireSegment found = null;
            var location = point.Location;
            foreach (var wire in graphical)
            {
                var a = wire.StartSymbolRef; var b = wire.EndSymbolRef;
                var ap = wire.StartConnectionPoint; var bp = wire.EndConnectionPoint;
                if (a == null || b == null || ap == null || bp == null) return invalid;
                double ax = a.Location.X + ap.Location.X, ay = a.Location.Y + ap.Location.Y;
                double bx = b.Location.X + bp.Location.X, by = b.Location.Y + bp.Location.Y;
                bool horizontal = Math.Abs(ay - by) <= ArrangeEps;
                bool vertical = Math.Abs(ax - bx) <= ArrangeEps;
                if (horizontal == vertical) return invalid;
                if (horizontal)
                {
                    if (Math.Abs(location.Y - ay) > ArrangeEps) return invalid;
                    if (location.X < Math.Min(ax, bx) - ArrangeEps || location.X > Math.Max(ax, bx) + ArrangeEps) return invalid;
                }
                else
                {
                    if (Math.Abs(location.X - ax) > ArrangeEps) return invalid;
                    if (location.Y < Math.Min(ay, by) - ArrangeEps || location.Y > Math.Max(ay, by) + ArrangeEps) return invalid;
                }
                var next = Arrangement.FromTwoPoints(ax, ay, bx, by, ArrangeEps);
                if (!next.Valid) return invalid;
                if (found != null && found.IsHorizontal != next.IsHorizontal) return invalid;
                found = next;
            }
            return found ?? invalid;
        }

        // The exit device is the source of the definition point's unique connection.
        // This is what makes a device exit win over plain sheet order: everything
        // leaving one device belongs to one group and shares one alignment line.
        static Function ExitDevice(ConnectionDefinitionPoint point, WireSegment segment, out double distance,out int side,out string reason)
        {
            reason = null;distance=double.PositiveInfinity;side=0;
            try
            {
                var connections = point.Connections;
                if (connections == null || connections.Length != 1)
                {
                    reason = "定义点没有唯一对应一条连接，未对齐";
                    return null;
                }
                var connection = connections[0];
                if (connection == null)
                {
                    reason = "定义点对应的连接无效，未对齐";
                    return null;
                }
                Function device=null;var pos=point.Location;
                foreach(var end in new[]{Tuple.Create(connection.StartSymbolReference,connection.StartSymbolConnPoint),Tuple.Create(connection.EndSymbolReference,connection.EndSymbolConnPoint)}){
                    var f=end.Item1 as Function;var pin=end.Item2;
                    if(f==null||pin==null||!f.IsPlaced||!point.Page.Equals(f.Page)||string.IsNullOrWhiteSpace(f.Name))continue;
                    double x=f.Location.X+pin.Location.X,y=f.Location.Y+pin.Location.Y;
                    double axis=segment.IsHorizontal?x:y,delta=segment.IsHorizontal?pos.X-x:pos.Y-y;
                    if(Math.Abs(segment.IsHorizontal?pos.Y-y:pos.X-x)>ArrangeEps||!segment.Contains(axis,ArrangeEps)||Math.Abs(delta)<=ArrangeEps)continue;
                    // Prefer the logical outgoing device on this segment. Distance ranks
                    // points within its exit group, not competing devices on this wire.
                    distance=Math.Abs(delta);side=Math.Sign(delta);device=f;break;
                }
                if (device == null || string.IsNullOrWhiteSpace(device.Name))
                {
                    reason = "连接两端没有可识别的设备符号，未对齐";
                    return null;
                }
                return device;
            }
            catch (Exception)
            {
                reason = "读取连接端点失败，未对齐";
                return null;
            }
        }

        // Group by device + direction + exit side. Never by numbering text or sheet
        // order. Points on different parallel wires still group together, so an
        // already shared column or row becomes the baseline for the rest.
        static string GroupKey(Function device, WireSegment segment, ConnectionDefinitionPoint point)
        {
            if (device == null || segment == null || !segment.Valid) return null;
            double side = segment.IsHorizontal
                ? (point.Location.X < device.Location.X ? -1 : 1)
                : (point.Location.Y < device.Location.Y ? -1 : 1);
            return device.ToStringIdentifier() + "|" + (segment.IsHorizontal ? "H" : "V") + "|" + side;
        }

        IEnumerable<Page> SelectedPagesOrOpen()
        {
            var selection = LiveSelection();
            var pages = selection.GetSelectedPages();
            if (pages != null && pages.Length > 0) return pages;
            var open = selection.OpenedPages;
            return open != null && open.Length == 1 ? open : new Page[0];
        }

        void AlignExisting()
        {
            VerifyActiveProject();
            var wanted=SelectedPagesOrOpen().Where(p=>p.IsValid && p.Project.Equals(project)).Distinct().ToArray();
            if(wanted.Length==0){status.Text="请先选择要对齐的图纸页。";return;}
            var after=Points(wanted).ToArray();
            var optimization = OptimizeBends(after, after);
            after = Points(wanted).ToArray();
            var targets = BuildArrangeTargets(after);
            var protectedCount = targets.Count(t => t.Protected);
            // Manual points join their device group so they anchor the baseline, but
            // the planner is told they are protected and leaves them untouched.
            var groups = targets.Where(t => t.Group != null).GroupBy(t => t.Group).Select(g => g.Select(t => t.Model).ToArray()).ToArray();
            var protectedKeys = new HashSet<string>(targets.Where(t => t.Protected).Select(t => t.Model.Key));
            var outcomes = Arrangement.Align(groups, p => protectedKeys.Contains(p.Key), ArrangeEps);
            var byKey = targets.ToDictionary(t => t.Model.Key);

            int moved = 0;
            using (var manager = new UndoManager()) using (var undo = manager.CreateUndoStep())
            using (var transaction = new TransactionManager().CreateTransaction())
            {
                undo.SetUndoDescription("线号管理器：按设备出线对齐");
                try
                {
                    foreach (var outcome in outcomes.Where(o => o.Move))
                    {
                        var point = byKey[outcome.Key].Point;
                        if (!point.IsValid || !point.IsPlaced) throw new InvalidOperationException("定义点在排列前失效：" + outcome.Key);
                        // Re-read right before writing; a stale flag must never move a
                        // protected point.
                        if (!TryReadManual(point, out bool manual)) throw new InvalidOperationException("定义点「手动放置」状态无法读取，未移动：" + outcome.Key);
                        if (manual) throw new InvalidOperationException("定义点已标记为手动放置，未移动：" + outcome.Key);
                        point.SmartLock();
                        var original=WireIdentity(point);
                        var model=byKey[outcome.Key].Model;
                        var live=DetectSegment(point);
                        if(!live.Valid||live.IsHorizontal!=model.Segment.IsHorizontal||Math.Abs(point.Location.X-model.X)>ArrangeEps||Math.Abs(point.Location.Y-model.Y)>ArrangeEps||!live.Contains(live.IsHorizontal?outcome.X:outcome.Y,ArrangeEps))throw new InvalidOperationException("原线段或定义点位置已变化，取消对齐："+outcome.Key);
                        point.Location = new PointD(outcome.X, outcome.Y);
                        if(!point.IsValid||!point.IsPlaced||!DetectSegment(point).Valid||Math.Abs(point.Location.X-outcome.X)>ArrangeEps||Math.Abs(point.Location.Y-outcome.Y)>ArrangeEps||!original.SequenceEqual(WireIdentity(point)))throw new InvalidOperationException("移动后无法确认原连接、端点和线号保持不变，本批对齐已中止："+outcome.Key);
                        moved++;
                    }
                    transaction.Commit();
                }
                catch { transaction.Abort(); throw; }
            }

            var reasons = new List<string>();
            foreach (var outcome in outcomes.Where(o => !o.Move && o.Reason != Arrangement.AlreadyAligned && o.Reason != Arrangement.ManualKept))
                reasons.Add(Label(outcome.Key, byKey) + "：" + outcome.Reason);
            foreach (var target in targets.Where(t => t.Group == null && !t.Protected))
                reasons.Add(Label(target.Model.Key, byKey) + "：" + target.GroupReason);
            var text = "按设备出线移动 " + moved + " 个，手动保护 " + protectedCount + " 个" + optimization + "。";
            if (reasons.Count > 0)
                text += " 未对齐 " + reasons.Count + " 项：" + string.Join("；", reasons.Take(6).ToArray()) + (reasons.Count > 6 ? " 等。" : "。");
            text += " 已重新读取预览。";
            LoadScope(Points(wanted));
            status.Text = text;
            if(reasons.Count>0)statusDetails="按设备出线移动 "+moved+" 个，手动保护 "+protectedCount+" 个"+optimization+"。未对齐 "+reasons.Count+" 项：\r\n"+string.Join("\r\n",reasons);
        }

        static string[] WireIdentity(ConnectionDefinitionPoint p)
        {
            var links=p.Connections;
            if(links==null||links.Length!=1)throw new InvalidOperationException("无法确认唯一的原连接："+p.ToStringIdentifier());
            var c=links[0];
            if(c.StartSymbolReference==null||c.EndSymbolReference==null||c.StartSymbolConnPoint==null||c.EndSymbolConnPoint==null)throw new InvalidOperationException("无法确认原连接端点："+p.ToStringIdentifier());
            return new[]{p.ToStringIdentifier(),p.Page.ToStringIdentifier(),c.ToStringIdentifier(),c.StartSymbolReference.ToStringIdentifier(),c.StartSymbolConnPoint.Index.ToString(),c.EndSymbolReference.ToStringIdentifier(),c.EndSymbolConnPoint.Index.ToString(),OptionalText(p.Properties[31011])};
        }

        static string Label(string key, Dictionary<string, ArrangeTarget> byKey)
        {
            ArrangeTarget target;
            if (!byKey.TryGetValue(key, out target)) return key;
            var device = target.Device == null ? "" : target.Point.Page.Name + " " + target.Device.Name;
            var number = OptionalText(target.Point.Properties.CDP_CON_DESIGNATION);
            return (device + (string.IsNullOrWhiteSpace(number) ? "" : " " + number)).Trim();
        }

        ArrangeTarget[] BuildArrangeTargets(IEnumerable<ConnectionDefinitionPoint> points)
        {
            var list = new List<ArrangeTarget>();
            foreach (var point in points)
            {
                bool manual;
                if (!TryReadManual(point, out manual)) throw new InvalidOperationException("定义点「手动放置」状态无法读取：" + point.ToStringIdentifier());
                var segment = DetectSegment(point);
                var model = new ArrangePoint { Key = point.ToStringIdentifier(), X = point.Location.X, Y = point.Location.Y, Segment = segment };
                Function device = null;
                string group = null;
                string reason = Arrangement.NoSegment;
                // A protected point still needs a group: it anchors the baseline for
                // the others. It is never moved because the planner treats it as such.
                if (segment.Valid)
                {
                    int side; device = ExitDevice(point,segment,out model.ExitDistance,out side,out reason);
                    if (device != null) {
                        var tag=OptionalText(device.Properties[20006]);
                        if(string.IsNullOrWhiteSpace(tag))reason="设备完整标识为空，未对齐";
                        else {group=point.Page.ToStringIdentifier()+"|"+tag+"|"+(segment.IsHorizontal?"H":"V")+side;reason=null;}
                    }
                }
                list.Add(new ArrangeTarget
                {
                    Point = point,
                    Segment = segment,
                    Model = model,
                    Device = device,
                    Group = group,
                    GroupReason = reason,
                    Protected = manual
                });
            }
            return list.ToArray();
        }
    }
}
