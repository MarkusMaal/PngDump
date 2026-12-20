# PngDump

Usage: ./PngAnalysis <path to .png file>

This is a simple tool for analyzing PNG files. The following types of PNG are supported:

- RGBA array (8 bpc)
- RGBTriplet (8 bpc)
- Indexed 8-bit (8 bpc)

HDR images and lower than 8-bit depth images are not supported. Trying to decode these types of files may not fully work.

The following stages of decoding are performed:

* PNG chunk decoding
  * Basic IHDR metadata decoding
  * Load IDAT chunks into memory for further processing
  * PLTE chunk for indexed images
  * IEND to determine the end of the image
  * Information on these and other unknown chunks is recorded into "Metadata.txt" file
* IDAT decompression
  * Relies on [ZLib extended library](https://github.com/celophi/zlib.extended) from [Nuget](https://nuget.org) for decompressing IDAT chunks
  * Raw decompressed IDAT chunk is saved as "DecompressedIDAT.DAT"
  * Write ZLib decompression result to "Metadata.txt"
* Image reconstruction
  * Processed image that is still filtered is saved as "ProcessedIDATFiltered.DAT" (raw data) and "FilteredBitmap.bmp" (viewable image)
  * Processed and unfiltered image is saved as "ProcessedIDATUnfiltered.DAT" (raw data) and "DecodedBitmap.bmp" (viewable image)
  * The filter method used for each row is recorded within the "Metadata.txt" file (repeated filter methods are not recorded, so if lines 2-4 use the same method, only line 2 is mentioned within this text file)


## Compiling

The project can be compiled using [dotnet tooling](https://dotnet.microsoft.com/en-us/download). Provided the framework is installed correctly, you can use the following command to compile it:
* `dotnet publish -c Release -o out -p:PublishReadyToRun=true -p:PublishSingleFile=true -p:PublishTrimmed=true --self-contained true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugSymbols=false`

For quick debugging, you may want to use `dotnet run` instead, which will also use Debug configuration by default. 

## External sources

* PNG file format specification: [https://www.w3.org/TR/png-3/](https://www.w3.org/TR/png-3/)
* Microsoft .NET download: [https://dotnet.microsoft.com/en-us/download](https://dotnet.microsoft.com/en-us/download)
* ZLib.Extended library: [https://github.com/celophi/zlib.extended](https://github.com/celophi/zlib.extended)
* Nuget: [https://nuget.org/](https://nuget.org)