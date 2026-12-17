namespace PixelPeekTests;

/// <summary>
/// Writes tiny 1x1 GIF files, so the tests don't depend on image files checked into the repository.
/// </summary>
public static class TestGif
{
    /// <summary>
    /// Pixel color of even-numbered frames.
    /// </summary>
    public static readonly (byte R, byte G, byte B) Red = (255, 0, 0);

    /// <summary>
    /// Pixel color of odd-numbered frames.
    /// </summary>
    public static readonly (byte R, byte G, byte B) Blue = (0, 0, 255);

    /// <summary>
    /// Creates a looping GIF with one frame per given delay, alternating red and blue.
    /// </summary>
    /// <param name="delays">Frame delays in hundredths of a second, as stored in the GIF format.</param>
    public static byte[] Create(params int[] delays)
    {
        var bytes = new List<byte>();

        // Header and logical screen descriptor: 1x1, global color table with 2 entries.
        bytes.AddRange("GIF89a"u8);
        bytes.AddRange([1, 0, 1, 0, 0x80, 0, 0]);
        bytes.AddRange([Red.R, Red.G, Red.B, Blue.R, Blue.G, Blue.B]);

        // NETSCAPE2.0 application extension: loop forever.
        bytes.AddRange([0x21, 0xFF, 0x0B]);
        bytes.AddRange("NETSCAPE2.0"u8);
        bytes.AddRange([3, 1, 0, 0, 0]);

        for (var i = 0; i < delays.Length; i++)
        {
            // Graphic control extension with the frame delay.
            bytes.AddRange([0x21, 0xF9, 4, 0, (byte)(delays[i] & 0xFF), (byte)(delays[i] >> 8), 0, 0]);

            // Image descriptor covering the whole 1x1 image, no local color table.
            bytes.AddRange([0x2C, 0, 0, 0, 0, 1, 0, 1, 0, 0]);

            // LZW data (minimum code size 2): clear code, color index 0 or 1, end code.
            byte[] pixel = i % 2 is 0 ? [0x44, 0x01] : [0x4C, 0x01];
            bytes.AddRange([2, 2, .. pixel, 0]);
        }

        bytes.Add(0x3B);

        return [.. bytes];
    }
}
