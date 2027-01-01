// SPDX-License-Identifier: MIT
using static Somnium.Windows.ModelingEditor;

namespace Somnium.Windows;

internal sealed partial class SplineEditor
{
    void SetupPath(string current)
    {
        var page = pages[2];
        Heading(page, "Objeto da cena", 6);
        string[] labels = entities.Length == 0 ? ["Sem objetos"] :
            entities.Select((e, i) => $"{i + 1}    {e.S("name")}").ToArray();
        targetBox = page.Add(new ModelingChoice(281, labels), 12, 39);
        int chosen = Array.FindIndex(entities, e => e.S("id") == current);
        if (chosen < 0) chosen = Array.FindIndex(entities, e => e["mesh"] != null);
        targetBox.SelectedIndex = Math.Max(0, chosen);
        targetBox.Enabled = entities.Length > 0;
        string IdOfCurrent() => entities.Length == 0 ? "" : entities[targetBox.SelectedIndex].S("id");
        View.Placement = new(IdOfCurrent());
        targetBox.SelectedIndexChanged += (_, _) =>
        {
            View.ObjectPreview = null;
            Placement(p => p with { EntityId = IdOfCurrent() });
        };
        LabelAt(page, "Orientação", 12, 72, 102);
        facing = page.Add(new ModelingChoice(181, ["Manter a original", "Tangente    +Z", "Câmera    −Z"]), 112, 72);
        facing.SelectedIndexChanged += (_, _) => Placement(p => p with { Facing = (SplineFacing)facing.SelectedIndex });
        anchor = ButtonAt(page, "Início no objeto", 12, 104, 135, () => Placement(p => p with { Anchor = !p.Anchor }),
            "Deslocar o percurso para que o primeiro ponto coincida com o objeto em seu espaço local.");
        useObject = ButtonAt(page, "Prévia do objeto", 151, 104, 142, PreviewObject,
            "Exibir a forma e a escala no lugar dos marcadores, sem texturas ou animações.");
        LabelAt(page, "Lateral", 12, 139, 51);
        lateral = Number(page, "Deslocamento para a direita", 66, 139, 81, -10000, 10000, 0, .1m, 2,
            n => Placement(p => p with { Lateral = (float)n }));
        LabelAt(page, "Altura", 155, 139, 50);
        lift = Number(page, "Deslocamento acima da curva", 211, 139, 82, -10000, 10000, 0, .1m, 2,
            n => Placement(p => p with { Lift = (float)n }));

        Heading(page, "Distribuição", 174);
        LabelAt(page, "Cópias visuais", 12, 208, 110);
        copies = Number(page, "Quantidade de cópias", 123, 208, 73, 1, 512, 12, 1, 0, n => Placement(p => p with { Copies = (int)n }));
        markers = ButtonAt(page, "Marcadores", 199, 206, 94, () => Toggle(() => View.Markers = !View.Markers));
        ends = ButtonAt(page, "Incluir pontas", 12, 239, 135, () => Placement(p => p with { IncludeEnds = !p.IncludeEnds }));
        spacing = LabelAt(page, "", 155, 240, 146);
        scatter = ButtonAt(page, "Usar destino   •   Distribuir cópias", 12, 271, 281, () => SetOutput(SplineOutput.Scatter),
            "Criar um grupo com cópias visuais estáticas. O objeto original permanece intacto.");

        Heading(page, "Animação por trajetória", 310);
        LabelAt(page, "Duração em segundos", 12, 344, 161);
        duration = Number(page, "Duração do clipe", 176, 344, 117, .01m, 3600, 5, .25m, 2,
            d => Placement(p => p with { Duration = (double)d }));
        loop = ButtonAt(page, "Repetir", 12, 377, 135, () => Placement(p => p with { Loop = !p.Loop }));
        pingPong = ButtonAt(page, "Ir e voltar", 151, 377, 142, () =>
        {
            returning = false;
            Placement(p => p with { PingPong = !p.PingPong });
        });
        animate = ButtonAt(page, "Usar destino   •   Criar trajetória", 12, 409, 281, () => SetOutput(SplineOutput.Animate),
            "Gravar trilhas de animação no objeto escolhido ao aplicar ao projeto.");
        targetInfo = LabelAt(page, "", 12, 448, 281, 81);
        LabelAt(page, "Aplique ao projeto para concluir. O GLB editável acompanha os dois destinos.", 12, 530, 281, 56);
    }

