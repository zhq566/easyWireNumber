using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EasyWireNumber
{
    internal sealed partial class WireManagerForm
    {
        const string MappingDefaults="0.08=28\r\n0.15=26\r\n0.2=24\r\n0.3=22\r\n0.5=20\r\n0.75=18\r\n1.5=16\r\n2.5=14\r\n4=12\r\n6=10\r\n10=8\r\n16=6\r\n25=4\r\n25=3\r\n35=2\r\n35=1\r\n50=0\r\n70=00\r\n95=000\r\n120=0000";
        static string MappingPath {get{return Path.Combine(Path.GetDirectoryName(NamingSettings.UserPath),"awg-mapping.txt");}}
        static string MappingText(){return File.Exists(MappingPath)?File.ReadAllText(MappingPath):MappingDefaults;}
        static string[][] ParseMapping(string text)
        {
            var pairs=text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(line=>line.Split('=').Select(x=>x.Trim()).ToArray()).ToArray();
            foreach(var p in pairs){decimal area;if(p.Length!=2 || !decimal.TryParse(p[0],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out area)||area<=0 || p[1].Length==0)throw new FormatException("每行格式应为：正数截面积=AWG 规格。");}
            if(pairs.Length==0)throw new FormatException("映射表不能为空。"); return pairs;
        }
        void EditMapping()
        {
            using(var dlg=new Form{Text="AWG 映射",StartPosition=FormStartPosition.CenterParent,Width=520,Height=520})
            {
                var table=new DataGridView {Dock=DockStyle.Fill, RowHeadersVisible=false, AllowUserToAddRows=false, AllowUserToDeleteRows=false, MultiSelect=false, SelectionMode=DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
                table.Columns.Add("awg","AWG 规格"); table.Columns.Add("area","截面积（mm²）");
                foreach(DataGridViewColumn c in table.Columns)c.SortMode=DataGridViewColumnSortMode.NotSortable;
                foreach(var pair in ParseMapping(MappingText())) table.Rows.Add(pair[1],pair[0]);
                var actions=new FlowLayoutPanel {Dock=DockStyle.Bottom,AutoSize=true};
                var add=new Button {Text="新增"}; var remove=new Button {Text="删除"}; var save=new Button {Text="保存映射"}; var cancel=new Button {Text="取消",DialogResult=DialogResult.Cancel};
                add.Click+=(s,e)=>{int i=table.Rows.Add();table.CurrentCell=table.Rows[i].Cells[0];table.BeginEdit(true);};
                remove.Click+=(s,e)=>{if(table.CurrentRow!=null)table.Rows.RemoveAt(table.CurrentRow.Index);};
                save.Click+=(s,e)=>{
                    try {
                        if(!table.EndEdit())return;
                        var lines=new System.Collections.Generic.List<string>();
                        foreach(DataGridViewRow row in table.Rows){
                            try {lines.Add(DisplayValues.MappingLine(Convert.ToString(row.Cells[0].Value),Convert.ToString(row.Cells[1].Value),row.Index+1));}
                            catch(FormatException){table.CurrentCell=row.Cells[0];throw;}
                        }
                        string text=string.Join(Environment.NewLine,lines); ParseMapping(text);
                        Directory.CreateDirectory(Path.GetDirectoryName(MappingPath)); string temp=MappingPath+Guid.NewGuid().ToString("N")+".tmp";
                        try{File.WriteAllText(temp,text);if(File.Exists(MappingPath))File.Replace(temp,MappingPath,null);else File.Move(temp,MappingPath);}finally{if(File.Exists(temp))File.Delete(temp);}
                        dlg.DialogResult=DialogResult.OK;
                    } catch(Exception ex){MessageBox.Show(dlg,ex.Message,dlg.Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
                };
                actions.Controls.AddRange(new Control[]{add,remove,save,cancel}); dlg.CancelButton=cancel;
                dlg.Controls.Add(table);dlg.Controls.Add(actions);dlg.Controls.Add(new Label {Text="相同规格按首行匹配；00 等 AWG 规格保留前导零。",AutoSize=true,Dock=DockStyle.Top});
                ApplyDialogTheme(dlg); dlg.ShowDialog(this);
            }
        }
        void ConvertGauge()
        {
            grid.EndEdit(); var pairs=ParseMapping(MappingText());int changed=0,skipped=0;
            foreach(var row in VisibleRows().ToArray())
            {
                string unit, value;
                if (!GaugeConversion.TryConvert(pairs, Cell(row,"截面积单位"), Cell(row,"截面积"), out unit, out value))
                {
                    skipped++;
                    continue;
                }
                row.Cells["截面积"].Value = value;
                row.Cells["截面积单位"].Value = unit;
                changed++;
            }
            status.Text="单位转换预览 "+changed+" 行；单位未知或无匹配映射保留原值 "+skipped+" 行。";UpdatePending();
        }
        static string DisplayUnit(string raw){return raw=="3"?"AWG":raw=="1"?"mm²":raw;}
        static readonly string[] ExtraNames={"源套管截面","目标套管截面","源剥线长度","目标剥线长度","导线长度"};
        static readonly int[] ExtraIds={31053,31054,31055,31056,31003};
        static bool ExtraDirty(DataGridViewRow row,Snapshot snap)
        {
            return snap.Note != Cell(row,"备注") || DisplayUnit(snap.Unit) != Cell(row,"截面积单位")
                || ExtraNames.Where((name,i) => snap.Extra[i] != Cell(row,name)).Any();
        }
        static void WriteExtra(DataGridViewRow row,Snapshot snap)
        {
            var props=snap.Point.Properties;string unit=Cell(row,"截面积单位");
            if(DisplayUnit(snap.Unit)!=unit || snap.Section!=Cell(row,"截面积")){
                if(OptionalText(props[31059])!=snap.Unit)throw new InvalidOperationException("截面积单位已变化，请重新读取。");
                if(DisplayUnit(snap.Unit)!=unit)props[31059]=unit=="AWG"?3:unit=="mm²"?1:throw new InvalidOperationException("未知的目标单位。");
            }
            for(int i=0;i<ExtraIds.Length;i++){string v=Cell(row,ExtraNames[i]);if(v==snap.Extra[i])continue;if(OptionalText(props[ExtraIds[i]])!=snap.Extra[i])throw new InvalidOperationException(ExtraNames[i]+"已变化，请重新读取。");props[ExtraIds[i]]=v;}
        }
    }
}
