using System.Text;
using Zlib.Extended;
using Zlib.Extended.Enumerations;

namespace PngAnalysis;

public static class Program
{
    public static Random r = new();
    internal static void Main(string[] args)
    {
        var txtStr = File.CreateText("Metadata.txt");
        if (args.Length == 0)
        {
            Console.WriteLine("Please provide a filename!");
            return;
        }

        if (!File.Exists(args[0]))
        {
            Console.WriteLine("The file specified does not exist");
            return;
        }

        StringBuilder decodeDump = new();
        Console.WriteLine("Stage 1/3: Identify chunks");
        var fs = File.OpenRead(args[0]);
        var palette = new List<RawBitmap.RawColor>();
        fs.Position = 8;
        var headerBytes = new byte[8];
        fs.ReadExactly(headerBytes, 0, 8);
        var length = BitConverter.ToUInt32([.. headerBytes.Take(4).Reverse()], 0);
        var name = Encoding.UTF8.GetString(headerBytes, 4, headerBytes.Length - 4);
        var hdrData = new byte[length];
        fs.ReadExactly(hdrData, 0, (int)length);

        var width = BitConverter.ToInt32([.. hdrData.Take(4).Reverse()]);
        var height = BitConverter.ToInt32([.. hdrData.Skip(4).Take(4).Reverse()]);
        var colorType = (ColorType)hdrData[9];
        var colorBits = hdrData[8];
        txtStr.WriteLine($"Dimensions: {width}x{height}");
        txtStr.WriteLine($"Color mode: {colorType}");
        txtStr.WriteLine($"Bit depth: {colorBits}");
        if (colorBits > 8)
        {
            Console.WriteLine("Warning: Will not export BMP file due to high pixel depth");
        }
        var inbuff = new byte[width * height * 32];
        decodeDump.AppendLine("PNG chunks:");
        decodeDump.AppendLine($"0x{0:X8}: {name} - {length} bytes");
        var i = 0;
        var compressedData = new MemoryStream(inbuff);
        var dataChunkCount = 0;
        while (fs.Position < fs.Length - 12)
        {
            var chunkHeaderBytes = new byte[12];
            fs.ReadExactly(chunkHeaderBytes, 0, 12);
            var crc = BitConverter.ToUInt32([.. chunkHeaderBytes.Take(4).Reverse()], 0);
            length = BitConverter.ToUInt32([.. chunkHeaderBytes.Skip(4).Take(4).Reverse()], 0);
            name = Encoding.UTF8.GetString([.. chunkHeaderBytes.Skip(8)], 0, 4);
            decodeDump.AppendLine($"0x{fs.Position - 12:X8}: {name} - {length} bytes (CRC: {crc:X8})");
            switch (name)
            {
                case "IHDR":
                {
                    break;
                }
                case "IDAT":
                {
                    var fastStrm = new byte[length];
                    fs.ReadExactly(fastStrm, 0, (int)length);
                    compressedData?.Write(fastStrm);
                    dataChunkCount++;
                    break;
                }
                case "PLTE":
                    var rawPalette = new byte[length];
                    fs.ReadExactly(rawPalette, 0, (int)length);
                    for (var j = 0; j < length; j += 3)
                    {
                        palette.Add(new RawBitmap.RawColor(rawPalette[j], rawPalette[j + 1], rawPalette[j + 2]));
                    }

                    foreach (var (j, p) in palette.Index())
                    {
                        txtStr.WriteLine($"Color {j} = #{p.R:X2}{p.G:X2}{p.B:X2}");
                    }
                    break;
                default:
                    if (fs.Position + length < fs.Length - 12)
                        fs.Seek(length, SeekOrigin.Current);
                    break;
            }
        }
        txtStr.WriteLine($"Image data (IDAT) chunks: {dataChunkCount}");
        RawBitmap bmp = new(width, height, palette.Count > 0, colorBits);
        RawBitmap bmp2 = new(width, height, palette.Count > 0, colorBits);
        var pngCrcBytes = new byte[4];
        fs.ReadExactly(pngCrcBytes, 0, 4);
        decodeDump.AppendLine("PNG CRC: " + BitConverter.ToInt32(pngCrcBytes).ToString("X"));
        fs.Close();
        var outbuff = new byte[compressedData?.Length ?? 0]; 
        var stream = new Zlib.Extended.Zlib.z_stream
        {
            in_buf = compressedData?.ToArray() ?? [],
            out_buf = outbuff,
            avail_in = (uint)(compressedData?.Length ?? 0),
            avail_out =  (uint)(compressedData?.Length ?? 0), adler = 10
        };
        Console.WriteLine("Stage 2/3: Decompress image data");
        Inflate.inflateInit(stream);
        var ret = Inflate.inflate(stream, FlushValue.Z_FULL_FLUSH);
        decodeDump.AppendLine("\nDecompression result: " + ret);
        if (ret != ReturnCode.Z_OK && ret != ReturnCode.Z_STREAM_END)
            Console.WriteLine($"Failed to decompress IDAT data: {ret}");
        Inflate.inflateEnd(stream);
        var os = File.Open("DecompressedIDAT.DAT", FileMode.Create, FileAccess.ReadWrite);
        os.Write(outbuff);
        os.Close();
        Console.WriteLine("Stage 3/3: Unfilter image data");
        decodeDump.AppendLine("\nFilter deconstructor:");
        os = File.Open("ProcessedIDATUnfiltered.DAT", FileMode.Create, FileAccess.ReadWrite);
        var os2 = File.Open("ProcessedIDATFiltered.DAT", FileMode.Create, FileAccess.ReadWrite);
        var pS = colorType switch
        {
            ColorType.RGBA => 4,
            ColorType.RGBTriple => 3,
            _ => 1
        };
        var reconLine = new byte[width * pS];
        var prevReconLine = new byte[width * pS];
        var lf = FilterMethod.None;
        for (var sl = 0; sl < height; sl ++)
        {
            var fm = (FilterMethod)(outbuff.Skip(sl * (width * pS + 1)).First());
            //var fm = (FilterMethod)r.Next(0, 4);
            //var fm = FilterMethod.None;
            if (lf != fm || sl == 0)
            {
                decodeDump.AppendLine($"R: {sl.ToString(),-4} F: {fm} ");
                lf = fm;
            }
            for (var px = 1; px < width * pS + 1; px++)
            {
                var a = (px >= pS + 1) ? reconLine[px - pS - 1] : 0;
                var b = (sl > 0) ? prevReconLine[px - 1] : 0;
                var c = (px >= pS + 1 && sl > 0) ? prevReconLine[px - pS - 1] : 0;

                var x = outbuff.Skip(px + sl * (width * pS + 1)).First();
                var ufb = fm switch
                {
                    FilterMethod.None => x,
                    FilterMethod.Sub => (byte)((x + a) % 256),
                    FilterMethod.Up => (byte)((x + b) % 256),
                    FilterMethod.Average => (byte)(((x + Math.Floor((double)(a + b)) / 2))),
                    FilterMethod.Paeth => (byte)((x + PaethPredictor(a, b, c)) % 256),
                    //_ => throw new IndexOutOfRangeException($"PNG filter method (ID: {fm}) is unsupported")
                    _ => x
                };
                os2.WriteByte(x);
                os.WriteByte(ufb);
                reconLine[px - 1] = ufb;
            }

            reconLine.CopyTo(prevReconLine);
        }
        
        Console.WriteLine();

        txtStr.WriteLine();
        txtStr.Write(decodeDump.ToString());
        txtStr.Close();
        // swap red/blue
        os.Seek(0, SeekOrigin.Begin);
        os2.Seek(0, SeekOrigin.Begin);

        for (i = 0; i < width * pS * height; i += pS)
        {
            if (pS == 1)
            {
                bmp.SetPixel(i % (width * pS) / pS, i / (width * pS), (byte)os.ReadByte());
                bmp2.SetPixel(i % (width * pS) / pS, i / (width * pS), (byte)os2.ReadByte());
            }
            if (pS < 3) continue;
            var buff = new byte[pS];
            os.ReadExactly(buff);
            (buff[0], buff[2]) = (buff[2], buff[0]);
            bmp.SetPixel(i % (width * pS) / pS, i / (width * pS), new RawBitmap.RawColor(buff[2], buff[1], buff[0]));
            os2.ReadExactly(buff);
            (buff[0], buff[2]) = (buff[2], buff[0]);
            bmp2.SetPixel(i % (width * pS) / pS, i / (width * pS), new RawBitmap.RawColor(buff[2], buff[1], buff[0]));
            if (i % (500 * pS) == 0)
                Console.Write(
                    $"Generating decoded bitmap... {Math.Round(os.Position / (double)os.Length * 100)}%".PadRight(
                        Console.WindowWidth - 2) + "\r");
        }

        if (colorBits <= 8)
        {
            bmp.Save("DecodedBitmap.bmp", palette.Count > 0 ? [.. palette] : null);
            bmp2.Save("FilteredBitmap.bmp", palette.Count > 0 ? [.. palette] : null);
        }

        Console.WriteLine();
        
        os.Close();
        os2.Close();
        
        //File.WriteAllBytes($"{++i}.DAT", outbuff);
        Console.WriteLine("Success");
    }
    private static int PaethPredictor(int a, int b, int c)
    {
        var p = a + b - c;
        var pa = Math.Abs(p - a);
        var pb = Math.Abs(p - b);
        var pc = Math.Abs(p - c);
        return (pa <= pb && pa <= pc) ? a :
            pb <= pc ? b :
            c;
    }
}