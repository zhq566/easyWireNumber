using System;
using System.Drawing;
using System.Windows.Forms;

namespace EasyWireNumber
{
    internal sealed partial class WireManagerForm
    {
        string statusDetails;
        Form statusPopup;

        void EnableStatusDetails()
        {
            status.TextChanged += (s,e) => { statusDetails = null; statusPopup?.Close(); };
            status.MouseHover += (s,e) => {
                if (statusPopup != null || string.IsNullOrWhiteSpace(status.Text)) return;
                var anchor = status.RectangleToScreen(status.ClientRectangle);
                var area = Screen.FromRectangle(anchor).WorkingArea;
                var popup = new Form { Text = "状态明细", FormBorderStyle = FormBorderStyle.SizableToolWindow,
                    ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Font = UiFont,
                    Size = new Size(Math.Min(680,area.Width),Math.Min(statusDetails == null ? 150 : 360,area.Height)) };
                popup.Location = new Point(Math.Max(area.Left,Math.Min(anchor.Left,area.Right-popup.Width)),
                    Math.Max(area.Top,Math.Min(area.Bottom-popup.Height,anchor.Top-popup.Height)));
                var log = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical, BackColor = Color.White, Text = statusDetails ?? status.Text };
                popup.Controls.Add(log);
                popup.KeyPreview = true;
                popup.KeyDown += (sender,key) => { if (key.KeyCode == Keys.Escape) popup.Close(); };
                popup.Deactivate += (sender,args) => popup.Close();
                popup.FormClosed += (sender,args) => statusPopup = null;
                statusPopup = popup;
                popup.Show(this);
                log.Select(0,0);
            };
        }

        void ShowAbout()
        {
            using (var stream = typeof(WireManagerForm).Assembly.GetManifestResourceStream("EasyWireNumber.Coffee.jpg"))
            {
                if (stream == null) { MessageBox.Show(this,"未找到插件内置的赞赏码图片。","关于"); return; }
                using (var image = Image.FromStream(stream))
                using (var dialog = new Form { Text = "关于 easyWireNumber", StartPosition = FormStartPosition.CenterParent,
                    ShowInTaskbar = false, MinimizeBox = false, ClientSize = new Size(490,530) })
                {
                    var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
                    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                    layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                    layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    layout.Controls.Add(new System.Windows.Forms.Label { AutoSize = true, Dock = DockStyle.Fill,
                        Text = "easyWireNumber · EPLAN 线号管理插件\r\n用于查看、筛选和批量修改线号，以及放置、对齐和删除连接定义点。" },0,0);
                    layout.Controls.Add(new PictureBox { Dock = DockStyle.Fill, Image = image, SizeMode = PictureBoxSizeMode.Zoom },0,1);
                    layout.Controls.Add(new System.Windows.Forms.Label { AutoSize = true, Dock = DockStyle.Fill,
                        Text = "赞赏完全自愿，仅作请作者喝杯咖啡，不是购买插件或技术服务。不赞赏不影响任何功能；赞赏也不产生服务承诺或额外权益。" },0,2);
                    var close = new Button { Text = "关闭", DialogResult = DialogResult.OK, Anchor = AnchorStyles.Right, AutoSize = true };
                    layout.Controls.Add(close,0,3);
                    dialog.Controls.Add(layout);
                    dialog.CancelButton = close;
                    ApplyDialogTheme(dialog);
                    dialog.ShowDialog(this);
                }
            }
        }
    }
}
