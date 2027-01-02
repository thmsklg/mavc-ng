# How the MAVC-NG app is built

A guide for anyone changing the desktop app. It explains the parts that are shared across the app, the rules the
interface follows, and the mistakes we already made once, so you can extend the app without reading every file first.

The app lives in `app/`:

| Project              | What it holds                                                                                                                        |
| -------------------- | ------------------------------------------------------------------------------------------------------------------------------------ |
| `MavcNg.Core`        | Plain logic with no Windows UI: the config file, knob targets, calibration, the serial frame parser. Everything here has unit tests. |
| `MavcNg.Audio`       | Talking to Windows audio (NAudio): app sessions, master volume, microphones.                                                         |
| `MavcNg.App`         | The WPF app: windows, view models, the shared controls described below.                                                              |
| `tests/MavcNg.Tests` | Unit tests for Core and the testable parts of Audio.                                                                                 |

If a piece of logic can be written without WPF, put it in Core and test it there. The calibration's
measuring steps, the knob count limits and the preset config all started in the app and moved to Core so they
could be tested.

---

## 1. Interface rules

### Wording

- Write for the person using the app, in plain words. Say what something does, not how it is built.
- Names: the device is the **knob box**. A thing a knob controls is a **target**. The Windows volume of an app is its
  **volume**; percentages are written `50%`, without a space.
- Labels are short nouns ("Hardware", "Fit window"). Hints under a heading are full sentences that end with a full stop.
- Every icon-only button has a `ToolTip` and an `AutomationProperties.Name`. The name is also what screen readers and
  UI tests use, so keep it short and stable ("Settings", "Presets", "Add knob").
- British spelling (colour, centre), because the rest of the text uses it.

### Spacing and shape

- Base unit: 4 px. Common gaps are 6, 8 and 12 px.
- The sidebar (`SidePanel`) and the content (`ContentArea`) are areas, and the style draws them. In Panels, the default, each is
  its own rounded panel, 8 px apart. In Soft the sidebar lies on top, round towards the flat content. The content gets narrower
  when the sidebar opens. No lines between areas.
- Buttons and edges are a small step from what is behind them. `CardStyle` and the areas see to that; a block of our own gets
  `kit:ThemeStyles.Area="card"`, or `"side"` for one in `BrushSurface`.
- Where the keyboard is: one thin grey ring on everything (`FocusRing`), set by the shared styles, never per control. It shows only
  while someone moves with Tab or the arrow keys, not after a click, a shortcut or Alt + Tab (`KeyboardRing`). It marks the
  thing Enter or Space acts on, so a container (`ItemsControl`, `ContentControl`) gets `Focusable="False"`.
- The focus ring sits 4 px outside a button. A scroll area cuts it off, so leave a 4 px margin inside.
- Cards and panels: `CardStyle`, with corner radius `RadiusCard` and a 1 px border.
- Buttons, text boxes, bubbles: `ControlHeight` high, corner radius `RadiusControl`. Menus use `RadiusPopup`.
- The user picks the style in the settings (`ThemeStyles`: Panels, Soft, Classic, ...). It sets corners, heights, edges and the lines
  between the areas, so use these resources, always as `{DynamicResource ...}`, and never a number.
  The areas are marked with `SidePanel` and `ContentArea`, and the style draws them.
- Sidebar icons: each sits centred in a square as high as a control, 8 px apart. Every icon uses the same square, so they line up.
- Settings pages: a grey section heading with an info icon for the explanation (`SectionHeader`), then the control.
- What is chosen or on is a lighter grey (`BrushActive`), never green. Green is for the main button, switches and sliders.
- Home answers first: what each knob controls, how loud it is, and whether the knob box works. A number sits where its slider
  ends, "+" sits behind the things it adds to, and what is seldom used (add a knob, delete a preset) is quiet or last.
