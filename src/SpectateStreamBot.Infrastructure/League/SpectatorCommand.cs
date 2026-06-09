using System.Collections.ObjectModel;

namespace SpectateStreamBot.Infrastructure.League;

public sealed record SpectatorCommand(
    string FileName,
    IReadOnlyList<string> Arguments,
    string CommandLine)
{
    public SpectatorCommand(string fileName, IEnumerable<string> arguments, string commandLine)
        : this(fileName, new ReadOnlyCollection<string>(arguments.ToArray()), commandLine)
    {
    }
}
