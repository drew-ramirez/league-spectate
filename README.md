# Spectate Stream Bot

Last Updated: 2026-12-26 21:04 PST

Windows-first C#/.NET supervisor for an automated League of Legends spectator stream.

The app is intended to watch a configured Riot ID, detect public spectatable games, launch the local League spectator client, control OBS scenes and streaming, update a local browser overlay, fetch postgame stats, and stop after an idle timeout.

This repository is currently scaffolded for the .NET implementation.

## Requirements

- Windows 10/11
- .NET 8 SDK
- League of Legends installed locally
- OBS with WebSocket enabled
- Riot developer API key

## Layout

- `src/SpectateStreamBot.Core` contains models, ports, and state machine logic.
- `src/SpectateStreamBot.Infrastructure` contains external adapters.
- `src/SpectateStreamBot.App` contains CLI commands and the supervisor worker.
- `src/SpectateStreamBot.Overlay` contains the local OBS browser overlay.

## Local Config

Copy `config/appsettings.example.json` to `config/appsettings.local.json` and `.env.example` to `.env`. Keep both local files uncommitted.

The committed config examples contain no real secrets.

## Run

From Git Bash at the repo root:

```bash
dotnet run --project ./src/SpectateStreamBot.App -- run
```

Run the OBS browser overlay server in a second Git Bash window:

```bash
dotnet run --project ./src/SpectateStreamBot.Overlay --urls http://127.0.0.1:7331
```

## Porofessor Between-Games Capture

If your OBS `BetweenGames` scene captures Porofessor Desktop, enable the optional navigator in `config/appsettings.local.json`:

```json
"Porofessor": {
  "Enabled": true
}
```

The bot will prepare Porofessor after the spectator replay ends and before switching OBS to `BetweenGames`. To test the navigation without waiting for a match:

```bash
dotnet run --project ./src/SpectateStreamBot.App -- porofessor-test
```

Adjust the `SearchBoxXRatio`, `SearchBoxYRatio`, `RecentGameXRatio`, and `RecentGameYRatio` values in local config if your Porofessor layout differs.
