using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Eplan.EplApi.Base;
using Eplan.EplApi.DataModel;
using Eplan.EplApi.DataModel.MasterData;

namespace EasyWireNumber
{
    internal sealed partial class WireManagerForm
    {
        Page[] ChoosePointScope(bool deleting,out bool includeManual)
        {
            includeManual=false;
            VerifyActiveProject();
            using(var dlg=new Form {Text=deleting?"删除连接定义点":"放置连接定义点",StartPosition=FormStartPosition.CenterParent,ClientSize=new System.Drawing.Size(380,135),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
                var here=new RadioButton {Text="本页",Checked=true,Left=18,Top=12};
                var all=new RadioButton {Text="项目",Left=150,Top=12};
                var manual=new CheckBox {Text="同时删除手动放置的连接定义点",AutoSize=true,Left=18,Top=51,Visible=deleting};
                var go=new Button {Text=deleting?"查看待删数量":"放置",Width=116,Left=155,Top=92,DialogResult=DialogResult.OK};
                var cancel=new Button {Text="取消",Left=284,Top=92,DialogResult=DialogResult.Cancel};
                dlg.Controls.AddRange(new Control[]{here,all,manual,go,cancel});dlg.AcceptButton=go;dlg.CancelButton=cancel;ApplyDialogTheme(dlg);
                if(dlg.ShowDialog(this)!=DialogResult.OK)return null;
                VerifyActiveProject();includeManual=deleting&&manual.Checked;
                if(all.Checked)return project.Pages;
                var selection=LiveSelection();var edited=selection.CurrentlyEdited as Page;
                if(edited!=null&&edited.IsValid&&edited.Project.Equals(project))return new[]{edited};
                var selected=(selection.GetSelectedPages()??new Page[0]).Where(p=>p.IsValid && p.Project.Equals(project)).Distinct().ToArray();
                if(selected.Length!=1)throw new InvalidOperationException("无法确定唯一的本页，请先在 EPLAN 中选中一张页。未修改图纸。");
                return selected;
            }
        }
        void DeletePoints()
        {
            bool includeManual;var pages=ChoosePointScope(true,out includeManual);if(pages==null)return;
            var victims=new List<ConnectionDefinitionPoint>();int protectedCount=0,unknown=0;
            foreach(var p in Points(pages).Distinct()){
                bool manual;if(!TryReadManual(p,out manual)){unknown++;continue;}
                if(manual&&!includeManual){protectedCount++;continue;}victims.Add(p);
            }
            string summary="范围："+(pages.Length==1?pages[0].Name:project.ProjectName)+"。待删除 "+victims.Count+" 个定义点；保留手动点 "+protectedCount+" 个，跳过状态不明 "+unknown+" 个。";
            if(victims.Count==0){status.Text=summary;return;}
            if(MessageBox.Show(this,summary+"\r\n"+(includeManual?"本次包含手动放置点。":"本次不删除手动放置点。")+"继续删除？", "确认删除连接定义点",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            VerifyActiveProject();
            using(var step=new LockingStep())using(var manager=new UndoManager())using(var undo=manager.CreateUndoStep())using(var tx=new TransactionManager().CreateTransaction()){
                undo.SetUndoDescription("线号管理器：删除连接定义点");
                try{foreach(var p in victims){p.SmartLock();bool manual;if(!p.IsValid||!p.IsPlaced||!pages.Contains(p.Page)||!TryReadManual(p,out manual)||(manual&&!includeManual))throw new InvalidOperationException("待删定义点已变化，已停止删除。");}
                    foreach(var p in victims)p.Remove();tx.Commit();}catch{tx.Abort();throw;}
            }
            LoadScope(Points(pages));status.Text="已删除 "+victims.Count+" 个定义点；可在 EPLAN 中撤销。";
        }
        static Connection[] Family(Connection root)
        {
            var seen=new HashSet<string>();var result=new List<Connection>();var queue=new Queue<Connection>();queue.Enqueue(root);
            while(queue.Count>0){var c=queue.Dequeue();if(!seen.Add(c.ToStringIdentifier()))continue;result.Add(c);foreach(var child in c.SubConnections??new Connection[0])queue.Enqueue(child);}
            return result.ToArray();
        }
    }
}