    internal void PreviewObject()
    {
        if (View.ObjectPreview != null) { View.ObjectPreview = null; View.RefreshCurve(); return; }
        if (entities.Length == 0) return;
        try
        {
            View.ObjectPreview = new SplineObject(project, entities[targetBox.SelectedIndex]);
            if (Target == SplineOutput.Animate) SetTime(View.Phase);
            else View.Markers = true;
            View.RefreshCurve();
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException or JsonException
            or OverflowException or FormatException)
        {
            status.ForeColor = Warn; status.Text = ex.Message + " Os marcadores continuam disponíveis.";
        }
    }

    internal void SetOutput(SplineOutput target)
    {
        int index = outputs.IndexOf(target);
        if (index < 0) return;
        destination.SelectedIndex = index;
        View.Focus();
    }
    internal void Placement(Func<SplinePlacement, SplinePlacement> change)
    {
        if (syncing || saving) return;
        View.Placement = change(View.Placement);
        View.RefreshCurve();
    }
    void SyncPath()
    {
        var placement = View.Placement;
        var target = entities.Length == 0 ? null : entities[targetBox.SelectedIndex];
        copies.Value = placement.Copies; duration.Value = (decimal)placement.Duration;
        lateral.Value = (decimal)placement.Lateral; lift.Value = (decimal)placement.Lift;
        facing.SelectedIndex = (int)placement.Facing;
        Active(anchor, placement.Anchor); Active(markers, View.Markers);
        Active(ends, placement.IncludeEnds); ends.Enabled = !State.Path.Closed && placement.Copies > 1;
        Active(loop, placement.Loop); Active(pingPong, placement.PingPong);
        int steps = !State.Path.Closed && placement.IncludeEnds ? placement.Copies - 1 : placement.Copies;
        spacing.Text = steps <= 0 ? "No centro" : $"Passo    {View.Samples.Length / steps:0.###} u";
        scatter.Enabled = target?["mesh"] != null && target["mesh"].S("shape") != "terrain";
        useObject.Enabled = scatter.Enabled && target?["mesh"].S("shape") is not ("text" or "sprite");
        Active(useObject, View.ObjectPreview != null);
        animate.Enabled = target != null && !target.B("locked") && target["stateMachine"] == null;
        Active(scatter, Target == SplineOutput.Scatter); Active(animate, Target == SplineOutput.Animate);
        targetInfo.Text = target == null ? "Adicione um objeto à cena para usar o percurso."
            : View.ObjectPreview != null && View.Markers && View.ObjectPreview.Geometry.Indices.Length * (long)placement.Copies > 6000000
                ? "A prévia ultrapassaria 2 milhões de triângulos e usa marcadores. As cópias manterão a malha original."
            : View.ObjectPreview != null ? "A prévia usa a geometria sem texturas e sem animação interna. As cópias mantêm o componente de malha do objeto."
            : Target == SplineOutput.Scatter ? scatter.Enabled
                ? "As cópias herdam a malha e a escala. Scripts, animação e colisores ficam apenas no objeto original."
                : "Escolha um objeto com malha para distribuir cópias."
            : !animate.Enabled ? "Para animar, escolha um objeto desbloqueado e sem controlador de animação."
            : target["animator"] != null ? "A trajetória substitui o movimento existente. As demais trilhas serão ajustadas à duração escolhida."
            : $"Velocidade média de {View.Samples.Length / placement.Duration:0.##} u/s. Use Espaço para reproduzir a prévia. Os marcadores são ilustrativos.";
    }
}
