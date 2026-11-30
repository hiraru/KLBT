# killbeat-build

Build workspace for shipping KILLBEAT.

- `build_game.sh` — publishes the .NET assemblies, runs the Godot Linux export and
  packs `dist/killbeat-linux-x86_64.tar.gz`. Reuses `home/.local/share/godot/export_templates`
  so the 1.2 GB template archive is only used once.
- `dist/linux/` — the exported build: `KILLBEAT.x86_64` + `data_KILLBEAT_linuxbsd_x86_64/`.
- `dist/killbeat-linux-x86_64.tar.gz` — what you hand to other people.
- `linux_template_x86_64.tpz` — official Godot 4.7.2 Mono export templates (1.2 GB),
  already downloaded; delete it to reclaim space, `build_game.sh` re-downloads on demand.
- `home/`, `nuget/` — throwaway caches that keep `.NET` happy when `$HOME` is read-only.

## Running the build (recipient side)

```bash
tar xzf killbeat-linux-x86_64.tar.gz
./linux/KILLBEAT.x86_64
```

Binary and its `data_*` folder must stay together.
