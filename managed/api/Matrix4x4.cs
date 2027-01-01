// SPDX-License-Identifier: MIT
using NativeMatrix = System.Numerics.Matrix4x4;

namespace Somnium;

/// <summary>Matriz em colunas. Em A * B * v, a transformação B atua antes de A.</summary>
public struct Matrix4x4 : IEquatable<Matrix4x4>
{
    public float m00, m10, m20, m30;
    public float m01, m11, m21, m31;
    public float m02, m12, m22, m32;
    public float m03, m13, m23, m33;

    public Matrix4x4(Vector4 column0, Vector4 column1, Vector4 column2, Vector4 column3)
    {
        (m00, m10, m20, m30) = (column0.x, column0.y, column0.z, column0.w);
        (m01, m11, m21, m31) = (column1.x, column1.y, column1.z, column1.w);
        (m02, m12, m22, m32) = (column2.x, column2.y, column2.z, column2.w);
        (m03, m13, m23, m33) = (column3.x, column3.y, column3.z, column3.w);
    }

    // System.Numerics usa vetores de linha. A transposição fica restrita à fronteira.
    private readonly NativeMatrix Rows => new(
        m00, m10, m20, m30, m01, m11, m21, m31,
        m02, m12, m22, m32, m03, m13, m23, m33);
    private Matrix4x4(NativeMatrix rows) : this(
        new(rows.M11, rows.M12, rows.M13, rows.M14), new(rows.M21, rows.M22, rows.M23, rows.M24),
        new(rows.M31, rows.M32, rows.M33, rows.M34), new(rows.M41, rows.M42, rows.M43, rows.M44)) { }

    public static Matrix4x4 identity => new(NativeMatrix.Identity);
    public static Matrix4x4 zero => default;
    public readonly bool isIdentity => Rows.IsIdentity;
    public readonly float determinant => Rows.GetDeterminant();
    public readonly Matrix4x4 inverse => Inverse(this);
    public readonly Matrix4x4 transpose => Transpose(this);
    public readonly Vector3 lossyScale =>
        new(new Vector3(m00, m10, m20).magnitude, new Vector3(m01, m11, m21).magnitude,
            new Vector3(m02, m12, m22).magnitude);
    public readonly Quaternion rotation => NativeMatrix.Decompose(Rows, out _, out var q, out _)
        ? new Quaternion(q.X, q.Y, q.Z, q.W) : Quaternion.identity;
    public readonly Vector3 GetPosition() => new(m03, m13, m23);
    public float this[int row, int column]
    {
        readonly get => this[Index(row, column)];
        set => this[Index(row, column)] = value;
    }
    private static int Index(int row, int column) => (uint)row < 4 && (uint)column < 4
        ? row + column * 4 : throw new IndexOutOfRangeException();
    public float this[int index]
    {
        readonly get => index switch
        {
            0 => m00, 1 => m10, 2 => m20, 3 => m30,
            4 => m01, 5 => m11, 6 => m21, 7 => m31,
            8 => m02, 9 => m12, 10 => m22, 11 => m32,
            12 => m03, 13 => m13, 14 => m23, 15 => m33,
            _ => throw new IndexOutOfRangeException()
        };
        set
        {
            switch (index)
            {
                case 0: m00 = value; break;
                case 1: m10 = value; break;
                case 2: m20 = value; break;
                case 3: m30 = value; break;
                case 4: m01 = value; break;
                case 5: m11 = value; break;
                case 6: m21 = value; break;
                case 7: m31 = value; break;
                case 8: m02 = value; break;
                case 9: m12 = value; break;
                case 10: m22 = value; break;
                case 11: m32 = value; break;
                case 12: m03 = value; break;
                case 13: m13 = value; break;
                case 14: m23 = value; break;
                case 15: m33 = value; break;
                default: throw new IndexOutOfRangeException();
            }
        }
    }
    public readonly Vector4 GetRow(int i) => new(this[i, 0], this[i, 1], this[i, 2], this[i, 3]);
    public readonly Vector4 GetColumn(int i) => new(this[0, i], this[1, i], this[2, i], this[3, i]);
    public void SetRow(int i, Vector4 row)
    {
        for (int j = 0; j < 4; j++) this[i, j] = row[j];
    }
    public void SetColumn(int i, Vector4 column)
    {
        for (int j = 0; j < 4; j++) this[j, i] = column[j];
    }

