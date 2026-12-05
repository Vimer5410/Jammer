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

    private ILogger _clientTcpLogger = Log.ForContext("SourceContext", "JammerClient");
    
    public async Task ConfigureClientAsync(string serverIp, int serverPort = 7777)
    {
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
    
    
    private async Task<int> ReceiveClientIdAsync()
    {
        byte[] buffer = await Frame.ReadFrameAsync(tcpSocket);
        
        var data = Crypto.AES.Decrypt(buffer, key);
        int clientId = BitConverter.ToInt32(data);
        
        _clientTcpLogger.Information("Получен идентификатор клиента: {id}", clientId);
        
        return clientId;
    }


    public async Task DataTransfer()
    {
        await Task.WhenAll(ReceiveDataAsync(), Task.Run(SendDataAsync));
    }
    
    async Task ReceiveDataAsync()
    {
        while (true)
        {
            byte[] buffer = await Frame.ReadFrameAsync(tcpSocket);
            
            var data = Crypto.AES.Decrypt(buffer, key);
            _tun.SendPacket(data);
            
            _clientTcpLogger.Debug("Получено {Bytes} байт", data.Length);
        }
    }
    

    async Task SendDataAsync()
    {
        
        while (true)
        {
            var input = _tun.ReceivePacket();
            
            var data = Crypto.AES.Encrypt(input, key);
            await Frame.WriteFrameAsync(tcpSocket,data);
            
            _clientTcpLogger.Debug("Отправлено {Bytes} байт", data.Length);
        }
    }
    
}
