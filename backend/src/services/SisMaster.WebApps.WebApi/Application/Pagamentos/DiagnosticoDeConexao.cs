using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;

namespace SisMaster.WebApps.WebApi.Application.Pagamentos;

/// <summary>
/// Quando uma chamada a um provedor falha por rede, descobre em que etapa a conexão trava (DNS, TCP ou TLS) e grava no log.
/// Só roda na falha, tem prazo curto em cada etapa e nunca lança exceção; não envia credencial nem dado de ninguém.
/// </summary>
public static class DiagnosticoDeConexao
{
    public static async Task ExecutarAsync(Uri destino, ILogger log)
    {
        var etapas = new List<string>();
        try
        {
            var cronometro = Stopwatch.StartNew();
            IPAddress[] enderecos;
            try
            {
                using var prazoDns = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                enderecos = await Dns.GetHostAddressesAsync(destino.Host, prazoDns.Token);
                etapas.Add($"DNS: {enderecos.Length} endereço(s) em {cronometro.ElapsedMilliseconds} ms [{string.Join(", ", enderecos.Select(e => e.ToString()))}]");
            }
            catch (Exception ex) { etapas.Add($"DNS: falhou em {cronometro.ElapsedMilliseconds} ms ({ex.GetType().Name})"); Gravar(log, destino, etapas); return; }

            IPAddress? conectado = null;
            foreach (var endereco in enderecos.Take(4))
            {
                cronometro.Restart();
                try
                {
                    using var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    using var socket = new Socket(endereco.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                    await socket.ConnectAsync(endereco, destino.Port, prazo.Token);
                    etapas.Add($"TCP {endereco}: conectou em {cronometro.ElapsedMilliseconds} ms");
                    conectado ??= endereco;
                }
                catch (Exception ex) { etapas.Add($"TCP {endereco}: falhou em {cronometro.ElapsedMilliseconds} ms ({(ex is OperationCanceledException ? "sem resposta em 5 s" : ex.GetType().Name + (ex.InnerException is null ? "" : "/" + ex.InnerException.GetType().Name))})"); }
            }

            if (conectado is not null)
            {
                cronometro.Restart();
                try
                {
                    using var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                    using var socket = new Socket(conectado.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                    await socket.ConnectAsync(conectado, destino.Port, prazo.Token);
                    using var rede = new NetworkStream(socket, ownsSocket: false);
                    using var tls = new SslStream(rede);
                    await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = destino.Host }, prazo.Token);
                    etapas.Add($"TLS {conectado}: {tls.SslProtocol} em {cronometro.ElapsedMilliseconds} ms");
                }
                catch (Exception ex) { etapas.Add($"TLS {conectado}: falhou em {cronometro.ElapsedMilliseconds} ms ({(ex is OperationCanceledException ? "sem resposta em 8 s" : ex.GetType().Name + (ex.InnerException is null ? "" : "/" + ex.InnerException.GetType().Name))})"); }
            }
        }
        catch (Exception ex) { etapas.Add($"diagnóstico interrompido: {ex.GetType().Name}"); }
        Gravar(log, destino, etapas);
    }

    private static void Gravar(ILogger log, Uri destino, List<string> etapas)
        => log.LogWarning("Diagnóstico de conexão com {Host}:{Porta} após falha — {Etapas}", destino.Host, destino.Port, string.Join(" | ", etapas));
}
