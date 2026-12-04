# Bounce Bash (Godot 4.7.2 C#) — M2: leader camera, PvE bot, PvP LAN

Built against **GDD v1.0.1** (`design/gdd/bounce-bash-gdd-v1.0.1.md`; the
changes from v0.9.2/v1.0.0 are in `design/gdd/bounce-bash-v1.0.1-changes.md`).

## Run

1. Godot **4.7.2 .NET (mono)** + .NET SDK 8 or newer.
2. Godot → Import → `project.godot` → F5. The first launch builds the C# project.
3. Menu: **Solo**, **PvE** (1–3 bots), **Tạo phòng LAN** (host, port 7777), **Vào phòng LAN** (enter the host's IP).

Controls: A/D walk · hold Space to charge · release while holding A/D to jump · S cancels · R restarts · Esc goes to the menu.

LAN: both machines on the same network, same build. Allow Godot through Windows Firewall (UDP 7777).

## Layout

| Path | What |
|---|---|
| `src/Core/` | Pure C# simulation, no Godot: climber physics (AABB), terrain, jump charge, match rules, camera, GoalZone, respawn, snapshots, bot (NavGraph + BotBrain) |
| `src/Game/` | Godot side: menu, match runner, rendering, HUD, LAN (`NetSession`, ENet, host-authoritative) |
| `src/Scenes/Main.tscn` | Main scene |
| `assets/data/` | Level JSON, tuning `.tres` (every gameplay value lives here), data schema |
| `tests/unit`, `tests/integration` | xUnit tests for `src/Core`: `dotnet test tests/unit/BounceBash.Tests.csproj` |

## Rules worth knowing

- **Camera** follows the leading player's last grounded height and only rises, never lowers. Solo adds a minimum auto-scroll. It stops at the roof cap.
- **Versus** ends when one player holds the goal zone alone for 10 s, or when one player is left standing. If everyone is eliminated together, it is a draw.
- **LAN**: the host simulates and sends a snapshot every tick; clients send only their keys. There is no interpolation yet, so lag shows as jitter.

## Debug args

`godot --path . -- --mode=solo|pve|host|join --bots=N --ip=127.0.0.1 --autostart=N --autopilot`
