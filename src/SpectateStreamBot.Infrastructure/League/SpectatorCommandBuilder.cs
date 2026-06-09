using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Infrastructure.Configuration;

namespace SpectateStreamBot.Infrastructure.League;

public sealed class SpectatorCommandBuilder
{
    private readonly LeagueOptions _options;

    public SpectatorCommandBuilder(IOptions<LeagueOptions> options)
    {
        _options = options.Value;
    }

    public SpectatorCommand Build(ActiveGame activeGame)
    {
        string[] configuredArguments = _options.SpectatorArguments.Length == 0
            ? ["spectator {SpectatorHost} {EncryptionKey} {GameId} {PlatformId}", "-UseRads"]
            : _options.SpectatorArguments;

        string[] arguments = configuredArguments
            .Select(argument => ReplacePlaceholders(argument, activeGame))
            .ToArray();

        string commandLine = _options.SpectatorCommandTemplate
            .Replace("{ExecutablePath}", _options.ExecutablePath, StringComparison.Ordinal);

        commandLine = ReplacePlaceholders(commandLine, activeGame);

        return new SpectatorCommand(_options.ExecutablePath, arguments, commandLine);
    }

    private static string ReplacePlaceholders(string value, ActiveGame activeGame) =>
        value
            .Replace("{SpectatorHost}", activeGame.SpectatorHost, StringComparison.Ordinal)
            .Replace("{EncryptionKey}", activeGame.EncryptionKey, StringComparison.Ordinal)
            .Replace("{GameId}", activeGame.GameId.ToString(), StringComparison.Ordinal)
            .Replace("{PlatformId}", activeGame.PlatformId, StringComparison.Ordinal);
}
