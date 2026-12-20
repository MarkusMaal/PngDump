namespace PngAnalysis;

public class RawBitmap(int width, int height, bool indexed, int bpp)
{
    private readonly byte[] _imageBytes = new byte[(int)(GetAlignedWidth(width) * height * (indexed ? (bpp / 8.0) : 4))];

    public void SetPixel(int x, int y, RawColor color)
    {
        var offset = ((height - y - 1) * GetAlignedWidth(width) + x) * 4;
        _imageBytes[offset + 0] = color.B;
        _imageBytes[offset + 1] = color.G;
        _imageBytes[offset + 2] = color.R;
    }

    private static int GetAlignedWidth(int width)
    {
        while (width % 4 != 0) width++;
        return width;
    }

    public void SetPixel(int x, int y, byte luma)
    {
        var offset = (int)(((height - y - 1) * GetAlignedWidth(width) + x) * (bpp / 8.0));
        _imageBytes[offset] = luma;
    }

    private byte[] GetBitmapBytes(RawColor[]? palette = null)
    {
        const int imageHeaderSize = 54;
        var bmpBytes = new byte[_imageBytes.Length + imageHeaderSize + (palette != null ? palette.Length * 4 : 0)];
        bmpBytes[0] = (byte)'B';
        bmpBytes[1] = (byte)'M';
        bmpBytes[14] = 40;
        Array.Copy(BitConverter.GetBytes(bmpBytes.Length), 0, bmpBytes, 2, 4);
        Array.Copy(BitConverter.GetBytes(imageHeaderSize + (palette != null ? palette.Length * 4 : 0)), 0, bmpBytes, 10, 4);
        Array.Copy(BitConverter.GetBytes(GetAlignedWidth(width)), 0, bmpBytes, 18, 4);
        Array.Copy(BitConverter.GetBytes(height), 0, bmpBytes, 22, 4);
        Array.Copy(BitConverter.GetBytes(palette != null ? bpp : 32), 0, bmpBytes, 28, 2);
        Array.Copy(BitConverter.GetBytes(_imageBytes.Length), 0, bmpBytes, 34, 4);
        if (palette != null)
        {
            Array.Copy(BitConverter.GetBytes(palette.Length), 0, bmpBytes, 0x2E, 4); // clrUsed
            Array.Copy(BitConverter.GetBytes(palette.Length), 0, bmpBytes, 0x32, 4); // clrImportant
            foreach (var (i, c) in palette.Index())
            {
                bmpBytes[0x36 + i * 4] = c.B;
                bmpBytes[0x36 + i * 4 + 1] = c.G;
                bmpBytes[0x36 + i * 4 + 2] = c.R;
                bmpBytes[0x36 + i * 4 + 3] = 0;
            }
        }
        Array.Copy(_imageBytes, 0, bmpBytes, imageHeaderSize + (palette != null ? palette.Length * 4 : 0), _imageBytes.Length);
        return bmpBytes;
    }
    
    public void Save(string filename, RawColor[]? palette = null)
    {
        var bytes = GetBitmapBytes(palette);
        bytes[0x1A] = 1;
        File.WriteAllBytes(filename, bytes);
    }
        
    public struct RawColor(byte r, byte g, byte b)
    {
        public readonly byte R = r, G = g, B = b;
    }
}