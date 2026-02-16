using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;

namespace Loader.code.Utility
{
    public sealed class StructHelper
    {
        private readonly Memory<byte> _data;
        private int _pos;

        public StructHelper(byte[] data, int pos = 0)
        {
            _data = data;
            _pos = pos;
        }

        public void Advance(int count) => _pos += count;
        public int GetPos() => _pos;
        public void Seek(int pos) => _pos = pos;

        public byte Byte()
        {
            if ((uint)_pos >= (uint)_data.Length) ThrowOutOfRange();
            return _data.Span[_pos++];
        }

        public ushort Short(bool bigEndian = false)
        {
            if ((uint)(_pos + 2) > (uint)_data.Length) ThrowOutOfRange();
            var span = _data.Span.Slice(_pos, 2);
            ushort v = bigEndian ? BinaryPrimitives.ReadUInt16BigEndian(span)
                                 : BinaryPrimitives.ReadUInt16LittleEndian(span);
            _pos += 2;
            return v;
        }

        public uint Dword(bool bigEndian = false)
        {
            if ((uint)(_pos + 4) > (uint)_data.Length) ThrowOutOfRange();
            var span = _data.Span.Slice(_pos, 4);
            uint v = bigEndian ? BinaryPrimitives.ReadUInt32BigEndian(span)
                               : BinaryPrimitives.ReadUInt32LittleEndian(span);
            _pos += 4;
            return v;
        }

        public ulong Qword(bool bigEndian = false)
        {
            Span<byte> span = _data.Slice(_pos, 8).Span;
            ulong result = bigEndian ? BinaryPrimitives.ReadUInt64BigEndian(span) : BinaryPrimitives.ReadUInt64LittleEndian(span);
            _pos += 8;
            return result;
        }

        public byte[] Bytes(int length)
        {
            if (length < 0 || (uint)(_pos + length) > (uint)_data.Length) ThrowOutOfRange();
            var slice = _data.Slice(_pos, length);
            _pos += length;
            return slice.ToArray();
        }

        public ushort[] Shorts(int count, bool bigEndian = false)
        {
            var arr = new ushort[count];
            for (int i = 0; i < count; i++) arr[i] = Short(bigEndian);
            return arr;
        }

        public uint[] Dwords(int count, bool bigEndian = false)
        {
            var arr = new uint[count];
            for (int i = 0; i < count; i++) arr[i] = Dword(bigEndian);
            return arr;
        }

        public ulong[] Qwords(int count, bool bigEndian = false)
        {
            var arr = new ulong[count];
            for (int i = 0; i < count; i++) arr[i] = Qword(bigEndian);
            return arr;
        }

        private static void ThrowOutOfRange() =>
            throw new ArgumentOutOfRangeException("读取越界");
    }
}