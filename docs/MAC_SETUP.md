# TERRACE on macOS

Use the repository root containing Terrace.sln. Install the .NET 8 SDK and Godot 4.7.2 .NET. The launchers look for the editor executable in /Applications/Godot.app/Contents/MacOS/Godot. You can set GODOT_BIN to a different absolute executable path.

1. Run `dotnet build Terrace.sln` after pulling changes.
2. Open `Editor.command` to edit the project or `Play.command` to start the game. Both launchers use the same local save profile. The Godot project is `src/Terrace.Client/project.godot`.
3. Run `dotnet test Terrace.sln --no-build` for the .NET suite.

## Optional local material

The development art library is separate from Git. If available, put the library under `Local-TERRACE/package/dev-library` in the repository root, preserving the manifest at `interface-v2/index.json`. Both launchers resolve this location relative to their own directory. An explicit TERRACE_DEV_LIBRARY takes priority. The game supports the built-in presentation when the kit is absent.

For QA commands run directly in a shell, set the library path from the repository root.

```sh
export TERRACE_DEV_LIBRARY="$PWD/Local-TERRACE/package/dev-library"
export GODOT_BIN=/Applications/Godot.app/Contents/MacOS/Godot
```

Local references, captures, test output and backup bundles belong under the ignored Local-TERRACE directory. Keep this directory separate from the Godot resource tree and take a separate copy when moving to another machine. Older design notes use a sibling package directory from the original transfer.
