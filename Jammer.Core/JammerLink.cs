using System.Net;
using System.Text.Json;
using Serilog;

namespace Jammer.Core;

public class JammerLink
{
    private static ILogger _jammerLinkLogger = Log.ForContext("SourceContext", "JammerLink");
    private static int _maxNameLength = 16;
    

    public static Uri CreateLink(string name, string ip, int port)
    {
        string link = $"jammer://{name}@{ip}:{port}";
        
        
        if (IsValidPort(port) && IsValidName(name) && IsValidIpAddress(ip))
        {
            if (Uri.TryCreate(link, UriKind.Absolute, out Uri jammerLink))
            {
                return jammerLink;
            }
        }
        
        throw new ArgumentException("[JammerLink] ошибка создания ссылки");
    }


    public static async void SaveLinkAsJson(Uri jammerLink, string jsonPath)
    {
        var options = new JsonSerializerOptions()
        {
            WriteIndented = true
        };
        var linksList = await GetLinkFromJson(jsonPath);
        linksList.Add(jammerLink);
        
        var links = JsonSerializer.Serialize(linksList, options);

        try
        {
            await File.WriteAllTextAsync(jsonPath, links);
        }
        catch (Exception e)
        {
            throw new FileNotFoundException("[JammerLink] не удалось записать ссылку в json файл");
        }
    }

    private static async Task<List<Uri>?> GetLinkFromJson(string jsonPath)
    {
        List<Uri> links = new List<Uri>();
        if (File.Exists(jsonPath))
        {
            var json = await File.ReadAllTextAsync(jsonPath);
            links = JsonSerializer.Deserialize<List<Uri>>(json) ?? new List<Uri>();
            
        }
        return links;
    }


    public static (string name,string ip, int port) GetValuesFromLink(string link)
    {
        string protocol = null;
        string name = null;
        string ip = null;
        int port = 0;
        
        if (Uri.TryCreate(link, UriKind.Absolute, out Uri jammerLink))
        {
            protocol = jammerLink.Scheme;
            name = jammerLink.UserInfo;
            ip = jammerLink.Host;
            port = jammerLink.Port;
        }
        

        if (protocol=="jammer" && IsValidName(name) && IsValidIpAddress(ip) && IsValidPort(port))
        {
            return (name, ip, port);
        }

        throw new ArgumentException("[JammerLink] ошибка парсинга ссылки");
    }

    
    
    #region Вспомогательные методы
    private static bool IsValidName(string name)
    {
        bool flag = true;

        if (!string.IsNullOrEmpty(name)  && (name.Length <= _maxNameLength))
        {
            foreach (var el in name)
            {
                if (!(char.IsAsciiLetterOrDigit(el) || el == '-' || el == '_'))
                {
                    flag = false;
                }
            }
        }
        else
        {
            flag = false;
        }

        return flag;
    }


    private static bool IsValidIpAddress(string ip)
    {
        var iptype = Uri.CheckHostName(ip);
        return (iptype == UriHostNameType.IPv4);
    }


    private static bool IsValidPort(int port)
    {
        return (port > 0 && port < 65536);
    }
    
    #endregion
   
}