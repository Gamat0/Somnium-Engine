// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal static class PlayTestUi
{
    internal static Button Command(string label, int width, Action command, bool primary = false)
    {
        var button = Btn(label, width, command);
        button.Height = 26;
        button.TabStop = true;
        button.Font = Face(12.5f, primary);
        button.ForeColor = primary ? Color.White : Chrome.Light;
        button.BackColor = primary ? Chrome.Blue : Chrome.Button;
        button.FlatAppearance.MouseOverBackColor = primary ? Chrome.Active : Chrome.Over;
        button.FlatAppearance.MouseDownBackColor = Chrome.Selected;
        return button;
    }
    internal static TextBox Field(string value, int width, int limit = 256) => new()
    {
        Text = value,
        Width = width,
        MaxLength = limit,
        BorderStyle = BorderStyle.FixedSingle,
        ForeColor = Chrome.Light,
        BackColor = Chrome.Split,
        Font = Face(13)
    };
    internal static void InitWindow(Form dialog, Size size, Size min)
    {
        dialog.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        dialog.BackColor = Chrome.Black;
        dialog.ForeColor = Chrome.Light;
        dialog.Font = Face(12.5f);
        dialog.AutoScaleMode = AutoScaleMode.None;
        dialog.StartPosition = FormStartPosition.CenterParent;
        dialog.ShowInTaskbar = false;
        dialog.MinimumSize = min;
        dialog.ClientSize = size;
    }
    internal static bool Confirm(IWin32Window owner, string message) =>
        MessageBox.Show(owner, message, "Somnium  /  Testes de jogo", MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    internal static string Decimal(double value) => value.ToString("R", CultureInfo.InvariantCulture);
    internal static double Number(string raw)
    {
        if (double.TryParse(raw.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double n)
            && double.IsFinite(n)) return n;
        throw new InvalidDataException("Digite um número finito.");
    }
    internal static int Integer(string raw)
    {
        if (int.TryParse(raw.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int n)) return n;
        throw new InvalidDataException("Digite uma quantidade inteira positiva ou zero.");
    }
    internal static string Duration(int steps)
    {
        int minutes = steps / 3600, seconds = steps / 60 % 60;
        return $"{minutes:00}:{seconds:00}.{steps % 60:00}";
    }
}
