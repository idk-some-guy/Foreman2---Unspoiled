# Keyboard shortcuts

On the Mac, Foreman 2 uses ⌘ for its command shortcuts. On Linux the Mac chords become Ctrl, with a few exceptions listed below, and the KDE and GNOME columns give the exact chord for each desktop. KDE Plasma and every desktop that is not GNOME use the KDE column; GNOME writes the same chords with Shift before Ctrl (Shift+Ctrl+S), and it has no menu bar, so its commands live in the Main Menu (F10) and the graph menu. A command with two chords answers to both.

## Menu commands

| Menu | Command | macOS | KDE | GNOME |
|---|---|---|---|---|
| Foreman 2 | Settings… | ⌘, | Ctrl+Shift+, and Ctrl+, | Ctrl+, |
| Foreman 2 | Hide Foreman 2 | ⌘H | none | none |
| Foreman 2 | Quit Foreman 2 | ⌘Q | Ctrl+Q | Ctrl+Q |
| File | New Graph | ⌘N | Ctrl+N | Ctrl+N |
| File | Open… | ⌘O | Ctrl+O | Ctrl+O |
| File | Save | ⌘S | Ctrl+S | Ctrl+S |
| File | Duplicate | ⇧⌘S | Ctrl+Shift+S | Shift+Ctrl+S |
| File | Sync Research | ⌘R | Ctrl+R and F5 | Ctrl+R |
| File | Sync Research From Another Save… | ⇧⌘R | Ctrl+Shift+R | Shift+Ctrl+R |
| File | Export Image… | ⇧⌘E | Ctrl+Shift+E | Shift+Ctrl+E |
| File | Close | ⌘W | Ctrl+W | Ctrl+W |
| Edit | Select All | ⌘A | Ctrl+A | Ctrl+A |
| Edit | Deselect All | ⇧⌘A | Ctrl+Shift+A | Shift+Ctrl+A |
| Edit ▸ Find | Find Node… | ⌘F | Ctrl+F | Ctrl+F |
| Edit ▸ Find | Find Next | ⌘G | F3 and Ctrl+G | Ctrl+G |
| Edit ▸ Find | Find Previous | ⇧⌘G | Shift+F3 and Ctrl+Shift+G | Shift+Ctrl+G |
| Edit ▸ Find | Select Next Node | ⇥ (only while the canvas has focus) | Tab (only while the canvas has focus) | Tab (only while the canvas has focus) |
| Edit ▸ Find | Select Previous Node | ⇧⇥ (only while the canvas has focus) | Shift+Tab (only while the canvas has focus) | Shift+Tab (only while the canvas has focus) |
| View | Zoom In | ⌘+ | Ctrl++ | Ctrl++ |
| View | Zoom Out | ⌘− | Ctrl+- | Ctrl+- |
| View | Actual Size | ⌘0 | Ctrl+0 | Ctrl+0 |
| View | Fit to Graph | ⇧⌘0 | Ctrl+Shift+0 | Shift+Ctrl+0 |
| View | Show Gridlines | ⌥⌘G | Ctrl+Shift+L | Shift+Ctrl+L |
| View | Show Logistics | ⌥⌘L | Ctrl+Shift+B | Shift+Ctrl+B |
| View | Pause All Calculations | ⌥⌘P | Ctrl+Shift+P | Shift+Ctrl+P |
| View | Show Inspector | ⌥⌘I | F9 | F9 |
| View | Pin Inspector | ⇧⌥⌘I | Shift+F9 | Shift+F9 |
| View | Show Networks | ⌥⌘N | Ctrl+Shift+N | Shift+Ctrl+N |
| View | Show Toolbar | ⌥⌘T | none | none |
| View | Enter Full Screen | ⌃⌘F (Mac only) | Ctrl+Shift+F and F11 | F11 |
| Window | Minimize | ⌘M | none | none |
| Window | Welcome to Foreman | ⇧⌘1 | Ctrl+Shift+1 | Shift+Ctrl+1 |
| Window | Research | ⌥⌘R | Ctrl+Shift+T | Shift+Ctrl+T |
| Help | Foreman 2 Help | ⌘? | F1 | F1 |
| Help | Keyboard Shortcuts | none | none | Ctrl+? (opens this page) |
| View | Show Menu Bar | none | Ctrl+M | none |
| Main Menu | Open the menu bar or Main Menu | none (system) | F10 opens File, or Alt and the underlined letter | F10 |

