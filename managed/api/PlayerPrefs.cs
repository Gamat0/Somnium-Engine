// SPDX-License-Identifier: MIT
namespace Somnium;

/// <summary>Preferências locais desta partida, separadas dos dados de Game.Save.</summary>
public static class PlayerPrefs
{
    private static string Key(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length is 0 or > 128 || key.Contains('\0'))
            throw new ArgumentException("Use uma chave de 1 a 128 caracteres sem NUL.", nameof(key));
        return key;
    }

    private static void Put(string type, string key, string text = "", double value = 0)
    {
        if (!Host.Flag(Host.Send(type, Key(key), text, value)))
            throw new InvalidOperationException("O perfil atingiu o limite de preferências do jogo.");
    }

    public static void SetInt(string key, int value) => Put("prefs:setInt", key, value: value);
    public static void SetFloat(string key, float value) => Put("prefs:setFloat", key, value: value);
    public static void SetString(string key, string value)
    {
        if (value is { Length: > 4096 })
            throw new ArgumentException("A preferência aceita até 4096 caracteres.", nameof(value));
        Put("prefs:setString", key, value ?? "");
    }

    public static int GetInt(string key, int defaultValue = 0)
    {
        string value = Host.Send("prefs:getInt", Key(key));
        return value.Length == 0 ? defaultValue : (int)Host.Number(value);
    }

    public static float GetFloat(string key, float defaultValue = 0f)
    {
        string value = Host.Send("prefs:getFloat", Key(key));
        return value.Length == 0 ? defaultValue : (float)Host.Number(value);
    }

    public static string GetString(string key, string defaultValue = "")
    {
        // O prefixo de presença preserva uma string vazia gravada explicitamente.
        string value = Host.Send("prefs:getString", Key(key));
        return value.Length == 0 ? defaultValue : value[1..];
    }

    public static bool HasKey(string key) => Host.Flag(Host.Send("prefs:has", Key(key)));
    public static void DeleteKey(string key) => Host.Send("prefs:delete", Key(key));
    public static void DeleteAll() => Host.Send("prefs:clear");

    /// <summary>Solicita a gravação no próximo retorno da simulação ao player.</summary>
    public static void Save() => Host.Send("prefs:save");
}