    public static Matrix4x4 TRS(Vector3 pos, Quaternion q, Vector3 scale)
    {
        var x = q * Vector3.right * scale.x;
        var y = q * Vector3.up * scale.y;
        var z = q * Vector3.back * scale.z;
        return new(x, y, z, new(pos.x, pos.y, pos.z, 1));
    }
    public void SetTRS(Vector3 pos, Quaternion q, Vector3 scale) => this = TRS(pos, q, scale);
    public static Matrix4x4 Translate(Vector3 vector) => new(NativeMatrix.CreateTranslation(vector.x, vector.y, vector.z));
    public static Matrix4x4 Scale(Vector3 vector) => new(NativeMatrix.CreateScale(vector.x, vector.y, vector.z));
    public static Matrix4x4 Rotate(Quaternion q) => TRS(Vector3.zero, q, Vector3.one);
    public static Matrix4x4 Transpose(Matrix4x4 m) => new(NativeMatrix.Transpose(m.Rows));
    public static float Determinant(Matrix4x4 m) => m.determinant;
    public static Matrix4x4 Inverse(Matrix4x4 m) => m.TryInverse(out var result) ? result : zero;
    public readonly bool TryInverse(out Matrix4x4 result)
    {
        bool ok = NativeMatrix.Invert(Rows, out var inverseRows);
        result = ok ? new(inverseRows) : zero;
        return ok;
    }

    // Perspectiva destra e profundidade normalizada de 0 a 1, como no caminho Direct3D.
    public static Matrix4x4 Perspective(float fov, float aspect, float zNear, float zFar) =>
        new(NativeMatrix.CreatePerspectiveFieldOfView(fov * Mathf.Deg2Rad, aspect, zNear, zFar));
    public static Matrix4x4 Ortho(float left, float right, float bottom, float top, float zNear, float zFar) =>
        new(NativeMatrix.CreateOrthographicOffCenter(left, right, bottom, top, zNear, zFar));
    public static Matrix4x4 LookAt(Vector3 from, Vector3 to, Vector3 up) =>
        TRS(from, Quaternion.LookRotation(to - from, up), Vector3.one).inverse;

    public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b) => new(b.Rows * a.Rows);
    public static Vector4 operator *(Matrix4x4 a, Vector4 v) => new(
        a.m00 * v.x + a.m01 * v.y + a.m02 * v.z + a.m03 * v.w,
        a.m10 * v.x + a.m11 * v.y + a.m12 * v.z + a.m13 * v.w,
        a.m20 * v.x + a.m21 * v.y + a.m22 * v.z + a.m23 * v.w,
        a.m30 * v.x + a.m31 * v.y + a.m32 * v.z + a.m33 * v.w);
    public readonly Vector3 MultiplyPoint(Vector3 point)
    {
        var v = this * new Vector4(point.x, point.y, point.z, 1);
        if (v.w == 0) throw new InvalidOperationException("Ponto sem projeção finita.");
        return new(v.x / v.w, v.y / v.w, v.z / v.w);
    }
    public readonly Vector3 MultiplyPoint3x4(Vector3 point) => MultiplyVector(point) + GetPosition();
    public readonly Vector3 MultiplyVector(Vector3 v) => new(
        m00 * v.x + m01 * v.y + m02 * v.z,
        m10 * v.x + m11 * v.y + m12 * v.z,
        m20 * v.x + m21 * v.y + m22 * v.z);

    public static bool operator ==(Matrix4x4 a, Matrix4x4 b) => a.Equals(b);
    public static bool operator !=(Matrix4x4 a, Matrix4x4 b) => !a.Equals(b);
    public readonly bool Equals(Matrix4x4 other) => Rows.Equals(other.Rows);
    public override readonly bool Equals(object? obj) => obj is Matrix4x4 other && Equals(other);
    public override readonly int GetHashCode() => Rows.GetHashCode();
    public override readonly string ToString() => $"{GetRow(0)}\n{GetRow(1)}\n{GetRow(2)}\n{GetRow(3)}";
}
