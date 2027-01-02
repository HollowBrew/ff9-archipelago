# Final Fantasy IX Archipelago Setup Guide

## Required Software

1. **Final Fantasy IX (Steam PC)**
2. **Memoria Engine** (latest release, `2026-11-09` or newer recommended) installed into your Final Fantasy IX Steam directory
3. **FF9 Archipelago Memoria Mod** (`FF9_Archipelago_Memoria_Mod_v*.zip`)
4. **Archipelago** (0.6.0 or newer) with `ff9.apworld` installed

## Installing the APWorld

1. Download `ff9.apworld` from the [GitHub Releases page](https://github.com/HollowBrew/ff9-archipelago/releases).
2. Double-click `ff9.apworld` (or place it into your Archipelago `custom_worlds/` directory).
3. Restart the Archipelago Launcher so **Final Fantasy IX** and the **Final Fantasy IX Client** are registered.

## Installing the Memoria Mod

1. Ensure Final Fantasy IX is closed.
2. Extract `FF9_Archipelago_Memoria_Mod_v*.zip`.
3. Run `Install_Mod.bat` to copy the mod files and patch your Memoria installation (re-run `Install_Mod.bat` if you update Memoria later).
4. Open `FF9_Launcher.exe` -> **Mod Manager** and enable **Archipelago Multiworld**.

## Generating a Multiworld Seed

1. Open the Archipelago Launcher and click **Generate Template Options** (or use `FF9_Player.yaml`), or configure your options on the WebHost options page.
2. Customize your YAML options (goal, starting zone, sanity toggles, side quests, and scaling).
3. Place your YAML in Archipelago's `Players/` folder and generate the multiworld, or upload it to the WebHost.

## Connecting & Playing

1. Open the **Archipelago Launcher** and launch **Final Fantasy IX Client**.
2. Connect the **Final Fantasy IX Client** to your Archipelago server room (or click the slot link on the WebHost).
3. Launch **Final Fantasy IX** through Steam/Memoria. The mod connects automatically to the local bridge hosted by the **Final Fantasy IX Client** (`127.0.0.1:28929`) and begins a New Game on your configured starting continent.
   - Alternatively, you can configure `archipelago.ini` in your Final Fantasy IX game directory and press **F5** in-game to connect directly over WebSocket.
4. Useful in-game hotkeys & navigation:
   - **F5:** Connect / re-sync location checks
   - **F11:** Open the Party Setting menu
   - **Save Moogles / Save Spheres:** Select **Exit to World Map** inside towns/dungeons, or talk to **Moguo** on the World Map and select **Return to Start** to reset your position.
