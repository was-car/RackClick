using System.Buffers.Binary;
using System.IO.Compression;
using RackClick.Domain;

namespace RackClick.Server;

/// <summary>Static PNG profile accepted for a customer document logo.</summary>
internal static class DocumentLogoPng
{
    internal const int MaximumBytes = 128 * 1024;
    internal const int MaximumSide = 512;
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(n =>
    {
        uint c = (uint)n;
        for (int i = 0; i < 8; i++) c = (c >> 1) ^ ((c & 1) == 0 ? 0u : 0xedb88320u);
        return c;
    }).ToArray();

    private static void Require(bool condition)
    {
        if (!condition) throw new DomainError(422, "document_logo_invalid");
    }

    private static uint U32(ReadOnlySpan<byte> b) => BinaryPrimitives.ReadUInt32BigEndian(b);

    public static void Validate(byte[] bytes)
    {
        Require(bytes.Length is >= 57 and <= MaximumBytes && bytes.AsSpan(0, 8).SequenceEqual(Signature));
        int width = 0, height = 0, depth = 0, color = 0, paletteSize = 0;
        bool dataStarted = false;
        var metadata = new HashSet<uint>();
        using var idat = new MemoryStream();
        for (int offset = 8; offset < bytes.Length;)
        {
            Require(bytes.Length - offset >= 12);
            uint size = U32(bytes.AsSpan(offset));
            Require(size <= bytes.Length - offset - 12);
            var chunk = bytes.AsSpan(offset + 4, checked((int)size + 4));
            var body = chunk[4..];
            uint crc = uint.MaxValue;
            foreach (byte b in chunk) crc = CrcTable[(byte)(crc ^ b)] ^ (crc >> 8);
            int next = offset + 12 + body.Length;
            Require(~crc == U32(bytes.AsSpan(next - 4)));
            uint type = U32(chunk);
            Require((offset == 8) == (type == 0x49484452));
            switch (type)
            {
                case 0x49484452: // IHDR
                    Require(size == 13 && U32(body) is >= 1 and <= MaximumSide && U32(body[4..]) is >= 1 and <= MaximumSide);
                    width = (int)U32(body); height = (int)U32(body[4..]);
                    depth = body[8]; color = body[9];
                    Require((color == 3 ? depth is 1 or 2 or 4 or 8 : depth == 8 && color is 0 or 2 or 4 or 6)
                        && body[10] == 0 && body[11] == 0 && body[12] == 0);
                    break;
                case 0x504c5445: // PLTE
                    Require(!dataStarted && paletteSize == 0 && !metadata.Contains(0x74524e53) && color is 2 or 3 or 6
                        && size is >= 3 and <= 768 && size % 3 == 0);
                    paletteSize = body.Length / 3;
                    Require(color != 3 || paletteSize <= 1 << depth);
                    break;
                case 0x74524e53: // tRNS
                    Require(!dataStarted && metadata.Add(type) && (color switch
                    {
                        3 => size >= 1 && size <= paletteSize,
                        0 => size == 2 && body[0] == 0,
                        2 => size == 6 && body[0] == 0 && body[2] == 0 && body[4] == 0,
                        _ => false
                    }));
                    break;
                case 0x73524742: // sRGB
                    Require(!dataStarted && paletteSize == 0 && metadata.Add(type) && size == 1 && body[0] <= 3);
                    break;
                case 0x67414d41: // gAMA
                    Require(!dataStarted && paletteSize == 0 && metadata.Add(type) && size == 4 && U32(body) != 0);
                    break;
                case 0x70485973: // pHYs
                    Require(!dataStarted && metadata.Add(type) && size == 9 && body[8] <= 1);
                    break;
                case 0x49444154: // IDAT
                    Require(color != 3 || paletteSize != 0);
                    dataStarted = true;
                    idat.Write(body);
                    break;
                case 0x49454e44: // IEND
                    Require(size == 0 && next == bytes.Length && dataStarted);
                    ValidatePixels(idat.ToArray(), width, height, color, depth, paletteSize);
                    return;
                default:
                    throw new DomainError(422, "document_logo_invalid");
            }
            offset = next;
        }
        throw new DomainError(422, "document_logo_invalid");
    }

    // At the end, supply one byte at a time to distinguish the end of the zlib
    // member from extra compressed bytes buffered by the inflater.
    private sealed class ExactMember(byte[] data) : Stream
    {
        private int cursor;
        public override long Length => data.Length;
        public override long Position { get => cursor; set => throw new NotSupportedException(); }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count) =>
            Read(buffer.AsSpan(offset, count));
        public override int Read(Span<byte> buffer)
        {
            if (buffer.IsEmpty) return 0;
            long remaining = Length - Position;
            if (remaining == 0) throw new InvalidDataException("Incomplete PNG image stream");
            int take = remaining > 16 ? (int)(remaining - 16) : 1;
            int count = Math.Min(take, buffer.Length);
            data.AsSpan(cursor, count).CopyTo(buffer);
            cursor += count;
            return count;
        }
    }

    private static void ValidatePixels(byte[] data, int width, int height, int color, int depth, int paletteSize)
    {
        Require(data.Length >= 8);
        int channels = color switch { 2 => 3, 4 => 2, 6 => 4, _ => 1 };
        int stride = (width * channels * depth + 7) / 8;
        var row = new byte[1 + stride];
        var previous = new byte[stride];
        using var member = new ExactMember(data);
        try
        {
            using var inflater = new ZLibStream(member, CompressionMode.Decompress, leaveOpen: true);
            for (int y = 0; y < height; y++)
            {
                inflater.ReadExactly(row);
                Require(row[0] <= 4);
                if (color == 3) ValidatePaletteRow(row, previous, width, depth, paletteSize);
            }
            Require(inflater.ReadByte() == -1 && member.Position == member.Length);
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException)
        {
            throw new DomainError(422, "document_logo_invalid");
        }
    }

    private static void ValidatePaletteRow(byte[] row, byte[] previous, int width, int depth, int paletteSize)
    {
        var samples = row.AsSpan(1);
        for (int x = 0; x < samples.Length; x++)
        {
            int left = x == 0 ? 0 : samples[x-1], up = previous[x], corner = x == 0 ? 0 : previous[x-1];
            int filter = row[0] switch { 1 => left, 2 => up, 3 => (left + up) / 2, 4 => Paeth(left, up, corner), _ => 0 };
            samples[x] = unchecked((byte)(samples[x] + filter));
        }
        int mask = (1 << depth) - 1;
        for (int x = 0; x < width; x++)
        {
            int bit = x * depth;
            Require(((samples[bit / 8] >> (8 - depth - bit % 8)) & mask) < paletteSize);
        }
        samples.CopyTo(previous);
    }

    private static int Paeth(int left, int up, int corner)
    {
        int p = left + up - corner;
        int a = Math.Abs(p - left), b = Math.Abs(p - up), c = Math.Abs(p - corner);
        return a <= b && a <= c ? left : b <= c ? up : corner;
    }
}
