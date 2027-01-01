// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// O campo fechado acompanha a paleta do editor e a lista mantém navegação,
// seleção por teclado, acessibilidade e rolagem nativas do ComboBox.
internal sealed class EditorChoice : ComboBox
{
    public EditorChoice(int width)
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        FlatStyle = FlatStyle.Flat;
        Font = Face(12.5f);
        Width = width;
        ItemHeight = 18;
        BackColor = Chrome.Field;
        ForeColor = Chrome.Light;
        IntegralHeight = false;
        DropDownHeight = 228;
        MaxDropDownItems = 12;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.DoubleBuffer | ControlStyles.ResizeRedraw, true);
        SelectedIndexChanged += (_, _) => Invalidate();
        GotFocus += (_, _) => Invalidate();
        LostFocus += (_, _) => Invalidate();
        DropDownClosed += (_, _) => Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Chrome.Field);
        using var outline = new Pen(Focused ? Chrome.Active : Chrome.Split);
        e.Graphics.DrawRectangle(outline, 0, 0, Width - 1, Height - 1);
        PaintText(e.Graphics, SelectedItem?.ToString() ?? "", new Rectangle(6, 0, Width - 28, Height),
            12.5f, Enabled ? Chrome.Light : Chrome.Quiet);
        Symbols.Draw(e.Graphics, "drop", Width - 19, (Height - 14) / 2, 14, Chrome.Text);
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        using var brush = new SolidBrush(e.State.HasFlag(DrawItemState.Selected) ? Chrome.Blue : Chrome.Field);
        e.Graphics.FillRectangle(brush, e.Bounds);
        if (e.Index >= 0 && e.Index < Items.Count)
            PaintText(e.Graphics, Items[e.Index]?.ToString() ?? "", e.Bounds, 12.5f, Chrome.Light);
    }
}