⌘. (Ctrl+. on Linux) cancels whatever is in progress: a running solve first, then an open popover or canvas panel, then the frontmost sheet. No menu item carries it. On Linux Escape also does this wherever it already closes something.

On Linux, Alt+Tab, Alt+F4, Super and Ctrl+Alt chords are never bound, and Alt plus a letter is used only for the access keys in menus and dialog buttons (Alt+D for Delete in a confirmation).

Cut, Copy, Paste and Delete appear in the Edit menu without shortcuts, because the canvas handles those keys itself (see below).

## Canvas keys

These work while the canvas has keyboard focus. The tables below use the Mac glyphs; where a Linux chord differs, it is listed in the last table of this section. Everything else is the same on Linux, with ⌥ read as Alt and ⌃ as Ctrl.

| Key | Action |
|---|---|
| ⇥ / ⇧⇥ | Select the next or previous node in reading order (top to bottom, then left to right) and wrap at the ends |
| ⌃⇥ / ⌃⇧⇥ | Leave the canvas for the next or previous stop in the window |
| ⌥ + ← → ↑ ↓ | Select the nearest node in that direction |
| ⇧⌥ + ← → ↑ ↓ | Add the nearest node in that direction to the selection |
| ⌥⇥ / ⌥⇧⇥ | From a node, step through its links (outputs left to right, then inputs); from a link, step to the node's next or previous link |
| Return | Open the inspector for the focused node and move focus into it |
| ← → ↑ ↓ | Move the selected nodes and annotations by one grid unit |
| ⇧ + ← → ↑ ↓ | Move them by a larger step (the major grid unit when one is set) |
| W A S D | Pan the view |
| ⇧ + W A S D | Pan five times as far |
| ⇧ (held while dragging) | Lock the drag to one axis |
| ⌘C / ⌘X / ⌘V | Copy, cut or paste the selection |
| Delete | Delete the selected annotations, or the selected nodes if no annotation is selected (asks first when more than ten are selected) |
| Space | Show or hide the gridlines |
| Escape | Cancel a link drag or a shape being drawn, or close an open panel; otherwise clear the selection and hide the focus ring. From a focused link, return to its node. In the inspector, return to the canvas and the same node |
| ⌃⇧⇥ | In the inspector, return to the canvas and the same node |

## Where Linux differs from the Mac

These chords differ on KDE and GNOME beyond the plain ⌘ to Ctrl swap. The KDE and GNOME columns are the same unless two are shown.

| Where | macOS | Linux |
|---|---|---|
| Canvas: step through a node's links | ⌥⇥ / ⌥⇧⇥ | Ctrl+] / Ctrl+[ |
| Inspector back to the canvas | ⌃⇧⇥ | Ctrl+Shift+Tab (Shift+Ctrl+Tab on GNOME) |
| Canvas: copy, cut, paste | ⌘C / ⌘X / ⌘V | Ctrl+C / Ctrl+X / Ctrl+V |
| Settings panes, Preset Comparator categories, Graph Summary views, Research segments | ⌘1 and up | Alt+1 and up |
| Graph Summary second segment, Research Technologies filter | ⌥⌘1 and up | Ctrl+1 and up |
| Networks list: open a network | ⌘↓ | Ctrl+Down |
| Networks list: back to the list | ⌘↑ | Ctrl+Up, Alt+Left or Escape |
| Revert an edited row | ⌘⌫ | no chord; Tab to the Revert button and press Space |
| Confirm a destructive button in a sheet or alert | ⌘⌫ | its access key (Alt+D for Delete) |
