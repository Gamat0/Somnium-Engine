// SPDX-License-Identifier: MIT
namespace Somnium.ApiTests;

internal static partial class Program
{
    private static void MaterialArrays()
    {
        var renderer = GameObject.Find("A")!.GetComponent<Renderer>()!;
        var block = new MaterialPropertyBlock();
        int model = Shader.PropertyToID("_Model");
        int poses = Shader.PropertyToID("_Poses");
        int points = Shader.PropertyToID("_Points");
        int weights = Shader.PropertyToID("_Weights");
        Equal(block.HasMatrix(model), false);
        Equal(block.GetMatrix("_Model"), Matrix4x4.identity);
        Equal(block.GetFloatArray(weights) == null, true);
        Equal(block.GetVectorArray("_Points") == null, true);
        Equal(block.GetMatrixArray(poses) == null, true);
        var transform = Matrix4x4.Translate(new Vector3(3, 4, 5));
        block.SetMatrix("_Model", transform);
        transform.m32 = -2;
        Equal(block.GetMatrix(model).m32, 0f);
        block.SetMatrix(model, transform);
        Equal(block.HasProperty(model), true);
        Equal(block.HasMatrix("_Model"), true);
        Equal(block.GetMatrix("_Model"), transform);
        Equal(block.GetMatrixArray(model)!.Length, 1);
        Equal(block.GetMatrixArray(model)![0], transform);
        Equal(block.GetVectorArray(model) == null, true);

        var matrices = new List<Matrix4x4> { Matrix4x4.identity, transform };
        block.SetMatrixArray(poses, matrices);
        Equal(block.HasMatrix(poses), true);
        Equal(block.GetMatrix(poses), matrices[0]);
        matrices.Clear();
        block.SetMatrixArray("_Poses", new[] { Matrix4x4.zero });
        block.GetMatrixArray("_Poses", matrices);
        Equal(matrices.Count, 2);
        Equal(matrices[0], Matrix4x4.zero);
        Equal(matrices[1], transform);
        block.GetMatrixArray(poses)![0] = transform;
        Equal(block.GetMatrixArray("_Poses")![0], Matrix4x4.zero);
        var vectors = new[] { Vector4.zero, Vector4.one };
        block.SetVectorArray(points, vectors);
        vectors[1] = default;
        block.SetVectorArray("_Points", new List<Vector4> { Vector4.one });
        Equal(block.HasVector(points), true);
        Equal(block.GetVector(points), Vector4.one);
        var results = new List<Vector4> { default, default, default };
        block.GetVectorArray("_Points", results);
        Equal(results.Count, 2);
        Equal(results[1], Vector4.one);
        block.GetVectorArray(points)![0] = default;
        Equal(block.GetVectorArray("_Points")![0], Vector4.one);
        block.SetFloatArray("_Weights", new[] { 1f, 2f });
        var input = new List<float> { 3, 4, 5 };
        block.SetFloatArray(weights, input);
        Equal(block.HasFloat(weights), true);
        Equal(block.GetFloat(weights), 3f);
        input[1] = 99;
        block.GetFloatArray("_Weights", input);
        Equal(input.Count, 2);
        Equal(input[1], 4f);
        block.GetFloatArray(weights)![0] = -1;
        Equal(block.GetFloatArray("_Weights")![0], 3f);

        renderer.SetPropertyBlock(block, 0);
        block.SetFloatArray(weights, new[] { 10f });
        block.SetMatrix(poses, Matrix4x4.identity);
        block.SetVectorArray(points, new[] { Vector4.zero });
        renderer.GetPropertyBlock(block, 0);
        Equal(block.GetFloatArray(weights)![0], 3f);
        Equal(block.GetMatrixArray(poses)![0], Matrix4x4.zero);
        Equal(block.GetVectorArray(points)![0], Vector4.one);
        block.SetFloatArray(weights, new[] { 7f });
        renderer.GetPropertyBlock(block, 0);
        Equal(block.GetFloatArray(weights)![0], 3f);
        renderer.SetPropertyBlock(null, 0);

        static void Reject<T>(Action set) where T : ArgumentException
        {
            try { set(); }
            catch (T) { checks++; return; }
            throw new Exception($"Esperado {typeof(T).Name}.");
        }
        Reject<ArgumentException>(() => block.SetMatrixArray(poses, Array.Empty<Matrix4x4>()));
        Reject<ArgumentNullException>(() => block.GetVectorArray(points, null!));
        Reject<ArgumentOutOfRangeException>(() => block.SetFloatArray(weights, new[] { 0f, float.NaN }));
        Equal(block.GetFloatArray(weights)![0], 3f);
        transform.m33 = float.PositiveInfinity;
        Reject<ArgumentOutOfRangeException>(() => block.SetMatrix(model, transform));
        block.Clear();
        block.GetFloatArray(weights, input);
        Equal(input.Count, 0);
        Equal(block.isEmpty, true);
        block.SetFloatArray(weights, new[] { 1f, 2f, 3f });
        Equal(block.GetFloatArray(weights)!.Length, 3);
        Runtime.Reset();
    }
}
