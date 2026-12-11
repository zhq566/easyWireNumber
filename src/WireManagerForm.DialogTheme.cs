using System.Drawing;
using System.Windows.Forms;

namespace EasyWireNumber
{
    internal sealed partial class WireManagerForm
    {
        internal static void ApplyDialogTheme(Form dialog)
        {
            dialog.Font = UiFont;
            dialog.ForeColor = Ink;
            dialog.BackColor = Canvas;
            dialog.Padding = new Padding(12);
            StyleChildren(dialog);
        }

        static void StyleChildren(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                c.Font = UiFont;
                c.ForeColor = Ink;
                var b = c as Button;
                if (b != null)
                {
                    bool primary = b.DialogResult == DialogResult.OK || b.Text.StartsWith("保存");
                    b.FlatStyle = FlatStyle.Flat;
                    b.UseVisualStyleBackColor = false;
                    b.BackColor = primary ? AccentDark : Color.White;
                    b.ForeColor = primary ? Color.White : Ink;
                    b.FlatAppearance.BorderColor = Line;
                    b.FlatAppearance.MouseOverBackColor = primary ? AccentDark : Color.FromArgb(233,241,250);
                    b.MinimumSize = new Size(TextRenderer.MeasureText(b.Text, UiFont).Width+24, ControlHeight);
                }
                else if (c is DataGridView)
                {
                    var g = (DataGridView)c;
                    g.EnableHeadersVisualStyles = false;
                    g.BackgroundColor = Color.White;
                    g.BorderStyle = BorderStyle.FixedSingle;
                    g.GridColor = Line;
                    g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(239,242,246);
                    g.ColumnHeadersDefaultCellStyle.ForeColor = Ink;
                    g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Ink;
                    g.ColumnHeadersDefaultCellStyle.SelectionBackColor = g.ColumnHeadersDefaultCellStyle.BackColor;
                    g.ColumnHeadersDefaultCellStyle.Font = BoldFont;
                    g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
                    g.DefaultCellStyle.ForeColor = Ink;
                    g.DefaultCellStyle.BackColor = Color.White;
                    g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(221,235,251);
                    g.DefaultCellStyle.SelectionForeColor = Color.FromArgb(20,34,48);
                    g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250,251,252);
                    g.RowTemplate.Height = 28;
                    foreach (DataGridViewRow row in g.Rows) row.Height = 28;
                    g.EditingControlShowing += (s,e) => { e.Control.ForeColor = Ink; e.Control.BackColor = Color.White; };
                    continue;
                }
                else if (c is FlowLayoutPanel || c is TabPage) c.BackColor = Color.White;
                else if (c is TextBoxBase || c is ComboBox || c is ListBox || c is NumericUpDown) c.BackColor = Color.White;
                StyleChildren(c);
            }
        }
    }
}
