namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IPerceptualHashService
{
    /// <summary>
    /// Computes a 64-bit DCT-based perceptual hash for the given image stream.
    /// Returns null when the stream can't be decoded as an image.
    /// </summary>
    long? Compute(Stream imageStream);

    /// <summary>Hamming distance between two pHashes (number of differing bits, 0–64).</summary>
    static int HammingDistance(long a, long b) => System.Numerics.BitOperations.PopCount((ulong)(a ^ b));
}
