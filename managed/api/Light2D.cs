// SPDX-License-Identifier: MIT
namespace Somnium;

// A mesma fonte continua acessível pelo componente Light dos projetos anteriores.
public sealed class Light2D : Light
{
    internal Light2D(GameObject owner) : base(owner) { }
    public enum LightType { Point = 3, Global = 4 }
    public LightType lightType
    {
        get => type == Somnium.LightType.Global2D ? LightType.Global : LightType.Point;
        set
        {
            if (value == LightType.Global) type = Somnium.LightType.Global2D;
            if (value == LightType.Point) type = Somnium.LightType.Spot2D;
        }
    }

    public float pointLightInnerRadius { get => Read("innerRadius"); set => Write("innerRadius", value); }
    public float pointLightOuterRadius { get => range; set => range = value; }
    public float pointLightInnerAngle { get => Read("innerAngle2D"); set => Write("innerAngle2D", value); }
    public float pointLightOuterAngle { get => Read("outerAngle2D"); set => Write("outerAngle2D", value); }
    public float falloffIntensity { get => Read("falloff2D"); set => Write("falloff2D", value); }
}
