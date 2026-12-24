using System;
using System.IO;
using System.IO.Compression;

namespace WtSkin
{
    // ZIP method 9 extends DEFLATE with a 64 KiB window and a 16-bit length code.
    // Only the requested entry is decoded, into the caller's bounded staging file.
    internal sealed class VoiceDeflate64
    {
        private static readonly int[] CodeOrder = {16,17,18,0,8,7,9,6,10,5,11,4,12,3,13,2,14,1,15};
        private static readonly int[] Lengths = {3,4,5,6,7,8,9,10,11,13,15,17,19,23,27,31,35,43,51,59,67,83,99,115,131,163,195,227,3};
        private readonly Stream input;
        private readonly Stream output;
        private readonly long limit;
        private readonly long expected;
        private readonly byte[] window = new byte[65536];
        private int bits, bitCount;
        private long written;
        private uint crc = 0xffffffff;
        private static readonly uint[] CrcTable = BuildCrcTable();

        private static uint[] BuildCrcTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < table.Length; i++)
            {
                uint value = i;
                for (int b = 0; b < 8; b++) value = (value >> 1) ^ ((value & 1) == 0 ? 0 : 0xedb88320u);
                table[i] = value;
            }
            return table;
        }

        private static InvalidDataException Invalid()
        {
            return new InvalidDataException(Lang.T("ZIP 压缩格式不支持或文件已损坏。", "Unsupported or damaged ZIP entry."));
        }

        private VoiceDeflate64(Stream input, Stream output, long compressed, long expected)
        {
            this.input = input;
            this.output = output;
            limit = input.Position + compressed;
            this.expected = expected;
            if (limit > input.Length) throw Invalid();
        }

        // The standard ZIP reader already supplied names and lengths. Resolve the
        // matching central-directory record by index, never by a filesystem path.
        public static void Extract(string path, ZipArchiveEntry entry, Stream output)
        {
            using (var file = File.OpenRead(path))
            using (var reader = new BinaryReader(file))
            {
                int tailSize = (int)Math.Min(file.Length, 65557);
                file.Position = file.Length - tailSize;
                byte[] tail = reader.ReadBytes(tailSize);
                int footer = tail.Length - 22;
                while (footer >= 0 && (BitConverter.ToUInt32(tail, footer) != 0x06054b50 ||
                    footer + 22 + BitConverter.ToUInt16(tail, footer + 20) != tail.Length)) footer--;
                if (footer < 0 || BitConverter.ToUInt32(tail, footer + 4) != 0 ||
                    BitConverter.ToUInt16(tail, footer + 10) != entry.Archive.Entries.Count) throw Invalid();
                file.Position = BitConverter.ToUInt32(tail, footer + 16);
                int index = entry.Archive.Entries.IndexOf(entry);
                if (index < 0) throw Invalid();
                for (int i = 0; i <= index; i++)
                {
                    if (reader.ReadUInt32() != 0x02014b50) throw Invalid();
                    file.Position += 4;
                    int flags = reader.ReadUInt16();
                    int method = reader.ReadUInt16();
                    file.Position += 4;
                    uint crc = reader.ReadUInt32();
                    uint compressed = reader.ReadUInt32();
                    uint length = reader.ReadUInt32();
                    int nameLength = reader.ReadUInt16();
                    int extra = reader.ReadUInt16();
                    int comment = reader.ReadUInt16();
                    file.Position += 8;
                    uint offset = reader.ReadUInt32();
                    if (i != index)
                    {
                        file.Position += nameLength + extra + comment;
                        continue;
                    }
                    if (method != 9 || (flags & 1) != 0 || compressed != entry.CompressedLength ||
                        length != entry.Length || offset == uint.MaxValue) throw Invalid();
                    byte[] name = reader.ReadBytes(nameLength);
                    file.Position = offset;
                    if (reader.ReadUInt32() != 0x04034b50) throw Invalid();
                    file.Position += 2;
                    if (reader.ReadUInt16() != flags || reader.ReadUInt16() != method) throw Invalid();
                    file.Position += 16;
                    if (reader.ReadUInt16() != nameLength) throw Invalid();
                    int localExtra = reader.ReadUInt16();
                    foreach (byte b in name) if (reader.ReadByte() != b) throw Invalid();
                    file.Position += localExtra;
                    new VoiceDeflate64(file, output, compressed, length).Decode(crc);
                }
            }
        }

        private int Read(int count)
        {
            while (bitCount < count)
            {
                if (input.Position >= limit) throw Invalid();
                int next = input.ReadByte();
                if (next < 0) throw Invalid();
                bits |= next << bitCount;
                bitCount += 8;
            }
            int result = bits & ((1 << count) - 1);
            bits >>= count;
            bitCount -= count;
            return result;
        }

        private void Emit(byte b)
        {
            if (written >= expected) throw Invalid();
            window[(int)(written++ & 65535)] = b;
            crc = CrcTable[(crc ^ b) & 255] ^ (crc >> 8);
            if ((written & 65535) == 0) output.Write(window, 0, window.Length);
        }

        private sealed class Codes
        {
            private readonly int[] counts = new int[16];
            private readonly int[] symbols;

            public Codes(int[] lengths)
            {
                symbols = new int[lengths.Length];
                foreach (int len in lengths) if (len != 0) counts[len]++;
                int index = 0, available = 1;
                for (int len = 1; len <= 15; len++)
                {
                    available = 2 * available - counts[len];
                    if (available < 0) throw Invalid();
                    for (int i = 0; i < lengths.Length; i++)
                        if (lengths[i] == len) symbols[index++] = i;
                }
            }

            public int Next(VoiceDeflate64 stream)
            {
                int code = 0, first = 0, index = 0;
                for (int len = 1; len <= 15; len++)
                {
                    code = (code << 1) | stream.Read(1);
                    if (code - first < counts[len]) return symbols[index + code - first];
                    first = (first + counts[len]) << 1;
                    index += counts[len];
                }
                throw Invalid();
            }
        }

        private void Trees(bool fixedCodes, out Codes literals, out Codes distances)
        {
            if (fixedCodes)
            {
                int[] lit = new int[288], dist = new int[32];
                for (int i = 0; i < lit.Length; i++) lit[i] = i < 144 ? 8 : i < 256 ? 9 : i < 280 ? 7 : 8;
                for (int i = 0; i < dist.Length; i++) dist[i] = 5;
                literals = new Codes(lit);
                distances = new Codes(dist);
                return;
            }
            int n = Read(5) + 257, d = Read(5) + 1, c = Read(4) + 4;
            if (n > 286) throw Invalid();
            int[] lengths = new int[19];
            for (int i = 0; i < c; i++) lengths[CodeOrder[i]] = Read(3);
            var codes = new Codes(lengths);
            int[] table = new int[n + d];
            for (int i = 0; i < table.Length;)
            {
                int value = codes.Next(this);
                if (value < 16) { table[i++] = value; continue; }
                if (value == 16 && i == 0) throw Invalid();
                int repeat = value == 16 ? 3 + Read(2) : value == 17 ? 3 + Read(3) : 11 + Read(7);
                if (repeat > table.Length - i) throw Invalid();
                int len = value == 16 ? table[i - 1] : 0;
                while (repeat-- > 0) table[i++] = len;
            }
            if (table[256] == 0) throw Invalid();
            int[] a = new int[n], b = new int[d];
            Array.Copy(table, a, n);
            Array.Copy(table, n, b, 0, d);
            literals = new Codes(a);
            distances = new Codes(b);
        }

        private void Decode(uint checksum)
        {
            bool last;
            do
            {
                last = Read(1) != 0;
                int kind = Read(2);
                if (kind == 3) throw Invalid();
                if (kind == 0)
                {
                    Read(bitCount % 8);
                    int size = Read(16);
                    if (Read(16) != (size ^ 65535)) throw Invalid();
                    while (size-- > 0) Emit((byte)Read(8));
                    continue;
                }
                Codes literals, distances;
                Trees(kind == 1, out literals, out distances);
                while (true)
                {
                    int symbol = literals.Next(this);
                    if (symbol < 256) { Emit((byte)symbol); continue; }
                    if (symbol == 256) break;
                    if (symbol > 285) throw Invalid();
                    int i = symbol - 257;
                    int length = Lengths[i] + Read(i == 28 ? 16 : Math.Max(0, i / 4 - 1));
                    int code = distances.Next(this);
                    int extra = Math.Max(0, code / 2 - 1);
                    int distance = code < 4 ? code + 1 : ((2 + code % 2) << extra) + 1 + Read(extra);
                    if (distance > written || length > expected - written) throw Invalid();
                    while (length-- > 0) Emit(window[(int)((written - distance) & 65535)]);
                }
            } while (!last);
            if (written != expected || input.Position != limit || ~crc != checksum) throw Invalid();
            output.Write(window, 0, (int)(written & 65535));
        }
    }
}
