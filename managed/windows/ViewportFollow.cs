// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // O enquadramento pertence à vista de edição, fora do documento e da câmera do jogo.
    sealed class FollowView(string sceneId, string primary, string[] members, bool center, JsonObject camera,
        Vector3 pivot, Vector3 eye)
    {
        public readonly string Scene = sceneId, Primary = primary;
        public readonly string[] Members = members;
        public readonly bool Center = center;
        public readonly JsonObject Camera = camera;
        public Vector3 Origin = pivot, Last = pivot, Eye = eye;
    }

    FollowView? following;
    (FollowView State, Vector3 Last, JsonNode Position)? followBeforePlay;

    void SetFollowMode(bool playing)
    {
        if (playing)
        {
            if (following is { } active)
                followBeforePlay ??= (active, active.Last, active.Camera["position"]!.DeepClone());
            return;
        }
        // A partida pode trocar de cena ou destruir o alvo e liberar a trava.
        // Recupere a posição da vista original mesmo nesse caso, sem voltar a travá-la.
        if (followBeforePlay is { } saved && lens == saved.State.Camera)
        {
            saved.State.Last = saved.Last;
            saved.State.Camera["position"] = saved.Position;
            needsFrame = true;
        }
        followBeforePlay = null;
    }

    void ReleaseFollow()
    {
        if (following == null) return;
        following = null;
        needsFrame = true;
    }

    void CheckFollowSelection()
    {
        if (following is { } state && (selected != state.Primary || !SelectedIds.SequenceEqual(state.Members)))
            ReleaseFollow();
    }

    // Reutilize as matrizes que o renderizador já resolveu para os pais e a interpolação física.
    Vector3? FollowPivot(string[] members, string primary, bool center)
    {
        var min = new Vector3(float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity);
        foreach (var id in members)
        {
            if (gpu?.ResolvedPosition(id) is not { } p || !float.IsFinite(p.X + p.Y + p.Z)) return null;
            if (!center && id != primary) continue;
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        return float.IsFinite(min.X) ? (min + max) * .5f : null;
    }

    void ToggleFollowSelection()
    {
        if (following != null) { ReleaseFollow(); return; }
        if (!EditingView || viewportDrag != DragKind.None) return;
        if (needsFrame) DrawFrame();
        var members = SelectedIds.ToArray();
        if (members.Length == 0 || FollowPivot(members, selected, centerMode) is not { } pivot)
        {
            Log("Selecione objetos ativos e visíveis para acompanhar na Cena.");
            return;
        }
        FocusSelection();
        if (lens != null)
            following = new(scene.S("id"), selected, members, centerMode, lens, pivot, EyePose().Translation);
        needsFrame = true;
    }

    void RememberFollowView()
    {
        if (following is not { } state) return;
        state.Origin = state.Last;
        state.Eye = EyePose().Translation;
    }

    void FollowSelectionFrame(JsonObject source)
    {
        CheckFollowSelection();
        if (following is not { } state) return;
        if (lens != state.Camera || source.S("id") != state.Scene)
        {
            ReleaseFollow();
            return;
        }
        // A projeção usada para converter o ponteiro em unidades de mundo deve permanecer
        // estável até confirmar ou cancelar uma transformação.
        if (viewportDrag is DragKind.Move or DragKind.Rotate or DragKind.Scale or DragKind.Rect) return;
        if (FollowPivot(state.Members, state.Primary, state.Center) is not { } pivot)
        {
            ReleaseFollow();
            return;
        }
        if (pivot == state.Last) return;
        if (viewportDrag == DragKind.Orbit) orbitPivot += pivot - state.Last;
        state.Last = pivot;
        // A referência fixa evita acumular erro a cada quadro e ao voltar de Jogar.
        state.Camera["position"] = Coordinates(state.Eye + (pivot - state.Origin));
    }
}
