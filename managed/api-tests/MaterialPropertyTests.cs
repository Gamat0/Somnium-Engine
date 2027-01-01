// SPDX-License-Identifier: MIT
using System.Text.Json;

namespace Somnium.ApiTests;

internal static partial class Program
{
    private static void MaterialProperties()
    {
        var a = GameObject.Find("A")!.GetComponent<Renderer>()!;
        var b = new MeshRenderer(GameObject.Find("B")!);
        var block = new MaterialPropertyBlock();
        var tint = Shader.PropertyToID("_BaseColor");
        var uv = Shader.PropertyToID("_MainTex_ST");
        Equal(block.isEmpty, true);
        Equal(block.GetFloat(tint), 0f);
        Equal(block.GetColor(tint), Color.clear);
        Equal(a.material.HasFloat("_AlphaCutoff"), true);
        Equal(a.material.HasTexture("_BaseMap"), true);
        Equal(a.material.HasVector(uv), true);
        Equal(a.material.HasFloat(uv), false);
        Equal(a.material.HasColor(uv), false);
        block.SetColor(tint, Color.red);
        block.SetFloat("_Glossiness", 0.75f);
        block.SetVector(uv, new(3, 2, .5f, -.25f));
        block.SetInteger("_Custom", 16777217);
        a.SetPropertyBlock(block);
        Equal(Calls[^1].op, "propertyBlock");
        using var data = JsonDocument.Parse(Calls[^1].text);
        Equal(data.RootElement.GetProperty("color").GetString(), "#ff0000");
        Equal(data.RootElement.GetProperty("roughness").GetSingle(), .25f);
        Equal(data.RootElement.GetProperty("uv")[3].GetSingle(), -.25f);
        Equal(data.RootElement.TryGetProperty("_Custom", out _), false);
        block.SetColor(tint, Color.green);
        b.SetPropertyBlock(block);
        block.Clear();
        a.GetPropertyBlock(block);
        Equal(block.GetColor("_BaseColor"), Color.red);
        Equal(block.GetInteger(Shader.PropertyToID("_Custom")), 16777217);
        Equal(block.HasFloat("_Custom"), false);
        Equal(block.HasInteger("_Custom"), true);
        b.GetPropertyBlock(block);
        Equal(block.GetVector(tint), (Vector4)Color.green);
        a.GetPropertyBlock(block, 0);
        Equal(block.isEmpty, true);
        block.SetFloat("_Metallic", .125f);
        a.SetPropertyBlock(block, 0);
        a.SetPropertyBlock(null);
        Equal(a.HasPropertyBlock(), true);
        using var indexed = JsonDocument.Parse(Calls[^1].text);
        Equal(indexed.RootElement.GetProperty("metalness").GetSingle(), .125f);
        a.SetPropertyBlock(null, 0);
        Equal(a.HasPropertyBlock(), false);
        Equal(Calls[^1].text, "");
        bool rejected = false;
        try { a.SetPropertyBlock(block, 1); } catch (ArgumentOutOfRangeException) { rejected = true; }
        Equal(rejected, true);
        rejected = false;
        try { block.SetVector(uv, new(1, 2, float.NaN)); } catch (ArgumentOutOfRangeException) { rejected = true; }
        Equal(rejected, true);
        block.Clear();
        b.SetPropertyBlock(block);
        Equal(b.HasPropertyBlock(), false);
        Runtime.Reset();
    }
}
