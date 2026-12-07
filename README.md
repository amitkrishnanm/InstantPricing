# Instant Pricing

[![Paradox Mods](https://img.shields.io/badge/Paradox%20Mods-171165-blue.svg)](https://mods.paradoxplaza.com/mods/171165/Windows)
[![Cities: Skylines II](https://img.shields.io/badge/Cities:%20Skylines%20II-Mod-orange.svg)](https://www.paradoxinteractive.com/games/cities-skylines-ii)
[![Version](https://img.shields.io/badge/Version-1.0.0-green.svg)](https://mods.paradoxplaza.com/mods/171165/Windows)
[![License: All Rights Reserved](https://img.shields.io/badge/License-All%20Rights%20Reserved-red.svg)](LICENSE.md)
[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-kl09joker-yellow.svg)](https://buymeacoffee.com/kl09joker)

**[Available on Paradox Mods](https://mods.paradoxplaza.com/mods/171165/Windows)** · **[Paradox Forum Discussion](https://forum.paradoxplaza.com/forum/threads/instant-pricing.1954299/)** · **[GitHub Repository](https://github.com/amitkrishnanm/InstantPricing)** · **[Buy Me a Coffee](https://buymeacoffee.com/kl09joker)**

**Instant Pricing** lets you view and change all citywide fees and ticket prices instantly from one floating panel (and **Options → Mod Settings → Instant Pricing**) — with live updates as you drag any slider and optional automation for newly built infrastructure.

---

## How to Use

1. Open the **Universal Mod Menu** icon in-game and select **Instant Pricing** (or configure settings under **Options → Mod Settings → Instant Pricing**).
2. Drag any slider or click a **Set All Modes** preset to update prices immediately across all matching transit lines, parking lots, districts, or park areas in your city.
3. Toggle **Auto-Apply on New** to automatically apply your configured prices to newly built transit lines, parking lots, districts, and parks.
4. Optionally enable **Include Other Buildings With Parking** if you also want on-lot parking fees set on stations, hubs, and service buildings that have parking lanes.

---

## Features

- **Public Transit Tickets**: Independent sliders with live route counts and current city price pills for **Bus**, **Tram**, **Subway**, **Train**, **Ferry**, **Ship**, and **Airplane** passenger lines, plus one-click **Set All Modes** presets (`Free`, `$5`, `$10`, `$15`, `$20`, `$30`).
- **Parking Lots & Garages**: Separate sliders for **Car Parking** and **Bicycle Parking**, plus an optional toggle to include other buildings with parking lanes (transit stations, hubs, and services).
- **District Roadside Parking**: Set roadside parking fees across all city districts instantly (`$0` = Free).
- **Park & Leisure Admission**: Set park entry fees globally across painted park/leisure districts (`Park Adventures`; automatically shown when at least one Park Area exists, with `$0` enabling Free Entry once unlocked and higher values capping at each park's tier limit).
- **Live City Sync on Load**: Automatically initializes sliders to your city's current dominant prices when loading a save without overwriting anything.
- **Instant Live Updates + Auto-Apply on New**: Moving any slider updates all matching targets immediately via CS2's native policy pipeline, and **Auto-Apply on New** applies your configured prices to newly created items.

---

## Development

### UI Development
```bash
cd ui
npm install
npm run build   # compile once
npm run dev     # watch mode
```

### C# Build
```bash
dotnet build -c Release   # compiles, builds UI, and deploys to local CS2 Mods folder
```

---

## Localization

UI, Mod Settings, and status text is loaded from embedded JSON files under `locales/<locale>.json` (`locales/en-US.json` is the English source).

- Keep `{0}`, `{1}`… formatting placeholders intact when editing or adding translations.

---

## License

This project is **All Rights Reserved** (free for players & monetized gameplay videos/livestreams and GitHub contributions; no reselling, paywalling, redistribution, or patent grant). See [LICENSE.md](LICENSE.md) for details.
