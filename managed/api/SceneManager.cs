// SPDX-License-Identifier: MIT
namespace Somnium;

public enum LoadSceneMode { Single, Additive }

/// <summary>Identidade de uma cena. isLoaded consulta o estado no passo atual.</summary>
public readonly struct Scene : IEquatable<Scene>
{
    private readonly string? key;
    internal Scene(string id) => key = id;
    public string id => key ?? "";
    public string name => IsValid() ? Host.Send("sceneName", text: id) : "";
    public int buildIndex => IsValid() ? (int)Host.Number(Host.Send("unity:index", id)) : -1;
    public int rootCount => GetRootGameObjects().Length;
    public GameObject[] GetRootGameObjects() => !IsValid() ? [] : Host.Send("unity:roots", id)
        .Split(',', StringSplitOptions.RemoveEmptyEntries).Select(k => Runtime.Reference(k)!).ToArray();
    public void GetRootGameObjects(List<GameObject> rootGameObjects)
    {
        rootGameObjects.Clear();
        rootGameObjects.AddRange(GetRootGameObjects());
    }
    public bool isLoaded => IsValid() && SceneManager.IsSceneLoaded(id);
    public bool IsValid() => !string.IsNullOrEmpty(key);
    public bool Equals(Scene other) => id == other.id;
    public override bool Equals(object? other) => other is Scene scene && Equals(scene);
    public override int GetHashCode() => id.GetHashCode(StringComparison.Ordinal);
    public static bool operator ==(Scene a, Scene b) => a.Equals(b);
    public static bool operator !=(Scene a, Scene b) => !a.Equals(b);
    public override string ToString() => name;
}

/// <summary>A cena principal conserva a câmera e o ambiente. Mudanças entram no fim do passo.</summary>
public static class SceneManager
{
    public static int sceneCountInBuildSettings => (int)Host.Number(Host.Send("unity:count"));
    public static Scene GetSceneByBuildIndex(int buildIndex) => new(Host.Send("unity:at", x: buildIndex));
    public static bool LoadScene(int sceneBuildIndex, LoadSceneMode mode = LoadSceneMode.Single)
    {
        var scene = GetSceneByBuildIndex(sceneBuildIndex);
        return scene.IsValid() && LoadScene(scene.id, mode);
    }
    public static bool UnloadScene(int sceneBuildIndex) => UnloadScene(GetSceneByBuildIndex(sceneBuildIndex));
    public static int sceneCount => (int)Host.Number(Host.Send("sceneCount"));
    public static Scene GetActiveScene() => GetSceneAt(0);
    public static Scene GetSceneAt(int index) => new(Host.Send("sceneAt", x: index));
    public static Scene GetSceneByName(string nameOrId) => new(Host.Send("sceneId", text: nameOrId));
    public static bool IsSceneLoaded(string nameOrId) => Host.Flag(Host.Send("sceneLoaded", text: nameOrId));
    public static bool LoadScene(string nameOrId, LoadSceneMode mode = LoadSceneMode.Single) =>
        mode == LoadSceneMode.Additive ? LoadSceneAdditive(nameOrId, Vector3.zero)
                                      : Host.Flag(Host.Send("sceneSingle", text: nameOrId));
    public static bool LoadSceneAdditive(string nameOrId, Vector3 offset = default) =>
        Host.Flag(Host.Send("sceneAdd", text: nameOrId, x: offset.x, y: offset.y, z: offset.z));
    public static bool UnloadScene(string nameOrId) => Host.Flag(Host.Send("sceneUnload", text: nameOrId));
    public static bool UnloadScene(Scene scene) => scene.IsValid() && UnloadScene(scene.id);
}
