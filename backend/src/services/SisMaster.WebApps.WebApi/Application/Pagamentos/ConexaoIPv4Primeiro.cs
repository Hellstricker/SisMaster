using System.Net;
using System.Net.Sockets;

namespace SisMaster.WebApps.WebApi.Application.Pagamentos;

/// <summary>
/// Abre a conexão com o provedor tentando os endereços IPv4 antes dos IPv6, cada um com prazo próprio. O servidor não tem saída IPv6
/// e uma tentativa IPv6 parada não pode consumir todo o tempo da chamada (o simulador da Rede, servido pela CloudFront, travava assim).
/// </summary>
public static class ConexaoIPv4Primeiro
{
    private static readonly TimeSpan PrazoPorEndereco = TimeSpan.FromSeconds(5);

    public static async ValueTask<Stream> ConectarAsync(SocketsHttpConnectionContext contexto, CancellationToken ct)
    {
        var enderecos = await Dns.GetHostAddressesAsync(contexto.DnsEndPoint.Host, ct);
        Exception? ultima = null;
        foreach (var endereco in enderecos.OrderBy(e => e.AddressFamily == AddressFamily.InterNetwork ? 0 : 1))
        {
            var socket = new Socket(endereco.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
                prazo.CancelAfter(PrazoPorEndereco);
                await socket.ConnectAsync(new IPEndPoint(endereco, contexto.DnsEndPoint.Port), prazo.Token);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                socket.Dispose();
                ultima = ex;
            }
        }
        throw ultima ?? new SocketException((int)SocketError.HostNotFound);
    }
}
