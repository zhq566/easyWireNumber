using System;
using Eplan.EplApi.Base;
using Eplan.EplApi.DataModel.Graphics;
using System.Linq;
using System.Windows.Forms;
using Eplan.EplApi.DataModel;
using Eplan.EplApi.DataModel.MasterData;

namespace EasyWireNumber
{
    internal sealed partial class WireManagerForm
    {
        sealed class StyleChange { internal ConnectionDefinitionPoint Point; internal string Original,Symbol,Library; internal int Variant; internal bool Local; }
        static bool SameStyle(StyleChange a,StyleChange b) {return a.Original==b.Original && a.Symbol==b.Symbol && a.Library==b.Library && a.Variant==b.Variant && a.Local==b.Local;}
        ConnectionDefinitionPoint[] SelectedStylePoints() {grid.EndEdit();return grid.SelectedRows.Cast<DataGridViewRow>().Where(r=>r.Visible && r.Tag is Snapshot).Select(r=>((Snapshot)r.Tag).Point).Distinct().ToArray();}
        static StyleChange CaptureStyle(ConnectionDefinitionPoint p)
        {
            var variant=p.SymbolVariant;
            return new StyleChange {Point=p,Original=p.PropertyPlacementsSchemas.Selected?.Name,Symbol=variant.SymbolName,Library=variant.SymbolLibraryName,Variant=variant.VariantNr,Local=p.UseLocalPropertyPlacements};
        }
        static bool? VerticalWire(ConnectionDefinitionPoint p)
        {
            const double eps=0.01;
            bool? axis=null; var pos=p.Location;
            foreach(var g in p.GraphicalConnections??new SymbolReference.GraphicalConnection[0]) {
                var a=g.StartSymbolRef;var b=g.EndSymbolRef;var ap=g.StartConnectionPoint;var bp=g.EndConnectionPoint;
                if(a==null||b==null||ap==null||bp==null)return null;
                double ax=a.Location.X+ap.Location.X,ay=a.Location.Y+ap.Location.Y;
                double bx=b.Location.X+bp.Location.X,by=b.Location.Y+bp.Location.Y;
                if(pos.X<Math.Min(ax,bx)-eps||pos.X>Math.Max(ax,bx)+eps||pos.Y<Math.Min(ay,by)-eps||pos.Y>Math.Max(ay,by)+eps)continue;
                bool h=Math.Abs(ay-by)<=eps,v=Math.Abs(ax-bx)<=eps;
                if(h==v||(axis.HasValue&&axis.Value!=v))return null;
                axis=v;
            }
            return axis;
        }
        // Local text anchors measured from the two approved CDPNG variant 0 examples.
        static PointD ExampleAnchor(int id,bool vertical)
        {
            switch(id){
                case 31011:return vertical?new PointD(-0.120079117814129,0):new PointD(0.0831134647465461,0.0678099833179715);
                case 31004:return vertical?new PointD(0.0731398489769504,-1.24337743260827):new PointD(-0.794898328966326,-0.112602705883631);
                case 31007:return vertical?new PointD(0.0914248112212022,0.460778281277968):new PointD(0.599347408392427,-0.140420692541738);
                default:throw new ArgumentOutOfRangeException("id");
            }
        }
        static void ClearLocalDisplay(ConnectionDefinitionPoint p)
        {
            p.UseLocalPropertyPlacements=true;
            if(!p.UseLocalPropertyPlacements)throw new InvalidOperationException("无法建立实例排列。");
            foreach(var t in p.PropertyPlacements.Reverse().ToArray())if(t.IsDocked)t.UndockText();
            foreach(var t in p.PropertyPlacements.Reverse().ToArray())t.Remove();
            if(p.PropertyPlacements.Any())throw new InvalidOperationException("旧显示项未完全移除。");
        }
        static string[] WireValues(ConnectionDefinitionPoint p) {return new[]{31011,31002,31003,31004,31007}.Select(id=>OptionalText(p.Properties[id])).ToArray();}
        static void CreateDirectionLayout(ConnectionDefinitionPoint p,bool vertical)
        {
            ClearLocalDisplay(p);
            var number=EnsureDisplayed(p,31011);var master=EnsureDisplayed(p,31004);var child=EnsureDisplayed(p,31007);
            foreach(var t in new[]{child,master,number})if(t.IsDocked)t.UndockText();
            // PropertyPlacement coordinates are offsets from the owning symbol, not page coordinates.
            number.Location=ExampleAnchor(31011,vertical);
            master.Location=ExampleAnchor(31004,vertical);
            number.Justification=TextBase.JustificationType.BaseLineCenter;
            master.Justification=TextBase.JustificationType.TopCenter;
            child.Justification=TextBase.JustificationType.TopLeft;
            foreach(var t in new[]{number,master,child})t.Rotation=vertical?Math.PI/2:0;
            child.Location=ExampleAnchor(31007,vertical);
        }
        static void TraceStyle(string stage,ConnectionDefinitionPoint p,bool? vertical,string detail="")
        {
            try {
                var dir=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EasyWireNumber");
                System.IO.Directory.CreateDirectory(dir);
                string texts=string.Join(";",p.PropertyPlacements.Select(t=>string.Format(System.Globalization.CultureInfo.InvariantCulture,"{0}[{1}] angle={2:R} xy={3:R},{4:R} vis={5} dock={6}",t.DisplayedProperty.AsInt,t.DisplayedProperty.Index,t.Rotation,t.Location.X,t.Location.Y,t.IsSetAsVisible,t.IsDocked)));
                System.IO.File.AppendAllText(System.IO.Path.Combine(dir,"style-trace.log"),DateTime.UtcNow.ToString("o")+" "+stage+" build="+typeof(WireManagerForm).Module.ModuleVersionId+" dll="+typeof(WireManagerForm).Assembly.Location+" point="+p.ToStringIdentifier()+" vertical="+vertical+" scheme="+p.PropertyPlacementsSchemas.Selected?.Name+" local="+p.UseLocalPropertyPlacements+" "+texts+" "+detail+Environment.NewLine);
            } catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex.Message);}
        }
        void SetStyleLocked(StyleChange before,bool vertical)
        {
            var p=before.Point;var current=CaptureStyle(p);
            if(!SameStyle(current,before)||p.KindOfWire==Connection.Enums.KindOfWire.Cable)throw new InvalidOperationException("符号或排列已变化，请重新读取。");
            if(VerticalWire(p)!=vertical)throw new InvalidOperationException("导线方向已变化，请重新读取。");
            var values=WireValues(p);
            if(current.Symbol!="CDPNG" || !string.Equals(current.Library,"SPECIAL",StringComparison.OrdinalIgnoreCase)) {
                var lib=project.SymbolLibraries.FirstOrDefault(l=>string.Equals(l.Name,"SPECIAL",StringComparison.OrdinalIgnoreCase));
                if(lib==null)throw new InvalidOperationException("项目缺少 SPECIAL 符号库，无法应用线号样式。");
                p.SymbolVariant=new SymbolVariant(new Symbol(lib,"CDPNG"),0);
            }
            {
                string name=vertical?"竖向":"横向";
                CreateDirectionLayout(p,vertical);
                foreach(var t in p.PropertyPlacements){
                    int id=t.DisplayedProperty.AsInt;
                    short? color=naming.TextInk(id);
                    if(t.DisplayedProperty.Index==0 && color.HasValue && t.TextColorId!=color.Value)t.TextColorId=color.Value;
                    double? height=naming.TextHeight(id);
                    if(t.DisplayedProperty.Index==0 && height.HasValue && Math.Abs(t.Height-height.Value)>0.0001)t.Height=height.Value;
                }
                // Both examples are undocked; neither uses a calculated text-width offset.
                TraceStyle("local",p,vertical);
                var after=p.PropertyPlacements.ToArray();
                double angle=vertical?Math.PI/2:0;
                foreach(int id in new[]{31011,31004,31007}){
                    var placed=after.SingleOrDefault(t=>t.DisplayedProperty.AsInt==id && t.DisplayedProperty.Index==0);
                    var expected=ExampleAnchor(id,vertical);
                    double x=expected.X,y=expected.Y;
                    if(placed==null || placed.IsDocked || placed.IsSetAsVisible!=Placement.Visibility.Visible || !(Math.Abs(Math.IEEERemainder(placed.Rotation-angle,2*Math.PI))<=0.01 && Math.Abs(placed.Location.X-x)<=0.01 && Math.Abs(placed.Location.Y-y)<=0.01))
                        throw new InvalidOperationException("定义点 "+p.ToStringIdentifier()+" 的"+name+"排列未生效（属性 "+id+"），本次修改已取消。");
                }
                if(after.Length!=3 || !values.SequenceEqual(WireValues(p)))throw new InvalidOperationException("显示项或连接属性值校验失败，本次修改已取消。");
            }
        }
        void ApplyStylesOnly()
        {
            var rows=SelectedStylePoints().Select(CaptureStyle).ToArray();
            if(rows.Length==0){status.Text="请在主表中选中要修改样式的行。";return;}
            {
                var entries=rows.Select(r=>new {Row=r,Vertical=VerticalWire(r.Point)}).ToArray();
                foreach(var e in entries)TraceStyle("before",e.Row.Point,e.Vertical);
                var targets=entries.Where(e=>e.Vertical.HasValue).ToArray();
                string skipped=string.Join("；",entries.Where(e=>!e.Vertical.HasValue).Select(e=>"线号："+OptionalText(e.Row.Point.Properties.CONNECTION_DESIGNATION)+"，连接点无法确认横竖"));
                if(targets.Length==0){status.Text=skipped;return;}
                int changes=0;
                using(var step=new LockingStep())using(var manager=new UndoManager())using(var undo=manager.CreateUndoStep())using(var tx=new TransactionManager().CreateTransaction()) {
                    undo.SetUndoDescription("线号管理器：修改选中样式");
                    try {foreach(var e in targets)e.Row.Point.SmartLock();
                        foreach(var e in targets){SetStyleLocked(e.Row,e.Vertical.Value);changes++;}
                        tx.Commit();}catch(Exception ex){tx.Abort();foreach(var e in targets)TraceStyle("rollback",e.Row.Point,e.Vertical,ex.Message);throw;}}
                foreach(var e in targets)TraceStyle("committed",e.Row.Point,e.Vertical);
                int verticalCount=targets.Count(e=>e.Vertical.Value);
                status.Text="已自动排列：横向 "+(changes-verticalCount)+" 行，竖向 "+verticalCount+" 行；线号预览未提交。"+skipped;
            }
        }
        static bool BuiltInDefault(SymbolReference.PropertyPlacementsSchema s){return s!=null && !s.IsCustom && s.ID==0;}
        static Eplan.EplApi.DataModel.Graphics.PropertyPlacement EnsureDisplayed(ConnectionDefinitionPoint p,int id)
        {
            var matches=p.PropertyPlacements.Where(t=>t.DisplayedProperty.AsInt==id && t.DisplayedProperty.Index==0).ToArray();
            if(matches.Length>1)throw new InvalidOperationException("默认排列中属性重复："+id);
            var text=matches.FirstOrDefault();
            if(text==null){text=new Eplan.EplApi.DataModel.Graphics.PropertyPlacement();text.Create(p,(Properties.ConnectionDefinitionPoint)id);}
            text.IsSetAsVisible=Placement.Visibility.Visible;
            return text;
        }
        void ResetSelectedStyles()
        {
            var targets=SelectedStylePoints().Select(CaptureStyle).ToArray();
            if(targets.Length==0){status.Text="请选中要还原默认样式的行。";return;}
            if(MessageBox.Show(this,"将把 "+targets.Length+" 个选中定义点切换为 SPECIAL 308 / CDP，并采用该符号的默认排列、文字颜色和文字大小。原自定义排列不会保留，不修改线号。继续？",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            int changed=0;
            using(var step=new LockingStep())using(var manager=new UndoManager())using(var undo=manager.CreateUndoStep())using(var tx=new TransactionManager().CreateTransaction()) {
                undo.SetUndoDescription("线号管理器：还原默认样式");
                try {
                    foreach(var r in targets)r.Point.SmartLock();
                    var lib=project.SymbolLibraries.FirstOrDefault(l=>string.Equals(l.Name,"SPECIAL",StringComparison.OrdinalIgnoreCase));
                    if(lib==null)throw new InvalidOperationException("缺少 SPECIAL 符号库，无法还原 308 / CDP。");
                    var symbol=new Symbol(lib,308);
                    if(!symbol.IsValid || !string.Equals(symbol.Name,"CDP",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("SPECIAL 中的 308 不是有效 CDP，已停止还原。");
                    foreach(var r in targets){
                        var p=r.Point;
                        if(p.KindOfWire==Connection.Enums.KindOfWire.Cable || !SameStyle(r,CaptureStyle(p)))throw new InvalidOperationException("定义点已变化，请重新读取。");
                        var values=WireValues(p);
                        ClearLocalDisplay(p);
                        if(r.Symbol!="CDP" || !string.Equals(r.Library,"SPECIAL",StringComparison.OrdinalIgnoreCase))
                            p.SymbolVariant=new SymbolVariant(symbol,0);
                        var matches=p.PropertyPlacementsSchemas.All.Where(BuiltInDefault).ToArray();
                        if(matches.Length!=1)throw new InvalidOperationException("定义点 "+p.ToStringIdentifier()+" 无法确认唯一的 EPLAN 内置默认排列。");
                        p.PropertyPlacementsSchemas.Selected=matches[0];
                        if(!BuiltInDefault(p.PropertyPlacementsSchemas.Selected))throw new InvalidOperationException("定义点未切换至 EPLAN 内置默认排列。");
                        if(!p.PropertyPlacements.Any() || !values.SequenceEqual(WireValues(p)))throw new InvalidOperationException("默认排列为空或连接属性值发生变化，本次还原已取消。");
                        changed++;
                    }
                    tx.Commit();
                }catch{tx.Abort();throw;}}
            status.Text="已还原符号内置默认排列："+changed+" 行；未修改连接属性值。";
        }
    }
}
