using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using Eplan.EplApi.DataModel;
using SelectionSet = Eplan.EplApi.HEServices.SelectionSet;

namespace EasyWireNumber
{
    internal sealed partial class WireManagerForm : Form
    {
        const int ControlHeight = 30;

        static readonly Color Accent = Color.FromArgb(45, 125, 210);
        static readonly Color AccentDark = Color.FromArgb(32, 104, 182);
        static readonly Color Line = Color.FromArgb(226, 230, 236);
        static readonly Color Muted = Color.FromArgb(112, 126, 142);
        static readonly Color Ink = Color.FromArgb(45, 58, 71);
        static readonly Color Canvas = Color.FromArgb(245, 246, 248);
        static readonly Font UiFont = CreateFont(9f, FontStyle.Regular);
        static readonly Font CaptionFont = CreateFont(9f, FontStyle.Regular);
        static readonly Font BoldFont = CreateFont(9f, FontStyle.Bold);
        static readonly Font TitleFont = CreateFont(15f, FontStyle.Bold);

        readonly DataGridView grid = new DataGridView();
        readonly Label status = new Label();
        readonly Label pending = new Label();
        readonly TextBox prefix = new TextBox { Text = "{页号}", Width = 78 };
        readonly CheckBox pageCounter = new CheckBox { Text = "按页计数", Checked = true };
        readonly NumericUpDown start = new NumericUpDown { Minimum = 0, Maximum = 99999999, Value = 1, Width = 74 };
        NamingSettings naming = NamingSettings.Load(NamingSettings.UserPath);
        readonly Project project;
        static SelectionSet LiveSelection() { return new SelectionSet { LockProjectByDefault=false }; }
        void VerifyActiveProject()
        {
            var active=LiveSelection().GetCurrentProject(false);
            if(active==null || !project.IsValid || !active.Equals(project))
                throw new InvalidOperationException("活动项目已切换或关闭。为避免操作旧项目，本次操作已取消。请切回原项目，或关闭窗口后从新项目打开。");
        }
        void ReadSelection()
        {
            var points=(LiveSelection().Selection ?? new StorableObject[0]).OfType<ConnectionDefinitionPoint>().ToArray();
            if(points.Length==0){status.Text="请先在图上选中连接定义点，再点读取选中。原预览已保留。";return;}
            LoadScope(points);
        }
        static void MarkEmptyPin(DataGridViewRow row,bool empty)
        {
            row.DefaultCellStyle.ForeColor=empty?Color.Red:Color.Empty;
            row.DefaultCellStyle.SelectionForeColor=empty?Color.Red:Color.Empty;
        }
        void ReadPages()
        {
            var selection=LiveSelection(); var pages=selection.GetSelectedPages();
            if(pages==null || pages.Length==0){var open=selection.OpenedPages;pages=open!=null && open.Length==1?open:new Page[0];}
            if(pages.Length==0){status.Text="请先选择要读取的页。原预览已保留。";return;}
            LoadScope(Points(pages));
        }
        const string DescriptionColumn = "连接描述（语言无关）";
        sealed class Snapshot { public int LoadOrder; public ConnectionDefinitionPoint Point; public TargetDescription Description, NoteText; public string Number, Section, Color, SourceEnd, TargetEnd, Unit, Note; public string[] Extra; }

        static Font CreateFont(float size, FontStyle style)
        {
            string family = "Microsoft YaHei UI";
            using (var installed = new InstalledFontCollection())
            {
                if (!installed.Families.Any(f => f.Name == family)) family = "Microsoft YaHei";
            }
            try { return new Font(family, size, style); }
            catch (ArgumentException) { return new Font(FontFamily.GenericSansSerif, size, style); }
        }

        public WireManagerForm()
        {
            using(var step=new LockingStep()) project=LiveSelection().GetCurrentProject(false);
            if (project == null) throw new InvalidOperationException("请先打开 EPLAN 项目。");

            Text = "线号管理器"; Width = 1160; Height = 720; MinimumSize = new Size(940, 580);
            StartPosition = FormStartPosition.CenterScreen;
            Font = UiFont; BackColor = Canvas;
            AutoScaleMode = AutoScaleMode.Dpi;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);

