using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure.Configuration;
using SpectateStreamBot.Infrastructure.Obs;

namespace SpectateStreamBot.App.Commands;

public sealed class ObsTestCommand
{
    private readonly IObsController _obsController;
    private readonly ObsSceneNames _scenes;
    private readonly ObsOptions _options;

    public ObsTestCommand(
        IObsController obsController,
        ObsSceneNames scenes,
        IOptions<ObsOptions> options)
    {
        _obsController = obsController;
        _scenes = scenes;
        _options = options.Value;
    }

    public async Task<int> ExecuteAsync(string[] args)
    {
        string[] sceneNames =
        [
            _scenes.Idle,
            _scenes.Loading,
            _scenes.InGame,
            _scenes.BetweenGames,
            _scenes.PostGame,
            _scenes.Error
        ];

        try
        {
            foreach (string sceneName in sceneNames)
            {
                bool exists = await _obsController.EnsureSceneExistsAsync(sceneName, CancellationToken.None);
                Console.WriteLine($"{sceneName}: {(exists ? "found" : "missing")}");
            }

            return 0;
        }
        catch (ObsWebSocketException ex)
        {
            Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine($"Check OBS Tools > WebSocket Server Settings, enable the server, and confirm port {_options.Port}.");
            return 2;
        }
    }
}
