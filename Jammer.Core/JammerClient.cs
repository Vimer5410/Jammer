using System.Net;
using System.Net.Sockets;
using Jammer.Core.Routing;
using Jammer.Core.Tun;
using Serilog;

namespace Jammer.Core;

public class JammerClient
{
    private string _serverIp;

    private int _serverPort;

    private Socket tcpSocket;

    private byte[] key = new byte[32];

    private ITun _tun;

    private IRoute _route;

    private CancellationTokenSource? _transferCancellation;
    private Task _dataTransferTask = Task.CompletedTask;

    private ILogger _clientTcpLogger = Log.ForContext("SourceContext", "JammerClient");
    
    public async Task ConfigureClientAsync(string serverIp, int serverPort = 7777)
    {
        if (!_dataTransferTask.IsCompleted)
        {
            throw new InvalidOperationException("[JammerClient] сначала отключите текущее соединение");
        }

        _transferCancellation?.Dispose();
        _transferCancellation = null;

        _serverIp = serverIp;
        _serverPort = serverPort;
        
        _route = IRoute.CreateRoute();
        _tun = ITun.CreateTun();
        
        await CreateTcpConnection();
        
        int clientId = await ReceiveClientIdAsync();
        
        string tunnelIp = $"172.16.0.{clientId}";
        
        _tun.InitializeTunnel();
        
        _tun.StartSession();
        
        _tun.ConfigureIpAddress(tunnelIp, 24);
        
        _route.Route(serverIp, tunnelIp,null, null);
        
        _route.DNS();
        
    }
    
    
    private async Task CreateTcpConnection()
    {
        tcpSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        tcpSocket.NoDelay = true;
        var serverEndPoint = new IPEndPoint(IPAddress.Parse(_serverIp), _serverPort);
        
        try
        {
            await tcpSocket.ConnectAsync(serverEndPoint);
            _clientTcpLogger.Information("==========TCP соедение установлено=======");
            
            //вычисляем AES ключ по общему секрету
            Crypto.ECDH ecdh = new Crypto.ECDH();
            key = await ecdh.CreateAesKey(tcpSocket);
        }
        catch (Exception ex)
        { 
            _clientTcpLogger.Error("Ошибка: {Ex}", ex.Message);
            throw;
        }
    }
    

    public async Task DisconnectAsync()
    {
        _transferCancellation?.Cancel();
        tcpSocket?.Close();

        if (_transferCancellation == null)
        {
            CloseTunnel();
            return;
        }

        await _dataTransferTask.ConfigureAwait(false);
    }
    
    
    public Task DataTransfer()
    {
        if (!_dataTransferTask.IsCompleted)
        {
            throw new InvalidOperationException("[JammerClient] передача уже запущена");
        }

        _transferCancellation?.Dispose();
        _transferCancellation = new CancellationTokenSource();
        _dataTransferTask = TransferDataAsync(_transferCancellation);
        return _dataTransferTask;
    }

    private async Task TransferDataAsync(CancellationTokenSource cancellation)
    {
        CancellationToken token = cancellation.Token;
        Task receiveTask = Task.Run(() => ReceiveDataAsync(token));
        Task sendTask = Task.Run(() => SendDataAsync(token));

        await Task.WhenAny(receiveTask, sendTask).ConfigureAwait(false);
        cancellation.Cancel();
        tcpSocket.Close();

        try
        {
            await Task.WhenAll(receiveTask, sendTask).ConfigureAwait(false);
        }
        finally
        {
            CloseTunnel();
        }
    }

    private void CloseTunnel()
    {
        tcpSocket?.Close();
        _route?.Clean(_serverIp, "JammerTun");
        _tun?.CloseSession();
    }
    
    
    private async Task<int> ReceiveClientIdAsync()
    {
        byte[] buffer = await Frame.ReadFrameAsync(tcpSocket);
        
        var data = Crypto.AES.Decrypt(buffer, key);
        int clientId = BitConverter.ToInt32(data);
        
        _clientTcpLogger.Information("Получен идентификатор клиента: {id}", clientId);
        
        return clientId;
    }
    
    async Task ReceiveDataAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                byte[] buffer = await Frame.ReadFrameAsync(tcpSocket);

                var data = Crypto.AES.Decrypt(buffer, key);
                _tun.SendPacket(data);

                _clientTcpLogger.Debug("Получено {Bytes} байт", data.Length);
            }
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested && ex is OperationCanceledException or SocketException or ObjectDisposedException or IOException)
        { }
    }
    

    async Task SendDataAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var input = _tun is WinTun winTun
                    ? winTun.ReceivePacket(cancellationToken)
                    : _tun.ReceivePacket();

                var data = Crypto.AES.Encrypt(input, key);
                await Frame.WriteFrameAsync(tcpSocket,data);

                _clientTcpLogger.Debug("Отправлено {Bytes} байт", data.Length);
            }
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested && ex is OperationCanceledException or SocketException or ObjectDisposedException or IOException)
        { }
    }
    
}
