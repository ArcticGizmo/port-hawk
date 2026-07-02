using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using PortHawk.Services;
using Xunit;

namespace PortHawk.Tests;

public class PortLookupTests
{
    [Fact]
    public void GetProcessesUsing_TcpListenerInThisProcess_ReportsThisProcessListening()
    {
        // Bind a TCP listener on an OS-assigned free port, then look it up.
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            var entries = PortLookup.GetProcessesUsing(port);

            int me = Process.GetCurrentProcess().Id;
            var mine = entries.Where(e => e.Pid == me).ToList();
            Assert.NotEmpty(mine);
            Assert.Contains(mine, e => e.Descriptor.Contains("TCP") && e.Descriptor.Contains("Listening"));
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public void GetProcessesUsing_UdpBindingInThisProcess_ReportsThisProcess()
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        int port = ((IPEndPoint)udp.Client.LocalEndPoint!).Port;

        var entries = PortLookup.GetProcessesUsing(port);

        int me = Process.GetCurrentProcess().Id;
        Assert.Contains(entries, e => e.Pid == me && e.Descriptor.Contains("UDP"));
    }

    [Fact]
    public void GetProcessesUsing_UnusedHighPort_ReportsNothingForThisProcess()
    {
        // Pick a port we haven't bound; this process shouldn't appear.
        var entries = PortLookup.GetProcessesUsing(1);
        int me = Process.GetCurrentProcess().Id;
        Assert.DoesNotContain(entries, e => e.Pid == me);
    }
}
