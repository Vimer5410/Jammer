using System.Net;
using System.Net.Sockets;
using System.Text;
using Jammer.Core;
using Jammer.Core.Routing;
using Jammer.Core.Tun;
using Serilog;

class Program
{
    public static string serverIp { get; private set; }
    
    public static int serverPort { get; private set; }

    private static Socket tcpSocket;

    private static byte[] key = new byte[32];

    private static ITun _tun;

    private static IRoute _route;

    private static ILogger _clientTcpLogger = Log.ForContext("SourceContext", "Client-Tcp");
    
    async static Task Main(string[] args)
    {
        Logging.ConfigureLogger();
        
        //ping 172.16.0.1 -l 1000
        await Task.WhenAll(ReceiveMessageAsync(), SendMessageAsync());
        
    }
    

    async static Task ReceiveMessageAsync()
    {
        while (true)
        {
            byte[] buffer = await Frame.ReadFrameAsync(tcpSocket);
            
            var data = Crypto.AES.Decrypt(buffer, key);
            _tun.SendPacket(data);
            
            _clientTcpLogger.Debug("Получено {Bytes} байт", data.Length);
        }
    }
    

    async static Task SendMessageAsync()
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
