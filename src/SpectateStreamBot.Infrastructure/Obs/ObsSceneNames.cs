using Microsoft.Extensions.Options;
using SpectateStreamBot.Infrastructure.Configuration;

namespace SpectateStreamBot.Infrastructure.Obs;

public sealed class ObsSceneNames
{
    public ObsSceneNames(IOptions<ObsOptions> options)
    {
        ObsOptions value = options.Value;
        Idle = value.SceneIdle;
        Loading = value.SceneLoading;
        InGame = value.SceneInGame;
        BetweenGames = value.SceneBetweenGames;
        PostGame = value.ScenePostGame;
        Error = value.SceneError;
    }

    public string Idle { get; }

    public string Loading { get; }

    public string InGame { get; }

    public string BetweenGames { get; }

    public string PostGame { get; }

    public string Error { get; }
}
