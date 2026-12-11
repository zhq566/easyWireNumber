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
        static void CreateDirectionLayout(ConnectionDefinitionPoint p,bool vertical)
        {
            // Replace only this instance's display placements, never its property values.
            var old=p.PropertyPlacements.ToArray();
            foreach(var t in old)if(t.IsDocked)t.UndockText();
            foreach(var t in old)t.Remove();
            var number=EnsureDisplayed(p,31011);var master=EnsureDisplayed(p,31004);var child=EnsureDisplayed(p,31007);
            var origin=p.Location;
            number.Location=new PointD(origin.X+(vertical?-0.5:0),origin.Y+(vertical?0:0.5));
            master.Location=origin;
            child.Location=new PointD(origin.X+(vertical?0:6),origin.Y);
            number.Justification=TextBase.JustificationType.BaseLineCenter;
            master.Justification=TextBase.JustificationType.TopCenter;
            child.Justification=TextBase.JustificationType.TopLeft;
            // Horizontal text inherits the layer rotation; vertical text is explicitly 90 degrees.
            foreach(var t in new[]{number,master,child})t.Rotation=vertical?Math.PI/2:-16002.0;
            master.DockingDirection=TextBase.TextDockingDirection.DockToRight;
            child.DockText(master);
        }
        void SetStyleLocked(StyleChange before,bool vertical)
        {
            var p=before.Point;var current=CaptureStyle(p);
            if(!SameStyle(current,before)||p.KindOfWire==Connection.Enums.KindOfWire.Cable)throw new InvalidOperationException("符号或排列已变化，请重新读取。");
            if(VerticalWire(p)!=vertical)throw new InvalidOperationException("导线方向已变化，请重新读取。");
            if(current.Symbol!="CDPNG" || !string.Equals(current.Library,"SPECIAL",StringComparison.OrdinalIgnoreCase)) {
                var lib=project.SymbolLibraries.FirstOrDefault(l=>string.Equals(l.Name,"SPECIAL",StringComparison.OrdinalIgnoreCase));
                if(lib==null)throw new InvalidOperationException("项目缺少 SPECIAL 符号库，无法应用线号样式。");
                p.SymbolVariant=new SymbolVariant(new Symbol(lib,"CDPNG"),0);
            }
            string name=vertical?"线号_竖向":"线号_横向";
            var scheme=p.PropertyPlacementsSchemas.All.FirstOrDefault(s=>s.Name==name);
            if(scheme!=null)p.PropertyPlacementsSchemas.Selected=scheme;
            {
                p.UseLocalPropertyPlacements=true;
                if(!p.UseLocalPropertyPlacements)throw new InvalidOperationException("无法建立实例排列，不修改共享方案颜色。");
                if(scheme==null)CreateDirectionLayout(p,vertical);
                foreach(var t in p.PropertyPlacements){
                    int id=t.DisplayedProperty.AsInt;
                    short? color=naming.TextInk(id);
                    if(t.DisplayedProperty.Index==0 && color.HasValue && t.TextColorId!=color.Value)t.TextColorId=color.Value;
                    double? height=naming.TextHeight(id);
                    if(t.DisplayedProperty.Index==0 && height.HasValue && Math.Abs(t.Height-height.Value)>0.0001)t.Height=height.Value;
                }
            }
        }
        void ApplyStylesOnly()
        {
            var rows=SelectedStylePoints().Select(CaptureStyle).ToArray();
            if(rows.Length==0){status.Text="请在主表中选中要修改样式的行。";return;}
            {
                var entries=rows.Select(r=>new {Row=r,Vertical=VerticalWire(r.Point)}).ToArray();
                var targets=entries.Where(e=>e.Vertical.HasValue).ToArray();
                string skipped=string.Join("；",entries.Where(e=>!e.Vertical.HasValue).Select(e=>"线号："+OptionalText(e.Row.Point.Properties.CONNECTION_DESIGNATION)+"，连接点无法确认横竖"));
                if(targets.Length==0){status.Text=skipped;return;}
                int changes=0;
                using(var step=new LockingStep())using(var manager=new UndoManager())using(var undo=manager.CreateUndoStep())using(var tx=new TransactionManager().CreateTransaction()) {
                    undo.SetUndoDescription("线号管理器：修改选中样式");
                    try {foreach(var e in targets)e.Row.Point.SmartLock();
                        foreach(var e in targets){SetStyleLocked(e.Row,e.Vertical.Value);changes++;}
                        tx.Commit();}catch{tx.Abort();throw;}}
                status.Text="已应用样式："+changes+" 行；线号预览未提交。"+skipped;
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
                        if(r.Symbol!="CDP" || !string.Equals(r.Library,"SPECIAL",StringComparison.OrdinalIgnoreCase))
                            p.SymbolVariant=new SymbolVariant(symbol,0);
                        var matches=p.PropertyPlacementsSchemas.All.Where(BuiltInDefault).ToArray();
                        if(matches.Length!=1)throw new InvalidOperationException("定义点 "+p.ToStringIdentifier()+" 无法确认唯一的 EPLAN 内置默认排列。");
                        p.PropertyPlacementsSchemas.Selected=matches[0];
                        if(!BuiltInDefault(p.PropertyPlacementsSchemas.Selected))throw new InvalidOperationException("定义点未切换至 EPLAN 内置默认排列。");
                        p.UseLocalPropertyPlacements=true;
                        if(!p.UseLocalPropertyPlacements)throw new InvalidOperationException("无法建立实例排列，不修改共享默认。");
                        var number=EnsureDisplayed(p,31011);var section=EnsureDisplayed(p,31002);
                        var origin=number.Location;
                        section.Location=new Eplan.EplApi.Base.PointD(origin.X,origin.Y-Math.Max(4,Math.Max(number.Height,section.Height)*1.8));
                        if(p.PropertyPlacements.Count(t=>(t.DisplayedProperty.AsInt==31011||t.DisplayedProperty.AsInt==31002)&&t.DisplayedProperty.Index==0&&t.IsSetAsVisible==Placement.Visibility.Visible)!=2)throw new InvalidOperationException("线号或线径未设为可见。");
                        changed++;
                    }
                    tx.Commit();
                }catch{tx.Abort();throw;}}
            status.Text="已按默认排列显示线号和线径："+changed+" 行；不填充空值，线号预览未提交。";
        }
    }
}
