using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Eplan.EplApi.DataModel;

namespace EasyWireNumber
{
    internal sealed partial class WireManagerForm
    {
        readonly TreeView scopeTree=new TreeView { Dock=DockStyle.Fill, HideSelection=false };
        readonly CheckBox abnormalOnly=new CheckBox {Text="异常"};
        readonly TextBox filterText=new TextBox { Width=140 };
        readonly ComboBox filterColumn=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Width=105 };
        readonly ComboBox batchColumn=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Width=98 };
        readonly TextBox batchValue=new TextBox {Width=86};
        IEnumerable<DataGridViewRow> VisibleRows() {return grid.Rows.Cast<DataGridViewRow>().Where(r=>r.Visible && r.Tag is Snapshot);}
        const int SelectAllHotkey=0x4577;
        bool selectAllRegistered;
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetFocus();
        protected override void OnActivated(EventArgs e){base.OnActivated(e);if(!selectAllRegistered)selectAllRegistered=RegisterHotKey(Handle,SelectAllHotkey,0x4002,(uint)Keys.A);}
        void ReleaseSelectAll(){if(selectAllRegistered && IsHandleCreated)UnregisterHotKey(Handle,SelectAllHotkey);selectAllRegistered=false;}
        protected override void OnDeactivate(EventArgs e){ReleaseSelectAll();base.OnDeactivate(e);}
        protected override void OnHandleDestroyed(EventArgs e){ReleaseSelectAll();base.OnHandleDestroyed(e);}
        void SelectVisibleRows(){grid.Focus();grid.ClearSelection();int count=0;foreach(var row in VisibleRows()){row.Selected=true;count++;}status.Text="已选中当前视图的全部 "+count+" 行。";}
        protected override void WndProc(ref Message m){
            if(m.Msg==0x0312 && m.WParam.ToInt32()==SelectAllHotkey){
                if(selectAllRegistered && ContainsFocus){
                    var focus=FromChildHandle(GetFocus());
                    if(focus is TextBoxBase text)text.SelectAll();
                    else if(focus is ComboBox combo && combo.DropDownStyle!=ComboBoxStyle.DropDownList)combo.SelectAll();
                    else if(grid.CanFocus)SelectVisibleRows();
                }
                return;
            }
            base.WndProc(ref m);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if(keyData == (Keys.Control | Keys.A))
            {
                Control focus = FromChildHandle(msg.HWnd);
                var combo = focus as ComboBox;
                bool textInput = focus is TextBoxBase || focus is UpDownBase ||
                    (combo != null && (combo.DroppedDown || combo.DropDownStyle != ComboBoxStyle.DropDownList));
                if(!textInput && !(grid.ContainsFocus && grid.IsCurrentCellInEditMode) && grid.CanFocus)
                {
                    SelectVisibleRows();
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg,keyData);
        }
        Control CreateScopeView(Control card)
        {
            var split=new SplitContainer {Dock=DockStyle.Fill,FixedPanel=FixedPanel.Panel1, Width=800,SplitterDistance=205}; split.Panel1.Controls.Add(scopeTree); split.Panel2.Controls.Add(card);
            scopeTree.AfterSelect+=(s,e)=>FilterRows();
            var bar=new FlowLayoutPanel {Dock=DockStyle.Top, AutoSize=true,WrapContents=true};
            filterColumn.Items.Add("全部显示列"); foreach(DataGridViewColumn c in grid.Columns)filterColumn.Items.Add(c.Name); filterColumn.SelectedIndex=0;
            batchColumn.Items.AddRange(new object[]{"预览线号","颜色／编号","截面积","源端部处理","目标端部处理"}); batchColumn.SelectedIndex=1;
            bar.Controls.Add(FieldLabel("筛选"));bar.Controls.Add(filterColumn);bar.Controls.Add(filterText);bar.Controls.Add(Button("清除筛选",()=>{filterText.Clear();filterColumn.SelectedIndex=0;abnormalOnly.Checked=false;}));bar.Controls.Add(Button("列",ChooseColumns));bar.Controls.Add(Toggle(abnormalOnly));abnormalOnly.CheckedChanged+=(s,e)=>FilterRows();
            var batchGroup=new FlowLayoutPanel {AutoSize=true,WrapContents=false,Margin=new Padding(0)};
            batchGroup.Controls.Add(new Panel {Width=1,Height=ControlHeight-4,BackColor=Muted,Margin=new Padding(6,2,10,2)});
            batchGroup.Controls.Add(batchColumn); batchGroup.Controls.Add(batchValue); batchGroup.Controls.Add(Button("批量修改",()=>{grid.EndEdit(); var rows=VisibleRows().ToArray(); if(rows.Length==0)return; if(MessageBox.Show(this,"将当前子树内符合筛选的 "+rows.Length+" 行的「"+batchColumn.Text+"」设为「"+batchValue.Text+"」？仅更新预览，确认写回后才修改图纸。",Text,MessageBoxButtons.YesNo)!=DialogResult.Yes)return; foreach(var r in rows)r.Cells[batchColumn.Text].Value=batchValue.Text; FilterRows();UpdatePending();}));bar.Controls.Add(batchGroup);
            bar.Controls.Add(Button("线径映射",EditMapping));bar.Controls.Add(Button("AWG ⇄ mm²",ConvertGauge));
            bar.Controls.Add(Button("导出线号表", ExportWireReport));
            bar.Controls.Add(Button("导出当前视图", ExportView));
            filterText.TextChanged+=(s,e)=>FilterRows();filterColumn.SelectedIndexChanged+=(s,e)=>FilterRows(); KeyPreview=true; KeyDown+=(s,e)=>{if(e.Control && e.KeyCode==Keys.F){filterText.Focus();filterText.SelectAll();e.SuppressKeyPress=true;}};
            var panel=new Panel {Dock=DockStyle.Fill};panel.Controls.Add(split);panel.Controls.Add(bar);return panel;
        }
        void ExportView()
        {
            grid.EndEdit(); var columns=grid.Columns.Cast<DataGridViewColumn>().Where(c=>c.Visible).OrderBy(c=>c.DisplayIndex).ToArray(); var rows=VisibleRows().ToArray();
            using(var dlg=new SaveFileDialog {Filter="Excel 工作簿 (*.xlsx)|*.xlsx",DefaultExt="xlsx",FileName="线号预览.xlsx"})
            {
                if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                XlsxExport.Write(dlg.FileName,new[]{columns.Select(c=>c.HeaderText).ToArray()}.Concat(rows.Select(r=>columns.Select(c=>Cell(r,c.Name)).ToArray())));
                status.Text="已按当前显示顺序导出 "+rows.Length+" 行、"+columns.Length+" 列；图纸未修改。";
            }
        }
        void ChooseColumns()
        {
            using(var dlg=new Form {Text="显示列",StartPosition=FormStartPosition.CenterParent,Width=320,Height=380})
            {
                var list=new CheckedListBox {Dock=DockStyle.Fill,CheckOnClick=true}; foreach(DataGridViewColumn c in grid.Columns)list.Items.Add(c.HeaderText,c.Visible);
                dlg.Controls.Add(list);dlg.Controls.Add(new Button {Text="应用",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK}); ApplyDialogTheme(dlg); if(dlg.ShowDialog(this)!=DialogResult.OK || list.CheckedIndices.Count==0)return;
                foreach(int i in list.CheckedIndices)grid.Columns[i].Visible=true;
                foreach(DataGridViewColumn c in grid.Columns)c.Visible=list.GetItemChecked(c.Index);FilterRows();
            }
        }
        static string StructureCaption(PropertyValue value,string raw)
        {
            if(value.Definition.Type==PropertyDefinition.PropertyType.MultilangString)
            {
                var multi=value.ToMultiLangString();
                string local=multi.GetString(Eplan.EplApi.Base.ISOCode.Language.L_zh_CN);
                return DisplayValues.Caption(local,multi.GetString(Eplan.EplApi.Base.ISOCode.Language.L___),raw);
            }
            return DisplayValues.Caption(null,null,raw);
        }
        void RebuildScopeTree()
        {
            int[] ids={1530,1330,1130,1430,1230,1630}; string[] names={"文档类型","功能分配","功能代号","安装地点","位置","自定义结构"};
            var root=new TreeNode(project.ProjectName) {Tag=new HashSet<Page>()};
            var branches=new Dictionary<Tuple<TreeNode,int,string>,TreeNode>();
            foreach(var page in grid.Rows.Cast<DataGridViewRow>().Select(r=>((Snapshot)r.Tag).Point.Page).Distinct().OrderBy(p=>p.Name,StringComparer.Ordinal))
            {
                var node=root; ((HashSet<Page>)node.Tag).Add(page);
                for(int i=0;i<ids.Length;i++)
                {
                    var value=page.Properties[ids[i]]; string raw=OptionalText(value); if(string.IsNullOrWhiteSpace(raw))continue;
                    var key=Tuple.Create(node,ids[i],raw); TreeNode child;
                    if (!branches.TryGetValue(key,out child))
                    {
                        child = new TreeNode(names[i]+"："+StructureCaption(value,raw)) { Name = names[i], Tag = new HashSet<Page>() };
                        branches.Add(key,child); node.Nodes.Add(child);
                    }
                    node = child;
                    ((HashSet<Page>)node.Tag).Add(page);
                }
                node.Nodes.Add(new TreeNode(page.Name){Tag=new HashSet<Page>{page}});
            }
            scopeTree.BeginUpdate();try{scopeTree.Nodes.Clear();scopeTree.Nodes.Add(root);root.Expand();scopeTree.SelectedNode=root;}finally{scopeTree.EndUpdate();}FilterRows();
            FitGridColumns();
        }
        void FilterRows()
        {
            grid.EndEdit();grid.CurrentCell=null; var pages=scopeTree.SelectedNode==null ? null : scopeTree.SelectedNode.Tag as HashSet<Page>;
            foreach(DataGridViewRow row in grid.Rows)
            {
                var snapshot=row.Tag as Snapshot; if(snapshot==null)continue;
                row.Visible=(!abnormalOnly.Checked || row.DefaultCellStyle.ForeColor==System.Drawing.Color.Red) && (pages==null || pages.Contains(snapshot.Point.Page)) && (filterText.Text.Length==0 || grid.Columns.Cast<DataGridViewColumn>().Any(c=>(filterColumn.SelectedIndex==0 ? c.Visible : c.Name==filterColumn.Text) && Cell(row,c.Name).IndexOf(filterText.Text,StringComparison.CurrentCultureIgnoreCase)>=0));
            }
        }
    }
}
