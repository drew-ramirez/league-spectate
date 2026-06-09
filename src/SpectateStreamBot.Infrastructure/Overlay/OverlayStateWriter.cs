using System.Text.Json;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure.Configuration;

namespace SpectateStreamBot.Infrastructure.Overlay;

public sealed class OverlayStateWriter : IOverlayStateWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly OverlayOptions _options;

    public OverlayStateWriter(IOptions<OverlayOptions> options)
    {
        _options = options.Value;
    }

    public async Task WriteAsync(OverlayState state, CancellationToken cancellationToken)
    {
        string? directory = Path.GetDirectoryName(_options.StateFile);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using FileStream stream = File.Create(_options.StateFile);
        await JsonSerializer.SerializeAsync(stream, state, JsonOptions, cancellationToken);
    }
}
