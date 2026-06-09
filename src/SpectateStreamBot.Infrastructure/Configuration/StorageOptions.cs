namespace SpectateStreamBot.Infrastructure.Configuration;

public sealed class StorageOptions
{
    public string ConnectionString { get; init; } = "Data Source=data/spectate-stream-bot.sqlite3";
}
