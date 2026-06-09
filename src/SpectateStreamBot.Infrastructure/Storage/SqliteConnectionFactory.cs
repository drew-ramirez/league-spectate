using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Infrastructure.Configuration;

namespace SpectateStreamBot.Infrastructure.Storage;

public sealed class SqliteConnectionFactory
{
    private readonly StorageOptions _options;

    public SqliteConnectionFactory(IOptions<StorageOptions> options)
    {
        _options = options.Value;
    }

    public SqliteConnection CreateConnection()
    {
        string? dataSource = new SqliteConnectionStringBuilder(_options.ConnectionString).DataSource;
        string? directory = string.IsNullOrWhiteSpace(dataSource) ? null : Path.GetDirectoryName(dataSource);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        SqliteConnection connection = new(_options.ConnectionString);
        return connection;
    }
}
