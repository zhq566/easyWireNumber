using System;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Windows.Forms;
using Eplan.EplApi.DataModel;
using Eplan.EplApi.HEServices;
using Eplan.EplApi.ApplicationFramework;

namespace EasyWireNumber
{
    internal sealed partial class WireManagerForm
    {
        const string NativeSwapAction="XCMSwapSourceTargetAction";
        static string PinKey(SymbolReference symbol, PinBase pin)
        {
            if(symbol==null || pin==null) throw new InvalidOperationException("无法读取真实端点和引脚。");
            return symbol.ToStringIdentifier()+":"+pin.Index;
        }
        void SwapSelectedConnections()
        {
            var points=SelectedStylePoints();
            if(points.Length==0){status.Text="请在主表选中要交换方向的连接。";return;}
            VerifyActiveProject();
            if(points.Any(p=>!p.IsValid || !p.Project.Equals(project)))throw new InvalidOperationException("定义点已失效或项目已改变。");
            if(points.Select(p=>p.Page.ToStringIdentifier()).Distinct().Count()!=1)throw new InvalidOperationException("请只选同一页的连接；未执行交换。");
            var action=new ActionManager().FindAction(NativeSwapAction,true);
            if(action==null)throw new InvalidOperationException("宿主没有注册交换源和目标动作，未执行交换。");
            var before=new EndpointIndex(project,points);
            var ends=new Dictionary<ConnectionDefinitionPoint,string[]>();
            var ids=new StringCollection();
            foreach(var p in points){
                var c=before.Unique(p);
                if(c==null || c.ConnectionDefPoints.Distinct().Count()!=1 || p.KindOfWire==Connection.Enums.KindOfWire.Cable)throw new InvalidOperationException("仅支持一个定义点唯一对应一条非电缆连接；未执行交换。");
                string a=PinKey(c.StartSymbolReference,c.StartPin),b=PinKey(c.EndSymbolReference,c.EndPin);
                if(a==b)throw new InvalidOperationException("两端为同一对象和引脚，无法验证方向。");
                ends.Add(p,new[]{a,b});
                var parts=p.ToStringIdentifier().Split('/');if(parts.Length!=4)throw new InvalidOperationException("无法解析定义点标识，未执行交换。");
                ids.Add(string.Join("/",parts.Skip(1)));
            }
            var wanted=new HashSet<string>(points.Select(p=>p.ToStringIdentifier()));
            bool MatchesSelection(SelectionSet set) {
                var actual=set.Selection??new StorableObject[0];
                return actual.Length==wanted.Count && actual.All(o=>o is ConnectionDefinitionPoint) && wanted.SetEquals(actual.Select(o=>o.ToStringIdentifier()));
            }
            SelectionSet ReadSet() => new SelectionSet{LockProjectByDefault=false,LockSelectionByDefault=false};
            bool MatchesDocument(SelectionSet set) => set.Document!=null && points[0].Page.Equals(set.CurrentlyEdited) && points[0].Page.Equals(set.Document);
            var initial=ReadSet();
            bool reuse=MatchesDocument(initial) && MatchesSelection(initial);
            try {
            if(!reuse) {
                var edit=new Edit();edit.OpenPageWithPlacement(points[0]);
                if(points.Length>1)edit.SelectObjects(project.ProjectFullName,ids,true);
            }
            VerifyActiveProject();
            var finalSet=ReadSet();
            if((reuse && !MatchesDocument(finalSet)) || !MatchesSelection(finalSet))throw new InvalidOperationException("图纸选区与主表不完全一致，未执行交换。");
            // The native action owns its update and undo boundary. Never replay or retry it automatically.
            try{
                if(!action.Execute(new ActionCallingContext()))throw new InvalidOperationException("原生命令未报告成功。");
                VerifyActiveProject();
                var after=new EndpointIndex(project,points);
                var labels=new Dictionary<ConnectionDefinitionPoint,(string Source,string Target,bool Empty)>();
                foreach(var p in points){var c=after.Unique(p);var e=ends[p];
                    if(c==null || c.ConnectionDefPoints.Distinct().Count()!=1 || PinKey(c.StartSymbolReference,c.StartPin)!=e[1] || PinKey(c.EndSymbolReference,c.EndPin)!=e[0])throw new InvalidOperationException("未能证实定义点 "+p.ToStringIdentifier()+" 的真实端点反转。");
                    string a,b;bool empty=after.Display(p,out a,out b);labels.Add(p,(a,b,empty));}
                foreach(DataGridViewRow row in grid.Rows){var s=row.Tag as Snapshot;if(s!=null && labels.TryGetValue(s.Point,out var label)){row.Cells["源"].Value=label.Source;row.Cells["目标"].Value=label.Target;MarkEmptyPin(row,label.Empty);}}
            }catch(Exception ex){throw new InvalidOperationException("已尝试执行 EPLAN 原生命令；请核对图纸，不要重复点击。插件没有自动撤销。\r\n"+ex.Message,ex);}
            FilterRows();
            status.Text="已由 EPLAN 交换并核对 "+points.Length+" 条连接；"+(reuse?"沿用图纸选区":"已定位图纸")+"，其他预览未提交。";
            } finally {
                if (!Disposing && !IsDisposed && Visible) {
                    if (!ContainsFocus) Activate();
                    if (grid.CanFocus) grid.Focus();
                }
            }
        }
    }
}
