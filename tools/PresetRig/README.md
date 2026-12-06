# PresetRig

Hand-run tool that runs Factorio headless to capture what the game reports. No test suite runs it. It never writes into a Factorio install or the real mods folder: each run gets its own folder under the system temp path (`rig-<guid>/{mods,write,config.ini}`) and deletes it afterwards unless `--keep` is given.

Sources:
- `docker` runs the `factoriotools/factorio:2.1.24` arm64 image (OrbStack; `/opt/homebrew/bin/docker`). The binary is `/opt/factorio/bin/arm64/factorio` inside the image.
- `steam` runs the local Steam install's own binary. Use it only when a Docker run is not possible.

Commands, from the repository root:

```
dotnet run --project tools/PresetRig -- probe --source docker [--binary <path>] --out tools/PresetRig/evidence/2.1.24.json [--log <file>] [--keep]
dotnet run --project tools/PresetRig -- export --source docker [--binary <path>] --set vanilla|space-age --mod <mod folder> [--out <file>] [--evidence <file>]
dotnet run --project tools/PresetRig -- readsave --source docker [--image <tag>] [--binary <path>] --set vanilla|space-age --reader <mod folder> [--test-research] --out <file> [--keep]
dotnet run --project tools/PresetRig -- build --export <export output> --data <Factorio data folder> --name "<preset name>" --out <folder>
dotnet run --project tools/PresetRig -- pngs [--install <Factorio install>]
```

`probe` creates a Space Age save, runs `probe/foremanprobe_2.1.0` with `--instrument-mod` for 3100 ticks and writes the JSON it prints, plus the exit codes of both Factorio runs. `export` runs any exporter mod the same way for one tick, writes the raw output, and with `--evidence` merges what happened when the game loaded the mod into that file as `legacy_mod_load`. `export` exits 0 when both export end markers are present, whatever the game's exit code (the exporter ends on an undefined call, so the game exits 1 on success). Otherwise it exits with the game's exit code when that is non-zero, else 1. With `--evidence` it always exits 0 so a refused mod can be recorded. `build` reads an output file written by `export` (without `--evidence`) and writes `<name>.pjson`, `<name>.json` and `<name>.dat` into the output folder through the same writer the app's importer uses; a failed `build` keeps its temp folder and prints the path (the export dump and the rig's own log are inside); a successful one deletes it. Icons come from the data folder, so point it at the Steam install's `factorio.app/Contents/data`. `--binary` overrides the Factorio binary path inside the image or install. The probe's last tick is set from the 3100-tick run length when the mod is copied into the run folder. `pngs` counts the PNG files under the install's data folders (read only).

`readsave` creates a save, installs a save reader mod (`src/Foreman.Core/Mods/foremansavereader_*`) and writes the text between `<<<START-EXPORT-P0>>>` and `<<<END-EXPORT-P0>>>`, markers included. It exits 0 when both markers are present (the reader ends on an undefined call, so the game exits 1 on success) and 1 otherwise. The rig writes `foreman-savereader-test-research` into the run's `mod-settings.dat`: `--test-research` sets it to true, which makes the reader mark a fixed list of technologies as researched before it exports (for example `mining-productivity-3` at level 5); without the flag it is false and the export is a fresh save's.

The save reader fixtures in `tests/Foreman.Core.Tests/assets/save-reader-*.txt` come from these runs, from the repository root. 2.1 uses the default image. 2.0 uses `factoriotools/factorio:2.0.77`, which ships only an x64 binary, so run it under amd64 emulation with `DOCKER_DEFAULT_PLATFORM=linux/amd64` and `--binary /opt/factorio/bin/x64/factorio`:

```
dotnet run --project tools/PresetRig -- readsave --source docker --set space-age --reader src/Foreman.Core/Mods/foremansavereader_2.1.0 --out tests/Foreman.Core.Tests/assets/save-reader-2.1-fresh.txt
dotnet run --project tools/PresetRig -- readsave --source docker --set space-age --reader src/Foreman.Core/Mods/foremansavereader_2.1.0 --test-research --out tests/Foreman.Core.Tests/assets/save-reader-2.1-researched.txt
DOCKER_DEFAULT_PLATFORM=linux/amd64 dotnet run --project tools/PresetRig -- readsave --source docker --image factoriotools/factorio:2.0.77 --binary /opt/factorio/bin/x64/factorio --set space-age --reader src/Foreman.Core/Mods/foremansavereader_2.0.0 --out tests/Foreman.Core.Tests/assets/save-reader-2.0-fresh.txt
DOCKER_DEFAULT_PLATFORM=linux/amd64 dotnet run --project tools/PresetRig -- readsave --source docker --image factoriotools/factorio:2.0.77 --binary /opt/factorio/bin/x64/factorio --set space-age --reader src/Foreman.Core/Mods/foremansavereader_2.0.0 --test-research --out tests/Foreman.Core.Tests/assets/save-reader-2.0-researched.txt
```

The bundled presets in `src/Foreman.App/Presets` and their copies in `tests/Foreman.Core.Tests/Presets` (the 2.0 Vanilla `.dat` is a symlink into `tests/Foreman.Core.Tests/assets`) come from these runs, from the repository root. Each `export` writes to a scratch file and each `build` reads it, with `--data` pointing at the Steam install's `factorio.app/Contents/data` for icons. 2.1 uses `factoriotools/factorio:2.1.24`; 2.0 uses `factoriotools/factorio:2.0.76` under amd64 emulation (the image ships only an x64 binary). Icons come from the installed game's data folder, because headless images ship no PNGs. The `.json` stub next to each preset is not rebuilt. The export mod writes export format 3: it carries `data-final-fixes.lua`, which hands the roboport charging figures to the control stage through a `mod-data` prototype named `foremanexport-roboports`. Swap `--set` and the preset name for the other three:

```
dotnet run --project tools/PresetRig -- export --source docker --set space-age --mod src/Foreman.Core/Mods/foremanexport_2.1.0 --out <scratch>/export-2.1-space-age.txt
dotnet run --project tools/PresetRig -- build --export <scratch>/export-2.1-space-age.txt --data "<Steam>/steamapps/common/Factorio/factorio.app/Contents/data" --name "Factorio 2.1 Space Age" --out <scratch>/presets
DOCKER_DEFAULT_PLATFORM=linux/amd64 dotnet run --project tools/PresetRig -- export --source docker --image factoriotools/factorio:2.0.76 --binary /opt/factorio/bin/x64/factorio --set vanilla --mod src/Foreman.Core/Mods/foremanexport_2.0.0 --out <scratch>/export-2.0-vanilla.txt
dotnet run --project tools/PresetRig -- build --export <scratch>/export-2.0-vanilla.txt --data "<Steam>/steamapps/common/Factorio/factorio.app/Contents/data" --name "Factorio 2.0 Vanilla" --out <scratch>/presets
```

Host paths in everything the rig writes are scrubbed: the home folder becomes `~` and the run folder `<run>`.
