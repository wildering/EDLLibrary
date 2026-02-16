using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;

namespace Loader.code.Utility
{
    public class AnyHelper
    {
        public static string TrimToFirstRepeat(byte[] res)
        {
            if (res == null || res.Length < 8)               // 不足8字节直接返回
                return BytesToHex(res);

            int idx = IndexOf(res, 4, res, 0, 4);            // 从第5字节开始找前4字节
            if (idx == -1)
                return BytesToHex(res);

            byte[] result = new byte[idx + 4];
            Array.Copy(res, 0, result, 0, idx + 4);
            return BytesToHex(result);
        }

        /// <summary>
        /// 把字节数组转成小写无分隔符十六进制字符串（兼容 .NET 4.x）
        /// </summary>
        private static string BytesToHex(byte[] data)
        {
            char[] c = new char[data.Length * 2];
            const string hex = "0123456789abcdef";
            for (int i = 0; i < data.Length; i++)
            {
                c[2 * i] = hex[data[i] >> 4];
                c[2 * i + 1] = hex[data[i] & 0x0F];
            }
            return new string(c);
        }

        /// <summary>
        /// 在 src 中从 start 开始查找 pattern（patOffset 起始、patLen 长度）
        /// </summary>
        private static int IndexOf(byte[] src, int srcOffset,
                                   byte[] pattern, int patOffset, int patLen)
        {
            int len = src.Length - srcOffset;
            if (patLen <= 0 || len < patLen) return -1;

            for (int i = srcOffset; i <= len - patLen; i++)
            {
                bool match = true;
                for (int j = 0; j < patLen; j++)
                    if (src[i + j] != pattern[patOffset + j])
                    { match = false; break; }

                if (match) return i;
            }
            return -1;
        }



    }

}
