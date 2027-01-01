// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// Um modelo é um projeto portátil normal. A capa e os metadados ao lado
// permitem desenhar a biblioteca sem ler todas as cenas a cada abertura.
internal sealed record UserTemplate(string File, string Cover, string Name, string Mode, string Description);
internal static class TemplateShelf
{
    internal static List<UserTemplate> ReadTemplates(string modelsFolder)
    {
        var result = new List<UserTemplate>();
        var root = new DirectoryInfo(modelsFolder);
        if (!root.Exists) return result;
        var entries = root.EnumerateDirectories().Where(d => !d.Attributes.HasFlag(FileAttributes.ReparsePoint) && !d.Name.StartsWith('.'));
        foreach (var child in entries.OrderByDescending(d => d.LastWriteTime))
        {
            try
            {
                string info = Path.Combine(child.FullName, "Modelo.json"), file = Path.Combine(child.FullName, "Modelo.somnium"), cover = Path.Combine(child.FullName, "Capa.jpg");
                if (!new[] { info, file, cover }.All(f => File.Exists(f) && !File.GetAttributes(f).HasFlag(FileAttributes.ReparsePoint))) continue;
                if (new FileInfo(info).Length > 8192 || new FileInfo(cover).Length > 375000 || new FileInfo(file).Length > 96 * 1024 * 1024) continue;
                var data = Read(info);
                if (data.N("format") != 1 || data.S("name") == "") continue;
                result.Add(new(file, cover, data.S("name"), data.S("mode"), data.S("description")));
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or InvalidOperationException)
            {
                Debug.WriteLine(e);
            }
        }
        return result;
    }
    internal static UserTemplate StoreTemplate(string modelsFolder, bool warp, JsonObject data, string name)
    {
        if (name.Length is < 1 or > 256) throw new InvalidDataException("O nome do modelo precisa ter de 1 a 256 caracteres.");
        var start = data.Item("scenes", data.S("start")) ?? throw new InvalidDataException("Selecione uma cena inicial.");
        using var surface = new DirectView { Visible = false, Size = new Size(640, 360) };
        using var renderer = new SceneRenderer(surface.Handle, 640, 360, Path.Combine(Root, "Shaders"), warp);
        renderer.Render(data, start, 0);
        using var frame = renderer.Capture();
        using var jpeg = new MemoryStream();
        frame.Save(jpeg, ImageFormat.Jpeg);
        string cover = "data:image/jpeg;base64," + Convert.ToBase64String(jpeg.GetBuffer(), 0, (int)jpeg.Length);
        if (cover.Length > 500000) throw new InvalidDataException("Capa muito grande para o modelo.");
        var copy = data.DeepClone().AsObject();
        copy["id"] = Id(); copy["name"] = name; copy["updated"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); copy["cover"] = cover;
        string raw = copy.ToJsonString();
        if (System.Text.Encoding.UTF8.GetByteCount(raw) > 96 * 1024 * 1024)
            throw new InvalidDataException("O projeto mais a miniatura excede 96 MiB.");
        int scenes = data.A("scenes").Count, items = data.A("assets").Count;
        string mode = start.S("mode"), description = $"{start.S("name")}    ·    {scenes} {(scenes == 1 ? "cena" : "cenas")}    ·    {items} {(items == 1 ? "recurso" : "recursos")}";
        string id = copy.S("id");
        Directory.CreateDirectory(modelsFolder);
        string shortName = Studio.SafeName(name);
        if (shortName.Length > 56) shortName = shortName[..(char.IsHighSurrogate(shortName[55]) ? 55 : 56)];
        string stage = Path.Combine(modelsFolder, ".novo-" + id), target = Path.Combine(modelsFolder, shortName + " - " + id[..8]);
        Directory.CreateDirectory(stage);
        try
        {
            File.WriteAllText(Path.Combine(stage, "Modelo.somnium"), raw);
            File.WriteAllBytes(Path.Combine(stage, "Capa.jpg"), jpeg.ToArray());
            File.WriteAllText(Path.Combine(stage, "Modelo.json"), JsonSerializer.Serialize(new { format = 1, name, mode, description }, new JsonSerializerOptions { WriteIndented = true }));
            Directory.Move(stage, target);
        }
        catch
        {
            foreach (string part in new[] { "Modelo.somnium", "Capa.jpg", "Modelo.json" }) File.Delete(Path.Combine(stage, part));
            Directory.Delete(stage); throw;
        }
        return new(Path.Combine(target, "Modelo.somnium"), Path.Combine(target, "Capa.jpg"), name, mode, description);
    }
}

internal sealed partial class Studio
{
    string ModelsFolder => Path.Combine(Documents, "Modelos");
    List<UserTemplate> ReadTemplates() => TemplateShelf.ReadTemplates(ModelsFolder);
    UserTemplate StoreTemplate(JsonObject data, string name) => TemplateShelf.StoreTemplate(ModelsFolder, warp, data, name);
    void SaveAsTemplate()
    {
        if (!CanEdit) return;
        if (activeField?.Focused == true) view.Focus();
        string? name = Ask(this, "Guardar modelo no Hub", project.S("name"));
        if (string.IsNullOrWhiteSpace(name)) return;
        Run("Criando modelo…", async () =>
        {
            using var session = new NativeSession();
            var valid = await session.ValidateAsync(project.DeepClone().AsObject());
            if (IsDisposed) return;
            var template = StoreTemplate(valid, name.Trim());
            Log("Modelo criado em " + template.File);
        });
    }
    static async Task<JsonObject> CreateFromModel(string file, string title)
    {
        if (title.Length is < 1 or > 256) throw new InvalidDataException("O nome precisa ter de 1 a 256 caracteres.");
        using var session = new NativeSession();
        var doc = await session.ValidateAsync(Read(file));
        doc["name"] = title; doc["id"] = Id(); doc["updated"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return doc;
    }
}
