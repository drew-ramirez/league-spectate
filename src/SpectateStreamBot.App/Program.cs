using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SpectateStreamBot.App.Commands;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure;
using SpectateStreamBot.Infrastructure.Configuration;
using SpectateStreamBot.Infrastructure.League;
using SpectateStreamBot.Infrastructure.Obs;
using SpectateStreamBot.Infrastructure.Overlay;
using SpectateStreamBot.Infrastructure.Porofessor;
using SpectateStreamBot.Infrastructure.Riot;
using SpectateStreamBot.Infrastructure.Storage;
using SpectateStreamBot.Infrastructure.Twitch;
using SpectateStreamBot.Infrastructure.Windows;

namespace SpectateStreamBot.App;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        LoadDotEnv(".env");

        using IHost host = Host.CreateDefaultBuilder(args)
            .ConfigureAppConfiguration(configuration =>
            {
                configuration.AddJsonFile("config/appsettings.example.json", optional: true, reloadOnChange: false);
                configuration.AddJsonFile("config/appsettings.local.json", optional: true, reloadOnChange: false);
                configuration.AddEnvironmentVariables();
            })
            .ConfigureServices((context, services) =>
            {
                IConfiguration configuration = context.Configuration;
                services.Configure<RiotOptions>(configuration.GetSection("Riot"));
                services.Configure<LeagueOptions>(configuration.GetSection("League"));
                services.Configure<ObsOptions>(configuration.GetSection("Obs"));
                services.Configure<TwitchOptions>(configuration.GetSection("Twitch"));
                services.Configure<OverlayOptions>(configuration.GetSection("Overlay"));
                services.Configure<PorofessorOptions>(configuration.GetSection("Porofessor"));
                services.Configure<StreamOptions>(configuration.GetSection("Stream"));
                services.Configure<StorageOptions>(configuration.GetSection("Storage"));

                services.AddSingleton<ISystemClock, SystemClock>();
                services.AddSingleton<SpectatorCommandBuilder>();
                services.AddSingleton<ObsSceneNames>();
                services.AddSingleton<WindowFinder>();
                services.AddSingleton<WindowFocusService>();
                services.AddSingleton<ProcessFinder>();
                services.AddSingleton<KeyboardInputSender>();
                services.AddSingleton<MouseInputSender>();
                services.AddSingleton<IDesktopAutomation, WindowsDesktopAutomation>();
                services.AddSingleton<SpectatorCameraTargetResolver>();
                services.AddSingleton<SqliteConnectionFactory>();
                services.AddSingleton<IObsWebSocketTransportFactory, ClientWebSocketObsTransportFactory>();
                services.AddTransient<ObsWebSocketClient>();

                services.AddHttpClient<RiotHttpClient>();
                services.AddHttpClient<TwitchHelixClient>();

                services.AddTransient<IRiotAccountClient, RiotAccountClient>();
                services.AddTransient<IRiotSpectatorClient, RiotSpectatorClient>();
                services.AddTransient<IRiotMatchClient, RiotMatchClient>();
                services.AddTransient<IObsController, ObsWebSocketController>();
                services.AddTransient<ITwitchController, TwitchChannelMetadataService>();
                services.AddTransient<ILeagueSpectatorLauncher, LeagueSpectatorLauncher>();
                services.AddTransient<ISpectatorWindowController, WindowsSpectatorWindowController>();
                services.AddTransient<IBetweenGamesScenePreparer, PorofessorDesktopNavigator>();
                services.AddTransient<IOverlayStateWriter, OverlayStateWriter>();
                services.AddTransient<IMatchRepository, MatchRepository>();
                services.AddTransient<CameraFollowService>();

                services.AddTransient<CheckRiotCommand>();
                services.AddTransient<ObsTestCommand>();
                services.AddTransient<LaunchTestCommand>();
                services.AddTransient<FocusTargetCommand>();
                services.AddTransient<PorofessorTestCommand>();
                services.AddTransient<RunBotCommand>();
                services.AddSingleton<StreamSupervisor>();
                services.AddHostedService<Worker>();
            })
            .Build();

        string command = args.FirstOrDefault() ?? "help";
        return command.ToLowerInvariant() switch
        {
            "check-riot" => await host.Services.GetRequiredService<CheckRiotCommand>().ExecuteAsync(args.Skip(1).ToArray()),
            "obs-test" => await host.Services.GetRequiredService<ObsTestCommand>().ExecuteAsync(args.Skip(1).ToArray()),
            "launch-test" => await host.Services.GetRequiredService<LaunchTestCommand>().ExecuteAsync(args.Skip(1).ToArray()),
            "focus-target" => await host.Services.GetRequiredService<FocusTargetCommand>().ExecuteAsync(args.Skip(1).ToArray()),
            "porofessor-test" => await host.Services.GetRequiredService<PorofessorTestCommand>().ExecuteAsync(args.Skip(1).ToArray()),
            "run" => await host.Services.GetRequiredService<RunBotCommand>().ExecuteAsync(host, args.Skip(1).ToArray()),
            _ => PrintHelp()
        };
    }

    private static int PrintHelp()
    {
        Console.WriteLine("SpectateStreamBot commands:");
        Console.WriteLine("  check-riot   Resolve configured Riot ID and print active/not active.");
        Console.WriteLine("  obs-test     Verify configured OBS scenes.");
        Console.WriteLine("  launch-test  Build a spectator command from fake active-game data.");
        Console.WriteLine("  focus-target Focus the current spectator window on the configured target.");
        Console.WriteLine("  porofessor-test Navigate Porofessor to the configured target's latest match.");
        Console.WriteLine("  run          Start the supervisor worker loop.");
        return 0;
    }

    private static void LoadDotEnv(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        foreach (string rawLine in File.ReadLines(path))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            int separator = line.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            string key = line[..separator].Trim();
            string value = line[(separator + 1)..].Trim();
            if (Environment.GetEnvironmentVariable(key) is null)
            {
                Environment.SetEnvironmentVariable(key, value);
            }
        }
    }
}
