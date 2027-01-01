// SPDX-License-Identifier: MIT
using System.Globalization;
namespace Somnium;

// Extensão Somnium. A referência segue a posição na lista, inclusive após MoveScreenPass.
public sealed class ScreenPass
{
    readonly GameObject owner;
    readonly string slot;
    internal ScreenPass(GameObject owner, int index)
    {
        this.owner = owner;
        slot = index.ToString(CultureInfo.InvariantCulture);
    }
    public string materialName => owner.Send("unity:screenName", slot);
    public string materialId => owner.Send("unity:screenId", slot);
    public bool enabled
    {
        get => Host.Flag(owner.Send("unity:screenEnabled", slot));
        set => owner.Send("unity:setScreenEnabled", slot, value ? 1 : 0);
    }
    public float intensity
    {
        get => (float)Host.Number(owner.Send("unity:screenWeight", slot));
        set
        {
            if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
            owner.Send("unity:setScreenWeight", slot, Math.Clamp(value, 0f, 1f));
        }
    }
}

public sealed partial class Camera
{
    public int screenPassCount => (int)Host.Number(gameObject.Send("unity:screenCount"));
    public ScreenPass GetScreenPass(int index)
    {
        if ((uint)index >= (uint)screenPassCount) throw new ArgumentOutOfRangeException(nameof(index));
        return new(gameObject, index);
    }
    public bool MoveScreenPass(int from, int to)
    {
        if ((uint)from >= 4 || (uint)to >= 4) return false;
        return Host.Flag(gameObject.Send("unity:moveScreenPass", from.ToString(CultureInfo.InvariantCulture), to));
    }
}
