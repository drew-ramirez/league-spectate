using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure.Configuration;
using SpectateStreamBot.Infrastructure.League;

namespace SpectateStreamBot.App.Commands;

public sealed class LaunchTestCommand
{
    private readonly SpectatorCommandBuilder _commandBuilder;
    private readonly ILeagueSpectatorLauncher _launcher;
    private readonly RiotOptions _riotOptions;

    public LaunchTestCommand(
        SpectatorCommandBuilder commandBuilder,
        ILeagueSpectatorLauncher launcher,
        IOptions<RiotOptions> riotOptions)
    {
        _commandBuilder = commandBuilder;
        _launcher = launcher;
        _riotOptions = riotOptions.Value;
    }

    public async Task<int> ExecuteAsync(string[] args)
    {
        ActiveGame activeGame = new(
            1234567890,
            _riotOptions.Platform.ToUpperInvariant(),
            420,
            DateTimeOffset.UtcNow,
            TimeSpan.FromMinutes(3),
            SpectatorHostMap.GetHost(_riotOptions.Platform),
            "fake-encryption-key",
            Array.Empty<GameParticipant>());

        SpectatorCommand command = _commandBuilder.Build(activeGame);
        Console.WriteLine(command.CommandLine);

        bool shouldLaunch = args.Contains("--launch", StringComparer.OrdinalIgnoreCase)
            && args.Contains("--i-understand-this-launches-league", StringComparer.OrdinalIgnoreCase);

        if (!shouldLaunch)
        {
            Console.WriteLine("Launch skipped. Add --launch --i-understand-this-launches-league to start the process.");
            return 0;
        }

        await _launcher.LaunchAsync(activeGame, null, null, CancellationToken.None);
        return 0;
    }
}