            SuspendLayout();
            Controls.Add(BuildBody());
            Controls.Add(BuildFooter());
            Controls.Add(BuildToolbar());
            Controls.Add(BuildHeader());
            ResumeLayout();
            EnableStatusDetails();

            try { using(var step=new LockingStep()){VerifyActiveProject(); ReadSelection();} }
            catch(Exception ex){status.Text="启动读取选区："+ex.Message;}
            UpdatePending();
        }

        Control BuildHeader()
        {
            var header = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.FromArgb(31, 59, 87) };
            var line = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
            line.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            line.Controls.Add(new Label
            {
                Text = "线号管理器", ForeColor = Color.White, Font = TitleFont, AutoSize = true,
                Anchor = AnchorStyles.Left, Margin = new Padding(18, 0, 18, 0)
            }, 0, 0);
            var projectInfo=new FlowLayoutPanel{Anchor=AnchorStyles.Left,AutoSize=true,WrapContents=false,Margin=Padding.Empty};
            projectInfo.Controls.Add(new Label{Text=project.ProjectName,ForeColor=Color.FromArgb(173,199,224),Font=CaptionFont,AutoSize=true,MaximumSize=new Size(500,0),Margin=Padding.Empty});
            var about=new LinkLabel{Text="关于",AutoSize=true,Font=CaptionFont,LinkColor=Color.LightSkyBlue,Margin=new Padding(20,0,0,0)};
            about.LinkClicked+=(s,e)=>ShowAbout();projectInfo.Controls.Add(about);line.Controls.Add(projectInfo,1,0);
            header.Controls.Add(line);
            return header;
        }

        Control BuildToolbar()
        {
            var first = new FlowLayoutPanel { Dock=DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = Color.White, Margin = new Padding(0) };
            first.Controls.Add(Section("读取范围", Button("读取选中", ReadSelection), Button("选择页", ReadPages), Button("本项目", () => LoadScope(Points(project.Pages)))));
            first.Controls.Add(Section("定义点", Button("放置", PlaceMissing), Button("对齐", AlignExisting, statusOnly:true), Button("删除", DeletePoints)));
            first.Controls.Add(Section("命名规则", Button("源>目标", () => NameEndpoints(false)), Button("设备:连接点", () => NameEndpoints(false, true)), Button("IO连接点", () => NameEndpoints(true))));

            first.Controls.Add(Section("编号预览", FieldLabel("起始"), Field(start), Button("标识 + 序号", () => Sequence(NamingMode.Identifier)), Button("从左到右", () => Sequence(NamingMode.Horizontal)), Button("从上到下", () => Sequence(NamingMode.Vertical))));
            var second = new FlowLayoutPanel { Dock=DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = Color.White, Margin = new Padding(0) };
            second.Controls.Add(Section("配置", Button("规则设置", () => { using (var dialog = new NamingSettingsForm(naming)) if (dialog.ShowDialog(this) == DialogResult.OK) { naming = dialog.Result; status.Text = "设置已保存。请重新生成预览；现有预览未改变。"; } })));
            second.Controls.Add(Section("样式", Button("修改选中样式", ApplyStylesOnly,statusOnly:true), Button("还原默认样式", ResetSelectedStyles)));
            second.Controls.Add(Section("连接", Button("交换:源-目标", SwapSelectedConnections, statusOnly:true)));
            second.Controls.Add(Section("提交", Button("页内去重", ReviewDuplicates), Button("确认写回", Save, true)));

            var host = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, RowCount = 3, BackColor = Color.White, Padding = new Padding(14, 8, 14, 10) };
            host.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            host.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            host.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            host.RowStyles.Add(new RowStyle(SizeType.Absolute, 1f));
            host.Controls.Add(first, 0, 0);
            host.Controls.Add(second, 0, 1);
            host.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Line }, 0, 2);
            return host;
        }

        Control Section(string caption, params Control[] items)
        {
            var body = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = Color.White, Margin = new Padding(0), Padding = new Padding(0) };
            foreach (var item in items) body.Controls.Add(item);
            var host = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 0, 22, 6), BackColor = Color.White };
            host.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            host.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            host.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            host.Controls.Add(new Label { Text = caption, ForeColor = Muted, Font = CaptionFont, AutoSize = true, Margin = new Padding(2, 0, 0, 3) }, 0, 0);
            host.Controls.Add(body, 0, 1);
            return host;
        }

        static Label FieldLabel(string text)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Ink, Font = UiFont, Margin = new Padding(0, 7, 6, 0) };
        }

        static Control Field(Control input)
        {
            input.AutoSize = false;
            input.Height = 24;
            input.Margin = new Padding(0, 3, 8, 0);
            return input;
        }

        static Control Toggle(CheckBox check)
        {
            check.AutoSize = false;
            check.Height = ControlHeight;
            check.Width = TextRenderer.MeasureText(check.Text, check.Font).Width + 24;
            check.TextAlign = ContentAlignment.MiddleLeft;
            check.Margin = new Padding(0, 0, 8, 0);
            return check;
        }

        Control BuildBody()
        {
            var card = new Panel { Dock = DockStyle.Fill, BackColor = Line, Padding = new Padding(1) };
            card.Controls.Add(grid);
            var body = new Panel { Dock = DockStyle.Fill, BackColor = Canvas, Padding = new Padding(14, 12, 14, 10) };
            StyleGrid(); grid.AllowUserToOrderColumns=true;
            body.Controls.Add(CreateScopeView(card));
            return body;
        }

        void StyleGrid()
        {
            grid.Dock = DockStyle.Fill;
            grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AllowUserToResizeRows = false;
            grid.BackgroundColor = Color.White; grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal; grid.GridColor = Color.FromArgb(235, 238, 242);
            grid.RowHeadersVisible = false; grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersHeight = 34; grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(239, 242, 246), ForeColor = Color.FromArgb(51, 71, 91), Font = BoldFont, Alignment = DataGridViewContentAlignment.MiddleLeft, Padding = new Padding(6, 0, 6, 0), SelectionBackColor = Color.FromArgb(239, 242, 246), SelectionForeColor = Color.FromArgb(51, 71, 91) };
            grid.DefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.White, ForeColor = Ink, Font = UiFont, Padding = new Padding(6, 0, 6, 0), SelectionBackColor = Color.FromArgb(221, 235, 251), SelectionForeColor = Color.FromArgb(20, 34, 48) };
            grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(250, 251, 252) };
            grid.RowTemplate.Height = 28;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;

            grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect=true;
            var locateMenu=new ContextMenuStrip();
            grid.Disposed+=(sender,args)=>locateMenu.Dispose();
            DataGridViewRow locateRow=null;
            locateMenu.Items.Add("全选",null,(sender,args)=>SelectVisibleRows());
            var locateItem=locateMenu.Items.Add("定位连接点",null,(sender,args)=>{
                string stage="建立锁作用域";
                try { using(var step=new LockingStep()) {
                    stage="核对活动项目";
                    VerifyActiveProject();
                    var snapshot=locateRow?.Tag as Snapshot;
                    if(locateRow?.DataGridView!=grid || !locateRow.Visible || !locateRow.Selected || grid.SelectedRows.Count!=1 || snapshot==null)
                        throw new InvalidOperationException("请在主表单选要定位的连接。");
                    stage="核对连接定义点";
                    var point=snapshot.Point;
                    if(point==null || !point.IsValid)
                        throw new InvalidOperationException("连接定义点已失效，未定位。");
                    stage="核对定义点所属项目";
                    if(!project.Equals(point.Project))
                        throw new InvalidOperationException("连接定义点不属于当前项目，未定位。");
                    stage="核对定义点放置状态";
                    if(!point.IsPlaced)
                        throw new InvalidOperationException("连接定义点当前未放置在图纸上，未定位。");
                    stage="核对定义点所属图页";
                    var page=point.Page;
                    if(page==null || !page.IsValid)
                        throw new InvalidOperationException("连接定义点没有有效的所属图页，未定位。");
                    stage="打开图页并选中定义点";
                    new Eplan.EplApi.HEServices.Edit().OpenPageWithPlacement(point);
                    stage="释放锁作用域";
                }
                    status.Text="已定位连接定义点；预览未提交。";
                } catch(Exception ex) { status.Text="定位（"+stage+"）："+ex.Message; }
            });
            grid.CellMouseDown+=(sender,e)=>{
                if(e.Button!=MouseButtons.Right || e.RowIndex<0)return;
                var row=grid.Rows[e.RowIndex];
                if(!(row.Tag is Snapshot))return;
                if(!row.Selected){grid.ClearSelection();row.Selected=true;}
                locateItem.Enabled=grid.SelectedRows.Count==1;
                locateRow=locateItem.Enabled ? row : null;
                locateMenu.Show(grid,grid.PointToClient(Cursor.Position));
            };
            string[] titles = { "页", "原线号", "预览线号", "源", "目标", "截面积", "颜色／编号", DescriptionColumn, "源端部处理", "目标端部处理", "位置" };
            for (int i = 0; i < titles.Length; i++)
            {
                int index = grid.Columns.Add(titles[i], titles[i]);
                grid.Columns[index].SortMode = DataGridViewColumnSortMode.Automatic;
            }
            foreach(string name in ExtraNames.Concat(new[]{"备注","截面积单位"})) {int i=grid.Columns.Add(name,name);grid.Columns[i].SortMode=DataGridViewColumnSortMode.Automatic;grid.Columns[i].Visible=name=="截面积单位";}
            FitGridColumns();
            grid.Columns["位置"].DisplayIndex=grid.Columns.Count-1;
            foreach (string title in new[] { "页", "原线号", "源", "目标", DescriptionColumn, "位置", "备注", "截面积单位" }) grid.Columns[title].ReadOnly = true;

            var preview = grid.Columns["预览线号"];
            preview.DefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(244, 249, 255), ForeColor = Color.FromArgb(21, 74, 128) };
            preview.HeaderCell.Style.ForeColor = AccentDark;

            grid.SortCompare += (sender,e) => {e.SortResult=DisplayValues.CompareGrid(Convert.ToString(e.CellValue1),Convert.ToString(e.CellValue2),e.Column.Name=="截面积"||ExtraNames.Contains(e.Column.Name));e.Handled=true;};
            grid.CellValueChanged += (sender, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                var row = grid.Rows[e.RowIndex];
                var snapshot = row.Tag as Snapshot;
                if (snapshot == null) return;
                if (grid.Columns[e.ColumnIndex].Name == DescriptionColumn &&
                    ReferenceEquals(snapshot.NoteText, snapshot.Description) &&
                    Cell(row, "备注") != Cell(row, DescriptionColumn))
                {
                    row.Cells["备注"].Value = row.Cells[DescriptionColumn].Value;
                    return;
                }
                UpdatePending();
            };
            grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        }

        void FitGridColumns()
        {
            // 只测量首批可见数据；长描述不应把其他列全部推出视口。
            var sample = grid.Rows.Cast<DataGridViewRow>().Where(r => r.Visible).Take(100).ToArray();
            foreach (DataGridViewColumn column in grid.Columns)
            {
                int header = TextRenderer.MeasureText(column.HeaderText, BoldFont).Width + 38;
                int width = header;
                foreach (var row in sample)
                {
                    string text = Convert.ToString(row.Cells[column.Index].Value);
                    if (text.Length > 80) text = text.Substring(0, 80);
                    width = Math.Max(width, Math.Min(340, TextRenderer.MeasureText(text, UiFont).Width + 20));
                }
                column.MinimumWidth = header;
                column.Width = width;
            }
        }

        Control BuildFooter()
        {
            pending.Dock = DockStyle.Right; pending.AutoSize = true; pending.TextAlign = ContentAlignment.MiddleRight;
            pending.ForeColor = Muted; pending.Font = CaptionFont; pending.Padding = new Padding(0, 0, 16, 0);
            status.Dock = DockStyle.Fill; status.TextAlign = ContentAlignment.MiddleLeft;
            status.ForeColor = Color.FromArgb(74, 90, 106); status.Font = CaptionFont; status.Padding = new Padding(16, 0, 0, 0);
            var host = new Panel { Dock = DockStyle.Bottom, Height = 40, BackColor = Color.White };
            host.Controls.Add(status); host.Controls.Add(pending);
            host.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Line });
            return host;
        }

        Button Button(string text, Action action, bool primary = false, bool statusOnly = false)
        {
            var b = new Button
            {
                Text = text, AutoSize = false, Height = ControlHeight,
                Width = TextRenderer.MeasureText(text, UiFont).Width + 26,
                Padding = new Padding(0), Margin = new Padding(0, 0, 8, 0),
                FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Font = UiFont,
                UseVisualStyleBackColor = false, BackColor = primary ? Accent : Color.FromArgb(248, 249, 251),
                ForeColor = primary ? Color.White : Ink
            };
            b.FlatAppearance.BorderSize = primary ? 0 : 1;
            b.FlatAppearance.BorderColor = Line;
            b.FlatAppearance.MouseOverBackColor = primary ? AccentDark : Color.FromArgb(233, 241, 250);
            b.FlatAppearance.MouseDownBackColor = primary ? AccentDark : Color.FromArgb(219, 232, 246);
            b.Click += (s, e) => { try { using(var step=new LockingStep()){VerifyActiveProject();action();} } catch (Exception ex) {
                if(statusOnly) status.Text=ex.Message.Replace("\r\n", " ");
                else MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            } };
            return b;
        }

        void UpdatePending()
        {
            int count = grid.Rows.Cast<DataGridViewRow>().Count(Dirty);
            pending.Text = count == 0 ? "无未写回修改" : "未写回修改 " + count + " 行";
            pending.ForeColor = count == 0 ? Muted : AccentDark;
        }

        static IEnumerable<ConnectionDefinitionPoint> Points(IEnumerable<Page> scope) { return scope.SelectMany(p=>p.AllPlacements.OfType<ConnectionDefinitionPoint>()); }
        static string Cell(DataGridViewRow r,string name) { return Convert.ToString(r.Cells[name].Value); }
        static bool Dirty(DataGridViewRow r) { var s=r.Tag as Snapshot; return s!=null && (ExtraDirty(r,s) || s.Description.Neutral!=Cell(r,DescriptionColumn) || s.Number!=Cell(r,"预览线号") || s.Section!=Cell(r,"截面积") || s.Color!=Cell(r,"颜色／编号") || s.SourceEnd!=Cell(r,"源端部处理") || s.TargetEnd!=Cell(r,"目标端部处理")); }
        internal static string OptionalText(PropertyValue value)
        {
            return ReferenceEquals(value,null) || value.IsEmpty ? string.Empty : value.ToString() ?? string.Empty;
        }
        static string Position(ConnectionDefinitionPoint p)
        {
            var props=((SymbolReference)p).Properties;
            string row=OptionalText(props.INSTANCE_POSID),col=OptionalText(props.INSTANCE_PATHID);
            var labels=new List<string>(); if(!string.IsNullOrWhiteSpace(row)) labels.Add("行 "+row); if(!string.IsNullOrWhiteSpace(col)) labels.Add("列 "+col);
            return labels.Count>0 ? string.Join(" · ",labels) : string.Format("X={0}, Y={1}",p.Location.X,p.Location.Y);
        }
        readonly Dictionary<DataGridViewRow,string> generatedTargets = new Dictionary<DataGridViewRow,string>();

        void UpdateTargetPreview(DataGridViewRow row, string target)
        {
            if (target != null)
            {
                row.Cells[DescriptionColumn].Value = target;
                generatedTargets[row] = target;
                return;
            }
            string previous;
            if (generatedTargets.TryGetValue(row, out previous) && Cell(row, DescriptionColumn) == previous)
                row.Cells[DescriptionColumn].Value = ((Snapshot)row.Tag).Description.Neutral;
            generatedTargets.Remove(row);
        }

        void Sequence(NamingMode mode)
        {
            grid.EndEdit();
            var ordered=VisibleRows().OrderBy(r=>((Snapshot)r.Tag).LoadOrder).OrderBy(r=>Cell(r,"页"),StringComparer.Ordinal);
            var rows=(mode==NamingMode.Vertical ? ordered.ThenBy(r=>((Snapshot)r.Tag).Point.Location.X).ThenByDescending(r=>((Snapshot)r.Tag).Point.Location.Y) : ordered.ThenByDescending(r=>((Snapshot)r.Tag).Point.Location.Y).ThenBy(r=>((Snapshot)r.Tag).Point.Location.X)).ToArray();
            var counts=new Dictionary<Tuple<RuleField,string>,int>();
            var previews=new List<string>(); var rule=naming.Get(mode);
            int[] structures={1300,1100,1400,1200,1600};
            foreach(var row in rows)
            {
                var p=((Snapshot)row.Tag).Point;
                var cache=new Dictionary<RuleField,string>();
                string text=rule.Render(field=>{
                    string result; if(cache.TryGetValue(field,out result)) return result;
                    if((int)field>=(int)RuleField.项目计数 && (int)field<=(int)RuleField.自定义结构计数)
                    {
                        string scope=field==RuleField.项目计数 ? "" : field==RuleField.页计数 ? p.Page.Name : OptionalText(p.Page.Properties[structures[(int)field-(int)RuleField.功能分配计数]]);
                        var key=Tuple.Create(field,scope); int n; if(!counts.TryGetValue(key,out n)) n=(int)start.Value; counts[key]=checked(n+1);
                        result=n.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    }
                    else if (field == RuleField.连接点)
                    {
                        var connections = p.Connections;
                        var pin = connections != null && connections.Length == 1 ? connections[0].StartPin : null;
                        result = pin?.Designation.ToString();
                        if (string.IsNullOrWhiteSpace(result))
                            throw new InvalidOperationException("无法确定唯一源连接点，已保留原预览。页 " + p.Page.Name + "，位置 " + Position(p));
                    }
                    else if(field==RuleField.电位) result=EndpointIndex.PotentialName(p.Connections?.FirstOrDefault());
                    else if((int)field>=1000) result=OptionalText(p.Properties[(int)field]);
                    else throw new InvalidOperationException("此编号模板需要端点数据："+field);
                    cache.Add(field,result); return result;
                });
                if(string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException("模板生成空线号，未应用本次预览。页："+p.Page.Name);
                previews.Add(text);
            }
            for(int i=0;i<rows.Length;i++) { rows[i].Cells["预览线号"].Value=previews[i]; UpdateTargetPreview(rows[i], null); }
            status.Text="已按所选模板生成 "+rows.Length+" 条预览，尚未写回。";
            UpdatePending();
        }
        void LoadScope(IEnumerable<ConnectionDefinitionPoint> points)
        {
            grid.EndEdit();
            points=points.ToArray();
            if(points.Any(p=>!p.IsValid || !project.Equals(p.Project)))throw new InvalidOperationException("读取范围包含失效或其他项目的对象，原预览已保留。");
            if(grid.Rows.Cast<DataGridViewRow>().Any(Dirty) && MessageBox.Show(this,"重新读取将放弃尚未写回的预览。继续？",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            var items=points.Where(p=>p.KindOfWire!=Connection.Enums.KindOfWire.Cable).Distinct().Select(p=>new Snapshot { Point=p, Number=OptionalText(p.Properties.CONNECTION_DESIGNATION), Color=OptionalText(p.Properties.CONNECTION_WIRENUMBER), Section=OptionalText(p.Properties.CONNECTION_WIRECROSSSECTION), SourceEnd=OptionalText(p.Properties.CONNECTION_TYPEOFENDSTOP_SOURCE), TargetEnd=OptionalText(p.Properties.CONNECTION_TYPEOFENDSTOP_DESTINATION) }).ToList();
            int progress=0; foreach(var s in items) {s.LoadOrder=progress;s.Description=TargetDescription.Read(s.Point,naming.TargetProperty,naming.TargetIndex);s.Unit=OptionalText(s.Point.Properties[31059]);s.Note=OptionalText(s.Point.Properties[20045]);s.Extra=ExtraIds.Select(id=>OptionalText(s.Point.Properties[id])).ToArray();if(++progress%50==0){status.Text="读取连接属性："+progress+" / "+items.Count;status.Refresh();}}
            foreach (var snapshot in items)
            {
                snapshot.NoteText = snapshot.Description.Id == 20045 && snapshot.Description.Index == 0
                    ? snapshot.Description : TargetDescription.Read(snapshot.Point, 20045);
                snapshot.Note = snapshot.NoteText.Neutral;
            }
            var endpoints=new EndpointIndex(project,items.Select(s=>s.Point));
            generatedTargets.Clear();
            grid.Rows.Clear();
            grid.Columns["备注"].ReadOnly = naming.TargetProperty == 20045 && naming.TargetIndex == 0;
            grid.Columns[DescriptionColumn].ReadOnly = false;
            grid.Columns[DescriptionColumn].HeaderText=naming.TargetProperty==31009 && naming.TargetIndex==0 ? DescriptionColumn : "目标属性 " + naming.TargetProperty + (naming.TargetIndex>0 ? "["+naming.TargetIndex+"]" : "");
            foreach(var s in items) { var p=s.Point; string source,target; bool empty=endpoints.Display(p,out source,out target); int i=grid.Rows.Add(p.Page.Name,s.Number,s.Number,source,target,s.Section,s.Color,s.Description.Neutral,s.SourceEnd,s.TargetEnd,Position(p)); var r=grid.Rows[i]; for(int j=0;j<ExtraNames.Length;j++)r.Cells[ExtraNames[j]].Value=s.Extra[j];r.Cells["备注"].Value=s.Note;r.Cells["截面积单位"].Value=DisplayUnit(s.Unit);r.Tag=s;MarkEmptyPin(r,empty); }
            RebuildScopeTree();
            status.Text = "已读取 " + items.Count + " 个非电缆连接定义点。编号与批改仅预览当前子树中符合筛选的行。";
            UpdatePending();
        }
        void NameEndpoints(bool io,bool sourceOnly=false)
        {
            grid.EndEdit();
            var rows=VisibleRows().OrderBy(r=>((Snapshot)r.Tag).LoadOrder).ToArray();
            if(rows.Length==0) { status.Text="请先读取连接定义点。"; return; }
            var index=new EndpointIndex(project, rows.Select(r=>((Snapshot)r.Tag).Point));
            if(sourceOnly && rows.Any(r=>{var snapshot=((Snapshot)r.Tag).Description; return snapshot.Id!=naming.TargetProperty || snapshot.Index!=naming.TargetIndex;})) throw new InvalidOperationException("目标属性或索引已改变，请重新读取当前范围以建立新快照。已有预览仍绑定原属性。");
            var next = new Dictionary<Tuple<RuleField,string>,int>();
            int[] structureIds = {1300,1100,1400,1200,1600};
            var values = rows.Select(row =>
            {
                var point = ((Snapshot)row.Tag).Point;
                var used = new HashSet<Tuple<RuleField,string>>();
                Func<RuleField,string> counter = field =>
                {
                    string scope = "";
                    if (field == RuleField.页计数) scope = point.Page.Name;
                    else if (field != RuleField.项目计数)
                        scope = OptionalText(point.Page.Properties[structureIds[(int)field - (int)RuleField.功能分配计数]]);
                    var key = Tuple.Create(field, scope);
                    used.Add(key);
                    int current;
                    return (next.TryGetValue(key, out current) ? current : (int)start.Value).ToString(System.Globalization.CultureInfo.InvariantCulture);
                };
                string target;
                string number = index.Preview(point,naming,io,sourceOnly,counter,out target);
                if (number != null)
                    foreach (var key in used)
                    {
                        int current;
                        next[key] = checked((next.TryGetValue(key,out current) ? current : (int)start.Value) + 1);
                    }
                return new {number,target};
            }).ToArray();
            int count=0;
            for(int i=0;i<rows.Length;i++) if(values[i].number!=null) { rows[i].Cells["预览线号"].Value=values[i].number; UpdateTargetPreview(rows[i], sourceOnly ? values[i].target : null); count++; }
            status.Text=string.Format("生成 {0} 条预览；跳过 {1} 条（连接未更新、端点不完整或不唯一）。尚未写回。",count,rows.Length-count);
            UpdatePending();
        }
        void Save()
        {
            grid.EndEdit(); var changed=grid.Rows.Cast<DataGridViewRow>().Where(Dirty).ToList();
            if(changed.Count==0) { status.Text="没有待写回的修改。"; return; }
            if(MessageBox.Show(this,"将写回全部已预览的修改，共 " + changed.Count + " 行（其中当前筛选隐藏 " + changed.Count(r=>!r.Visible) + " 行）。不修改样式。继续？",Text,MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
            using(var step=new LockingStep()) using(var manager=new UndoManager()) using(var undo=manager.CreateUndoStep()) using(var tx=new TransactionManager().CreateTransaction())
            {
                undo.SetUndoDescription("线号管理器：确认写回");
                try
                {
                    foreach(var row in changed)
                    {
                        var s=(Snapshot)row.Tag; var p=s.Point; p.SmartLock();
                        if(p.KindOfWire==Connection.Enums.KindOfWire.Cable || OptionalText(p.Properties.CONNECTION_DESIGNATION)!=s.Number || OptionalText(p.Properties.CONNECTION_WIRECROSSSECTION)!=s.Section || OptionalText(p.Properties.CONNECTION_WIRENUMBER)!=s.Color || OptionalText(p.Properties.CONNECTION_TYPEOFENDSTOP_SOURCE)!=s.SourceEnd || OptionalText(p.Properties.CONNECTION_TYPEOFENDSTOP_DESTINATION)!=s.TargetEnd)
                            throw new InvalidOperationException("连接定义点已变化，请重新读取。");
                        s.Description.UpdateLocked(p,Cell(row,DescriptionColumn));
                        if (!ReferenceEquals(s.NoteText, s.Description)) s.NoteText.UpdateLocked(p, Cell(row,"备注"));
                        WriteExtra(row,s);
                        if(s.Number!=Cell(row,"预览线号")) p.Properties.CONNECTION_DESIGNATION=Cell(row,"预览线号");
                        if(s.Section!=Cell(row,"截面积")) p.Properties.CONNECTION_WIRECROSSSECTION=Cell(row,"截面积");
                        if(s.Color!=Cell(row,"颜色／编号")) p.Properties.CONNECTION_WIRENUMBER=Cell(row,"颜色／编号");
                        if(s.SourceEnd!=Cell(row,"源端部处理")) p.Properties.CONNECTION_TYPEOFENDSTOP_SOURCE=Cell(row,"源端部处理");
                        if(s.TargetEnd!=Cell(row,"目标端部处理")) p.Properties.CONNECTION_TYPEOFENDSTOP_DESTINATION=Cell(row,"目标端部处理");
                    }
                    tx.Commit();
                }
                catch { tx.Abort(); throw; }
            }
            Close();
        }
    }
}
