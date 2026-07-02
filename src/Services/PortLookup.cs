using System.Runtime.InteropServices;

namespace PortHawk.Services;

/// <summary>A process using a queried port, with a human-readable descriptor (protocol • state).</summary>
public record PortEntry(int Pid, string Descriptor);

/// <summary>
/// Answers "which processes are using this port?" by walking the extended TCP and UDP tables
/// (iphlpapi.dll) for both IPv4 and IPv6, matching on local port. Returns one entry per
/// socket/binding; callers dedupe by PID.
/// </summary>
public static class PortLookup
{
    public static IReadOnlyList<PortEntry> GetProcessesUsing(int port)
    {
        var list = new List<PortEntry>();
        ReadTcp(AF_INET, port, ipv6: false, list);
        ReadTcp(AF_INET6, port, ipv6: true, list);
        ReadUdp(AF_INET, port, ipv6: false, list);
        ReadUdp(AF_INET6, port, ipv6: true, list);
        return list;
    }

    static void ReadTcp(int af, int port, bool ipv6, List<PortEntry> list)
    {
        IntPtr table = AllocFilled((IntPtr t, ref int s) =>
            GetExtendedTcpTable(t, ref s, true, af, TCP_TABLE_OWNER_PID_ALL, 0));
        if (table == IntPtr.Zero) return;
        try
        {
            int n = Marshal.ReadInt32(table);
            IntPtr row = table + 4;
            string proto = ipv6 ? "TCP (IPv6)" : "TCP";
            int rowSize = ipv6 ? Marshal.SizeOf<MIB_TCP6ROW>() : Marshal.SizeOf<MIB_TCPROW>();

            for (int i = 0; i < n; i++)
            {
                int localPort, pid, state;
                if (ipv6)
                {
                    var r = Marshal.PtrToStructure<MIB_TCP6ROW>(row);
                    localPort = ToPort(r.dwLocalPort); pid = (int)r.dwOwningPid; state = (int)r.dwState;
                }
                else
                {
                    var r = Marshal.PtrToStructure<MIB_TCPROW>(row);
                    localPort = ToPort(r.dwLocalPort); pid = (int)r.dwOwningPid; state = (int)r.dwState;
                }
                if (localPort == port)
                    list.Add(new PortEntry(pid, $"{proto} • {TcpStateName(state)}"));
                row += rowSize;
            }
        }
        finally { Marshal.FreeHGlobal(table); }
    }

    static void ReadUdp(int af, int port, bool ipv6, List<PortEntry> list)
    {
        IntPtr table = AllocFilled((IntPtr t, ref int s) =>
            GetExtendedUdpTable(t, ref s, true, af, UDP_TABLE_OWNER_PID, 0));
        if (table == IntPtr.Zero) return;
        try
        {
            int n = Marshal.ReadInt32(table);
            IntPtr row = table + 4;
            string proto = ipv6 ? "UDP (IPv6)" : "UDP";
            int rowSize = ipv6 ? Marshal.SizeOf<MIB_UDP6ROW>() : Marshal.SizeOf<MIB_UDPROW>();

            for (int i = 0; i < n; i++)
            {
                int localPort, pid;
                if (ipv6)
                {
                    var r = Marshal.PtrToStructure<MIB_UDP6ROW>(row);
                    localPort = ToPort(r.dwLocalPort); pid = (int)r.dwOwningPid;
                }
                else
                {
                    var r = Marshal.PtrToStructure<MIB_UDPROW>(row);
                    localPort = ToPort(r.dwLocalPort); pid = (int)r.dwOwningPid;
                }
                if (localPort == port)
                    list.Add(new PortEntry(pid, proto));
                row += rowSize;
            }
        }
        finally { Marshal.FreeHGlobal(table); }
    }

    delegate uint TableFn(IntPtr table, ref int size);

    /// <summary>
    /// Runs the two-call size/fill dance for an extended table, retrying while the buffer is too
    /// small. Returns a filled unmanaged buffer the caller must free, or <see cref="IntPtr.Zero"/>
    /// on error.
    /// </summary>
    static IntPtr AllocFilled(TableFn fn)
    {
        int size = 0;
        fn(IntPtr.Zero, ref size); // ask for the required size (returns ERROR_INSUFFICIENT_BUFFER)
        if (size <= 0) return IntPtr.Zero;

        while (true)
        {
            IntPtr table = Marshal.AllocHGlobal(size);
            uint result = fn(table, ref size);
            if (result == NO_ERROR) return table;
            Marshal.FreeHGlobal(table);
            if (result != ERROR_INSUFFICIENT_BUFFER) return IntPtr.Zero;
            // size now holds a larger required count; loop and reallocate.
        }
    }

    static int ToPort(uint dwPort)
        => ((int)(dwPort & 0xFF) << 8) | (int)((dwPort >> 8) & 0xFF); // low 16 bits, network order

    static string TcpStateName(int state) => state switch
    {
        1 => "Closed",
        2 => "Listening",
        3 => "SYN sent",
        4 => "SYN received",
        5 => "Established",
        6 => "FIN wait 1",
        7 => "FIN wait 2",
        8 => "Close wait",
        9 => "Closing",
        10 => "Last ACK",
        11 => "Time wait",
        12 => "Delete TCB",
        _ => "Unknown",
    };

    // ── Interop ──────────────────────────────────────────────────────────────────

    const int AF_INET = 2;
    const int AF_INET6 = 23;
    const int TCP_TABLE_OWNER_PID_ALL = 5;
    const int UDP_TABLE_OWNER_PID = 1;
    const uint NO_ERROR = 0;
    const uint ERROR_INSUFFICIENT_BUFFER = 122;

    [DllImport("iphlpapi.dll", SetLastError = true)]
    static extern uint GetExtendedTcpTable(IntPtr pTcpTable, ref int pdwSize, bool bOrder, int ulAf, int tableClass, int reserved);

    [DllImport("iphlpapi.dll", SetLastError = true)]
    static extern uint GetExtendedUdpTable(IntPtr pUdpTable, ref int pdwSize, bool bOrder, int ulAf, int tableClass, int reserved);

    [StructLayout(LayoutKind.Sequential)]
    struct MIB_TCPROW
    {
        public uint dwState, dwLocalAddr, dwLocalPort, dwRemoteAddr, dwRemotePort, dwOwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MIB_TCP6ROW
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public byte[] ucLocalAddr;
        public uint dwLocalScopeId, dwLocalPort;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public byte[] ucRemoteAddr;
        public uint dwRemoteScopeId, dwRemotePort, dwState, dwOwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MIB_UDPROW
    {
        public uint dwLocalAddr, dwLocalPort, dwOwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MIB_UDP6ROW
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public byte[] ucLocalAddr;
        public uint dwLocalScopeId, dwLocalPort, dwOwningPid;
    }
}
