// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    async Task VerifySourceProjects(Action<bool, string> check)
    {
        var dir = Path.Combine(test!, "Projeto em pasta");
        var tree = new ProjectTree(dir);
        SaveTree(tree);
        string file = Path.Combine(dir, "Assets", "Scripts", "Giro.cs");
        var reader = new ProjectTree(dir);
        check(tree.Count >= 22 && File.Exists(file) && File.Exists(Path.Combine(dir, "Assets", "Editor", "Atelie.cs"))
            && JsonNode.DeepEquals(project, reader.ReadProject()), "Salvar pasta com fontes C#, JSON e mídias sem perda");
        check(IsProjectPath(dir) && IsProjectPath(tree.Manifest), "Abrir pasta e índice pelo Explorador");
        const string marker = "// Edição externa no arquivo C#";
        File.AppendAllText(file, "\n" + marker);
        string before = project.ToJsonString();
        bool blocked = false;
        try { SaveTo(tree.Manifest); } catch (IOException) { blocked = true; }
        check(blocked && tree.ChangedFile() != null && File.ReadAllText(file).EndsWith(marker) && project.ToJsonString() == before,
            "Ctrl+S preserva uma edição externa concorrente");
        await ReloadFolderAsync();
        check(sourceFolder != tree && project.Objects("scripts").Any(s => s.S("code").EndsWith(marker)) && saved == project.ToJsonString(),
            "Recarregar fontes e validar a pasta");
        History(false);
        check(project.ToJsonString() == before, "Desfazer recarga preserva a versão em memória");
        History(true);
        var stamp = File.GetLastWriteTimeUtc(file);
        var mat = project.Objects("materials").First();
        string name = mat.S("name");
        mat["name"] = "Material com nome novo";
        var other = Path.Combine(dir, "Assets", "Materials", "Material com nome novo.mat.json");
        File.WriteAllText(other, "Rascunho");
        blocked = false;
        try { SaveTo(tree.Manifest); } catch (IOException) { blocked = true; }
        check(blocked && File.ReadAllText(other) == "Rascunho", "Salvar não substitui arquivos fora do índice");
        File.Delete(other);
        SaveTo(tree.Manifest);
        check(File.Exists(other) && !File.Exists(Path.Combine(dir, "Assets", "Materials", name + ".mat.json")) && File.GetLastWriteTimeUtc(file) == stamp &&
            File.ReadAllText(file).EndsWith(marker) && JsonNode.DeepEquals(project, reader.ReadProject()), "Renomear material mantém vínculos e horário dos scripts");
        bool rejected = false;
        try { reader.Resolve("Assets/Scripts/..\\fora.cs"); } catch (InvalidDataException) { rejected = true; }
        check(rejected && Directory.GetFiles(Path.Combine(Documents, "Backups"), "*.somnium").Length > 0,
            "Recusar caminhos relativos indevidos e guardar versão portátil");
        string portable = Path.Combine(test!, "Pasta portátil.somnium");
        SaveTo(portable);
        check(sourceFolder == null && JsonNode.DeepEquals(Read(portable), project), "Salvar como arquivo portátil desconecta a pasta");
        check(!WindowInstance.IsOpen(ProjectRequest.Key(tree.Manifest)) && WindowInstance.IsOpen(ProjectRequest.Key(portable)),
            "Salvar como transfere o registro do editor para o novo caminho");
        string occupiedPath = Path.Combine(test!, "Em edição.somnium");
        using (var otherWindow = new Form())
        using (var lease = WindowInstance.TryAcquire(ProjectRequest.Key(occupiedPath), otherWindow))
        {
            bool conflict = false;
            try { SaveTo(occupiedPath); } catch (IOException) { conflict = true; }
            check(lease != null && conflict && !File.Exists(occupiedPath) && filename == portable,
                "Salvar como evita sobrescrever um projeto aberto em outro editor");
        }
        string missing = Path.Combine(test!, "Diretório ausente", "Novo arquivo.somnium");
        bool unwritable = false;
        try { SaveTo(missing); } catch (IOException) { unwritable = true; }
        check(unwritable && WindowInstance.IsOpen(ProjectRequest.Key(portable)) && !WindowInstance.IsOpen(ProjectRequest.Key(missing)),
            "Falha de gravação mantém o registro anterior e libera o destino");
        await VerifyPortableConflict(portable, check);
    }

    async Task VerifyPortableConflict(string path, Action<bool, string> check)
    {
        // A mesma proteção deve valer depois de salvar e ao reabrir uma cópia.
        foreach (bool reopen in new[] { false, true })
        {
            if (reopen) await OpenInitialProject(ProjectRequest.Open(path));
            string document = project.ToJsonString();
            var stamp = File.GetLastWriteTimeUtc(path);
            byte[] original = File.ReadAllBytes(path);
            var outside = Read(path);
            string name = outside.S("name");
            outside["name"] = (name[0] == 'X' ? "Y" : "X") + name[1..];
            File.WriteAllText(path, outside.ToJsonString());
            File.SetLastWriteTimeUtc(path, stamp);
            byte[] changed = File.ReadAllBytes(path);
            bool refused = false;
            try { SaveTo(path); } catch (IOException) { refused = true; }
            check(refused && changed.Length == original.Length && !original.SequenceEqual(changed) &&
                File.ReadAllBytes(path).SequenceEqual(changed) && project.ToJsonString() == document && filename == path,
                "Mesmo tamanho e data preservam edição externa " + (reopen ? "após reabrir" : "após salvar"));
            string copy = Path.Combine(test!, reopen ? "Resgate 2.somnium" : "Resgate 1.somnium");
            SaveTo(copy);
            check(File.ReadAllBytes(path).SequenceEqual(changed) && JsonNode.DeepEquals(Read(copy), project),
                "Salvar como mantém as duas versões depois de detectar um conflito");
            path = copy;
        }
        SaveTo(path);
        check(!unsavedProject && JsonNode.DeepEquals(Read(path), project),
            "Uma cópia sem alterações externas continua gravável");
        check(RecentProjects.List(Documents).Single(p => p.Path == path).SavedEditor == Hub.VersionName,
            "O editor registra no perfil a versão que gravou a cópia portátil");
    }
}
