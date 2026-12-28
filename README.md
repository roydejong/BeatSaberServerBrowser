<h1>
    <img src="https://raw.githubusercontent.com/roydejong/BeatSaberServerBrowser/master/Assets/Sprites/BSSB.png" height="32"/>
    <span>Beat Saber Server Browser (PC)</span>
</h1>

**Beat Saber multiplayer mod that adds a Server Browser to the Online menu, making it easy to share and join multiplayer games.**

<table>
    <tr>
        <td><strong>⏬ PC Mod</strong></td>
        <td><strong><a href="https://github.com/roydejong/BeatSaberServerBrowser/releases/latest" target="_self">💚 Download latest release</a></strong></td>
    </tr>
    <tr>
        <td><strong>🆕 Quest Mod</strong></td>
        <td><strong><a href="https://github.com/EnderdracheLP/BeatSaberServerBrowserQuest/releases/latest" target="_self">BeatSaberServerBrowserQuest</a></strong></td>
    </tr>
    <tr>
        <td><strong>🌎 Online</strong></td>
        <td><strong><a href="https://bssb.app">https://bssb.app</a></strong></td>
    </tr>
</table>

## Installation
👉 **Server Browser is *usually* available on [ModAssistant](https://github.com/Assistant/ModAssistant/blob/master/README.md), which is the easiest way to install it!**

You can also install the mod manually by following the instructions below.

If you need help, you can ask in the [Beat Saber Modding Group](https://discord.com/invite/beatsabermods) Discord (#pc-help) or [BeatTogether Discord](https://discord.com/invite/gezGrFG4tz) (#help).

### Requirements

- Beat Saber 1.29+ on PC (Steam or Oculus)
- With the latest version of the following mods:
  - Core mods (BSIPA and SongCore) 
  - SiraUtil 
  - BeatSaberMarkupLanguage
  - MultiplayerCore

ℹ️ **Compatibility note:** Check the GitHub releases for up-to-date information on Beat Saber compatibility and older supported versions. The mod usually doesn't require updates after a new game version drops.  

### Download
You can download the latest release directly from GitHub:

[**Download latest release**](https://github.com/roydejong/BeatSaberServerBrowser/releases/latest)

Extract the downloaded ZIP file to your Beat Saber installation directory.

If the mod is installed successfully, you should see `ServerBrowser.dll` in your Beat Saber `Plugins` directory. It will only load if you also have the right dependencies like MultiplayerCore.

## How it works

### Joining games
Open the Online menu, then click on the "Server Browser" button. From there, you'll see all public multiplayer games. Click on a game, and then select "Connect" to jump right in.

### Sharing games
When creating a server, you'll see the option to add it to the Server Browser. You can also set a custom name for the game if you want.

If you're the party leader or lobby owner, you can control these settings from the Gameplay Modifiers panel as well. This is located on the left side of the lobby.

If you joined a listing through **Server Browser** and become party leader, the mod continues that listing under its existing name. If you joined by code, you can turn on the listing manually once you become leader. The saved Create Server setting applies only when creating a room.

**If you share your game on the Server Browser, anyone will be able to join! Your server code will be publicly visible on the site (https://bssb.app) as well.**

## Master server selection

New installs include the public BeatTogether server and select it by default. You do not need the BeatTogether mod. Official Servers remains available in the picker.

Open Online and press the current server name above the menu. Scroll to a server, highlight its tile and press **Select server** to switch. Official Servers is always available. ServerBrowser replaces BeatTogether's selector while both mods are active.

Drop one JSON object per file into `UserData\ServerBrowser\MasterServers\` under the game directory. Reopen the picker to see changes. To apply an edited endpoint, select the entry again.

Example `development.json` (replace both addresses with the ones for your server)

```json
{
  "name": "Development",
  "graphUrl": "https://multiplayer.example.org",
  "statusUrl": "https://multiplayer.example.org/status",
  "maxPlayers": 10,
  "useSsl": true
}
```

- Use a unique name and absolute HTTP or HTTPS addresses. Only add servers you trust. The status address is independent of the graph address.
- `maxPlayers` defaults to 8 and accepts 2–254. `useSsl` defaults to true and controls the gameplay transport.
- Each file may instead contain an individual BeatTogether entry with `ServerName`, `ApiUrl`, `StatusUri`, `MaxPartySize` and `DisableSsl`.
- If the folder does not exist on launch, ServerBrowser imports the entries and selection from `UserData\BeatTogether.json` once. The original file stays intact. With no entries to import, ServerBrowser creates `01-BeatTogether.json` using the public server settings. An existing folder is left alone, so deleting this file removes the entry.
- Files load in filename order. Invalid files and later duplicate names are skipped and logged. A new selection is saved when the status check succeeds and the multiplayer mode menu opens. If it fails, press OK to return to the picker with the previous selection intact. A missing selection falls back to Official Servers on startup.
- Custom tiles report live availability. Scheduled maintenance lists the local time window. Active maintenance shows the expected end time and the game displays the server message in its error dialog.
- Opening the picker refreshes the display metadata from each status endpoint. The local name stays stable for selection and the reported name appears beside it when different. Changed values are saved as `statusName`, `description` and `imageUrl` in the same file. The picker reads both `image_url` and `imageUrl` from status responses.
- Downloaded icons are cached as PNG or JPEG files under `MasterServers\Icons`. Older .img icons are renamed on first use according to their contents. Unreachable servers retain their saved details. A server without artwork gets the v2 placeholder.
- The master server picker works independently of the BSSB lobby directory and requires no v2 backend.

## Custom Songs
Want to play Custom Songs in Beat Saber Multiplayer? Here's what you'll need:

- **A modded copy of Beat Saber 1.22+**
- **[MultiplayerCore](https://github.com/Goobwabber/MultiplayerCore):** This mod makes multiplayer modding possible, and makes custom songs work.

The Server Browser mod isn't required for custom songs, but it's here to help you find multiplayer lobbies.

The [MultiplayerExtensions](https://github.com/Goobwabber/MultiplayerExtensions) mod adds additional multiplayer features and is recommended but not required anymore.

Here's some important things you should know:
- Official servers do **NOT** allow Custom Songs at all; it doesn't matter what mods you have.
- The BeatTogether mod will let you choose which master server to play on. Make sure you choose BeatTogether or another modded master server if you want to play custom songs!

If you need more help, you can ask in the [BeatTogether Discord](https://discord.com/invite/gezGrFG4tz) (#help).

## Cross-play
Beat Saber has enabled cross-play for all platforms on official servers. Unofficial servers like BeatTogether always allow cross play. You'll encounter both Steam and Oculus players when you play.

Please note that different versions of Beat Saber may not be compatible. Make sure everyone is on the same game version for the best experience.

## Reporting issues
If you have any issues with the Server Browser mod itself, please report them via GitHub:

[https://github.com/roydejong/BeatSaberServerBrowser/issues](https://github.com/roydejong/BeatSaberServerBrowser/issues)