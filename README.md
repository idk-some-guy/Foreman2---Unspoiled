# Foreman2 - Unspoiled

A native macOS and Linux port of [DanielKote/Foreman2](https://github.com/DanielKote/Foreman2), a production-planning tool for Factorio. This is an unofficial port, not affiliated with the upstream project or with Wube Software.

Foreman2 itself is derived from [Nick Powell's original Foreman](https://github.com/Rybadour/Foreman). This project carries that lineage forward on platforms upstream doesn't target.

## Screenshots

![A production chain drawn as a graph: each node is a recipe or item, and the lines show where items flow](docs/screenshots/hero.png)

*Plan a whole production chain as a graph. Each node is a recipe or an item; the lines show where items flow and how much.*

![The inspector sidebar open on a Plastic bar node, with its recipe, rate, machine, modules and beacon](docs/screenshots/inspector.png)

*Select a node to change its recipe, machine, modules, beacons and rate in the sidebar.*

## Platform support

**macOS (Apple Silicon) and Linux. No Windows, ever** — Windows is already covered by upstream Foreman2, a native WinForms application. See [CONTRIBUTING.md](CONTRIBUTING.md) for where Windows-related requests belong.

macOS support targets Apple Silicon (`osx-arm64`); there is currently no Intel Mac build.

Linux support is cross-compiled from a Mac and has not been runtime-verified on a real Linux install yet. If you hit a problem, an issue report with what actually happened is useful. Still unchecked against a real host:

- End-to-end runtime behavior: app launch, windowing, and Avalonia/SkiaSharp native rendering.
- The Factorio user-data path resolution (`~/.factorio`), sourced from a Factorio forums user report and the wiki's stated default location, not from a real engine install.
- The Steam-on-Linux library path variants (`~/.local/share/Steam`, `~/.steam/steam`, `~/.steam/root`), implemented from common knowledge of Steam's Linux layout, not checked against a real Steam install.

## Linux

Foreman looks and behaves like a native app on the desktop it runs in. KDE Plasma is the primary target and GNOME the second. Every other desktop gets the KDE look.

- **KDE Plasma and other desktops:** a menu bar inside the window, Ctrl-based shortcuts with the usual KDE function keys (F5 to sync, F3 to find the next node), and Alt access keys in menus and dialog buttons.
- **GNOME:** a header bar with a Main Menu button instead of a menu bar, GNOME's Shift+Ctrl chord order, a Preferences window, and dialog buttons in GNOME's order.
- Documents go to the folder `xdg-user-dirs` names for Documents, settings and presets to `$XDG_DATA_HOME/Foreman` (`~/.local/share/Foreman`), and the error log to `$XDG_STATE_HOME/Foreman` (`~/.local/state/Foreman`).
- A second launch hands its files to the running Foreman and exits. Dropping `.fjson` files on a window opens them.
- Increase Contrast and Reduce Motion follow the desktop's settings where the portal publishes them.

Foreman runs on X11 or under XWayland. It has no native Wayland backend. On a Wayland session it runs through XWayland.

Releases ship two tarballs, `Foreman2-<version>-linux-x64.tar.gz` and `Foreman2-<version>-linux-arm64.tar.gz`. Extract one and run `foreman2`. To add Foreman to your application menu, run `install-desktop-entry.sh` from the extracted folder. It installs the desktop entry, the `.fjson` file type and the icons under `$XDG_DATA_HOME` (`~/.local/share`) and can be re-run.

To see the Linux look on a Mac, start the app with `--chrome kde` or `--chrome gnome` (or set `FOREMAN_CHROME`). The preview changes the menus, shortcuts, dialogs and layout, and leaves the system's own parts alone: file pickers, paths and quit rules stay macOS. The KDE preview keeps the Mac window frame, and the GNOME preview draws its own header bar.

See [docs/keyboard-shortcuts.md](docs/keyboard-shortcuts.md) for the KDE and GNOME shortcut columns.

## Two versions

This project maintains two long-lived branches with different purposes.

### Ported (`parity` branch)

The `parity` branch is a straight port of upstream Foreman2: it aims to stay functionally identical to upstream, receiving only ports of upstream's own changes. It currently tracks upstream release `2.4.0`.

The in-app version string reads `v 1.0.0 based on 2.4.0`: `1.0.0` is this port's own version, `2.4.0` is the upstream Foreman2 release it currently tracks.

**How to get it:** build from source (see [CONTRIBUTING.md](CONTRIBUTING.md) for the build/packaging commands) or use the packaged macOS dmg / Linux tarballs once a release is published. Releases are cut from tagged commits on `parity` and attach the dmg and the two Linux tarballs.

### Unspoiled (`main` branch)

The `main` branch, "Unspoiled," is where this project extends freely beyond upstream: modernization, new features, anything that departs from upstream Foreman2's own direction. This section is kept current with every user-facing change as it lands on `main`.

**Current state:** `main` has diverged from `parity` with real feature work, beyond the initial rebranding. The window now supports true dark mode (follow the system appearance, or set light/dark manually) and an adjustable interface scale, independent of the graph canvas's own zoom. The toolbar and titlebar are unified into one row, macOS-style, with a View Options popover replacing the always-open gridlines/graph-options controls, and a full menu bar covers canvas zoom, window commands, and a real About panel. See the [Changelog](CHANGELOG.md) for the complete list, including internal modernization that doesn't change what you see.

Unspoiled drops support for Factorio 1.x: presets and save files require Factorio 2.0 or later.

**How to get it:** same as Ported, built from the `main` branch instead. Unspoiled versions follow their own semver as `main` diverges.

## Installing

The macOS build is not notarized or signed with a paid Apple Developer certificate, only ad-hoc signed. macOS Gatekeeper will refuse to open it with a normal double-click. To run it:

1. Move `Foreman2.app` to `/Applications` (or wherever you keep apps).
2. Right-click (or Control-click) the app and choose **Open**.
3. Confirm **Open** in the dialog that appears. You only need to do this once; afterward it opens normally.

On Linux, extract the tarball for your CPU (x64 or arm64) anywhere and run the `foreman2` launcher script inside it. See [Linux](#linux) for the desktop entry.

## Game assets

The bundled icons under `Graphics/` are Factorio artwork, © Wube Software. They're included under the same fan-content posture upstream Foreman2 uses, on the condition that this project stays free and non-commercial.

## License

[Blue Oak Model License 1.0.0](LICENSE.md). ©2021 Daniel Kotes; ©2014 Nick Powell; ©2026 Jozef Tokarcik (macOS/Linux port).

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for the branch model, build instructions, and where different kinds of requests belong.
