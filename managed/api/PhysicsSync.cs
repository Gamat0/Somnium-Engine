// SPDX-License-Identifier: MIT
namespace Somnium;

// A política fica no World da sessão, junto às poses usadas pelo núcleo.
public static partial class Physics
{
    public static bool autoSyncTransforms
    {
        get => Host.Flag(Host.Send("autoSyncTransforms", x: 3, y: -1));
        set => Host.Send("autoSyncTransforms", x: 3, y: value ? 1 : 0);
    }

    public static void SyncTransforms() => Host.Send("syncTransforms", x: 3);
}

public static partial class Physics2D
{
    public static bool autoSyncTransforms
    {
        get => Host.Flag(Host.Send("autoSyncTransforms", x: 2, y: -1));
        set => Host.Send("autoSyncTransforms", x: 2, y: value ? 1 : 0);
    }

    public static void SyncTransforms() => Host.Send("syncTransforms", x: 2);
}

internal static partial class Queries
{
    internal static float Depth2D(GameObject obj)
    {
        string depth = obj.Send("queryDepth2D");
        return depth.Length == 0 ? obj.transform.worldPosition.z : (float)Host.Number(depth);
    }
}
