namespace SpectateStreamBot.Core.Models;

public sealed record RiotId(string GameName, string TagLine)
{
    public override string ToString() => $"{GameName}#{TagLine}";
}
