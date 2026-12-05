using System.Net;
using System.Net.Sockets;
using System.Text;
using Jammer.Core;
using Jammer.Core.Routing;
using Jammer.Core.Tun;
using Serilog;

class Program
{
    private static ILogger _clientTcpLogger = Log.ForContext("SourceContext", "Client-Tcp");

    private static string _serverIp;

    private static int _serverPort = 7777;
    async static Task Main(string[] args)
    {
        Logging.ConfigureLogger();

        var client = new JammerClient();

        Console.WriteLine("Введите ip сервера");
        _serverIp = Console.ReadLine();
        Console.WriteLine("Введите port сервера");
        _serverPort = Convert.ToInt32(Console.ReadLine());

        await client.ConfigureClientAsync(_serverIp, _serverPort);

        await client.DataTransfer();

    }
    

    
    
}
