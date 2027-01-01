// SPDX-License-Identifier: MIT
namespace Somnium;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AddComponentMenu(string componentMenu, int componentOrder = 0) : Attribute
{
    public string componentMenu { get; } = componentMenu;
    public int componentOrder { get; } = componentOrder;
}

[AttributeUsage(AttributeTargets.Field, AllowMultiple = true)]
public sealed class SpaceAttribute(float height = 8f) : Attribute
{
    public float height { get; } = height;
}

[AttributeUsage(AttributeTargets.Field)]
public sealed class MultilineAttribute(int lines = 3) : Attribute
{
    public int lines { get; } = lines;
}

[AttributeUsage(AttributeTargets.Field)]
public sealed class TextAreaAttribute(int minLines = 3, int maxLines = 3) : Attribute
{
    public int minLines { get; } = minLines;
    public int maxLines { get; } = maxLines;
}
