// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Security.Cryptography;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    enum BookmarkAction { Browse, Save, Rename, Update, Remove }
    const int BookmarkLimit = 64, BookmarkNameLimit = 64;
    // Só a pose e a projeção pertencem ao favorito. Não grave componentes,
    // referências, efeitos nem os planos de corte da câmera da partida.
    sealed record SceneBookmark(string Name, float X, float Y, float Z, float Pitch, float Yaw, float Roll,
        bool Ortho, float Size, float Fov, float Depth, float Fit, bool Planar)
    {
        public bool Valid() => ValidBookmarkName(Name) && MathF.Abs(X) <= 1e9f && MathF.Abs(Y) <= 1e9f &&
            MathF.Abs(Z) <= 1e9f && MathF.Abs(Pitch) <= 1e6f && MathF.Abs(Yaw) <= 1e6f && MathF.Abs(Roll) <= 1e6f &&
            Size is >= .1f and <= 10000 && Fov is >= 5 and <= 165 &&
            Depth is >= .05f and <= 4500 && Fit is >= 0 and <= 1000 &&
            (!Planar || Ortho && Pitch == 0 && Yaw == 0 && Roll == 0);
        public JsonObject Lens()
        {
            var result = new JsonObject
            {
                ["position"] = Coordinates(new(X, Y, Z)),
                ["rotation"] = Coordinates(new(Pitch, Yaw, Roll)),
                ["camera"] = new JsonObject
                {
                    ["projection"] = Ortho ? "orthographic" : "perspective", ["size"] = Size, ["fov"] = Fov
                }
            };
            if (Fit > 0) result["fitAspect"] = Fit;
            return result;
        }
        public string Caption() => Planar ? $"2D   {Size:0.##} u" : Ortho ? $"Ortográfica   {Size:0.##} u" : $"Perspectiva   {Fov:0.#}°";
    }

    sealed record BookmarkFile(int Version, string Project, string Scene, List<SceneBookmark> Views);
    static readonly JsonSerializerOptions BookmarkFormat = new() { RespectRequiredConstructorParameters = true };
    List<SceneBookmark> sceneBookmarks = [];
    string bookmarkPath = "", bookmarkError = "";
    byte[]? bookmarkSource;
    int SceneBookmarkCount => sceneBookmarks.Count;
    bool CanUseSceneBookmarks => CanEdit && gpu != null && space.Visible && viewportDrag == DragKind.None;
    static bool ValidBookmarkName(string name) => name is { Length: > 0 and <= BookmarkNameLimit }
        && name == name.Trim() && !name.Any(char.IsControl);

    string SceneBookmarkPath()
    {
        // Nunca use nomes ou identificadores fornecidos pelo projeto como segmentos de caminho.
        var ids = JsonSerializer.SerializeToUtf8Bytes(new[] { project.S("id"), scene.S("id") });
        return Path.Combine(Documents, "Preferencias", "FavoritosDeCamera", Convert.ToHexString(SHA256.HashData(ids)) + ".json");
    }

    static byte[]? ReadBookmarkBytes(string path)
    {
        var folder = new DirectoryInfo(Path.GetDirectoryName(path)!);
        var file = new FileInfo(path);
        if (folder.Exists && folder.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
            file.Exists && file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("Local de favoritos inválido.");
        if (!file.Exists) return null;
        using var input = file.OpenRead();
        if (input.Length is <= 0 or > 131072) throw new InvalidDataException("Tamanho de favoritos inválido.");
        var bytes = new byte[(int)input.Length];
        input.ReadExactly(bytes);
        return bytes;
    }

    void ResetSceneBookmarks()
    {
        sceneBookmarks = []; bookmarkSource = null; bookmarkError = bookmarkPath = "";
        if (player || covers || project.S("id") == "" || scene.S("id") == "") return;
        bookmarkPath = SceneBookmarkPath();
        try
        {
            bookmarkSource = ReadBookmarkBytes(bookmarkPath);
            if (bookmarkSource == null) return;
            var data = JsonSerializer.Deserialize<BookmarkFile>(bookmarkSource, BookmarkFormat);
            if (data is not { Version: 1, Views.Count: <= BookmarkLimit } || data.Project != project.S("id")
                || data.Scene != scene.S("id") || data.Views.Any(v => v == null || !v.Valid()) ||
                data.Views.DistinctBy(v => v.Name, StringComparer.OrdinalIgnoreCase).Count() != data.Views.Count)
                throw new InvalidDataException("Conteúdo de favoritos inválido.");
            sceneBookmarks = data.Views;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            bookmarkError = "Falha ao ler os favoritos. O arquivo foi preservado.";
            Debug.WriteLine(e.Message);
        }
    }

    SceneBookmark CaptureSceneBookmark(string name)
    {
        // EyePose resolve também a câmera inicial com pai, sem materializar nem mover a lente do editor.
        var pose = EyePose();
        var p = pose.Translation;
        var r = lens == null ? Euler(pose) : SceneData.Vec(lens["rotation"]);
        var settings = (lens ?? GameLens())?["camera"];
        return new(name, p.X, p.Y, p.Z, r.X, r.Y, r.Z, IsOrtho,
            Math.Clamp((float)settings.N("size", 10), .1f, 10000), Math.Clamp((float)settings.N("fov", 50), 5, 165),
            lens == null ? FocusDistance(pose) : focusDepth, (float)lens.N("fitAspect"), FlatView);
    }

    string ChangeSceneBookmark(BookmarkAction action, int index, string text = "")
    {
        if (!CanUseSceneBookmarks || bookmarkPath != SceneBookmarkPath()) return "Reabra os favoritos na vista Cena.";
        if (bookmarkError != "") return bookmarkError;
        if (action != BookmarkAction.Save && (index < 0 || index >= sceneBookmarks.Count)) return "Escolha um favorito.";
        string name = text.Trim();
        if (action is BookmarkAction.Save or BookmarkAction.Rename)
        {
            if (!ValidBookmarkName(name)) return $"Use um nome de 1 a {BookmarkNameLimit} caracteres.";
            int existing = sceneBookmarks.FindIndex(v => v.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0 && (action == BookmarkAction.Save || index != existing)) return "Já existe um favorito com esse nome.";
        }
        var next = sceneBookmarks.ToList();
        switch (action)
        {
            case BookmarkAction.Save:
                if (next.Count >= BookmarkLimit) return $"O limite é de {BookmarkLimit} favoritos por cena.";
                next.Add(CaptureSceneBookmark(name)); break;
            case BookmarkAction.Rename: next[index] = next[index] with { Name = name }; break;
            case BookmarkAction.Update: next[index] = CaptureSceneBookmark(next[index].Name); break;
            case BookmarkAction.Remove: next.RemoveAt(index); break;
            default: return "Escolha uma ação.";
        }
        if (next.Any(v => !v.Valid())) return "O enquadramento atual está fora dos limites da câmera.";
        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(new BookmarkFile(1, project.S("id"), scene.S("id"), next));
            Directory.CreateDirectory(Path.GetDirectoryName(bookmarkPath)!);
            var current = ReadBookmarkBytes(bookmarkPath);
            if (!current.AsSpan().SequenceEqual(bookmarkSource.AsSpan()))
                return "Os favoritos mudaram. Reabra a lista antes de salvar.";
            string temp = bookmarkPath + "." + Id() + ".tmp";
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    file.Write(bytes); file.Flush(true);
                }
                File.Move(temp, bookmarkPath, current != null);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            bookmarkSource = bytes; sceneBookmarks = next;
            tools.Invalidate();
            return "";
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Debug.WriteLine(e.Message);
            return "Não foi possível gravar os favoritos no perfil local.";
        }
    }

    string RestoreSceneBookmark(int index)
    {
        if (!CanUseSceneBookmarks || bookmarkPath != SceneBookmarkPath()) return "Reabra os favoritos na vista Cena.";
        if (index < 0 || index >= sceneBookmarks.Count) return "Escolha um favorito.";
        var item = sceneBookmarks[index];
        var restored = item.Lens();
        if (orientationLock)
        {
            var a = Quaternion.CreateFromRotationMatrix(ViewBasis(EyePose()));
            var b = Quaternion.CreateFromRotationMatrix(SceneData.Transform(restored));
            if (item.Planar != FlatView || MathF.Abs(Quaternion.Dot(a, b)) < .9999999f)
                return "Desbloqueie a orientação para abrir esta vista.";
        }
        ApplyPlanarBookmark(item.Planar);
        lens = restored; focusDepth = item.Depth;
        viewportMenu = ViewMenu.None;
        ViewTab(false);
        Log("Enquadramento restaurado   ·   " + item.Name);
        return "";
    }

    void OpenSceneBookmarks() => ShowSceneBookmarks(false);
    void SaveSceneBookmark() => ShowSceneBookmarks(true);
    void ShowSceneBookmarks(bool save)
    {
        if (!CanUseSceneBookmarks) return;
        viewportMenu = ViewMenu.None; needsFrame = true;
        ResetSceneBookmarks();
        using var palette = new SceneBookmarkPalette(this, save);
        palette.ShowDialog(this);
        if (!IsDisposed && CanUseSceneBookmarks) view.Focus();
    }
}
