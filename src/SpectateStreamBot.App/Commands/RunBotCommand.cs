using Microsoft.Extensions.Hosting;

namespace SpectateStreamBot.App.Commands;

public sealed class RunBotCommand
{
    public async Task<int> ExecuteAsync(IHost host, string[] args)
    {
        await host.RunAsync();
        return 0;
    }
}
