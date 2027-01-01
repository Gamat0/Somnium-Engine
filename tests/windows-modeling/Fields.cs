// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class ModelingEditor
{
    internal void VerifyFields(Action<bool, string> check)
    {
        var text = vector[0].Controls.OfType<TextBox>().Single();
        text.Text = "1,75"; check(vector[0].Value == 1.75m, "Número com vírgula");
        text.Text = "-0.5"; check(vector[0].Value == -.5m, "Número com ponto");
        text.Text = "erro"; check(vector[0].Value == -.5m, "Conservar valor após entrada inválida");
        transform.SelectedIndex = 2;
        check(vector.All(n => n.Value == 1), "Restaurar fator unitário ao escolher escala");
        transform.SelectedIndex = 0;
        check(vector.All(n => n.Value == 0), "Restaurar deslocamento nulo ao voltar para mover");
        check(targets[destination.SelectedIndex] == ModelingTarget.Update, "Destino padrão de uma malha reeditável");
        destination.SelectedIndex = targets.IndexOf(ModelingTarget.Library);
        fileName.Text = "Ensaio";
    }

    internal void RequestSave() => apply.PerformClick();
}

internal sealed partial class Studio
{
    void ModalChecks(ModelingSource source)
    {
        ModelingSave? accepted = null;
        using var form = new ModelingEditor(source, scene.S("id"), ActiveEntity, warp, async save =>
        {
            await Task.Yield(); accepted = save;
        });
        form.StartPosition = FormStartPosition.Manual;
        form.Opacity = 0;
        form.Location = new(-16000, -16000);
        form.Shown += (_, _) => form.BeginInvoke(() =>
        {
            form.VerifyFields(Check);
            form.RequestSave();
        });
        var result = form.ShowDialog();
        Check(result == DialogResult.OK && accepted != null && accepted.Target == ModelingTarget.Library &&
            accepted.Name == "Ensaio.glb", "Aplicar com validação assíncrona e destino explícito");
    }

    static unsafe void CompareIfAvailable(string image)
    {
        string other = Path.Combine("..", "gpu", image);
        if (!File.Exists(other)) return;
        using var a = new Bitmap(other);
        using var b = new Bitmap(image);
        if (a.Size != b.Size) throw new InvalidDataException("Tamanhos de captura distintos.");
        var rect = new Rectangle(Point.Empty, a.Size);
        var x = a.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var y = b.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        long delta = 0, changed = 0;
        try
        {
            for (int i = 0; i < a.Height; i++)
            {
                var rowA = (byte*)x.Scan0 + i * x.Stride;
                var rowB = (byte*)y.Scan0 + i * y.Stride;
                for (int k = 0; k < a.Width * 4; k += 4)
                {
                    int error = Math.Abs(rowA[k] - rowB[k]) + Math.Abs(rowA[k + 1] - rowB[k + 1]) + Math.Abs(rowA[k + 2] - rowB[k + 2]);
                    delta += error;
                    if (error > 24) changed++;
                }
            }
        }
        finally { a.UnlockBits(x); b.UnlockBits(y); }
        double total = (double)a.Width * a.Height;
        double mae = delta / (3 * total);
        if (mae > 1.5 || changed > total * .01) throw new InvalidDataException("Diferença em " + image);
        Console.WriteLine($"GPU × WARP   ·   {image}   ·   erro médio RGB {mae:0.0000} / 255");
    }
}
