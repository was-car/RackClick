using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class DocumentLogoPngTests
{
    private static byte[] Word(uint value)
    {
        var buffer = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(buffer, value);
        return buffer;
    }

    private static byte[] Chunk(string name, byte[] body)
    {
        byte[] content = [.. Encoding.ASCII.GetBytes(name), .. body];
        uint crc = uint.MaxValue;
        foreach (byte value in content)
        {
            crc ^= value;
            for (int i = 0; i < 8; i++) crc = (crc & 1) != 0 ? 0xedb88320u ^ (crc >> 1) : crc >> 1;
        }
        return [.. Word((uint)body.Length), .. content, .. Word(~crc)];
    }

    private static byte[] Compress(byte[] raw)
    {
        using var buffer = new MemoryStream();
        using (var z = new ZLibStream(buffer, CompressionLevel.SmallestSize, true)) z.Write(raw);
        return buffer.ToArray();
    }

    private static byte[] Image(byte[] data, uint width = 1, uint height = 1, byte color = 6, byte depth = 8, byte[]? extra = null) =>
        [137,80,78,71,13,10,26,10, .. Chunk("IHDR", [.. Word(width), .. Word(height), depth, color, 0, 0, 0]),
         .. (extra ?? []), .. Chunk("IDAT",data), .. Chunk("IEND",[])];

    [Fact]
    public void StaticTruecolorAndIndexedWithTransparencyValidate()
    {
        DocumentLogoPng.Validate(Image(Compress([0,31,34,212,90])));
        DocumentLogoPng.Validate(Image(Compress([0,0x80]), color:3, depth:1,
            extra:[..Chunk("PLTE",[120,100,2,60,30,30]), ..Chunk("tRNS",[255,100])]));
    }

    [Fact]
    public void RejectsWrongSignatureChecksumDimensionsAndActiveOrUnboundedMetadata()
    {
        byte[] data = Compress([0,31,34,212,90]);
        var flipped = Image(data); flipped[29] ^= 1;
        foreach (var bytes in new[] { Array.Empty<byte>(), "<svg/>"u8.ToArray(), flipped, Image(data, width:513),
                 Image(data, height:0), Image(data, extra:Chunk("tEXt","note"u8.ToArray())),
                 Image(data, extra:Chunk("acTL",new byte[8])), (byte[])[..Image(data),0], new byte[131073] })
            Assert.Equal(422, Assert.Throws<DomainError>(() => DocumentLogoPng.Validate(bytes)).Status);
    }

    [Fact]
    public void RejectsTruncatedAndTrailingStreamsInvalidFilterOrInvalidPaletteIndex()
    {
        byte[] data = Compress([0,31,34,212,90]);
        foreach (var bytes in new[] { Image(data[..^1]), Image([..data,0]), Image([..data,..data]), Image(Compress([5,1,1,1,1])),
                 Image(Compress([0,0,0,0])), Image(Compress(new byte[100000])), Image(Compress([0,0x80]),color:3,depth:1,extra:Chunk("PLTE",[0,0,0])) })
            Assert.Equal("document_logo_invalid", Assert.Throws<DomainError>(() => DocumentLogoPng.Validate(bytes)).Code);
    }
}
