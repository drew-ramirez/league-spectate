using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using Xunit;

namespace SpectateStreamBot.Infrastructure.Tests;

public sealed class ObsControllerMockTests
{
    [Fact]
    public async Task MockController_RecordsSceneSwitch()
    {
        MockObsController fake = new();

        await fake.SetSceneAsync("InGame", CancellationToken.None);

        Assert.Equal("InGame", fake.CurrentScene);
    }

    private sealed class MockObsController : IObsController
    {
        public string? CurrentScene { get; private set; }

        public Task SetSceneAsync(string sceneName, CancellationToken cancellationToken)
        {
            CurrentScene = sceneName;
            return Task.CompletedTask;
        }

        public Task StartStreamAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopStreamAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<ObsStreamStatus> GetStreamStatusAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new ObsStreamStatus(true, false, TimeSpan.FromSeconds(5), 10, 0, 30));

        public Task<bool> EnsureSceneExistsAsync(string sceneName, CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }
}
