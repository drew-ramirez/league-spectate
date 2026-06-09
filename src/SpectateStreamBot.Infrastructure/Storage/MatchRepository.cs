using Microsoft.Data.Sqlite;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;

namespace SpectateStreamBot.Infrastructure.Storage;

public sealed class MatchRepository : IMatchRepository
{
    private readonly SqliteConnectionFactory _connectionFactory;

    public MatchRepository(SqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task SaveAsync(MatchSummary summary, CancellationToken cancellationToken)
    {
        await using SqliteConnection connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await EnsureSchemaAsync(connection, cancellationToken);

        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT OR REPLACE INTO matches (
              match_id, riot_id, win, champion_name, kills, deaths, assists,
              creep_score, damage_dealt_to_champions, vision_score, queue_name,
              game_duration_seconds, ended_at
            )
            VALUES (
              $match_id, $riot_id, $win, $champion_name, $kills, $deaths, $assists,
              $creep_score, $damage, $vision_score, $queue_name,
              $duration, $ended_at
            );
            """;
        command.Parameters.AddWithValue("$match_id", summary.MatchId);
        command.Parameters.AddWithValue("$riot_id", summary.RiotId.ToString());
        command.Parameters.AddWithValue("$win", summary.Win ? 1 : 0);
        command.Parameters.AddWithValue("$champion_name", summary.ChampionName);
        command.Parameters.AddWithValue("$kills", summary.Kills);
        command.Parameters.AddWithValue("$deaths", summary.Deaths);
        command.Parameters.AddWithValue("$assists", summary.Assists);
        command.Parameters.AddWithValue("$creep_score", summary.CreepScore);
        command.Parameters.AddWithValue("$damage", summary.DamageDealtToChampions);
        command.Parameters.AddWithValue("$vision_score", summary.VisionScore);
        command.Parameters.AddWithValue("$queue_name", summary.QueueName);
        command.Parameters.AddWithValue("$duration", summary.GameDuration.TotalSeconds);
        command.Parameters.AddWithValue("$ended_at", summary.EndedAt.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MatchSummary>> GetRecentAsync(RiotId riotId, int count, CancellationToken cancellationToken)
    {
        await using SqliteConnection connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await EnsureSchemaAsync(connection, cancellationToken);

        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT match_id, win, champion_name, kills, deaths, assists, creep_score,
                   damage_dealt_to_champions, vision_score, queue_name,
                   game_duration_seconds, ended_at
            FROM matches
            WHERE riot_id = $riot_id
            ORDER BY ended_at DESC
            LIMIT $count;
            """;
        command.Parameters.AddWithValue("$riot_id", riotId.ToString());
        command.Parameters.AddWithValue("$count", count);

        List<MatchSummary> summaries = new();
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            summaries.Add(new MatchSummary(
                reader.GetString(0),
                riotId,
                reader.GetInt32(1) == 1,
                reader.GetString(2),
                reader.GetInt32(3),
                reader.GetInt32(4),
                reader.GetInt32(5),
                reader.GetInt32(6),
                reader.GetInt32(7),
                reader.GetInt32(8),
                reader.GetString(9),
                TimeSpan.FromSeconds(reader.GetDouble(10)),
                DateTimeOffset.Parse(reader.GetString(11))));
        }

        return summaries;
    }

    private static async Task EnsureSchemaAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS matches (
              match_id TEXT PRIMARY KEY,
              riot_id TEXT NOT NULL,
              win INTEGER NOT NULL,
              champion_name TEXT NOT NULL,
              kills INTEGER NOT NULL,
              deaths INTEGER NOT NULL,
              assists INTEGER NOT NULL,
              creep_score INTEGER NOT NULL,
              damage_dealt_to_champions INTEGER NOT NULL,
              vision_score INTEGER NOT NULL,
              queue_name TEXT NOT NULL,
              game_duration_seconds REAL NOT NULL,
              ended_at TEXT NOT NULL
            );
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
