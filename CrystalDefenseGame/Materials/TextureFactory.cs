using System;
using System.IO;
using Engine.OpenGL;

namespace CrystalDefenseGame.Materials;

public static class TextureFactory
{
    // =====================================================
    // LOAD AN EMBEDDED IMAGE
    // =====================================================

    public static Texture FromImageBytes(byte[] imageBytes)
    {
        if (imageBytes == null || imageBytes.Length == 0)
        {
            throw new ArgumentException(
                "Image data is empty.",
                nameof(imageBytes)
            );
        }

        string path = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString("N") + ".img"
        );

        try
        {
            File.WriteAllBytes(path, imageBytes);

            return Texture.FromFile(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // =====================================================
    // CREATE A TEXTURE FROM RGBA PIXELS
    // =====================================================

    public static Texture FromPixels(
        int width,
        int height,
        byte[] rgbaPixels)
    {
        if (width <= 0 || height <= 0 ||
            width > 65535 || height > 65535)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                "Invalid texture dimensions."
            );
        }

        if (rgbaPixels == null ||
            rgbaPixels.Length != checked(width * height * 4))
        {
            throw new ArgumentException(
                "Invalid RGBA pixel data.",
                nameof(rgbaPixels)
            );
        }

        // Create an uncompressed 32-bit TGA image.

        byte[] image = new byte[
            checked(18 + rgbaPixels.Length)
        ];

        image[2] = 2;

        image[12] = (byte)(width & 255);
        image[13] = (byte)(width >> 8);

        image[14] = (byte)(height & 255);
        image[15] = (byte)(height >> 8);

        image[16] = 32;
        image[17] = 0x08;

        // Convert RGBA pixels to BGRA.

        for (int i = 0; i < rgbaPixels.Length; i += 4)
        {
            image[18 + i] = rgbaPixels[i + 2];

            image[19 + i] = rgbaPixels[i + 1];

            image[20 + i] = rgbaPixels[i];

            image[21 + i] = rgbaPixels[i + 3];
        }

        return FromImageBytes(image);
    }

    // =====================================================
    // CREATE A SINGLE-COLOR TEXTURE
    // =====================================================

    public static Texture FromColor(
        byte red,
        byte green,
        byte blue,
        byte alpha = 255)
    {
        return FromPixels(
            1,
            1,
            new byte[]
            {
                red,
                green,
                blue,
                alpha
            }
        );
    }
}