using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using Eplan.EplApi.DataModel;

namespace EasyWireNumber
{
    internal sealed partial class WireManagerForm
    {
        void ReviewDuplicates()
        {
            grid.EndEdit();
            var loaded=grid.Rows.Cast<DataGridViewRow>().OrderBy(r=>((Snapshot)r.Tag).LoadOrder).ToArray();
            if(loaded.Any(Dirty)) throw new InvalidOperationException("请先写回或放弃未提交的修改，再按图纸中的线号去重。");
            var pairs=DuplicatePreview.Build(loaded,r=>Cell(r,"页"),r=>((Snapshot)r.Tag).Number).Where(pair=>pair.Item2.Visible).ToArray();
            if(pairs.Length==0){status.Text="当前可见范围没有待去重的定义点。";return;}
            using(var review=new Form {Text="页内去重预览",Size=new Size(860,480),StartPosition=FormStartPosition.CenterParent})
            {
                var table=new DataGridView {Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
                foreach(var title in new[]{"完整页名","线号","保留点（读取行 / 位置）","删除点（读取行 / 位置）"}) table.Columns.Add(title,title);
                foreach(var pair in pairs) table.Rows.Add(Cell(pair.Item2,"页"),((Snapshot)pair.Item2.Tag).Number,(pair.Item1.Index+1)+" / "+Cell(pair.Item1,"位置"),(pair.Item2.Index+1)+" / "+Cell(pair.Item2,"位置"));
                var actions=new FlowLayoutPanel {Dock=DockStyle.Bottom,Height=45,FlowDirection=FlowDirection.RightToLeft};
                actions.Controls.Add(new Button {Text="取消",DialogResult=DialogResult.Cancel});
                actions.Controls.Add(new Button {Text="删除列出的定义点…",AutoSize=true,DialogResult=DialogResult.OK});
                review.CancelButton=(Button)actions.Controls[0];
                review.Controls.Add(table);review.Controls.Add(actions);
                review.Controls.Add(new Label {Dock=DockStyle.Top,Height=48,Text="按已读取范围内的完整页名和线号保留首项，仅列出可见的删除候选。相同线号不代表相同电气连接。"});
                ApplyDialogTheme(review);
                if(review.ShowDialog(this)!=DialogResult.OK)return;
            }
            if(MessageBox.Show(this,"将从图纸移除上表列出的 "+pairs.Length+" 个连接定义点，不只是清空线号。确认删除？",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            using(var step=new LockingStep())using(var manager=new UndoManager())using(var undo=manager.CreateUndoStep())using(var tx=new TransactionManager().CreateTransaction())
            {
                undo.SetUndoDescription("线号管理器：页内去重");
                try
                {
                    foreach(var row in pairs.SelectMany(x=>new[]{x.Item1,x.Item2}).Distinct())
                    {
                        var s=(Snapshot)row.Tag; var p=s.Point;p.SmartLock();
                        if(p.KindOfWire==Connection.Enums.KindOfWire.Cable || p.Page.Name!=Cell(row,"页") || OptionalText(p.Properties.CONNECTION_DESIGNATION)!=s.Number || Position(p)!=Cell(row,"位置") || OptionalText(p.Properties.CONNECTION_WIRENUMBER)!=s.Color || OptionalText(p.Properties.CONNECTION_WIRECROSSSECTION)!=s.Section || OptionalText(p.Properties[31059])!=s.Unit || OptionalText(p.Properties[31051])!=s.SourceEnd || OptionalText(p.Properties[31052])!=s.TargetEnd || !ExtraIds.Select(id=>OptionalText(p.Properties[id])).SequenceEqual(s.Extra)) throw new InvalidOperationException("保留点或删除点已变化，本批次取消。请重新读取。");
                        if (!ReferenceEquals(s.NoteText, s.Description)) s.NoteText.VerifyLocked(p);
                        s.Description.VerifyLocked(p);
                    }
                    foreach(var pair in pairs)((Snapshot)pair.Item2.Tag).Point.Remove();
                    tx.Commit();
                }
                catch {tx.Abort();throw;}
            }
            Close();
        }
    }
}
