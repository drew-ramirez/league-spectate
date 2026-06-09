const overlayRoot = document.querySelector("#overlayRoot");
const statusText = document.querySelector("#statusText");
const targetText = document.querySelector("#targetText");
const sinceLastGameText = document.querySelector("#sinceLastGameText");
const lastGameText = document.querySelector("#lastGameText");
const recordText = document.querySelector("#recordText");
const kdaText = document.querySelector("#kdaText");
const errorText = document.querySelector("#errorText");

const visibleStatuses = new Set(["idle", "between_games", "postgame", "error"]);
let lastState = null;

async function refresh() {
  try {
    const response = await fetch("/state", { cache: "no-store" });
    const state = await response.json();
    lastState = state;
    render(state);
  } catch {
    render({
      status: "error",
      errorMessage: "Overlay state unavailable"
    });
  }
}

function render(state) {
  const status = normalizeStatus(state.status);
  overlayRoot.hidden = !visibleStatuses.has(status);

  if (overlayRoot.hidden) {
    return;
  }

  statusText.textContent = statusLabel(status);
  targetText.textContent = formatTarget(state.target);
  sinceLastGameText.textContent = formatSinceLastGame(state.lastGame?.endedAt);

  const last = state.lastGame;
  lastGameText.textContent = formatLastGame(last);

  const rolling = state.rollingStats;
  recordText.textContent = formatRecord(rolling);
  kdaText.textContent = formatAverageKda(rolling);

  const error = state.errorMessage?.trim();
  errorText.textContent = error ?? "";
  errorText.hidden = !error || status !== "error";
}

function normalizeStatus(value) {
  return String(value ?? "idle").trim().toLowerCase();
}

function statusLabel(status) {
  switch (status) {
    case "between_games":
      return "In Queue";
    case "postgame":
      return "Updating Match";
    case "error":
      return "Overlay Unavailable";
    case "idle":
    default:
      return "Waiting For Next Game";
  }
}

function formatTarget(target) {
  const gameName = target?.gameName?.trim();
  const tagLine = target?.tagLine?.trim();

  if (gameName && tagLine) {
    return `${gameName}#${tagLine}`;
  }

  if (gameName) {
    return gameName;
  }

  return "Waiting for target";
}

function formatSinceLastGame(value) {
  const endedAt = parseDate(value);
  if (!endedAt) {
    return "--";
  }

  const elapsedSeconds = Math.max(0, Math.floor((Date.now() - endedAt.getTime()) / 1000));
  return formatElapsed(elapsedSeconds);
}

function parseDate(value) {
  if (!value) {
    return null;
  }

  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? null : date;
}

function formatElapsed(totalSeconds) {
  const hours = Math.floor(totalSeconds / 3600);
  const minutes = Math.floor((totalSeconds % 3600) / 60);
  const seconds = totalSeconds % 60;

  if (hours > 0) {
    return `${hours}h ${String(minutes).padStart(2, "0")}m`;
  }

  if (minutes > 0) {
    return `${minutes}m ${String(seconds).padStart(2, "0")}s`;
  }

  return `${seconds}s`;
}

function formatLastGame(last) {
  if (!last) {
    return "--";
  }

  const result = last.win ? "Win" : "Loss";
  const champion = last.championName?.trim() || "Unknown champion";
  const kda = `${last.kills ?? 0}/${last.deaths ?? 0}/${last.assists ?? 0}`;
  const queue = last.queueName?.trim();

  return queue ? `${result} - ${champion} - ${kda} - ${queue}` : `${result} - ${champion} - ${kda}`;
}

function formatRecord(rolling) {
  if (!rolling || Number(rolling.games ?? 0) <= 0) {
    return "--";
  }

  return `${rolling.wins ?? 0}W ${rolling.losses ?? 0}L`;
}

function formatAverageKda(rolling) {
  if (!rolling || Number(rolling.games ?? 0) <= 0) {
    return "--";
  }

  return Number(rolling.averageKda ?? 0).toFixed(2);
}

refresh();
setInterval(refresh, 2000);
setInterval(() => {
  if (lastState) {
    render(lastState);
  }
}, 1000);
