using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure.Configuration;

namespace SpectateStreamBot.App.Commands;

public sealed class CheckRiotCommand
{
    private readonly IRiotAccountClient _accountClient;
    private readonly IRiotSpectatorClient _spectatorClient;
    private readonly RiotOptions _options;

    public CheckRiotCommand(
        IRiotAccountClient accountClient,
        IRiotSpectatorClient spectatorClient,
        IOptions<RiotOptions> options)
    {
        _accountClient = accountClient;
        _spectatorClient = spectatorClient;
        _options = options.Value;
    }

    public async Task<int> ExecuteAsync(string[] args)
    {
        RiotId riotId = new(_options.GameName, _options.TagLine);
        string puuid = await _accountClient.ResolvePuuidAsync(riotId, CancellationToken.None);
        ActiveGame? activeGame = await _spectatorClient.GetActiveGameAsync(puuid, CancellationToken.None);

        Console.WriteLine($"Riot ID: {riotId}");
        Console.WriteLine(activeGame is null
            ? "Status: not in an active spectatable game"
            : $"Status: active game {activeGame.GameId} on {activeGame.PlatformId}");
        return 0;
    }
}
