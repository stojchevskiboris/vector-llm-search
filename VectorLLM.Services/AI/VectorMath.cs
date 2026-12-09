using System.Numerics.Tensors;
using System.Runtime.InteropServices;

namespace VectorLLM.AI;

/// <summary>
/// Hardware-accelerated (SIMD via System.Numerics.Tensors) vector operations
/// powering semantic search, vector algebra, clustering, and 2D PCA projection.
/// </summary>
public static class VectorMath
{
    public static float[] DecodeAndNormalize(byte[] rawBytes)
    {
        var span = MemoryMarshal.Cast<byte, float>(rawBytes);
        var copy = span.ToArray();
        NormalizeInPlace(copy);
        return copy;
    }

    public static byte[] Encode(ReadOnlySpan<float> vector)
    {
        return MemoryMarshal.AsBytes(vector).ToArray();
    }

    public static float[] Normalize(ReadOnlySpan<float> vector)
    {
        var copy = vector.ToArray();
        NormalizeInPlace(copy);
        return copy;
    }

    public static void NormalizeInPlace(Span<float> vector)
    {
        if (vector.IsEmpty) return;
        float norm = TensorPrimitives.Norm(vector);
        if (norm > 1e-8f)
        {
            TensorPrimitives.Divide(vector, norm, vector);
        }
    }

    /// <summary>
    /// Exact cosine similarity for L2-normalized vectors using SIMD dot product.
    /// </summary>
    public static float Dot(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        if (a.Length != b.Length || a.IsEmpty) return 0f;
        return TensorPrimitives.Dot(a, b);
    }

    public static float CosineSimilarity(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        if (a.Length != b.Length || a.IsEmpty) return 0f;
        float score = TensorPrimitives.CosineSimilarity(a, b);
        return float.IsNaN(score) ? 0f : score;
    }

    public static float[]? WeightedCombineNormalized(IEnumerable<(float[] Vector, float Weight)> terms)
    {
        float[]? acc = null;
        int dim = 0;

        foreach (var (vec, weight) in terms)
        {
            if (vec.Length == 0 || MathF.Abs(weight) < 1e-8f) continue;

            if (acc is null)
            {
                dim = vec.Length;
                acc = new float[dim];
            }
            else if (vec.Length != dim)
            {
                continue;
            }

            // acc += vec * weight
            for (int i = 0; i < dim; i++)
            {
                acc[i] += vec[i] * weight;
            }
        }

        if (acc is null) return null;
        float norm = TensorPrimitives.Norm(acc);
        if (norm <= 1e-8f) return null;
        TensorPrimitives.Divide(acc, norm, acc);
        return acc;
    }

    public static float[] LerpNormalized(ReadOnlySpan<float> a, ReadOnlySpan<float> b, float t)
    {
        int dim = Math.Min(a.Length, b.Length);
        var result = new float[dim];
        float oneMinusT = 1f - t;

        for (int i = 0; i < dim; i++)
        {
            result[i] = a[i] * oneMinusT + b[i] * t;
        }

        NormalizeInPlace(result);
        return result;
    }

    /// <summary>
    /// Projects high-dimensional vectors onto their top 2 principal components
    /// via centered power iteration + Hotelling deflation, scaled into [-1, 1].
    /// </summary>
    public static (float X, float Y)[] ProjectTo2DPca(IReadOnlyList<float[]> vectors, int powerIterations = 24)
    {
        int n = vectors.Count;
        if (n == 0) return [];

        int dim = vectors[0].Length;
        if (n == 1 || dim < 2)
        {
            return Enumerable.Repeat((0f, 0f), n).ToArray();
        }

        // 1. Compute mean vector
        var mean = new float[dim];
        for (int i = 0; i < n; i++)
        {
            var v = vectors[i];
            for (int d = 0; d < dim; d++) mean[d] += v[d];
        }
        float invN = 1f / n;
        for (int d = 0; d < dim; d++) mean[d] *= invN;

        // 2. Center vectors
        var centered = new float[n][];
        for (int i = 0; i < n; i++)
        {
            var c = new float[dim];
            TensorPrimitives.Subtract(vectors[i], mean, c);
            centered[i] = c;
        }

        // 3. Find PC1 via power iteration on X^T X without materializing dim x dim covariance
        var pc1 = PowerIteratePrincipalComponent(centered, dim, seed: 42, powerIterations);

        // 4. Deflate centered data along PC1 to extract orthogonal PC2
        var deflated = new float[n][];
        var rawX = new float[n];
        for (int i = 0; i < n; i++)
        {
            float proj = TensorPrimitives.Dot(centered[i], pc1);
            rawX[i] = proj;

            var rem = new float[dim];
            for (int d = 0; d < dim; d++)
            {
                rem[d] = centered[i][d] - proj * pc1[d];
            }
            deflated[i] = rem;
        }

        var pc2 = PowerIteratePrincipalComponent(deflated, dim, seed: 1337, powerIterations);

        var rawY = new float[n];
        for (int i = 0; i < n; i++)
        {
            rawY[i] = TensorPrimitives.Dot(deflated[i], pc2);
        }

        // 5. Normalize coordinates to [-1, 1] for crisp 2D display
        float maxAbsX = rawX.Max(MathF.Abs);
        float maxAbsY = rawY.Max(MathF.Abs);
        if (maxAbsX < 1e-6f) maxAbsX = 1f;
        if (maxAbsY < 1e-6f) maxAbsY = 1f;

        var coords = new (float X, float Y)[n];
        for (int i = 0; i < n; i++)
        {
            coords[i] = (rawX[i] / maxAbsX, rawY[i] / maxAbsY);
        }

        return coords;
    }

    private static float[] PowerIteratePrincipalComponent(float[][] matrix, int dim, int seed, int iterations)
    {
        var rng = new Random(seed);
        var component = new float[dim];
        for (int d = 0; d < dim; d++)
        {
            component[d] = (float)(rng.NextDouble() * 2.0 - 1.0);
        }
        NormalizeInPlace(component);

        var next = new float[dim];
        for (int iter = 0; iter < iterations; iter++)
        {
            Array.Clear(next);
            for (int i = 0; i < matrix.Length; i++)
            {
                var row = matrix[i];
                float dot = TensorPrimitives.Dot(row, component);
                for (int d = 0; d < dim; d++)
                {
                    next[d] += row[d] * dot;
                }
            }

            float norm = TensorPrimitives.Norm(next);
            if (norm <= 1e-8f) break;

            TensorPrimitives.Divide(next, norm, component);
        }

        return component;
    }
}
