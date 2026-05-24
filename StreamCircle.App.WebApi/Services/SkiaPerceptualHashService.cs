using SkiaSharp;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

// DCT-based perceptual hash (pHash). Standard algorithm:
//   1. Decode + convert to 32x32 grayscale
//   2. Apply 2-D Discrete Cosine Transform
//   3. Keep top-left 8x8 (low-frequency) block, skip the DC coefficient
//   4. Threshold each coefficient against the median → 1 bit each
// Two images with Hamming distance <= ~5 bits are typically the same picture,
// even after recompression or minor edits.
internal sealed class SkiaPerceptualHashService(ILogger<SkiaPerceptualHashService> logger) : IPerceptualHashService
{
    private const int Size      = 32;
    private const int HashBlock = 8;
    private static readonly double[][] _dctMatrix = BuildDctMatrix(Size);

    public long? Compute(Stream imageStream)
    {
        try
        {
            using var bitmap = SKBitmap.Decode(imageStream);
            if (bitmap is null) return null;

            var pixels = ResizeToGrayscale(bitmap);
            var dct    = ApplyDct(pixels);

            var coeffs = new double[HashBlock * HashBlock];
            int idx = 0;
            for (int y = 0; y < HashBlock; y++)
                for (int x = 0; x < HashBlock; x++)
                    coeffs[idx++] = dct[y][x];

            var sorted = coeffs.Skip(1).OrderBy(v => v).ToArray();
            var median = sorted[sorted.Length / 2];

            ulong hash = 0UL;
            for (int i = 0; i < 64; i++)
                if (coeffs[i] > median) hash |= 1UL << i;

            return unchecked((long)hash);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "pHash computation failed.");
            return null;
        }
    }

    private static double[][] ResizeToGrayscale(SKBitmap src)
    {
        using var resized = src.Resize(new SKImageInfo(Size, Size), SKSamplingOptions.Default);
        var values = NewMatrix(Size);
        if (resized is null) return values;

        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var c = resized.GetPixel(x, y);
                // Rec. 601 luma — matches what most pHash libraries use.
                values[y][x] = 0.299 * c.Red + 0.587 * c.Green + 0.114 * c.Blue;
            }
        return values;
    }

    private static double[][] ApplyDct(double[][] pixels)
    {
        // Two 1-D DCTs via matrix multiplication: T · pixels · Tᵀ
        var temp = NewMatrix(Size);
        for (int i = 0; i < Size; i++)
            for (int j = 0; j < Size; j++)
            {
                double sum = 0;
                for (int k = 0; k < Size; k++)
                    sum += _dctMatrix[i][k] * pixels[k][j];
                temp[i][j] = sum;
            }

        var result = NewMatrix(Size);
        for (int i = 0; i < Size; i++)
            for (int j = 0; j < Size; j++)
            {
                double sum = 0;
                for (int k = 0; k < Size; k++)
                    sum += temp[i][k] * _dctMatrix[j][k];
                result[i][j] = sum;
            }
        return result;
    }

    private static double[][] BuildDctMatrix(int n)
    {
        var m = NewMatrix(n);
        var c0 = Math.Sqrt(1.0 / n);
        var c  = Math.Sqrt(2.0 / n);
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                m[i][j] = (i == 0 ? c0 : c) * Math.Cos((2 * j + 1) * i * Math.PI / (2.0 * n));
        return m;
    }

    private static double[][] NewMatrix(int n)
    {
        var m = new double[n][];
        for (int i = 0; i < n; i++) m[i] = new double[n];
        return m;
    }
}
