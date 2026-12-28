# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Wolf-UI is a Godot (C#/.NET) frontend for [Wolf](https://github.com/games-on-whales/wolf). It is the first thing a user sees when starting a streaming session: they pick a profile, then launch, join or stop apps ("lobbies"). It runs in a Docker container and talks to Wolf over a Unix socket.

## Commands

The Godot project root is `src/`, not the repository root. The **.NET (mono) build** of Godot is required.

```bash
cd src && dotnet build                                      # compile C# (also builds the source generator)
Godot --path src                                            # run the app (run `dotnet build` first)
Godot --path src --editor                                   # open the editor
cd src && mkdir -p bin && Godot --headless --export-release "Linux" ./bin/wolf-ui   # release export, as the Dockerfile does
docker build -t wolf-ui .                                   # full image
```

There is no test project and no lint configuration. CI (`.github/workflows/docker-build.yml`) only builds the Docker image, on every push.

The Godot and .NET versions are declared in several places that must agree: `Godot.NET.Sdk` and `TargetFramework` in `src/Wolf-UI.csproj`, `config/features` in `src/project.godot`, and `GODOT_VERSION` plus the `dotnet/sdk` base image tag in `Dockerfile`.

### Environment variables

- `WOLF_SOCKET_PATH`: Wolf API socket (default `/etc/wolf/cfg/wolf.sock`). Without a reachable socket the UI starts, but every API call fails and no profiles load.
- `WOLF_SESSION_ID`: the current Moonlight session. Falls back to a dummy id when unset.
- `LOGLEVEL`: `NONE`, `ERROR`, `WARN`/`WARNING`, `INFO`/`INFORMATION` (default), `DEBUG`. `DEBUG` logs API request and response bodies.
- `WOLF_UI_AUTOUPDATE`: `True` pulls the latest Wolf-UI image on start (`Misc/AutoUpdate.cs`) and also makes the exit button stop the session. The two call sites have different defaults when it is unset.
- `WOLF_UI_ARGS`: extra launch arguments, applied by `scripts/startup.sh` in the container only.
- `WOLF_VIDEO_BUFFER_CAPS`: passed through to Wolf when creating a lobby.

`config.toml` is an example Wolf config entry for running the image.

## Architecture

### Source generator: scene nodes as typed properties

`Skerga.GodotNodeUtilGenerator/` is a Roslyn generator referenced as an analyzer. For a class marked `[SceneAutoConfigure]`, it finds the `.tscn` with the **same base filename as the `.cs` file** and generates:

- a lazy property for every node with "Access as Unique Name" enabled (`%Name`), so `AppButton` or `Main.Singleton.HeaderLabel` have no declaration in the C# source;
- `SelfRef` and a static `Create()` that instantiates the scene, unless `GenerateNewMethod = false` is passed.

Consequences:

- Renaming a unique node, or clearing its unique flag, in a `.tscn` is a C# API change. Rebuild after editing scenes.
- Nodes that are instanced sub-scenes are typed as plain `Node`, hence casts like `Main.Singleton.AppList is AppList appList`.
- The `.tscn` files are parsed with line-based regexes, so changes to Godot's scene format can break generation.

### Wolf API client

`WolfApi` (`src/Resources/WolfAPI/`) is one partial class: core HTTP and events in `WolfAPI.cs`, one file per endpoint group in `v1/`, DTOs in `Model/`. Requests are static methods; events and signals are on `WolfApi.Singleton`.

- HTTP goes over the Unix socket through a client-side rate limiter that queues requests. Failed responses must not be cached (see `IsImageOnDisk`).
- A background task reads server-sent events from `/events` and forwards them to the main thread with `CallDeferred`. `FilterApiEvents` maps event names to handlers; a new Wolf event needs an entry there. Code running off the main thread must defer signals the same way.
- Image pulls stream progress through the `ImagePullProgress`, `ImageUpdated` and `ImageAlreadyUptoDate` signals.

**JSON is opt-in**: only properties with `[JsonInclude]` are (de)serialized when `WolfApi.JsonOptions` is used. Forgetting it silently drops the field.

**`App` and `Profile` are both Godot nodes and API models.** Their JSON properties are in `Resources/WolfAPI/Model/`, their UI behavior in `Scenes/Main/Body/`, as partials of the same class. They implement `IRestorable<T>`, so `StaticFactoryConverter` (`Misc/JsonUtil.cs`) deserializes API responses directly into instantiated scenes, which are then added to the tree. `Lobby` is different: `Resources.WolfAPI.Lobby` is the DTO and `WolfUI.Lobby` is the scene that wraps it.

### UI structure

- `Main` (`Main.Singleton`) is the root scene and is how other nodes reach shared nodes: `Users`, `Apps`, `Menu`, `Header` and `Footer`. These are `[Export]` node references set in `Main.tscn`, because the generator would type them as plain `Node`. `Main` is also split across `Misc/Logger.cs` (`Main.GetLogger<T>()`), `Misc/AutoUpdate.cs` and `Misc/Connection.cs`.
- `Header` owns the title and the buttons at the top: pages call its methods instead of changing its nodes. `Footer` asks the menu, or else the page, for its `ButtonHints`. A button without a text there has no hint.
- Navigation has no router. `UserList`, `AppList` and `Settings` are children of `VisibilitySwitcher`, which keeps exactly one visible: set `Visible = true` on a page to switch to it. Pages reload their data on `VisibilityChanged`. The chosen profile is `WolfApi.ActiveProfile`.
- `AppList` filters lobby events to the active profile and re-emits them to its `App` children, which derive their state (`AppState`) from the running lobby and whether the image is on disk. `App` is the tile and its menu, `AppStrip` shows the state on the artwork, and `AppLauncher` creates the lobby and lets the user join it.
- There are no pop-up dialogs. Menus, PIN entry, the starting panel and errors all open in the shared `ContextMenu` (`Main.Singleton.Menu`), next to the control that opened it, which implements `IMenuOwner`. `MenuOptions` is the part with the buttons, `MenuForm` the one with the PIN, and `LobbyActions` joins and stops sessions. Full-page messages (nothing to show, Wolf can't be reached) use `MessageScreen`.
- Wolf has no error codes. `WolfApi.JoinLobby` and `StopLobby` turn its messages into a `LobbyResult`; that is the only place that looks at the text (`v1/LobbyResult.cs`).
- Colors come from `Themes/WolfUI_theme.tres`, also the ones chosen in code (`GetThemeColor`). The side margin of the pages is its `PageMargins` type (`GetSideMargin` in code), icons chosen in code in `UiIcons`.
- Helpers for new pages: `PageLoader` (loads that can overlap, delayed placeholders), `ViewWatcher` (load something once it is visible), `ControlExtensions` (focus neighbors, lifting a tile above the menu).
- `SoundEffects` gives every `Button` its sounds when it enters the tree. Other sounds go through `SoundEffects.Play`.
- After waiting for Wolf, a page can be gone or loaded again: check that before touching nodes, and reset "busy" flags in a `finally`.
- The UI must be fully usable with a controller. New views need to grab focus and set focus neighbors. A page that uses `ui_cancel` also needs a text for it in its `ButtonHints`.
- Many scene scripts are `[Tool]` and also run in the editor. Guard runtime code with `Engine.IsEditorHint()`; several scenes fill in mock content there.
- `Settings`, `ThemeSettings` and `DynamicTheme` are work in progress.
