# Native component library

The campaign and the component laboratory instantiate the same Godot controls. The laboratory's printing bench supplies deliberately difficult examples. Its second tab runs a fresh pilot campaign. The laboratory lives under `tools/qa` outside the client export and creates its own save directory on each run.

| Surface | Implementation | What controls the display |
| --- | --- | --- |
| Typography, selections and actions | `TerracePresentation.cs`, `MainScene.CampaignDesign.cs` | IBM Plex Sans, Roboto Condensed and PT Serif. Club trim comes from the club ID. Confirmation and destructive actions have distinct theme variations and visible keyboard focus. |
| Headquarters | `MainScene.RoomEnvironment.cs`, `MainScene.Headquarters.cs` | The current tenancy selects the photograph. Independent anchor sets locate the objects in each photograph. The rented room's cabinet opens the group's records, a table opens its council, and its map opens travel planning. |
| Council protocol | `MainScene.Governance.cs` | Current question, declared positions, eligibility and authority. Each participant opens their own profile. The signed decision opens its exact archive record. |
| Stadium sheet | `GroundLocator.cs`, `MainScene.MatchdayPlan.cs`, `MainScene.MatchdaySectors.cs` | Home and visiting ends carry the relevant action. An unresolved booking shows the forecast, a paid plan shows the committed state, and a played fixture reads recorded participation. Home stand-design buttons select a physical grid in the workshop. |
| Workshop | `StandDesignCanvas.cs`, `MainScene.WorkshopEditing.cs`, `MainScene.StandTransform.cs` | Each drawn cell is a supporter position. Paint, text, rotation, layer order and material coverage feed the simulator's estimate and the saved revision. Draft gestures share undo history with buttons and property edits. |
| Documents, museum, map and people | `MainScene.MuseumExhibitions.cs`, `MainScene.CareerBiography.cs`, `PilotAtlasView.cs`, `RelationshipNetworkView.cs` | The live campaign tab exposes actual exhibition objects, passport entries, place markers and the observing group's relationship evidence. |

## Run the laboratory

From the repository root, set `GODOT_BIN` to the Godot .NET executable and build the client. Start the interactive printing bench with the command below. Choose the campaign tab to operate its real workspaces. Omit `--interactive` for the automatic check. Set `TERRACE_CAPTURE_DIR` to an existing directory to capture the viewport in a graphical run.

```sh
dotnet build src/Terrace.Client/Terrace.Client.csproj
"$GODOT_BIN" --path src/Terrace.Client --script "$PWD/tools/qa/component_laboratory.gd" -- --interactive --language=ru
```

The printing bench contains six family inks, seventeen bilingual state samples, an editable search, a context menu, a modal inspection, a disabled command, a selectable proof, a long Cyrillic name and a seven-digit financial amount. Hover and focus use the actual theme. The press proof is an explicit test fixture. It does not create campaign transactions.

## Verify the supplied kit

`tools/qa/verify_component_kit.py` extracts the Expansion Kit's eleven declarative control scenes and its theme into a disposable project. The Godot engine instantiates each control. Passing the Design Kit 2 archive also runs its original theme generator inside a temporary Godot editor and checks the five generated button states.

```sh
python3 tools/qa/verify_component_kit.py "$EXPANSION_KIT_ZIP" --design-kit "$DESIGN_KIT_ZIP" --godot "$GODOT_BIN"
```

## Input and evidence

- `room_environment_route.gd` starts with informal premises, rents the same group's room, checks each photographed button for containment and overlap, and captures both states. The optional `--loss` spends available cash and advances through the rent due date. `--temporary` books a one-day venue and verifies that the notice disappears the following day. `--matchday-states` books a home display and shows the room during preparation and after the recorded performance. `--centre` earns the cultural designation through two scheduled evenings and a museum exhibition. `--require-kit` requires a staged room photograph. `--hq-shipped-art` forces the bundled photograph for inspection.
- `workshop_transforms_route.gd` draws a three-seat strip with the pointer. Keyboard actions rotate and duplicate it, change the second layer's coverage, undo and redo. The route inspects the actual campaign save for both layers and reloads it.
- `matchday_pointer_route.gd -- --assembly` goes from governance to a paid and performed display. It checks the minutes, the selected home sector, the dated workshop, the ledger and the observed outcome.
- The component and room routes accept both `--language=en` and `--language=ru`. For visual review use a graphics backend and capture the requested window size. A headless run validates controls and data only.
