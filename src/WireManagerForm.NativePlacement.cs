using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Eplan.EplApi.Base;
using Eplan.EplApi.DataModel;
using ConnectionService = Eplan.EplApi.HEServices.ConnectionService;
namespace EasyWireNumber {
 internal sealed partial class WireManagerForm {
  static readonly string[] PlacementModes={"在每个独立的部分连接上（O）","每个连接一次（C）","每页一次（E）","在连接的开端和末尾（A）"};
  void PlaceMissing(){
   VerifyActiveProject();int mode;bool local;
   using(var dlg=new Form{Text="放置连接定义点",ClientSize=new System.Drawing.Size(420,145),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
    var here=new RadioButton{Text="本页",Left=16,Top=10,Checked=true};var all=new RadioButton{Text="项目",Left=155,Top=10};var label=new Label{Text="放置数",Left=16,Width=65,AutoSize=false,TextAlign=System.Drawing.ContentAlignment.MiddleLeft};var combo=new ComboBox{Left=85,Top=50,Width=310,DropDownStyle=ComboBoxStyle.DropDownList};combo.Items.AddRange(PlacementModes);combo.SelectedIndex=1;
    dlg.Layout+=(sender,args)=>{label.Top=combo.Top;label.Height=combo.Height;};
    var go=new Button{Text="放置",Left=210,Top=100,DialogResult=DialogResult.OK};var cancel=new Button{Text="取消",Left=315,Top=100,DialogResult=DialogResult.Cancel};dlg.Controls.AddRange(new Control[]{here,all,label,combo,go,cancel});dlg.AcceptButton=go;dlg.CancelButton=cancel;ApplyDialogTheme(dlg);if(dlg.ShowDialog(this)!=DialogResult.OK)return;local=here.Checked;mode=combo.SelectedIndex;
   }
   VerifyActiveProject();Page page=null;if(local){var sel=LiveSelection();page=sel.CurrentlyEdited as Page;if(page==null||!page.IsValid||!page.Project.Equals(project)){var pp=(sel.GetSelectedPages()??new Page[0]).Where(p=>p.IsValid&&p.Project.Equals(project)).Distinct().ToArray();if(pp.Length!=1)throw new InvalidOperationException("无法确定唯一的本页。");page=pp[0];}}
   var roots=new DMObjectsFinder(project).GetConnections(null).Where(c=>c.IsValid&&!c.IsTemplate&&c.IsPlaced&&c.KindOfWire!=Connection.Enums.KindOfWire.Cable).ToArray();var children=new HashSet<string>(roots.SelectMany(c=>c.SubConnections??new Connection[0]).Select(c=>c.ToStringIdentifier()));var before=Points(project.Pages).ToArray();var occupied=new HashSet<string>(before.SelectMany(p=>p.Connections??new Connection[0]).Select(c=>c.ToStringIdentifier()));var batch=new ArrayList();int cross=0;
   foreach(var root in roots.Where(c=>!children.Contains(c.ToStringIdentifier())).Distinct()){
    var family=Family(root);if(mode==1&&family.Any(c=>occupied.Contains(c.ToStringIdentifier())||c.ConnectionDefPoints.Any(p=>p.IsValid&&p.IsPlaced)))continue;
    if(local){var pages=family.SelectMany(c=>(c.SymbolReferences??new SymbolReference[0]).Concat(new[]{c.StartSymbolReference,c.EndSymbolReference})).Where(s=>s!=null&&s.IsPlaced).Select(s=>s.Page).Concat(family.Select(c=>c.Page).Where(p=>p!=null)).Distinct().ToArray();if(!pages.Contains(page))continue;if(pages.Length!=1){cross++;continue;}}
    batch.Add(root);
   }
   string skipped="；本页范围跳过跨页连接 "+cross+" 条。";if(batch.Count==0){status.Text="没有待放置连接"+skipped;return;}var ids=new HashSet<string>(before.Select(p=>p.ToStringIdentifier()));
   var settings=new ProjectSchemeSetting();settings.Init("WireNumberingLog.Schema",project);var original=settings.GetLastUsed();if(string.IsNullOrWhiteSpace(original))throw new InvalidOperationException("请先在 EPLAN 中选用一个连接编号方案。");var tmp="EWN_"+Guid.NewGuid().ToString("N");var display=new MultiLangString();display.SetAsString(tmp);bool copied=false;
   try{settings.CopyScheme(original,tmp,display,display);copied=true;settings.SetScheme(tmp);
    // ProjectSchemeSetting resolves setting paths from the selected scheme's Data node.
    const string modePath="TabPlacement.PlaceMode",alignPath="TabPlacement.AlignPlacements";
    settings.SetNumericSetting(modePath,mode,0);settings.SetBoolSetting(alignPath,false,0);
    if(settings.GetNumericSetting(modePath,0)!=mode||settings.GetBoolSetting(alignPath,0))throw new InvalidOperationException("未确认临时方案的放置设置，已停止。");new ConnectionService().PlaceConnectionDefinitionPoints(batch,tmp,true);}
   finally{if(copied){settings.SetScheme(original);if(settings.GetLastUsed()!=original)settings.SetLastUsed(original);settings.RemoveScheme(tmp);}}
   var after=Points(project.Pages).ToArray();var fresh=after.Where(p=>!ids.Contains(p.ToStringIdentifier())&&(!local||p.Page.Equals(page))).ToArray();
   string optimization=mode==1&&fresh.Length>0?OptimizeBends(fresh,after):"";
   LoadScope(local?Points(new[]{page}):after);status.Text=PlacementModes[mode]+"：新增 "+fresh.Length+" 个定义点"+optimization+skipped;
  }
 }
}
