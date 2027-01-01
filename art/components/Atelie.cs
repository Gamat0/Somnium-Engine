// SPDX-License-Identifier: MIT
using System;
using System.Numerics;
using Somnium.Editor;

public static class Atelie
{
    [MenuItem("Prisma/Criar escada")]
    public static void Escada(EditorContext cena, int degraus = 8,
        float altura = 0.25f, float largura = 2, bool colisao = true)
    {
        if (degraus < 1 || degraus > 128 || altura <= 0 || largura <= 0)
            throw new ArgumentException("Use de 1 a 128 degraus e medidas positivas.");

        var inicio = cena.Selection.Count == 0 ? Vector3.Zero : cena.Selection[0].Position;
        var criados = new EditorObject[degraus];
        for (int i = 0; i < degraus; ++i)
        {
            var bloco = cena.Create("box", $"Degrau {i+1:00}");
            float h = altura * (i + 1);
            bloco.Position = inicio + new Vector3(0, h / 2, -i * 0.7f);
            bloco.Scale = new Vector3(largura, h, 0.7f);
            bloco.Set("mesh", "color", i % 2 == 0 ? "#3abbad" : "#f8d570");
            if (colisao) cena.AddComponent(bloco, "collider");
            criados[i] = bloco;
        }
        cena.Select(criados);
        cena.Log($"Escada com {degraus} degraus na cena {cena.SceneName}.");
    }

    [MenuItem("Seleção/Numerar objetos")]
    public static void Numerar(EditorContext cena, string prefixo = "Bloco", int inicio = 1)
    {
        if (cena.Selection.Count == 0) throw new Exception("Selecione os objetos na hierarquia.");
        foreach (var obj in cena.Selection)
            obj.Name = $"{prefixo} {inicio++:00}";
    }
}
