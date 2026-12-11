using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Eplan.EplApi.DataModel;

namespace EasyWireNumber
{
    internal sealed partial class WireManagerForm
    {
        static string ReportEndpoint(Function function, string pin, bool target)
        {
            if (function == null || string.IsNullOrWhiteSpace(function.Name)) return "";
            string name = function.Name;
            if (!(target && function is Eplan.EplApi.DataModel.EObjects.Terminal))
            {
                pin=EndpointIndex.EndpointName(function,pin);
                if (string.IsNullOrWhiteSpace(pin)) return "";
                if(!name.EndsWith(":"+pin,StringComparison.Ordinal))name += ":" + pin;
            }
            int startIndex = name.IndexOf('-');
            return startIndex < 0 ? "" : name.Substring(startIndex);
        }

        static IEnumerable<string> StructureNames(TreeNodeCollection nodes)
        {
            foreach (TreeNode node in nodes)
            {
                if (!string.IsNullOrEmpty(node.Name)) yield return node.Name;
                foreach (var name in StructureNames(node.Nodes)) yield return name;
            }
        }

        void ExportWireReport()
        {
            grid.EndEdit();
            var rows = grid.Rows.Cast<DataGridViewRow>().Where(r => r.Tag is Snapshot).ToArray();
            if (rows.Length == 0) { status.Text = "请先读取连接定义点。"; return; }
            using (var dialog = new SaveFileDialog { Title = "导出全部已读定义点的线号表", Filter = "Excel 工作簿 (*.xlsx)|*.xlsx", FileName = "线号表.xlsx" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                int[] ids = {1520,1320,1120,1420,1220,1620};
                string[] labels = {"文档类型","功能分配","功能代号","安装地点","位置","自定义结构"};
                var structures = rows.Select(r => ((Snapshot)r.Tag).Point.Page).Distinct().ToDictionary(page => page, page => ids.Select(id => OptionalText(page.Properties[id])).ToArray());
                var used = StructureNames(scopeTree.Nodes).Distinct(StringComparer.Ordinal)
                    .Select(name => Array.IndexOf(labels, name)).Where(index => index >= 0).ToArray();
                var sheet = new List<string[]> { used.Select(i => labels[i]).Concat(new[]{"源","目标","完整页名","线号","截面积","颜色或编号","并联数量","源端部处理","目标端部处理","线长"}).ToArray() };
                foreach (var row in rows)
                {
                    var point = ((Snapshot)row.Tag).Point;
                    var connections = point.Connections;
                    var connection = connections == null ? null : connections.FirstOrDefault();
                    string source = "", target = "", parallel = "";
                    if (connection != null)
                    {
                        source = ReportEndpoint(connection.StartSymbolReference as Function, connection.StartPin?.Name, false);
                        target = ReportEndpoint(connection.EndSymbolReference as Function, connection.EndPin?.Name, true);
                        parallel = connections.Length.ToString(CultureInfo.InvariantCulture);
                    }
                    var values = structures[point.Page];
                    sheet.Add(used.Select(i => values[i]).Concat(new[]{source,target,Cell(row,"页"),Cell(row,"预览线号"),Cell(row,"截面积"),Cell(row,"颜色／编号"),parallel,Cell(row,"源端部处理"),Cell(row,"目标端部处理"),Cell(row,"导线长度")}).ToArray());
                }
                XlsxExport.Write(dialog.FileName, sheet);
                status.Text = "已导出全部已读范围的线号表，共 " + rows.Length + " 行。";
            }
        }
    }
}
