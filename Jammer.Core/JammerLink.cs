using System.Net;
using System.Text.Json;
using Serilog;

namespace Jammer.Core;


public class ServerSettings
{
    public Uri? LastConnectionLink { get; set; }

    public List<Uri>? LinksList { get; set; } = new List<Uri>();
}

public class JammerLink
{
    private static ILogger _jammerLinkLogger = Log.ForContext("SourceContext", "JammerLink");
    private static int _maxNameLength = 16;
    
    
    #region Создание и разбор ссылок
    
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
    
    
    public static (string name, string ip, int port) GetValuesFromLink(Uri link)
    {
        if (link.Scheme=="jammer" && IsValidName(link.UserInfo) && IsValidIpAddress(link.Host) && IsValidPort(link.Port))
        {
            return (link.UserInfo, link.Host, link.Port);
        }
        
        throw new ArgumentException("[JammerLink] ошибка парсинга ссылки");
    }
    

    public static (string name,string ip, int port) GetValuesFromLink(string link)
    {
        Uri.TryCreate(link, UriKind.Absolute, out Uri? jammerLink);
        return GetValuesFromLink(jammerLink);
    }
    
    #endregion
    
    

    #region Сохранение и загрузка
    
    public static async Task SaveLinkAsJson(ServerSettings serverSettings, Uri jammerLink, string jsonPath)
    {
        serverSettings.LastConnectionLink = jammerLink;
        serverSettings.LinksList = (await GetServerSettigsFromJson(jsonPath)).LinksList;
        
        serverSettings.LinksList?.Add(jammerLink);

        await SaveSettings(serverSettings, jsonPath);
        
    }
    
    
    public static async Task SaveLinkAsJson(Uri jammerLink, string jsonPath)
    {

        ServerSettings serverSettings = new ServerSettings()
        {
            LastConnectionLink = jammerLink,
            LinksList = (await GetServerSettigsFromJson(jsonPath)).LinksList
        };
        
        serverSettings.LinksList?.Add(jammerLink);

        await SaveSettings(serverSettings, jsonPath);
        
    }
    

    public static async Task SetLastConnectionLink(ServerSettings serverSettings, Uri jammerLink, string jsonPath)
    {
        serverSettings.LastConnectionLink = jammerLink;
        await SaveSettings(serverSettings, jsonPath);
    }
    
    
    public static async Task SetLastConnectionLink(Uri jammerLink, string jsonPath)
    {
        ServerSettings serverSettings = await GetServerSettigsFromJson(jsonPath);
        serverSettings.LastConnectionLink = jammerLink;
        await SaveSettings(serverSettings, jsonPath);
    }
    

    public static async Task SaveSettings(ServerSettings serverSettings, string jsonPath)
    {
        var options = new JsonSerializerOptions()
        {
            WriteIndented = true
        };
        
        var links = JsonSerializer.Serialize(serverSettings, options);
        try
        {
            await File.WriteAllTextAsync(jsonPath, links);
        }
        catch (Exception e)
        {
            throw new FileNotFoundException("[JammerLink] не удалось записать ссылку в json файл");
        }
    }
    

    public static async Task<ServerSettings> GetServerSettigsFromJson(string jsonPath)
    {
        ServerSettings serverSettings = new ServerSettings();
        if (File.Exists(jsonPath))
        {
            var json = await File.ReadAllTextAsync(jsonPath);
            serverSettings = JsonSerializer.Deserialize<ServerSettings>(json) ?? new ServerSettings();
            
        }
        return serverSettings;
    }
    
    
    #endregion
    
    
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