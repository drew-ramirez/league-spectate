using System.Text.Json;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("config/appsettings.example.json", optional: true, reloadOnChange: false);
builder.Configuration.AddJsonFile("config/appsettings.local.json", optional: true, reloadOnChange: false);

WebApplication app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/state", async (IConfiguration configuration, CancellationToken cancellationToken) =>
{
    string stateFile = configuration["Overlay:StateFile"] ?? "overlay_state.json";
    if (!File.Exists(stateFile))
    {
        return Results.Json(new
        {
            status = "idle",
            errorMessage = "Overlay state has not been written yet."
        });
    }

    await using FileStream stream = File.OpenRead(stateFile);
    using JsonDocument document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    JsonElement root = document.RootElement.Clone();
    return Results.Json(root);
});

app.Run();
