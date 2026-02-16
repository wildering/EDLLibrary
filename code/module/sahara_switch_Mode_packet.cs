using System.Runtime.InteropServices;

namespace Loader.code.module;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct sahara_switch_Mode_packet
{
    public uint Command;

    public uint Length;

    public uint Mode;
}
