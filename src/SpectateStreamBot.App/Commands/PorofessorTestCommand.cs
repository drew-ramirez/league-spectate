using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure.Configuration;

namespace SpectateStreamBot.App.Commands;

public sealed class PorofessorTestCommand
{
    private readonly IBetweenGamesScenePreparer _betweenGamesScenePreparer;
    private readonly RiotOptions _riotOptions;
    private readonly PorofessorOptions _porofessorOptions;

    public PorofessorTestCommand(
        IBetweenGamesScenePreparer betweenGamesScenePreparer,
        IOptions<RiotOptions> riotOptions,
        IOptions<PorofessorOptions> porofessorOptions)
    {
        _betweenGamesScenePreparer = betweenGamesScenePreparer;
        _riotOptions = riotOptions.Value;
        _porofessorOptions = porofessorOptions.Value;
    }

    public async Task<int> ExecuteAsync(string[] args)
    {
        if (!_porofessorOptions.Enabled)
        {
            Console.Error.WriteLine("Porofessor navigation is disabled. Set Porofessor:Enabled to true in local config.");
            return 2;
        }

        RiotId target = new(_riotOptions.GameName, _riotOptions.TagLine);
        bool prepared = await _betweenGamesScenePreparer.PrepareAsync(target, null, CancellationToken.None);
        Console.WriteLine(prepared
            ? "Porofessor latest-match navigation completed."
            : "Porofessor latest-match navigation did not complete.");
        return prepared ? 0 : 2;
    }
}
