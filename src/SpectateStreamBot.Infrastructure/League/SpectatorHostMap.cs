namespace SpectateStreamBot.Infrastructure.League;

public static class SpectatorHostMap
{
    private static readonly IReadOnlyDictionary<string, string> Hosts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["br1"] = "spectator.br1.lol.pvp.net:8080",
        ["eun1"] = "spectator.eun1.lol.pvp.net:8080",
        ["euw1"] = "spectator.euw1.lol.pvp.net:8080",
        ["jp1"] = "spectator.jp1.lol.pvp.net:8080",
        ["kr"] = "spectator.kr.lol.pvp.net:8080",
        ["la1"] = "spectator.la1.lol.pvp.net:8080",
        ["la2"] = "spectator.la2.lol.pvp.net:8080",
        ["na1"] = "spectator.na1.lol.pvp.net:8080",
        ["oc1"] = "spectator.oc1.lol.pvp.net:8080",
        ["tr1"] = "spectator.tr1.lol.pvp.net:8080",
        ["ru"] = "spectator.ru.lol.pvp.net:8080"
    };

    public static string GetHost(string platform) =>
        Hosts.TryGetValue(platform, out string? host)
            ? host
            : $"spectator.{platform}.lol.pvp.net:8080";
}
