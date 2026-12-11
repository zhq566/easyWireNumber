using System;
using System.Linq;
using System.Collections.Generic;
using Eplan.EplApi.Base;
using Eplan.EplApi.DataModel;
using Eplan.EplApi.HEServices;

namespace EasyWireNumber {
 internal sealed partial class WireManagerForm {
  sealed class BendEdge {
   internal string A,B,Key;
   internal WireSegment Segment;
   internal double Fixed;
   internal bool Covers(PointD p){return Math.Abs((Segment.IsHorizontal?p.Y:p.X)-Fixed)<=ArrangeEps && Segment.Contains(Segment.IsHorizontal?p.X:p.Y,ArrangeEps);}
  }
  static BendEdge BendGeometry(SymbolReference.GraphicalConnection g){
   var a=g.StartSymbolRef;var b=g.EndSymbolRef;var ap=g.StartConnectionPoint;var bp=g.EndConnectionPoint;
   if(a==null||b==null||ap==null||bp==null)return null;
   double x=a.Location.X+ap.Location.X,y=a.Location.Y+ap.Location.Y,u=b.Location.X+bp.Location.X,v=b.Location.Y+bp.Location.Y;
   var s=Arrangement.FromTwoPoints(x,y,u,v,ArrangeEps);if(!s.Valid)return null;
   string ai=a.ToStringIdentifier(),bi=b.ToStringIdentifier(),ak=ai+":"+ap.Index,bk=bi+":"+bp.Index;
   return new BendEdge{A=ai,B=bi,Key=string.CompareOrdinal(ak,bk)<0?ak+"|"+bk:bk+"|"+ak,Segment=s,Fixed=s.IsHorizontal?y:x};
  }
  static BendEdge LongerBend(ConnectionDefinitionPoint p,IEnumerable<ConnectionDefinitionPoint> pagePoints){
   var links=p.Connections;var attached=p.GraphicalConnections;
   if(links==null||links.Length!=1||attached==null||attached.Length!=1)return null;
   var current=BendGeometry(attached[0]);if(current==null||!current.Covers(p.Location))return null;
   var c=links[0];if(c.SubConnections!=null&&c.SubConnections.Length>0)return null;
   var start=c.StartSymbolReference;var end=c.EndSymbolReference;if(start==null||end==null)return null;
   var refs=(c.SymbolReferences??new SymbolReference[0]).Concat(new[]{start,end}).Distinct().ToArray();
   if(refs.Any(r=>r==null||!r.IsPlaced||!p.Page.Equals(r.Page)))return null;
   var ids=new HashSet<string>(refs.Select(r=>r.ToStringIdentifier()));var edges=new Dictionary<string,BendEdge>();
   foreach(var r in refs)foreach(var g in r.GraphicalConnections??new SymbolReference.GraphicalConnection[0]){
    if(g.StartSymbolRef==null||g.EndSymbolRef==null)return null;
    if(!ids.Contains(g.StartSymbolRef.ToStringIdentifier())||!ids.Contains(g.EndSymbolRef.ToStringIdentifier()))continue;
    var e=BendGeometry(g);if(e==null)return null;edges[e.Key]=e;
   }
   if(!edges.ContainsKey(current.Key))return null;
   // Require one unbranched path and visit every candidate; reject loops and disconnected components.
   var path=new List<BendEdge>();string node=start.ToStringIdentifier(),last=end.ToStringIdentifier();var visited=new HashSet<string>();
   while(node!=last){if(!visited.Add(node))return null;var next=edges.Values.Where(e=>(e.A==node||e.B==node)&&!path.Contains(e)).ToArray();if(next.Length!=1)return null;path.Add(next[0]);node=next[0].A==node?next[0].B:next[0].A;}
   if(path.Count!=edges.Count||!path.Any(e=>e.Segment.IsHorizontal!=current.Segment.IsHorizontal))return null;
   double old=current.Segment.Max-current.Segment.Min;
   var candidates=path.Where(e=>e.Segment.Max-e.Segment.Min>=old*1.5 && e.Segment.Max-e.Segment.Min>=old+2 && !pagePoints.Any(q=>!q.Equals(p)&&e.Covers(q.Location))).OrderByDescending(e=>e.Segment.Max-e.Segment.Min).ToArray();
   return candidates.Length==0 || (candidates.Length>1 && Math.Abs((candidates[0].Segment.Max-candidates[0].Segment.Min)-(candidates[1].Segment.Max-candidates[1].Segment.Min))<=ArrangeEps)?null:candidates[0];
  }
  string OptimizeBends(ConnectionDefinitionPoint[] candidates,ConnectionDefinitionPoint[] all){
   int moved=0,failed=0;var byPage=all.ToLookup(q=>q.Page.ToStringIdentifier());
   using(var manager=new UndoManager())using(var undo=manager.CreateUndoStep()){
    undo.SetUndoDescription("线号管理器：优化定义点位置");
    foreach(var p in candidates){try{
     if(!TryReadManual(p,out bool manual)||manual)continue;
     var e=LongerBend(p,byPage[p.Page.ToStringIdentifier()]);if(e==null)continue;
     using(var tx=new TransactionManager().CreateTransaction()){try{
      p.SmartLock();if(!TryReadManual(p,out manual)||manual){tx.Abort();continue;}
      var original=WireIdentity(p);double mid=(e.Segment.Min+e.Segment.Max)/2;
      p.Location=e.Segment.IsHorizontal?new PointD(mid,e.Fixed):new PointD(e.Fixed,mid);
      var live=p.GraphicalConnections;if(live==null||live.Length!=1||BendGeometry(live[0])?.Key!=e.Key||!e.Covers(p.Location)||!original.SequenceEqual(WireIdentity(p)))throw new InvalidOperationException("无法确认目标线段或原连接");
      if(!TryReadManual(p,out manual)||manual)throw new InvalidOperationException("移动后手动放置状态发生变化");
      tx.Commit();moved++;
     }catch{tx.Abort();throw;}}
    }catch(Exception){failed++;}}
   }
   return "；移至较长线段 "+moved+" 个"+(failed==0?"":"；优化未通过检查 "+failed+" 个");
  }
 }
}
