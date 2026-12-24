# Knock Knock!

A doorbell for your personal estate. When someone on your whitelist sends you the tell `knock knock!`, the plugin opens your estate to guests for a few seconds, shows a countdown, then closes it again.

## Install

In XIVLauncher, open Dalamud Settings -> Experimental -> Custom Plugin Repositories and add:

`https://raw.githubusercontent.com/auxee/AuxDalamudRepo/main/repo.json`

Then install **Knock Knock!** from `/xlplugins`. The [Unverified in game](#unverified-in-game) checklist is kept below for transparency.

## Read this first

Opening and closing the door is not a client-side trick. The plugin sends the same guest-access request the Estate Settings window sends, and it does so **automatically, in response to a chat message, without a click from you**. Automating server requests like this may conflict with Dalamud's plugin rules and with the Square Enix Terms of Service. Use it knowing that, on your own account.

## What it does

- Listens for incoming tells only (`TellIncoming`).
- Matches the phrase after trimming and collapsing spaces, ignoring case. Default `knock knock!`, configurable. `knock knock` or `knock knock! let me in` do not match.
- Accepts a tell only from a whitelisted sender, identified by the player link the game attaches to the tell (name plus home world). Plain text in a message is never used to identify anyone.
- Opens the door by allowing entry, keeps it open for 5 seconds by default (3 to 30), then closes it.
- Each person has a cooldown, 30 seconds by default (0 to 300).
- Keeps a short recent-activity list in the window (last 30 events, memory only, cleared on reload).

## Install and build

Requirements: Windows, .NET 10 SDK, XIVLauncher with Dalamud API 15 installed (the build uses the dev libraries Dalamud places under `%APPDATA%\XIVLauncher\addon\Hooks\dev`).

```
dotnet build KnockKnock.sln -c Release
dotnet test KnockKnock.sln -c Release
```

The plugin package ends up in `KnockKnock/bin/x64/Release/KnockKnock/latest.zip`.

To try it, add the full path of `KnockKnock/bin/x64/Release/KnockKnock/KnockKnock.dll` under Dalamud Settings, Experimental, Dev Plugin Locations, then enable it in the plugin installer under Dev Tools.

## Commands

| Command | What it does |
| --- | --- |
| `/knockknock` | Show or hide the window |
| `/knockknock on` | Start answering knocks |
| `/knockknock off` | Stop answering knocks, close the door if it is open |
| `/knockknock pause` | Pause until resumed or reloaded, close the door if it is open |
| `/knockknock resume` | Resume after a pause |
| `/knockknock close` | Send a close request now |
| `/knockknock status` | Print door state, on/off, list size and whether an estate was found |

The doorbell starts **off** on a fresh install. Turn it on with the switch in the window or `/knockknock on`.

## Window

A small window, about 380 pixels wide, with its own look. A static mock-up is in [docs/preview.html](docs/preview.html) (opens offline, no network requests).

- **Header:** on/off switch and close button.
- **Status card:** closed, open with a countdown bar and a Close now button, or an error with a Retry close button.
- **Whitelist:** add your current target, pick someone nearby, or type a name and home world. Remove with the cross. The person who opened the door is highlighted.
- **Settings:** phrase, open time, cooldown, friend teleport, and the visitor option below.
- **Recent:** what happened and when.

## Settings

| Setting | Default | Range |
| --- | --- | --- |
| Phrase | `knock knock!` | up to 40 characters, blank resets to default |
| Open for | 5 seconds | 3 to 30 |
| Cooldown | 30 seconds per person | 0 to 300 |
| Keep friend teleport on | on | |
| Trust tells that show my world | off | |
| Whitelist | empty | up to 100 people |

## How a sender is matched

Each whitelist entry stores a character name and their **home world**. People are added from your target, from players around you, or by typing the name and choosing a world. Players around you are only used to fill the list, never to decide who may knock.

When a tell arrives, the plugin reads the sender's name and world from the player link in the tell, then:

1. **Same name and same world as an entry:** accepted.
2. **Same name, but the tell shows the world you are currently on, and the entry is for another world:** rejected by default. This is the one case where a visitor and a stranger look the same. If tells from visitors turn out to show your world instead of their home world, a friend from another world would show up as "Alys Stone of your world", and so would a different player called Alys Stone who actually lives on your world. The plugin cannot tell them apart, so it refuses. Turning on **Trust tells that show my world** accepts this case, and the risk is that a same-named stranger on your world could open the door.
3. **Same name, any other world:** rejected, logged as "knocked from a different world".
4. **Name not on the list:** rejected.

Dalamud documents the world in a player link as the home world, so rule 1 should already cover friends from other worlds and the option in rule 2 should stay off. That has not been confirmed in game yet (see below). The rule is covered by unit tests in `KnockKnock.Tests/MatchingTests.cs`.

## Open and close

- The door is opened with guest-access command 1118 for the house ID returned by `GetOwnedHouseId(PersonalEstate)`, with Entry on and Teleport set by **Keep friend teleport on**.
- **Closed is always defined as Entry off plus your teleport setting.** The plugin cannot read your current guest-access state from the game, so it cannot restore whatever you had before. If you normally keep entry open, this plugin is not for you.
- A knock while the door is already open is ignored and does not extend the countdown.
- Pausing, turning off, logging out or unloading the plugin while the door is open sends a close request straight away.
- If no estate is found (house ID 0) or the request is refused, nothing opens, no cooldown is used, and the reason shows in the status card and the Recent list.
- If closing fails, it retries every 2 seconds up to 5 times. After that the window shows **Could not close** and asks you to turn off Private Estate Access in Estate Settings yourself. New knocks are ignored until the door is confirmed closed.

## Ignored on purpose

Knocks are ignored, and logged except for a wrong phrase, when:

- the phrase does not match
- the sender is not on the list, or is listed with a different world
- the tell has no player link
- the doorbell is off or paused
- the door is already open, or a close has not been confirmed
- the sender is still in their cooldown

## Unverified in game

These checks have not all been confirmed in the live game yet:

- Command 1118 with `GetOwnedHouseId(PersonalEstate)` actually changes guest access, both while you are at your estate and while you are elsewhere.
- The Estate Settings guest-access window shows the change.
- A non-tenant really cannot enter while closed, and can while open.
- Incoming tells carry a player link, and which world it shows for a sender on your world and for a visitor from another world.
- Friend teleport stays as set after an open and close cycle.
- `GetOwnedHouseId` returns the right ID away from the estate, and its format matches what command 1118 expects (high and low 32-bit halves).
- What happens on logout while the door is open.
- What the `true`/`false` result of `ExecuteCommand` means. It is treated as "the client accepted the request", not as "the server confirmed it".

## Limits

- Personal estate only. Free Company estates, apartments and private chambers are not supported.
- The real door state is not read back from the game. The window shows what the plugin last asked for.
- The whitelist is stored in the plugin's config file. The activity list is never saved.
- Tests cover the matching rules, timers, cooldowns and close behaviour using a fake gate. They do not touch the game.