- Something that is normally off (a closed game) is grey. Red is only for what needs fixing.
- A setting that does nothing right now is not shown (the halo's colour while there is no halo), rather than greyed out.
- The same things are listed once: the Hardware page has one table with a row per knob, not one list per setting.

### Colours

Use the theme brushes, never fixed colours, so light and dark themes and the accent choice keep working:

| Brush                                                                 | For                                                  |
| --------------------------------------------------------------------- | ---------------------------------------------------- |
| `BrushBackground`, `BrushSurface`, `BrushRaised`                      | The content, the sidebar and panels, cards and menus |
| `BrushButton`, `BrushButtonHover`                                     | Buttons                                              |
| `BrushControl`, `BrushControlHover`                                   | Text boxes and other fields                          |
| `BrushActive`, `BrushActiveHover`                                     | What is chosen or on                                 |
| `BrushLine`, `BrushEdge`                                              | Borders and rules                                    |
| `BrushText`, `BrushMuted`                                             | Text, and quieter text                               |
| `BrushAccent`, `BrushAccentText`, `BrushAccentDim`, `BrushAccentLine` | Sliders, switches and accent text                    |
| `BrushTint`, `BrushTintHover`                                         | The fill of the main button                          |
| `BrushDanger`, `BrushDangerLine`, `BrushDangerTint`                   | Errors and deleting                                  |

They are set in `Kit/ThemePalettes.cs`. The files in `Kit` are shared with other apps and
stay as they are; what only this app needs goes elsewhere. Reference the brushes with `{DynamicResource ...}` so a theme change applies
straight away.

---

## 2. Shared controls and styles

Shared styles live in `Kit/Theme.xaml` (the basic look) and `App.xaml` (what only this app needs), not in a window's resources. A `UserControl` cannot see its parent window's
resources, so a style that a shared control needs must be app-wide.

### Styles (Theme.xaml and App.xaml)

| Style                                          | Use it for                                                                                                                     |
| ---------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------ |
| `ButtonBase` (also the default `Button` style) | Every ordinary button.                                                                                                         |
| `PrimaryButton`                                | The one main action of a view (Apply, Start).                                                                                  |
| `Switch`                                       | Every on/off setting. Put the label in `Content`.                                                                              |
| `RowButton`                                    | A row of a menu, dropdown or side menu. It lights up under the mouse but never moves: only a real button shrinks when pressed. |
| `NavButton`                                    | Items in a side menu (settings sections, presets). Uses `local:NavState.IsSelected` for the lighter grey fill.                 |
| `PageTitle`, `SectionLabel`, `Hint`            | Page title, grey section heading, grey explanation.                                                                            |
| `PagePart`, `PartLine`                         | A page made of parts: a menu, a line, the page beside it. `PageParts.Arrange` places them, side by side or stacked.            |
| `Muted`, `Label`                               | Captions on the calibration page. `Label` is the small grey capitals used under big numbers ("VOLUME").                        |
| Default `TextBox`                              | Every text box. Put placeholder text in `Tag`; it shows while the box is empty.                                                |
| Default `ScrollViewer`                         | No dotted focus box around whole pages.                                                                                        |

### Styles (MainWindow.xaml)

| Style or template                               | Use it for                                                                                      |
| ----------------------------------------------- | ----------------------------------------------------------------------------------------------- |
| `GlyphButton`                                   | A small icon button outside the sidebar. No fill until the mouse is over it.                    |
| `Segmented` with `Segment`                      | A choice between 2 to 4 options, all visible: Rows or Columns on Home.                          |
| `SideButton`                                    | Sidebar buttons. Icon in `Content`, name in `Tag`; the name shows when the sidebar is expanded. |
| `TargetBubble`, `TargetItem`, `TargetItemInRow` | The target bubbles on a knob card: status edge, name, remove button on hover.                   |
| `KnobHeader`                                    | A knob card's title: the fixed number (`#2`) and the editable name.                             |
| `KnobCardColumn`, `KnobCardRow`                 | The two knob card layouts. Switched by `RowsLayout`.                                            |
| `KnobCardArea`, `KnobGear`                      | Every knob card: right-click opens its settings; the gear fades in on hover (`Fade`).           |
| `AddKnobButton`                                 | The "+" / "+ Add knob" after the last card.                                                     |
| `OverlayScrollViewer`                           | A scroll area whose scrollbar floats over the edge instead of taking width.                     |

### Controls

**`ValueSlider`** (`ValueSlider.xaml`): a slider with a number box next to it. Use it for every numeric setting, so
people can drag or type.

```xml
<local:ValueSlider Minimum="0" Maximum="100" TickFrequency="1" Decimals="0" Unit="%"
                   Value="{Binding OverlayOpacityPercent, Mode=TwoWay}" />
```

`SliderWidth` narrows it for tight spaces; the `ValueChanged` event fires for slider, typed and code changes alike.
The mouse wheel over it scrolls the page and never changes the value. `DefaultValue` is what a double-click on the slider
goes back to; bind it to where the default lives (`Defaults`, a new config), never to a number.

**`ChoiceButton`** (`ChoiceButton.cs`): a settings choice that shows the current value and opens a menu of every
option. Use it instead of a ComboBox, so all menus look and behave the same.

```xml
<local:ChoiceButton ItemsSource="{Binding OverlayStyles}" SelectedValue="{Binding OverlayStyle, Mode=TwoWay}"
                    SelectedValuePath="Name" DisplayMemberPath="Label" />
```

Names in a menu (apps, microphones, ports) are sorted with `MenuOrder.Names`. A fixed list goes from none to most, or from
the usual choice to the special one.

Options are usually `Choice(Name, Label)` records from the view model. An option with a `Swatch` brush shows a
colour dot.

**`ColorField`** (`ColorField.xaml`): one colour, as a 32 px swatch, a hex box (type or paste `#RRGGBB`) and a "Choose…"
button for the Windows colour dialog. Text that is not a colour goes back to the last good one. Set `EmptyText` (for
example "Accent") to allow "no colour, use the default": the swatch then shows the accent and a button (`EmptyButton`)
goes back to it. Put each one in a settings row with a muted 88 px label on the left.

```xml
<local:ColorField Hex="{Binding OverlayBarColor, Mode=TwoWay}" EmptyText="Accent" EmptyButton="Use accent" />
```

**`SectionHeader`**: the grey capitals heading of one setting, with an info icon (`Info="…"`) for any explanation longer than a line.
A settings page that gets too long keeps its one entry in the menu and gets a switch (`Segmented`) beside its title with its two
to four parts, such as "Knob box" and "Knobs" on Hardware. A new page needs its entry in `SettingsItems` and a `StackPanel` with the same
`Tag` in `SettingsPages`.

```xml
<local:SectionHeader Title="REVERSE DIRECTION" Info="Turn a knob's direction around." />
```

**`Dropdown`** (`Dropdown.cs`): the one popup menu behind ChoiceButton, the target picker and the blacklist picker.
Call `Dropdown.Show(owner, buildRows, searchable)`. `buildRows` returns `DropdownRow`s and is called again whenever
the menu redraws, so a refresh shows up while it is open. Rows can be ticked (`Checked`), separators
(`DropdownRow.Separator`) or group labels (`DropdownRow.Header("Input")`); a label hides when search empties its
group. Search also finds a row by its `Alias`. A press outside closes it; `Dropdown.ConsumeClosingPress()` stops that same press from reopening it.

**`TargetButton`** (`TargetButton.cs`): the "+ Add target" button. Its `DataContext` is anything that implements
`ITargetHolder` (a knob card or a preset). A preset also implements `IKnobPicker`, which adds a "Knobs" group so a
preset can set everything on a knob. Targets are grouped running apps, functions, output, input, apps that are not running.

**`NavMenu`** (`NavMenu.xaml`): the side menu used by Settings and Presets. Give it `ItemsSource`, an
`ItemTemplate` built on `NavButton`, and optionally a `Footer` (for example "+ New preset").

**`Meter`** (`Meter.cs`): a thin bar for a level that is only read (`Value` 0 to 1), drawn without animation, so it never flickers.

**`Busy`** (`Busy.cs`): `await Busy.Run(button, work)` spins a button's icon while the work runs and always finishes the turn, so a
quick click shows too. Use it for refresh buttons.

**`SliderWheel`** (`SliderWheel.cs`): the mouse wheel over a knob's volume slider moves it by its
`SmallChange` a notch, unless the page was already scrolling when the slider came under the mouse (`SmoothScroll`).

**Scroll bars** (style in `App.xaml`, `AutoHideBar.cs`): 4 px and hidden, everywhere by themselves. A bar shows when it
appears, while the page scrolls and while the mouse is on it, then fades out. An upright bar sits in the middle of the free space
between the content and the edge. The frame of a page says how wide that space is (`AutoHideBar.Space`): the main area does, and
`PageParts` does it for every menu and page part, so a new page needs nothing. A frame of its own inside a page sets it too.

**`ScrollFade`** (`Kit/ScrollFade.cs`): nothing that scrolls is cut off hard. Set `ScrollFade.Colour` on a `ScrollViewer` to the
brush behind it (`BrushSurface`, or `BrushPage` for a page); it fades out over 12 px where there is more.

**Converters** (`Helpers/`): `FillOrMinimumWidth` (cards fill the window but never get narrower than a minimum;
below that the row scrolls).

---

## 3. State and saving

### Save, discard, undo

Settings changes are not written at once. The view model compares its state to the saved file:

- Every setter that changes something the user can save calls `MarkDirty()`. Save and discard appear in the sidebar
  while `Dirty` is true. Ctrl+S saves, Ctrl+Z / Ctrl+Y undo and redo.
- A tooltip says only what cannot be read already. A sidebar button builds its own from its name (`Tag`) and
  `NavState.Shortcut`: both while only the icon shows, just the shortcut when the name stands beside it.
- `WriteToConfig()` copies the whole UI state into the config object; `Revert()` loads it back. A new setting needs
  a line in both, plus a `Changed(...)` in `Revert` so the UI refreshes.
- Live values (knob positions, the running-app status) never mark the state dirty. Only knob settings such as
  reverse, calibration, name and targets do.

### View choices save straight away

The card layout and the expanded sidebar are view choices, not settings. `SaveViewChoice(...)` writes only that
choice into the saved file, so other unsaved changes stay unsaved. Use it for anything that is about how the window
looks rather than what the knobs do.

### The config file

- `AppConfig` (Core) is the file. Missing properties get their defaults, so old files keep loading. Unknown
  properties are ignored, so removing a setting is safe.
- A file that cannot be read is moved aside, never overwritten.
- One-time changes to existing files (such as renaming a blacklist entry) run in the
  `MainViewModel` constructor, guarded by `SystemAppsVersion`, and save once. Add a new step at the end with the
  next number.
- `--config <file>` runs the app on another file. Use it for every manual test, so your own settings are never
  touched.

---

## 4. Hardware, audio and background work

- **Serial** (`Services/SerialService.cs`): finds the knob box on any port by asking `?#` and waiting for `V,<n>#`,
  reconnects after unplugging, and asks again until the board answers (opening the port can restart it). Frames are
  parsed in Core (`FrameParser`) and queued; one worker applies them to the mixer.
- **Threads**: audio and serial work runs off the UI thread. Changes to bound properties go back through `Post(...)`.
  A queued UI update looks things up again by index when it runs (the cards may have been rebuilt meanwhile).
- **Names of apps** (`AppNames.cs`): a target holds the name of the program, and `KnobTarget.ToString` shows the name people know. Those of
  Steam games come from the folder the game is in (`SteamGames.cs`), read once when the game first plays sound and kept in the config.
- **Levels and reverse**: `KnobViewModel.Level` is the volume in percent, everywhere. A reversed knob is turned around once,
  where a reading becomes a level (`KnobMath.ToLevel`). Never apply it again further on.
- **Audio** (`MavcNg.Audio/AudioMixer.cs`): `Apply(target, level)` for every kind of target, `ReadVolume(target)`
  for putting things back after a preset. A microphone on a knob with "Keep it at this level" is held (`keep: true`): if
  another program changes it, the mixer sets it back; the view model also re-checks it every 2 seconds.
- **Live sound levels** (`MavcNg.Audio/SoundLevels.cs`): how loud each knob's targets are, about 20 times a second, only while
  something shows it: the cards (`ShowSoundLevels`, Settings > General) or the overlay (`OverlaySound`, Settings > Overlay > Layout). Both are on until someone turns them off. It reads what Windows measures anyway and never opens a microphone. Which programs and microphones a target means
  is decided in `AudioMixer.AppsOf` and `MicrophonesOf`, for setting volumes and for reading levels alike. Windows
  measures an app before its volume is applied, so the reading needs no correction for it.
  `LiveLevel` makes the line's length from the readings. Try changes to it on a recording of real music.
- **Less power** (`LessPower`, Settings > General): overrules both live level switches without changing them, and looks for started and
  closed apps less often (`PresenceEvery`). That look is most of what the idle app costs. Measure before adding more to it.
- **Presets**: a preset's hotkey switches it on and, pressed again, off. Off means: its knobs go back to where they were, and other targets to
  the volume they had. A knob you turned by hand in the meantime stays where you put it.
- **Device tools** (`Services/DeviceTools.cs`): esptool and the CP2102 driver are downloaded on first use from fixed
  addresses and checked by SHA-256 before anything runs.

---

## 5. Testing and checking your change

Run `tools/Check.ps1` before every commit (`-Fix` formats the files first). It checks formatting, builds, and runs
all tests: logic tests, speed budgets for the work that runs on every knob movement or edit
(`tests/.../Performance`), and a startup test that launches the real app and fails if the window takes longer than
4 seconds to appear (`--startup-check`). When you add something that runs per knob frame or per edit, add a budget
for it there.

| How                                         | When                                                                                                                                 |
| ------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------ |
| `dotnet test app/MavcNg.sln`                | Always. Logic in Core should come with a test.                                                                                       |
| `MavcNg.exe --config <copy of config.json>` | Any manual check, so your real settings stay as they are.                                                                            |
| `MavcNg.exe --overlay-test <folder>`        | After touching the overlay: it shows every style, size and corner and saves a screenshot of each, plus a report of the window sizes. |
| `tools/Capture-Window.ps1`                  | Screenshot of the app window for reviews.                                                                                            |
| `tools/Package.ps1 -Install`                | Builds the installer and runs it, so you get the app exactly as a user does (needs Inno Setup 6).                                    |
| `tools/Build-Firmware.ps1`                  | Rebuilds the firmware image the app ships (needs PlatformIO).                                                                        |

Only one copy of the app runs at a time. A second start hands over to the running copy and exits, so close the
installed app before starting a debug build.

---

## 6. Things that went wrong once

- **Blurry text.** A `DropShadowEffect` on a border renders everything inside it as a bitmap, which blurs text and
  icons. If something needs a shadow, draw it on a separate shape behind the content.
- **Events inside a style.** WPF does not allow event handlers (`Click=`, `DragOver=`) in a template that sits inside
  a `Style` setter. Put such templates in the window's resources with a key and point the style at them.
- **Window resources in a UserControl.** A `UserControl` does not see the window's resources. Shared styles go in
  `App.xaml`.
- **Progress bars flicker.** The themed `ProgressBar` animates. For live bars use `Meter`.
- **Text cursor invisible.** WPF can choose a dark caret on a dark field. The shared text box style sets
  `CaretBrush` to the text colour; keep it.
- **Icons not lining up.** A `ContentPresenter` of fixed width left-aligns a glyph. Centre the presenter in a
  fixed square.
- **"Calibrated" that wasn't.** A knob whose pot really reaches 0 and 100 looks identical to an uncalibrated one.
  The calibration remembers that it was measured (`Measured`).
- **Second launch crashed.** Only the copy that owns the single-instance lock may release it.
