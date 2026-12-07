# Instant Pricing

[![Cities: Skylines II](https://img.shields.io/badge/Cities:%20Skylines%20II-1.7.*-orange.svg)](https://www.paradoxinteractive.com/games/cities-skylines-ii)
[![Version](https://img.shields.io/badge/Version-1.0.0-green.svg)](https://github.com/amitkrishnanm/InstantPricing)
[![License: All Rights Reserved](https://img.shields.io/badge/License-All%20Rights%20Reserved-red.svg)](LICENSE.md)
[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-kl09joker-yellow.svg)](https://buymeacoffee.com/kl09joker)

**Instant Pricing** lets you view and change all citywide fees and ticket prices instantly from one floating panel (and **Options → Mod Settings → Instant Pricing**).

---

## Features

- **Public Transit Tickets**: Independent sliders with live route counts for **Bus**, **Tram**, **Subway**, **Train**, **Ferry**, **Ship**, and **Airplane**, plus one-click **Set All Modes** presets (`Free`, `₡5`, `₡10`, `₡15`, `₡20`, `₡30`).
- **Parking Lots & Garages**: Separate sliders for **Car Parking** and **Bicycle Parking**, plus an optional toggle to include other buildings with parking lanes (transit stations, hubs, and services).
- **District Roadside Parking**: Set roadside parking fees across all city districts in one click.
- **Park & Leisure Admission**: Set park entry fees globally across painted park/leisure districts (`Park Adventures`; automatically shown when at least one Park Area exists, with `₡0` enabling Free Entry once unlocked and higher values capping at each park's tier limit).
- **Instant Live Updates + Auto-Apply on New**: Moving any slider updates all matching targets immediately, and **Auto-Apply on New** optionally applies your configured prices to newly built lots, districts, parks, and transit lines.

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

## License

This project is **All Rights Reserved** (free for players & monetized gameplay videos/livestreams and GitHub contributions; no reselling, paywalling, redistribution, or patent grant). See [LICENSE.md](LICENSE.md) for details.
