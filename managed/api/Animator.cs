// SPDX-License-Identifier: MIT
using System.Text.Json;

namespace Somnium;

/// <summary>Retrato do estado avaliado pelo controlador no instante da consulta.</summary>
public readonly struct AnimatorStateInfo
{
    private readonly string? identifier, title;
    public string id => identifier ?? "";
    public string name => title ?? "";
    public bool isValid => identifier != null;
    public bool loop { get; }
    public bool pingPong { get; }

    /// <summary>Segundos em um ciclo inteiro, incluindo a volta quando configurada.</summary>
    public float length { get; }

    /// <summary>Ciclos completos e fração do ciclo atual. Sem repetição, termina em 1.</summary>
    public float normalizedTime { get; }

    internal AnimatorStateInfo(JsonElement data)
    {
        identifier = data.GetProperty("id").GetString();
        title = data.GetProperty("name").GetString();
        length = data.GetProperty("length").GetSingle();
        normalizedTime = data.GetProperty("normalizedTime").GetSingle();
        loop = data.GetProperty("loop").GetBoolean();
        pingPong = data.GetProperty("pingPong").GetBoolean();
    }

    public bool IsName(string name) => isValid && (name == identifier || name == title);
}

public sealed partial class Animator
{
    // Cada controlador da Somnium possui uma única camada. -1 procura na camada disponível.
    public int layerCount => 1;
    private static bool HasLayer(int index) => index is -1 or 0;

    private static string Key(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();
        if (name.Length > 256) throw new ArgumentException("Use até 256 caracteres no nome.", nameof(name));
        return name;
    }

    private double Read(string name) => Host.Number(gameObject.Send("animGet", Key(name)));
    public float GetFloat(string name) => (float)Read(name);
    public int GetInteger(string name) => (int)Math.Clamp(Read(name), int.MinValue, int.MaxValue);
    public bool GetBool(string name) => Read(name) != 0;
    public void SetFloat(string name, float value) => gameObject.Send("animSet", Key(name), value);
    public void SetInteger(string name, int value) => gameObject.Send("animSet", Key(name), value);
    public void SetBool(string name, bool value) => gameObject.Send("animSet", Key(name), value ? 1 : 0);

    /// <summary>Marca um disparo até uma transição que o consulta ser escolhida.</summary>
    public void SetTrigger(string name) => gameObject.Send("animTrigger", Key(name), 1);
    public void ResetTrigger(string name) => gameObject.Send("animTrigger", Key(name), 0);

    /// <summary>Remove o valor local. Condições com esse nome voltam a ler a variável da partida.</summary>
    public void ClearParameter(string name) => gameObject.Send("animClear", Key(name));

    public bool HasState(string stateName) => HasState(0, stateName);
    public bool HasState(int layerIndex, string stateName) =>
        HasLayer(layerIndex) && Host.Flag(gameObject.Send("animHas", Key(stateName)));
    public bool IsInTransition(int layerIndex = 0) =>
        HasLayer(layerIndex) && Host.Flag(gameObject.Send("animBlend"));

    public AnimatorStateInfo GetCurrentAnimatorStateInfo(int layerIndex = 0)
    {
        if (!HasLayer(layerIndex)) return default;
        string snapshot = gameObject.Send("animInfo");
        if (snapshot.Length == 0) return default;
        using var data = JsonDocument.Parse(snapshot);
        return new AnimatorStateInfo(data.RootElement);
    }

    /// <summary>Entra no estado pelo ID ou pelo nome único. O deslocamento é medido em ciclos do destino.</summary>
    public void Play(string stateName, int layer = -1, float normalizedTime = 0)
    {
        if (HasLayer(layer)) gameObject.Send("animPlay", Key(stateName), y: normalizedTime);
    }

    /// <summary>Duração em ciclos da origem e deslocamento em ciclos do destino.</summary>
    public void CrossFade(string stateName, float normalizedTransitionDuration, int layer = -1,
        float normalizedTimeOffset = 0, float normalizedTransitionTime = 0)
    {
        if (HasLayer(layer))
            gameObject.Send("animFade", Key(stateName), normalizedTransitionDuration, normalizedTimeOffset, normalizedTransitionTime);
    }

    /// <summary>Duração e deslocamento em segundos. O progresso inicial da mistura é uma fração de zero a um.</summary>
    public void CrossFadeInFixedTime(string stateName, float fixedTransitionDuration, int layer = -1,
        float fixedTimeOffset = 0, float normalizedTransitionTime = 0)
    {
        if (HasLayer(layer))
            gameObject.Send("animFadeSeconds", Key(stateName), fixedTransitionDuration, fixedTimeOffset, normalizedTransitionTime);
    }
}
