using System.Net;
using System.Net.Sockets;

namespace SaveLink.Core.Network;

public sealed class LanTcpClient
{
    public async Task<LanTcpConnection> ConnectAsync(
        IPAddress ipAddress,
        int port,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ipAddress);

        if (port is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port));
        }

        var client = new TcpClient(ipAddress.AddressFamily);

        try
        {
            await client.ConnectAsync(ipAddress, port, cancellationToken).ConfigureAwait(false);
            return new LanTcpConnection(client);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }
}
