using System.Runtime.InteropServices;

namespace Loader.code.module;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct SimpleResponse
{
    public byte uResponse;
}
