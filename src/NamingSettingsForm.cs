using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EasyWireNumber
{
    internal sealed class NamingSettingsForm : Form
    {
        readonly NamingSettings draft;
        readonly Dictionary<NamingMode, DataGridView> grids = new Dictionary<NamingMode, DataGridView>();
        readonly TextBox separator = new TextBox();
        readonly NumericUpDown property = new NumericUpDown { Minimum=1, Maximum=int.MaxValue };
        readonly NumericUpDown index = new NumericUpDown { Minimum=0, Maximum=int.MaxValue };
        internal NamingSettings Result { get { return draft; } }
        internal NamingSettingsForm(NamingSettings current)
        {
            draft = new NamingSettings { BetweenEndpoints=current.BetweenEndpoints, TargetProperty=current.TargetProperty, TargetIndex=current.TargetIndex,
                NumberTextHeight=Positive(current.NumberTextHeight,NamingSettings.DefaultNumberTextHeight), SectionTextHeight=Positive(current.SectionTextHeight,NamingSettings.DefaultSectionTextHeight), WireColorTextHeight=Positive(current.WireColorTextHeight,NamingSettings.DefaultWireColorTextHeight) };
            Text="命名规则设置"; StartPosition=FormStartPosition.CenterParent; MinimumSize=new Size(680,440); Size=new Size(820,530);
            var tabs=new TabControl { Dock=DockStyle.Fill };
            string[] names={"源 → 目标","设备：连接点","IO 连接点","标识 + 序号","从左到右","从上到下"};
            foreach(var rule in current.Rules.OrderBy(r=>r.Mode))
            {
                var tab=new TabPage(names[(int)rule.Mode]); tabs.TabPages.Add(tab);
                var grid=new DataGridView { Dock=DockStyle.Fill, AllowUserToAddRows=false, AllowUserToDeleteRows=false, RowHeadersVisible=false, SelectionMode=DataGridViewSelectionMode.FullRowSelect, MultiSelect=false, AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill };
                grid.Columns.Add(new DataGridViewComboBoxColumn { HeaderText="占位符",DataSource=Enum.GetValues(typeof(RuleField)),ValueType=typeof(RuleField) });
                foreach(var title in new[]{"固定文本","最少位数","填充数字"}) grid.Columns.Add(title,title);
                foreach(DataGridViewColumn col in grid.Columns) col.SortMode=DataGridViewColumnSortMode.NotSortable;
                foreach(var part in rule.Parts) grid.Rows.Add(part.Field,part.Text,part.Width,part.Fill);
                grids.Add(rule.Mode,grid);
                var bar=new FlowLayoutPanel { Dock=DockStyle.Top,AutoSize=true };
                AddButton(bar,"添加",()=>{int i=grid.Rows.Add(RuleField.固定文本,"",0,0); grid.CurrentCell=grid.Rows[i].Cells[1];});
                AddButton(bar,"移除",()=>{if(grid.CurrentRow!=null)grid.Rows.RemoveAt(grid.CurrentRow.Index);});
                AddButton(bar,"上移",()=>MoveRow(grid,-1)); AddButton(bar,"下移",()=>MoveRow(grid,1));
                if(rule.Mode==NamingMode.SourceTarget) { AddField(bar,"两端分隔符",separator); separator.Text=current.BetweenEndpoints; }
                if(rule.Mode==NamingMode.SplitEndpoints) { AddField(bar,"目标属性",property); AddField(bar,"索引（0=无）",index); property.Value=current.TargetProperty; index.Value=current.TargetIndex; }
                tab.Controls.Add(grid); tab.Controls.Add(bar);
            }
            var colors=new TabPage("样式文字"); tabs.TabPages.Add(colors);
            var fields=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(12)};
            colors.Controls.Add(fields);
            fields.Controls.Add(new Label {AutoSize=true,Text="颜色与文字大小（mm）；默认：线号 红 1.80、颜色代号 黑 1.30、线径 黑 1.30。",Margin=new Padding(3,0,3,6)});
            var numberStyle=AddColor(fields,"线号文字",current.NumberTextColor,v=>draft.NumberTextColor=v,draft.NumberTextHeight,v=>draft.NumberTextHeight=v);
            var sectionStyle=AddColor(fields,"线径文字",current.SectionTextColor,v=>draft.SectionTextColor=v,draft.SectionTextHeight,v=>draft.SectionTextHeight=v);
            var wireStyle=AddColor(fields,"颜色代号文字",current.WireColorTextColor,v=>draft.WireColorTextColor=v,draft.WireColorTextHeight,v=>draft.WireColorTextHeight=v);
            fields.Controls.Add(new Label {AutoSize=true,Text="横竖共用。仅修改选中样式时应用；还原使用 308 / CDP 的默认颜色和文字大小。"});
            fields.Controls.Add(new Label {AutoSize=true,Text="加大文字后如与相邻属性重叠，请在 EPLAN 中微调属性位置。",ForeColor=SystemColors.GrayText});
            var footer=new FlowLayoutPanel {Dock=DockStyle.Bottom,AutoSize=true,FlowDirection=FlowDirection.RightToLeft};
            var cancel=new Button {Text="取消",DialogResult=DialogResult.Cancel}; footer.Controls.Add(cancel); CancelButton=cancel;
            AddButton(footer,"保存设置",Store);
            AddButton(footer,"恢复默认配置",()=>{
                var defaults=NamingSettings.Defaults();
                foreach(var rule in defaults.Rules){
                    var grid=grids[rule.Mode]; grid.CancelEdit(); grid.Rows.Clear();
                    foreach(var part in rule.Parts) grid.Rows.Add(part.Field,part.Text,part.Width,part.Fill);
                }
                separator.Text=defaults.BetweenEndpoints; property.Value=defaults.TargetProperty; index.Value=defaults.TargetIndex;
                numberStyle.Color.SelectedIndex=ColorIndex(defaults.NumberTextColor); sectionStyle.Color.SelectedIndex=ColorIndex(defaults.SectionTextColor); wireStyle.Color.SelectedIndex=ColorIndex(defaults.WireColorTextColor);
                numberStyle.Height.Value=(decimal)defaults.NumberTextHeight; sectionStyle.Height.Value=(decimal)defaults.SectionTextHeight; wireStyle.Height.Value=(decimal)defaults.WireColorTextHeight;
            });
            Controls.Add(tabs); Controls.Add(footer);
            WireManagerForm.ApplyDialogTheme(this);
        }
        static void AddButton(Control host,string name,Action action) { var b=new Button {Text=name,AutoSize=true}; b.Click+=(s,e)=>action(); host.Controls.Add(b); }
        static double Positive(double value,double fallback) { return value>0 && value<=100 && !double.IsNaN(value) ? value : fallback; }
        static void AddField(Control host,string name,Control input) {host.Controls.Add(new Label {Text=name,AutoSize=true,Margin=new Padding(6,7,2,0)}); input.Width=80; host.Controls.Add(input);}
        static int ColorIndex(short? color) { return !color.HasValue||color==NamingSettings.FromLayer?0:color.Value+1; }
        sealed class TextStyleRow { internal ComboBox Color; internal NumericUpDown Height; }
        TextStyleRow AddColor(Control host,string title,short? current,Action<short?> set,double currentHeight,Action<double> setHeight)
        {
            var row=new FlowLayoutPanel {AutoSize=true};host.Controls.Add(row);
            var box=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};AddField(row,title,box);box.Width=170;
            string[] names={"黑","红","黄","绿","青","蓝","品红","白"};
            box.Items.Add("随图层");
            for(int i=0;i<256;i++)box.Items.Add(i+" · "+(i<8?names[i]:i==252?"深灰":i==253?"灰":"EPLAN 色号"));
            var sample=new ColorSample();row.Controls.Add(sample);
            Action refresh=()=>{
                int id=box.SelectedIndex-1;bool known=id>=0;
                sample.Text=known?"颜色参考":"以图层实际颜色为准";
                sample.ResizeSample();var ink=known?ReferenceInk(id):SystemColors.GrayText;
                sample.Ink=ink;sample.Paper=!known?SystemColors.Control:(ink.R*299+ink.G*587+ink.B*114>128000?Color.Black:Color.White);
                sample.Refresh();
            };
            box.SelectedIndexChanged+=(s,e)=>{set(box.SelectedIndex==0?NamingSettings.FromLayer:(short)(box.SelectedIndex-1));refresh();};
            Shown+=(s,e)=>refresh();
            box.SelectedIndex=ColorIndex(current);
            var height=new NumericUpDown {DecimalPlaces=2,Increment=0.1m,Minimum=0.1m,Maximum=100m,Value=Math.Min(100m,Math.Max(0.1m,(decimal)currentHeight)),TextAlign=HorizontalAlignment.Right};
            AddField(row,"大小 / mm",height);
            height.ValueChanged+=(s,e)=>setHeight((double)height.Value);
            setHeight((double)height.Value);
            return new TextStyleRow {Color=box,Height=height};
        }
        sealed class ColorSample : Control
        {
            internal Color Ink=SystemColors.ControlText, Paper=SystemColors.Control;
            internal ColorSample(){Text="颜色参考";AccessibleName=Text;TabStop=false;DoubleBuffered=true;}
            protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);ResizeSample();}
            protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);ResizeSample();}
            internal void ResizeSample(){var size=TextRenderer.MeasureText(Text,Font);Size=new Size(size.Width+12,size.Height+8);}
            protected override void OnPaint(PaintEventArgs e){e.Graphics.Clear(Paper);TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);}
        }
        static Color ReferenceInk(int id)
        {
            Color[] basic={Color.Black,Color.Red,Color.Yellow,Color.Lime,Color.Cyan,Color.Blue,Color.Magenta,Color.White,Color.Gray,Color.Silver};
            if(id<10)return basic[id];
            if(id>=250){int gray=new[]{51,80,96,128,192,255}[id-250];return Color.FromArgb(gray,gray,gray);}
            int group=(id-10)/10,shade=(id-10)%10;double hue=group/4.0;
            int v=new[]{255,204,153,127,76}[shade/2],lo=shade%2==0?0:v/2;
            int mid=(int)Math.Round(lo+(v-lo)*(1-Math.Abs(hue%2-1)));
            switch((int)hue){case 0:return Color.FromArgb(v,mid,lo);case 1:return Color.FromArgb(mid,v,lo);case 2:return Color.FromArgb(lo,v,mid);case 3:return Color.FromArgb(lo,mid,v);case 4:return Color.FromArgb(mid,lo,v);default:return Color.FromArgb(v,lo,mid);}
        }
        static void MoveRow(DataGridView grid,int offset)
        {
            if(grid.CurrentRow==null || !grid.EndEdit())return;
            int from=grid.CurrentRow.Index,to=from+offset; if(to<0 || to>=grid.Rows.Count)return;
            var values=grid.Rows[from].Cells.Cast<DataGridViewCell>().Select(c=>c.Value).ToArray();
            grid.Rows.RemoveAt(from); grid.Rows.Insert(to,values); grid.CurrentCell=grid.Rows[to].Cells[0];
        }
        void Store()
        {
            try
            {
                draft.Rules.Clear();
                foreach(var item in grids)
                {
                    if(!item.Value.EndEdit()) throw new FormatException("请先完成当前单元格的编辑。");
                    var rule=new NamingTemplate {Mode=item.Key};
                    foreach(DataGridViewRow r in item.Value.Rows)
                    {
                        int width,fill; if(!int.TryParse(Convert.ToString(r.Cells[2].Value),out width)||!int.TryParse(Convert.ToString(r.Cells[3].Value),out fill)) throw new FormatException("最少位数和填充数字必须为整数。");
                        rule.Parts.Add(new RulePart {Field=(RuleField)r.Cells[0].Value,Text=Convert.ToString(r.Cells[1].Value),Width=width,Fill=fill});
                    }
                    draft.Rules.Add(rule);
                }
                draft.BetweenEndpoints=separator.Text; draft.TargetProperty=(int)property.Value; draft.TargetIndex=(int)index.Value;
                draft.Save(NamingSettings.UserPath); DialogResult=DialogResult.OK;
            }
            catch(Exception ex) {MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
    }
}
