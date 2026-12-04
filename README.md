# Directly Abandon Settlement (RimWorld Mod)

Use RimWorld’s normal **Abandon** command. The abandoned-settlement marker clears immediately or after a configurable cooldown. The old colony map is not preserved; clearing the marker frees the tile for a fresh settlement, subject to the game’s normal settlement rules.

---

## 📦 Features

- **Instant removal** – Turn off the cooldown to clear new markers immediately.
- **Cooldown** – Keep new markers for 1–180 in-game days (default: 15). The daily cleanup removes a marker once its deadline has passed.
- **Manual removal** – Select an existing abandoned-settlement marker and choose **Remove Abandoned Tile**. With the cooldown enabled, this schedules an untracked marker for cleanup. The inspector shows the remaining time.
- **Localization Support** – Includes English, Japanese, German, Russian, French, and Simplified Chinese translations.

---

## ⚙️ Settings

- **Enable tile cooldown after abandonment** – Use the slider to set the delay, or uncheck this for immediate removal.
- **Auto-remove abandoned tiles** – With this enabled, uncheck **Respect cooldown period** to clear new markers immediately without changing the configured duration.
- **Reset to Default** – Quickly restore default settings (15-day cooldown).

---
## 🔄 Compatibility

- RimWorld **1.7** has a native build. The package also includes the original 1.3–1.6 assemblies. [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) is required; Odyssey is optional.
- On 1.7, removal and cooldowns belong to the marker’s **planet layer and tile**. An orbital departure that leaves no abandoned-settlement marker does nothing to the matching surface tile. Quest-site cleanup, camps, gravship launch craters and kept maps are left alone.
- Vanilla Gravship Expanded’s **Discard the map** uses the same marker handling as an ordinary abandonment. Starting a launch or choosing **Keep the map** does not start a cooldown.
- Existing numeric cooldowns keep their original deadlines on the surface. Older versions didn’t store a layer, so previously misplaced markers cannot be identified and repaired automatically. If you downgrade and save with the 1.6 mod, it retains surface deadlines but drops other layers’ timers and all marker IDs. Keep your 1.7 save if you want to preserve those protections.

---

## 🛠️ Installation

1. Download the source ZIP of this branch or clone it. The compiled DLL is included at `1.7/Assemblies/DirectAbandonSet.dll`.
2. Put the extracted mod folder under `RimWorld/Mods` so `About/About.xml` is directly inside it. If switching from the [Workshop version](https://steamcommunity.com/sharedfiles/filedetails/?id=2010863958), name the local folder `2010863958` to keep using its existing mod-settings file.
3. In **Mods**, enable the **local** copy of Directly Abandon Settlement and Harmony. Only one copy of Directly Abandon Settlement should be active.
4. Adjust the cooldown in **Options → Mod settings → Directly Abandon Settlement**.

For contributors: [build and run the layer regression](docs/contributing/verification.md).

---

## 🌐 Translations

- ✅ English
- ✅ Japanese
- ✅ German
- ✅ Russian
- ✅ French
- ✅ Simplified Chinese
- Contributions welcome! Submit a PR to add your language.

---

## 📜 Credits

- **Original Concept** – [LingLuo’s Mod](https://steamcommunity.com/sharedfiles/filedetails/?id=1811987061)
- **Revised & Updated** – Jellypowered
- **Community Feedback & Testing** – RimWorld modding community

---

## 📄 License

This mod is licensed under the **MIT License** — free to modify and redistribute with attribution.
