using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Audio;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Menu;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.Storage;
using ASCII_Hero.Client.Game.World;
using Microsoft.JSInterop;

namespace ASCII_Hero.Client.Game;

/// <summary>
/// Ties together world state, physics, collision, camera and rendering, and drives them once
/// per animation frame. Invoked from JS via requestAnimationFrame, never via Blazor's StateHasChanged.
/// </summary>
public class GameLoop(CanvasBridge canvasBridge, IAssetFileProvider assetFileProvider, ISoundPlayer soundPlayer, GameSaveStore? saveStore = null)
{
    // ---------------------------------------------------------------------------------------
    // Modes
    // ---------------------------------------------------------------------------------------

    /// <summary>The state <see cref="OnFrame"/> is in; exactly one is active at a time.</summary>
    private enum GameMode
    {
        /// <summary>World-selection screen; no <see cref="World2D"/> exists yet.</summary>
        WorldSelecting,

        /// <summary>A confirmed world is loading in the background; the selection screen and a filling progress bar are drawn.</summary>
        LoadingWorld,

        /// <summary>Normal Physics/Collision/Camera/Render tick against the loaded <see cref="World2D"/>.</summary>
        Playing,

        /// <summary>Gameplay is frozen and a message is shown, then the game returns to <see cref="WorldSelecting"/>.</summary>
        WorldComplete,

        /// <summary>Same as <see cref="WorldComplete"/>, but shown when the player lost their last life.</summary>
        GameOver,

        /// <summary>The world's countdown expired: gameplay is frozen behind a blue message until confirmation returns to selection.</summary>
        TimeUp,

        /// <summary>Gameplay is frozen and an "Exit Game?" message is shown; confirming returns to <see cref="WorldSelecting"/>, Escape resumes <see cref="Playing"/>.</summary>
        ConfirmExit,

        /// <summary>Gameplay is frozen and the gear ring (<see cref="GearRingScreen"/>) is shown; once it has closed again, <see cref="Playing"/> resumes.</summary>
        GearRing,
    }

    private GameMode _mode = GameMode.WorldSelecting;

    /// <summary>Guards <see cref="OnFrame"/> against overlapping calls; an overlapping frame is simply dropped.</summary>
    private bool _isProcessingFrame;

    /// <summary>Set by <see cref="Stop"/>; once set, <see cref="OnFrame"/> does nothing.</summary>
    private bool _isStopped;

    // ---------------------------------------------------------------------------------------
    // Systems and world state
    // ---------------------------------------------------------------------------------------

    private readonly InputState _input = new();
    private readonly PhysicsSystem _physics = new();
    private readonly CollisionSystem _collision = new();
    private readonly Camera _camera = new();
    private readonly WorldRenderer _renderer = new();
    private readonly AnimationSystem _animation = new();

    private World2D _world = null!;
    private WorldTimer? _worldTimer;
    private readonly WorldTimerRenderer _worldTimerRenderer = new();
    private int _lastTimerWarningStep = -1;
    private const double TimerWarningSeconds = 10;
    private const string TimerTickSoundName = "TimerTick";
    private const string TimerTockSoundName = "TimerTock";

    /// <summary>
    /// The worlds of the current play session by sub-world number (0 is the main world), kept so that
    /// going back through a portal finds a world exactly as it was left: opened gates, collected items and all.
    /// </summary>
    private readonly Dictionary<int, World2D> _sessionWorlds = [];
    private WorldSelectScreen _worldSelect = null!;
    private string? _savedColorName;
    private string? _savedPresetId;
    private TouchLayout _touchLayout = TouchLayout.Left;

    /// <summary>Unspent time carried between frames by the fixed-timestep physics loop (always less than one fixed step).</summary>
    private double _physicsAccumulatorSeconds;

    // ---------------------------------------------------------------------------------------
    // Viewport
    // ---------------------------------------------------------------------------------------

    private double _viewportWidthCells;
    private double _viewportHeightCells;
    private int _viewportWidthPixels;
    private int _viewportHeightPixels;

    // ---------------------------------------------------------------------------------------
    // World selection and loading
    // ---------------------------------------------------------------------------------------

    /// <summary>Sound played when the world-select highlight moves (see Global/SoundLibrary.ini).</summary>
    private const string MenuMoveSoundName = "MenuMove";

    /// <summary>Sound played when a world is confirmed (see Global/SoundLibrary.ini).</summary>
    private const string MenuSelectSoundName = "MenuSelect";

    /// <summary>Progress bar shown while <see cref="GameMode.LoadingWorld"/> is active; created when a world is confirmed.</summary>
    private UIBar? _loadingBar;

    /// <summary>The in-flight world load; polled each frame while <see cref="GameMode.LoadingWorld"/> is active, never awaited inline.</summary>
    private Task? _loadWorldTask;

    // ---------------------------------------------------------------------------------------
    // Pending transitions and end screens (world complete / game over / time up)
    // ---------------------------------------------------------------------------------------

    private double _pendingTransitionElapsedSeconds;
    private const double EndScreenDismissDelaySeconds = 1.0;

    /// <summary>Set once no confirm key is held after the end-screen delay, or on the exit prompt.</summary>
    private bool _endScreenKeysReleased;

    /// <summary>Draws the active world-complete, game-over, time-up or exit-confirmation message box.</summary>
    private readonly EndScreenRenderer _endScreenRenderer = new();

    /// <summary>Time since the end screen opened; drives the ripple animation.</summary>
    private double _endScreenElapsedSeconds;
    private bool _highScoreImproved;

    private SpriteAsset _completionMedalSprite = null!;
    private SpriteClip? _completionMedalClip;
    private readonly FrameAnimator _completionMedalAnimator = new();

    // Per-screen woosh sound (played as the ripple opens; see Global/SoundLibrary.ini).
    private const string WorldCompleteWooshSoundName = "WorldCompleteWoosh";
    private const string GameOverWooshSoundName = "GameOverWoosh";
    private const string ConfirmExitWooshSoundName = "ConfirmExitWoosh";

    /// <summary>Interface colors (Global/InterfaceColors.ini), loaded in <see cref="StartAsync"/>.</summary>
    private InterfaceColors _colors = InterfaceColors.Fallback;

    // ---------------------------------------------------------------------------------------
    // Gear ring
    // ---------------------------------------------------------------------------------------

    private readonly GearRingScreen _gearRing = new();
    private readonly GearRingRenderer _gearRingRenderer = new();

    // Woosh sounds as the gear ring opens and closes (see Global/SoundLibrary.ini).
    private const string GearRingOpenSoundName = "GearRingOpenWoosh";
    private const string GearRingCloseSoundName = "GearRingCloseWoosh";
    private const string CannotEquipSoundName = "CannotEquip";

    // ---------------------------------------------------------------------------------------
    // HUD (top-left): frame, text row and health bar, with the gear box to its right
    // ---------------------------------------------------------------------------------------

    private readonly UIFrame _hudBox = new(col: 1, row: 1, width: 35, height: 4);

    /// <summary>Lives on the first row and the "Health:" caption on the second.</summary>
    private readonly UILabel _hudText = new(col: 3, row: 2, width: 32, height: 2);

    /// <summary>Rings and score follow the lives counter on the first row.</summary>
    private readonly UILabel _hudCounters = new(col: 0, row: 2, width: 32, height: 1);

    /// <summary>Health gauge (0-1) right of the "Health:" caption.</summary>
    private readonly UIBar _hudBar = new(col: 11, row: 3, width: 20, height: 1, minValue: 0, maxValue: GameDefaults.PlayerFullHealth) { CurrentValue = GameDefaults.PlayerFullHealth };

    /// <summary>Gear box right of the HUD box: the selected gear's icon and count. The gear ring opens out of it.</summary>
    private readonly UIFrame _hudGearBox = new(col: 37, row: 1, width: 7, height: 4);

    /// <summary>The selected gear's fallback text icon and dimmed count; sprite icons are drawn over its two rows.</summary>
    private readonly UILabel _hudGearLabel = new(col: 38, row: 2, width: 5, height: 2);

    // ---------------------------------------------------------------------------------------
    // Debug overlays (top-right) and debug keys
    // ---------------------------------------------------------------------------------------

    private const double FpsSmoothingFactor = 0.1;

    /// <summary>FPS overlay, toggled by <see cref="InputState.IsFpsToggleKeyDown"/>.</summary>
    private readonly UILabel _fpsLabel = new(col: 0, row: 0, width: 12, height: 1);

    /// <summary>World object-count overlay, toggled by <see cref="InputState.IsObjectCounterToggleKeyDown"/>; sits under the FPS overlay.</summary>
    private readonly UILabel _objectCounterLabel = new(col: 0, row: 1, width: 12, height: 1);

    /// <summary>Names the briefly displayed parallax variant; sits under the object-count overlay.</summary>
    private readonly UILabel _parallaxLabel = new(col: 0, row: 2, width: 12, height: 1);

    private const double ParallaxOverlayDurationSeconds = 1.0;
    private bool _showFpsOverlay;
    private bool _showObjectCounterOverlay;
    private double _parallaxOverlayRemainingSeconds;

    /// <summary>Smoothed frames per second, based on accepted animation-frame timestamps.</summary>
    private double _smoothedFps;
    private double? _previousFpsTimestampMilliseconds;

    // ---------------------------------------------------------------------------------------
    // Edge-detection state for keys that trigger once per press
    // ---------------------------------------------------------------------------------------

    private bool _wasFpsToggleKeyDown;
    private bool _wasObjectCounterToggleKeyDown;
    private bool _wasParallaxCycleKeyDown;
    private bool _wasAction1KeyDown;
    private bool _wasAction2KeyDown;
    private bool _suppressEquipmentAction;
    private bool _wasEscapeKeyDown;
    private bool _wasGearRingKeyDown;
    private readonly EasterEggCode _easterEggCode = new();
    private readonly HashSet<string> _easterEggKeys = [];
    private string? _loadingWorldName;

    // ---------------------------------------------------------------------------------------
    // Startup
    // ---------------------------------------------------------------------------------------

    public async Task StartAsync(string canvasElementId)
    {
        var globalSettingsContent = await assetFileProvider.TryReadTextAsync($"{AssetPathResolver.GlobalRoot}/Settings.ini");
        var globalSettings = IniDocument.Parse(globalSettingsContent ?? string.Empty);
        if (_isStopped)
        {
            return;
        }
        var soundEnabled = !bool.TryParse(globalSettings.TryGetValue("Sound", "Enabled"), out var parsedSoundEnabled) || parsedSoundEnabled;
        var masterVolume = IniValueParser.TryParseDouble(globalSettings.TryGetValue("Sound", "MasterVolume"), out var parsedMasterVolume)
            ? Math.Clamp(parsedMasterVolume, 0.0, 1.0)
            : 1.0;
        await soundPlayer.InitializeAsync(soundEnabled ? masterVolume : 0.0);
        if (_isStopped)
        {
            return;
        }

        var worlds = await WorldCatalog.LoadAllAsync(assetFileProvider);
        ApplyInterfaceColors(await InterfaceColors.LoadAsync(assetFileProvider));
        _completionMedalSprite = await new SpriteLoader(assetFileProvider)
            .LoadAsync("CompletionMedal", ["bronze", "silver", "gold"], worldName: null);

        var presets = KeyBindingsPreset.Load(globalSettings);
        _input.Preset = presets[0];
        var fontFamily = globalSettings.TryGetValue("Render", "FontFamily") ?? RenderConstants.DefaultFontFamily;
        var viewportColumns = IniValueParser.TryParseInt(globalSettings.TryGetValue("Render", "ViewportColumns"), out var parsedColumns)
            ? parsedColumns
            : RenderConstants.DefaultViewportColumns;
        var viewportRows = IniValueParser.TryParseInt(globalSettings.TryGetValue("Render", "ViewportRows"), out var parsedRows)
            ? parsedRows
            : RenderConstants.DefaultViewportRows;
        _camera.ApplySettings(globalSettings, viewportColumns, viewportRows);

        // The font's native pixel size has no default and must be supplied explicitly. These are
        // the final on-screen cell size (already scaled), so a non-uniform value stretches the font.
        if (!IniValueParser.TryParseInt(globalSettings.TryGetValue("Render", "FontWidthPixels"), out var fontWidthPixels))
        {
            throw new InvalidOperationException("Global/Settings.ini is missing a required [Render] FontWidthPixels value.");
        }
        if (!IniValueParser.TryParseInt(globalSettings.TryGetValue("Render", "FontHeightPixels"), out var fontHeightPixels))
        {
            throw new InvalidOperationException("Global/Settings.ini is missing a required [Render] FontHeightPixels value.");
        }
        foreach (var preset in presets)
        {
            if (WorldSelectRenderer.ControlsLines(preset).Max(UIRenderer.GetVisibleLength) > viewportColumns)
            {
                throw new InvalidOperationException($"Controls for preset '{preset.Name}' do not fit the configured viewport width.");
            }
        }

        if (_isStopped)
        {
            return;
        }

        var cellMetrics = await canvasBridge.InitializeAsync(canvasElementId, this, fontFamily, viewportColumns, viewportRows, fontWidthPixels, fontHeightPixels);
        if (_isStopped)
        {
            return;
        }

        ApplyCellMetrics(cellMetrics, viewportColumns, viewportRows);

        // Register the global sounds for the menu; a world's own library replaces them once loaded.
        var globalSounds = await SoundLibrary.LoadAsync(assetFileProvider, null);
        if (_isStopped)
        {
            return;
        }

        await soundPlayer.SetSoundsAsync(globalSounds);
        if (_isStopped)
        {
            return;
        }

        var saved = saveStore is null ? null : await saveStore.LoadAsync();
        if (_isStopped)
        {
            return;
        }
        var visibleSlotCount = WorldSelectRenderer.ComputeVisibleSlotCount(_viewportWidthCells, worlds.Count);
        var worldSelect = new WorldSelectScreen(worlds, visibleSlotCount, presets);
        if (saved is not null)
        {
            worldSelect.RestoreProgress(saved.Worlds);
            if (!worldSelect.SelectPreset(saved.PresetId))
            {
                Console.Error.WriteLine($"Saved control preset '{saved.PresetId}' is unavailable; using the configured default.");
            }
            var restoredColors = _colors.FindForeground(saved.InterfaceColor);
            if (restoredColors is null)
            {
                Console.Error.WriteLine($"Saved interface color '{saved.InterfaceColor}' is unavailable; using the configured default.");
            }
            else
            {
                ApplyInterfaceColors(restoredColors);
            }
        }
        _input.Preset = worldSelect.SelectedPreset;
        _savedPresetId = saved?.PresetId ?? worldSelect.SelectedPreset.Id;
        _savedColorName = saved?.InterfaceColor ?? _colors.ForegroundName;
        _touchLayout = saved?.TouchLayout ?? TouchLayout.Left;
        _worldSelect = worldSelect;
        _mode = GameMode.WorldSelecting;
        await canvasBridge.ConfigureTouchControlsAsync(_input.Preset, _touchLayout);
    }

    /// <summary>Stores the interface colors and applies them to the fixed HUD/overlay widgets.</summary>
    private void ApplyInterfaceColors(InterfaceColors colors)
    {
        _colors = colors;
        GlyphBuilder.DefaultForeColor = colors.Interface.Normal;

        _hudBox.ForeColor = colors.Interface.Normal;
        _hudText.ForeColor = colors.Interface.Normal;
        _hudText.HighlightColor = colors.Interface.Dark;
        _hudCounters.ForeColor = colors.Interface.Normal;
        _hudCounters.HighlightColor = colors.Interface.Dark;
        _hudBar.ForeColor = colors.Interface.Normal;
        _hudGearBox.ForeColor = colors.Interface.Normal;
        _hudGearLabel.ForeColor = colors.Interface.Normal;
        _hudGearLabel.HighlightColor = colors.Interface.Dark;
        _fpsLabel.ForeColor = colors.Interface.Normal;
        _objectCounterLabel.ForeColor = colors.Interface.Normal;
        _parallaxLabel.ForeColor = colors.Interface.Normal;
    }

    private void ApplyCellMetrics(CellMetrics cellMetrics, int viewportColumns, int viewportRows)
    {
        // Fall back to the previous/default cell size if the browser reports an invalid one.
        var width = cellMetrics.CellWidthPixels;
        var height = cellMetrics.CellHeightPixels;

        if (!double.IsFinite(width) || width <= 0)
        {
            width = _renderer.CellWidthPixels > 0 ? _renderer.CellWidthPixels : RenderConstants.DefaultCellWidthPixels;
        }
        if (!double.IsFinite(height) || height <= 0)
        {
            height = _renderer.CellHeightPixels > 0 ? _renderer.CellHeightPixels : RenderConstants.DefaultCellHeightPixels;
        }

        _renderer.CellWidthPixels = width;
        _renderer.CellHeightPixels = height;

        // The viewport is always exactly viewportColumns x viewportRows cells.
        _viewportWidthCells = viewportColumns;
        _viewportHeightCells = viewportRows;
        _viewportWidthPixels = (int)Math.Round(viewportColumns * _renderer.CellWidthPixels);
        _viewportHeightPixels = (int)Math.Round(viewportRows * _renderer.CellHeightPixels);
    }

    /// <summary>
    /// Marks the loop as stopped: frame processing, startup and world loading check this after each
    /// await and return without touching the browser adapters again. Called by the page before it
    /// disposes those adapters. A JS call already in flight at that moment may still complete or
    /// fault; nothing new is started.
    /// </summary>
    public void Stop() => _isStopped = true;

    // ---------------------------------------------------------------------------------------
    // JS entry points
    // ---------------------------------------------------------------------------------------

    [JSInvokable]
    public void OnKeyDown(string code, string? key = null, bool repeat = false)
    {
        if (_easterEggKeys.Contains(code))
        {
            return;
        }
        if (_mode == GameMode.WorldSelecting && _worldSelect is not null && _worldSelect.IsIntroComplete && !repeat
            && _easterEggCode.WorldName is null && _easterEggCode.HandleKey(key ?? code))
        {
            _easterEggKeys.Add(code);
            if (_input.IsMenuDirectionKey(code))
            {
                _input.KeyDown(code);
            }
            return;
        }
        _input.KeyDown(code, key);
    }

    [JSInvokable]
    public void OnKeyUp(string code)
    {
        _easterEggKeys.Remove(code);
        _input.KeyUp(code);
    }

    [JSInvokable]
    public async Task ToggleTouchLayout()
    {
        if (_isStopped)
        {
            return;
        }
        _touchLayout = _touchLayout == TouchLayout.Left ? TouchLayout.Right : TouchLayout.Left;
        await canvasBridge.ConfigureTouchControlsAsync(_input.Preset, _touchLayout);
        if (!_isStopped)
        {
            await SaveProgressAsync();
        }
    }

    [JSInvokable]
    public async Task OnFrame(double deltaSeconds, double timestampMilliseconds)
    {
        if (_isProcessingFrame || _isStopped)
        {
            return;
        }

        // The JS frame loop starts inside canvasBridge.InitializeAsync, before StartAsync has
        // finished (sound setup, world-select screen); skip frames until startup completes.
        if (_worldSelect is null)
        {
            return;
        }

        _isProcessingFrame = true;
        try
        {
            // Clamp delta to avoid huge jumps after tab switches, etc.
            deltaSeconds = Math.Clamp(deltaSeconds, 0, GameDefaults.MaxFrameDeltaSeconds);
            UpdateOverlayToggles(deltaSeconds);
            UpdateSmoothedFps(timestampMilliseconds);

            switch (_mode)
            {
                case GameMode.WorldSelecting:
                    await OnWorldSelectingFrameAsync(deltaSeconds);
                    break;
                case GameMode.LoadingWorld:
                    await OnLoadingWorldFrameAsync();
                    break;
                case GameMode.Playing:
                    await OnPlayingFrameAsync(deltaSeconds);
                    break;
                case GameMode.WorldComplete:
                case GameMode.GameOver:
                case GameMode.TimeUp:
                    await OnEndScreenFrameAsync(deltaSeconds);
                    break;
                case GameMode.ConfirmExit:
                    await OnConfirmExitFrameAsync(deltaSeconds);
                    break;
                case GameMode.GearRing:
                    await OnGearRingFrameAsync(deltaSeconds);
                    break;
            }
        }
        finally
        {
            _isProcessingFrame = false;
        }
    }

    private void UpdateOverlayToggles(double deltaSeconds)
    {
        _parallaxOverlayRemainingSeconds = Math.Max(0, _parallaxOverlayRemainingSeconds - deltaSeconds);

        var fpsToggleKeyDown = _input.IsFpsToggleKeyDown;
        if (fpsToggleKeyDown && !_wasFpsToggleKeyDown)
        {
            _showFpsOverlay = !_showFpsOverlay;
        }
        _wasFpsToggleKeyDown = fpsToggleKeyDown;

        var objectCounterToggleKeyDown = _input.IsObjectCounterToggleKeyDown;
        if (objectCounterToggleKeyDown && !_wasObjectCounterToggleKeyDown)
        {
            _showObjectCounterOverlay = !_showObjectCounterOverlay;
        }
        _wasObjectCounterToggleKeyDown = objectCounterToggleKeyDown;

        var parallaxCycleKeyDown = _input.IsParallaxCycleKeyDown;
        if (parallaxCycleKeyDown && !_wasParallaxCycleKeyDown && _mode == GameMode.Playing)
        {
            _world.CycleParallax();
            _parallaxOverlayRemainingSeconds = ParallaxOverlayDurationSeconds;
        }
        _wasParallaxCycleKeyDown = parallaxCycleKeyDown;
    }

    private void UpdateSmoothedFps(double timestampMilliseconds)
    {
        var previousTimestamp = _previousFpsTimestampMilliseconds;
        _previousFpsTimestampMilliseconds = timestampMilliseconds;
        if (previousTimestamp is null || timestampMilliseconds <= previousTimestamp.Value)
        {
            return;
        }

        var instantaneousFps = 1000.0 / (timestampMilliseconds - previousTimestamp.Value);
        _smoothedFps = _smoothedFps <= 0
            ? instantaneousFps
            : _smoothedFps + (instantaneousFps - _smoothedFps) * FpsSmoothingFactor;
    }

    // ---------------------------------------------------------------------------------------
    // World selection and loading frames
    // ---------------------------------------------------------------------------------------

    /// <summary>Handles the world-selection screen: moves the highlight and starts loading the chosen world on confirm.</summary>
    private async Task OnWorldSelectingFrameAsync(double deltaSeconds)
    {
        var previousSelectedIndex = _worldSelect.SelectedIndex;
        var previousPresetIndex = _worldSelect.SelectedPresetIndex;
        _worldSelect.Update(_input, deltaSeconds);

        if (_worldSelect.ColorCycleDirection != 0)
        {
            ApplyInterfaceColors(_colors.CycleForeground(_worldSelect.ColorCycleDirection));
            _savedColorName = _colors.ForegroundName;
        }
        if (_worldSelect.SelectedPresetIndex != previousPresetIndex)
        {
            _savedPresetId = _worldSelect.SelectedPreset.Id;
            await canvasBridge.ConfigureTouchControlsAsync(_input.Preset, _touchLayout);
            if (_isStopped)
            {
                return;
            }
        }
        if (_worldSelect.ColorCycleDirection != 0 || _worldSelect.SelectedPresetIndex != previousPresetIndex)
        {
            await SaveProgressAsync();
            if (_isStopped)
            {
                return;
            }
        }
        if (_worldSelect.SelectedIndex != previousSelectedIndex || _worldSelect.SelectedPresetIndex != previousPresetIndex
            || _worldSelect.ColorCycleDirection != 0)
        {
            soundPlayer.Play(MenuMoveSoundName);
        }
        if (_worldSelect.Confirmed || _easterEggCode.WorldName is not null)
        {
            soundPlayer.Play(MenuSelectSoundName);
            _loadingWorldName = _easterEggCode.WorldName ?? _worldSelect.SelectedWorld.WorldName;
            _easterEggCode.Reset();

            // Start the load without awaiting it, so frames keep being drawn while it runs.
            _mode = GameMode.LoadingWorld;
            _loadingBar = WorldLoadingRenderer.CreateLoadingBar(_colors, _viewportWidthCells, _viewportHeightCells, World2D.LoadStepCount);
            _loadWorldTask = LoadWorldAsync(_loadingWorldName);

            await OnLoadingWorldFrameAsync();
            return;
        }

        var glyphs = WorldSelectRenderer.BuildFrame(
            _worldSelect, _colors, _viewportWidthCells, _viewportHeightCells,
            _renderer.CellWidthPixels, _renderer.CellHeightPixels);
        await DrawAsync(glyphs);
    }

    private async Task LoadWorldAsync(string worldName)
    {
        var progress = new Progress<double>(stepsCompleted =>
        {
            _loadingBar?.CurrentValue = stepsCompleted;
        });
        var world = await World2D.LoadAsync(assetFileProvider, worldName, progress);
        if (_isStopped)
        {
            return;
        }

        _world = world;
        _worldTimer = world.Timer;
        _lastTimerWarningStep = -1;
        _sessionWorlds.Clear();
        _sessionWorlds[0] = world;
        await soundPlayer.SetSoundsAsync(_world.Sounds);
        if (_isStopped)
        {
            return;
        }

        ResetForNewActiveWorld();
    }

    /// <summary>
    /// Clears everything the systems carry between frames, which belongs to the previous active world,
    /// and snaps the camera to the new one. Time spent loading is not gameplay time.
    /// </summary>
    private void ResetForNewActiveWorld()
    {
        _physicsAccumulatorSeconds = 0;
        _pendingTransitionElapsedSeconds = 0;

        // State the systems carry between frames belongs to the previous world. Keys still held
        // from the menu seed the edge history, so they do not count as fresh presses in the first frame.
        _physics.Reset(_input);
        _collision.Reset();
        _collision.ArmPortals(_world);
        _animation.Reset();
        _wasAction1KeyDown = _input.IsAction1KeyDown;
        _wasAction2KeyDown = _input.IsAction2KeyDown;
        _suppressEquipmentAction = _input.IsAction1KeyDown;

        var cameraBounds = _world.CameraTarget.PhysicalBounds;
        _camera.SnapTo(
            new Vector2D(cameraBounds.X, cameraBounds.Y),
            new Vector2D(cameraBounds.Width, cameraBounds.Height),
            _world.WidthCells,
            _world.HeightCells,
            _viewportWidthCells,
            _viewportHeightCells);
    }

    /// <summary>
    /// Carries out <see cref="PendingTransition.EnterWorld"/>: moves the player, with the progress they carry,
    /// to the entered portal's target world (loading it on first use). A target that fails to load is logged and
    /// play simply continues in the current world.
    /// </summary>
    private async Task EnterPortalTargetAsync()
    {
        var source = _world;
        var portal = source.PendingPortal!;
        source.PendingTransition = PendingTransition.None;
        source.PendingPortal = null;

        try
        {
            if (!_sessionWorlds.TryGetValue(portal.TargetWorld, out var target))
            {
                target = await World2D.LoadAsync(assetFileProvider, source.WorldName, subWorld: portal.TargetWorld);
                if (_isStopped)
                {
                    return;
                }

                _sessionWorlds[portal.TargetWorld] = target;
            }

            target.Player.CarryOverFrom(source.Player);
            target.EnterAt(portal.TargetEntry);
            target.Player.Wake();
            InteractionHandler.OnPortalArrived(target, target.Player);
            _world = target;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Failed to enter world {portal.TargetWorld} of '{source.WorldName}': {ex}");
            return;
        }

        ResetForNewActiveWorld();
    }

    /// <summary>Draws the selection screen with the loading bar, and switches to <see cref="GameMode.Playing"/> once the load completes.</summary>
    private async Task OnLoadingWorldFrameAsync()
    {
        if (_loadingBar is null || _loadWorldTask is null)
        {
            return;
        }

        var glyphs = WorldLoadingRenderer.BuildLoadingFrame(
            _worldSelect, _colors, _loadingBar, _viewportWidthCells, _viewportHeightCells,
            _renderer.CellWidthPixels, _renderer.CellHeightPixels);
        await DrawAsync(glyphs);

        if (_loadWorldTask.IsCompleted)
        {
            try
            {
                await _loadWorldTask;
                _mode = GameMode.Playing;
            }
            catch (Exception ex)
            {
                // No error screen exists; log to the browser console and return to world selection.
                Console.Error.WriteLine($"Failed to load world '{_loadingWorldName}': {ex}");
                _mode = GameMode.WorldSelecting;
                _worldSelect.ResetConfirmation(_input);
            }
            finally
            {
                _loadingWorldName = null;
                _loadingBar = null;
                _loadWorldTask = null;
            }
        }
    }

    // ---------------------------------------------------------------------------------------
    // Playing frame
    // ---------------------------------------------------------------------------------------

    private async Task OnPlayingFrameAsync(double deltaSeconds)
    {
        // Escape asks for confirmation before abandoning the world.
        var escapeDown = _input.IsEscapeKeyDown;
        if (escapeDown && !_wasEscapeKeyDown)
        {
            _wasEscapeKeyDown = true;
            _mode = GameMode.ConfirmExit;
            _endScreenKeysReleased = false;
            _endScreenElapsedSeconds = 0;
            soundPlayer.Play(ConfirmExitWooshSoundName);
            return;
        }
        _wasEscapeKeyDown = escapeDown;

        // Holding the gear ring key pauses play and opens the gear ring; releasing it picks the highlighted gear.
        var gearRingKeyDown = _input.IsGearRingKeyDown;
        if (_world.ShowHud && _world.Player.Sprite is not null && gearRingKeyDown && !_wasGearRingKeyDown
            && _world.PendingTransition == PendingTransition.None
            && _world.Player.Gear.Count > 0)
        {
            _wasGearRingKeyDown = true;
            _world.Player.IsEquipmentActive = false;
            _gearRing.Open(_world.Player.Gear, _world.Player.SelectedGear, _input);
            _mode = GameMode.GearRing;
            soundPlayer.Play(GearRingOpenSoundName);
            return;
        }
        _wasGearRingKeyDown = gearRingKeyDown;

        if (_world.PendingTransition != PendingTransition.WorldEnd && _worldTimer is { } timer)
        {
            timer.Advance(deltaSeconds);
            if (timer.IsExpired)
            {
                _world.PendingTransition = PendingTransition.None;
                _world.PendingPortal = null;
                OpenEndScreen(GameMode.TimeUp);
                await SaveProgressAsync();
                if (!_isStopped)
                {
                    await OnEndScreenFrameAsync(0);
                }
                return;
            }
            if (timer.RemainingSeconds <= TimerWarningSeconds)
            {
                var warningStep = (int)Math.Floor((TimerWarningSeconds - timer.RemainingSeconds) * 2);
                if (warningStep > _lastTimerWarningStep)
                {
                    _lastTimerWarningStep = warningStep;
                    soundPlayer.Play(warningStep % 2 == 0 ? TimerTickSoundName : TimerTockSoundName);
                }
            }
        }

        var action2KeyDown = _input.IsAction2KeyDown;
        if (_world.Player.Sprite is not null && action2KeyDown && !_wasAction2KeyDown && _world.PendingTransition == PendingTransition.None)
        {
            _world.TryDropContainer();
        }
        _wasAction2KeyDown = action2KeyDown;
        if (_world.Player.Sprite is not null)
        {
            HandleActionKeys();
        }
        if (_world.PendingTransition == PendingTransition.None)
        {
            RunFixedPhysicsSteps(deltaSeconds);
        }
        PlayQueuedSounds();

        if (_world.PendingTransition == PendingTransition.EnterWorld)
        {
            // Physics stays frozen while the player's portal effect and the sound play; with no effect there is no wait.
            _pendingTransitionElapsedSeconds += deltaSeconds;
            if (_world.Player.PortalEnteredEffectClipName is null || _pendingTransitionElapsedSeconds >= GameDefaults.PortalTransitionSeconds)
            {
                _pendingTransitionElapsedSeconds = 0;
                await EnterPortalTargetAsync();
                return;
            }
        }
        else if (_world.PendingTransition != PendingTransition.None && AdvancePendingTransition(deltaSeconds))
        {
            await SaveProgressAsync();
            return;
        }

        _animation.Update(_world, deltaSeconds);
        PlayQueuedSounds();

        var cameraBounds = _world.CameraTarget.PhysicalBounds;
        _camera.Follow(
            new Vector2D(cameraBounds.X, cameraBounds.Y),
            new Vector2D(cameraBounds.Width, cameraBounds.Height),
            _world.WidthCells,
            _world.HeightCells,
            _viewportWidthCells,
            _viewportHeightCells,
            deltaSeconds);

        var glyphs = _renderer.BuildFrame(_world, _camera, _viewportWidthCells, _viewportHeightCells);
        var worldGlyphCount = glyphs.Count;
        var backdrop = new LightingFrame();
        AddHud(glyphs, backdrop);
        AddDebugOverlays(glyphs, backdrop);
        await DrawWorldAsync(glyphs, worldGlyphCount, backdrop);
    }

    /// <summary>
    /// Counts down the pending transition set by <see cref="CollisionSystem"/> (physics is frozen
    /// meanwhile, effects keep animating). Once <see cref="GameDefaults.PendingTransitionSeconds"/> have passed,
    /// carries it out: a world end opens the world-complete screen, a death respawns the player or,
    /// with no lives left, opens the game-over screen. Returns whether the mode changed, so the
    /// caller skips the rest of this playing frame.
    /// </summary>
    private bool AdvancePendingTransition(double deltaSeconds)
    {
        _pendingTransitionElapsedSeconds += deltaSeconds;
        if (_world.PendingTransition == PendingTransition.Arrive)
        {
            if (_pendingTransitionElapsedSeconds >= GameDefaults.PortalTransitionSeconds)
            {
                _world.PendingTransition = PendingTransition.None;
                _pendingTransitionElapsedSeconds = 0;
            }

            return false;
        }

        if (_pendingTransitionElapsedSeconds < GameDefaults.PendingTransitionSeconds)
        {
            return false;
        }

        var transition = _world.PendingTransition;
        _world.PendingTransition = PendingTransition.None;
        _pendingTransitionElapsedSeconds = 0;

        if (transition == PendingTransition.Death && _world.Player.Lives > 0)
        {
            _world.Respawn();
            return false;
        }

        OpenEndScreen(transition == PendingTransition.WorldEnd ? GameMode.WorldComplete : GameMode.GameOver);
        return true;
    }

    private Task SaveProgressAsync() => saveStore is null
        ? Task.CompletedTask
        : saveStore.SaveAsync(new GameSaveData(_savedColorName ?? _colors.ForegroundName,
            _savedPresetId ?? _worldSelect.SelectedPreset.Id, _worldSelect.SnapshotProgress()) { TouchLayout = _touchLayout });

    private void OpenEndScreen(GameMode mode)
    {
        var completed = mode == GameMode.WorldComplete;
        var medal = completed ? _world.GetCompletionRating(_world.Player.Score) : WorldCompletionRating.None;
        _highScoreImproved = _worldSelect.RecordRun(_world.WorldName, _world.Player.Score, completed, medal);
        _mode = mode;
        _endScreenKeysReleased = false;
        _endScreenElapsedSeconds = 0;
        StartCompletionMedalAnimation();
        soundPlayer.Play(_mode == GameMode.WorldComplete ? WorldCompleteWooshSoundName : GameOverWooshSoundName);
    }

    /// <summary>
    /// Handles the once-per-press Action1 key: operates a switch, opens a key gate, uses selected
    /// healing gear, toggles a selected light, or throws selected gear, in that priority order.
    /// </summary>
    private void HandleActionKeys()
    {
        var actionKeyDown = _input.IsAction1KeyDown;
        if (!actionKeyDown)
        {
            _suppressEquipmentAction = false;
        }
        if (actionKeyDown && !_wasAction1KeyDown
            && (_world.TryOperateSwitch()
                || _world.TryOperateGate()
                || InteractionHandler.TryUseHealing(_world)
                || _world.TryToggleLight()
                || _world.TryThrow()))
        {
            _suppressEquipmentAction = true;
            _world.ApplyPendingRemovals();
        }
        _wasAction1KeyDown = actionKeyDown;
    }

    /// <summary>
    /// Runs Physics and Collision in identically sized fixed steps, carrying any remainder to the
    /// next frame. Pending removals are applied after every step.
    /// </summary>
    private void RunFixedPhysicsSteps(double deltaSeconds)
    {
        _physicsAccumulatorSeconds += deltaSeconds;
        while (_physicsAccumulatorSeconds >= PhysicsConstants.FixedPhysicsStepSeconds)
        {
            // Split fast steps using estimated travel, subject to the substep cap. This reduces
            // tunneling risk but cannot guarantee the target travel limit or prevent all tunneling.
            var substeps = CountSubsteps();
            var substepSeconds = PhysicsConstants.FixedPhysicsStepSeconds / substeps;
            for (var i = 0; i < substeps; i++)
            {
                _physics.Step(_world, _input, substepSeconds, allowEquipmentAction: !_suppressEquipmentAction);
                _collision.Resolve(_world, substepSeconds);
                _world.ApplyPendingRemovals();
            }
            _physicsAccumulatorSeconds -= PhysicsConstants.FixedPhysicsStepSeconds;
        }
    }

    /// <summary>
    /// Substeps needed this fixed step: the fastest moving body's travel in one step (estimated
    /// from its current velocity plus one step of gravity) divided by
    /// <see cref="PhysicsConstants.MaxStepTravelCells"/>, capped at
    /// <see cref="PhysicsConstants.MaxSubsteps"/>.
    /// </summary>
    private int CountSubsteps()
    {
        var gravityGain = Math.Abs(_world.Gravity) * PhysicsConstants.FixedPhysicsStepSeconds;
        var maxSpeed = 0.0;
        foreach (var body in _world.Objects)
        {
            if (body is IPhysicsBody movingBody && body.IsDynamic)
            {
                var speed = Math.Max(Math.Abs(movingBody.Velocity.X), Math.Abs(movingBody.Velocity.Y) + gravityGain);
                maxSpeed = Math.Max(maxSpeed, speed);
            }
        }

        var travel = maxSpeed * PhysicsConstants.FixedPhysicsStepSeconds;
        return Math.Clamp((int)Math.Ceiling(travel / PhysicsConstants.MaxStepTravelCells), 1, PhysicsConstants.MaxSubsteps);
    }

    /// <summary>Forwards every sound queued on the world this frame to the sound player.</summary>
    private void PlayQueuedSounds()
    {
        foreach (var soundName in _world.DrainPendingSounds())
        {
            soundPlayer.Play(soundName);
        }
    }

    /// <summary>Adds the optional world timer and the player's lives, rings, score, health and selected gear.</summary>
    private void AddHud(List<Glyph> glyphs, LightingFrame backdrop)
    {
        if (!_world.ShowHud)
        {
            return;
        }

        var cellWidth = _renderer.CellWidthPixels;
        var cellHeight = _renderer.CellHeightPixels;
        _worldTimerRenderer.AddTimer(glyphs, backdrop, _worldTimer,
            _viewportWidthCells, _colors.Interface, _world.InterfaceBackdrop, cellWidth, cellHeight);
        if (_world.Player.Sprite is null)
        {
            return;
        }

        UIRenderer.AddBackdrop(backdrop, _hudBox.Col, _hudBox.Row, _hudBox.Width, _hudBox.Height,
            _world.InterfaceBackdrop, cellWidth, cellHeight);
        UIRenderer.AddFrame(glyphs, _hudBox, cellWidth, cellHeight);

        var player = _world.Player;
        var lives = $"{player.Lives,3}";
        // Reuse the active reward effect's tint and timing without a separate HUD timer.
        EffectInstance2D? extraLifeEffect = null;
        for (var index = _world.Objects.Count - 1; index >= 0; index--)
        {
            if (_world.Objects[index] is EffectInstance2D { IsExtraLifeReward: true, IsExpiredAndShouldBeRemoved: false } effect
                && effect.FollowTarget == player)
            {
                extraLifeEffect = effect;
                break;
            }
        }
        _hudText.HighlightColor = extraLifeEffect?.CurrentTintColor is { } tint
            ? _world.Palette.TryGetColor(tint) ?? _colors.Interface.Dark
            : _colors.Interface.Dark;
        _hudText.Lines.Clear();
        _hudText.Lines.Add($"Lives:{{{lives}}}");
        _hudText.Lines.Add("Health:");
        UIRenderer.AddLabel(glyphs, _hudText, cellWidth, cellHeight);

        var livesWidth = Math.Min("Lives:".Length + lives.Length, _hudText.Width);
        _hudCounters.Col = _hudText.Col + livesWidth;
        _hudCounters.Width = _hudText.Width - livesWidth;
        _hudCounters.Lines.Clear();
        _hudCounters.Lines.Add($"  Rings:{{{player.Rings,3}}}  Score:{{{player.Score,3}}}");
        UIRenderer.AddLabel(glyphs, _hudCounters, cellWidth, cellHeight);

        _hudBar.CurrentValue = _world.Player.Health;
        UIRenderer.AddBar(glyphs, _hudBar, cellWidth, cellHeight);

        if (_world.Player.SelectedGear is { } selectedGear)
        {
            UIRenderer.AddBackdrop(backdrop, _hudGearBox.Col, _hudGearBox.Row, _hudGearBox.Width, _hudGearBox.Height,
                _world.InterfaceBackdrop, cellWidth, cellHeight);
            UIRenderer.AddFrame(glyphs, _hudGearBox, cellWidth, cellHeight);

            var icon = CenterIn(selectedGear.Icon, _hudGearLabel.Width);
            _hudGearLabel.Lines.Clear();
            _hudGearLabel.Lines.Add(selectedGear.IconFrame is null
                ? selectedGear.Count > 0 ? icon : "{" + icon + "}"
                : string.Empty);
            var amount = UIRenderer.FormatGearResource(selectedGear) ?? "x" + selectedGear.Count;
            _hudGearLabel.Lines.Add("{" + CenterIn(amount, _hudGearLabel.Width) + "}");
            UIRenderer.AddLabel(glyphs, _hudGearLabel, cellWidth, cellHeight);
            if (selectedGear.IconFrame is { } iconFrame)
            {
                UIRenderer.AddMonochromeIcon(
                    glyphs, iconFrame, selectedGear.IconEmptyChar,
                    _hudGearLabel.Col, _hudGearLabel.Row - 1, _hudGearLabel.Width, _hudGearLabel.Height,
                    _colors.Interface.Normal, _colors.Background, null,
                    cellWidth, cellHeight);
            }
        }
    }

    /// <summary>Pads <paramref name="text"/> on both sides to <paramref name="width"/>, centered (an odd spare cell goes right).</summary>
    private static string CenterIn(string text, int width) => text.PadLeft((width + text.Length) / 2).PadRight(width);

    /// <summary>Adds the FPS, object-count and parallax-variant overlays, right-aligned to the top-right corner.</summary>
    private void AddDebugOverlays(List<Glyph> glyphs, LightingFrame backdrop)
    {
        var firstRow = _world.ShowHud && _worldTimer is not null ? 5 : 0;
        _fpsLabel.Row = firstRow;
        _objectCounterLabel.Row = firstRow + 1;
        _parallaxLabel.Row = firstRow + 2;
        if (_showFpsOverlay)
        {
            var fpsText = $"{_smoothedFps:F0} FPS";
            _fpsLabel.Col = _viewportWidthCells - fpsText.Length;
            UIRenderer.AddBackdrop(backdrop, _fpsLabel.Col, _fpsLabel.Row, fpsText.Length, 1,
                _world.InterfaceBackdrop, _renderer.CellWidthPixels, _renderer.CellHeightPixels);
            _fpsLabel.Lines.Clear();
            _fpsLabel.Lines.Add(fpsText);
            UIRenderer.AddLabel(glyphs, _fpsLabel, _renderer.CellWidthPixels, _renderer.CellHeightPixels);
        }

        if (_showObjectCounterOverlay)
        {
            var objectCountText = $"{_world.Objects.Count} Obj";
            _objectCounterLabel.Col = _viewportWidthCells - objectCountText.Length;
            UIRenderer.AddBackdrop(backdrop, _objectCounterLabel.Col, _objectCounterLabel.Row, objectCountText.Length, 1,
                _world.InterfaceBackdrop, _renderer.CellWidthPixels, _renderer.CellHeightPixels);
            _objectCounterLabel.Lines.Clear();
            _objectCounterLabel.Lines.Add(objectCountText);
            UIRenderer.AddLabel(glyphs, _objectCounterLabel, _renderer.CellWidthPixels, _renderer.CellHeightPixels);
        }

        if (_parallaxOverlayRemainingSeconds > 0 && _world.Parallax is { } parallax)
        {
            var parallaxText = parallax.Clip;
            _parallaxLabel.Col = _viewportWidthCells - parallaxText.Length;
            UIRenderer.AddBackdrop(backdrop, _parallaxLabel.Col, _parallaxLabel.Row, parallaxText.Length, 1,
                _world.InterfaceBackdrop, _renderer.CellWidthPixels, _renderer.CellHeightPixels);
            _parallaxLabel.Lines.Clear();
            _parallaxLabel.Lines.Add(parallaxText);
            UIRenderer.AddLabel(glyphs, _parallaxLabel, _renderer.CellWidthPixels, _renderer.CellHeightPixels);
        }
    }

    // ---------------------------------------------------------------------------------------
    // End screen frame (world complete / game over)
    // ---------------------------------------------------------------------------------------

    /// <summary>Shows the frozen last frame with a ripple-animated message box until a confirm key press, then returns to world selection.</summary>
    private async Task OnEndScreenFrameAsync(double deltaSeconds)
    {
        _endScreenElapsedSeconds += deltaSeconds;
        AdvanceCompletionMedalAnimation(deltaSeconds);
        if (_endScreenElapsedSeconds >= EndScreenDismissDelaySeconds)
        {
            var confirmPressed = _input.IsConfirmKeyDown;
            if (!confirmPressed)
            {
                _endScreenKeysReleased = true;
            }
            else if (_endScreenKeysReleased)
            {
                _worldSelect.ResetConfirmation(_input);
                _mode = GameMode.WorldSelecting;
                return;
            }
        }

        await DrawEndScreenAsync();
    }

    /// <summary>
    /// Draws the frozen frame with the exit prompt. A confirm press returns to world selection
    /// without recording the run; a fresh Escape press cancels and resumes play.
    /// </summary>
    private async Task OnConfirmExitFrameAsync(double deltaSeconds)
    {
        _endScreenElapsedSeconds += deltaSeconds;

        var escapeDown = _input.IsEscapeKeyDown;
        if (escapeDown && !_wasEscapeKeyDown)
        {
            _wasEscapeKeyDown = true;
            _mode = GameMode.Playing;
            return;
        }
        _wasEscapeKeyDown = escapeDown;

        var confirmPressed = _input.IsConfirmKeyDown;
        if (!confirmPressed)
        {
            _endScreenKeysReleased = true;
        }
        else if (_endScreenKeysReleased)
        {
            _worldSelect.ResetConfirmation(_input);
            _mode = GameMode.WorldSelecting;
            return;
        }

        await DrawEndScreenAsync();
    }

    private Task DrawEndScreenAsync()
    {
        var glyphs = _renderer.BuildFrame(_world, _camera, _viewportWidthCells, _viewportHeightCells);
        var worldGlyphCount = glyphs.Count;
        var backdrop = new LightingFrame();
        AddHud(glyphs, backdrop);
        AddEndScreenMessage(glyphs, backdrop);
        return DrawWorldAsync(glyphs, worldGlyphCount, backdrop);
    }

    /// <summary>
    /// Draws the frozen frame with the gear ring on top. Releasing the gear ring key selects the
    /// highlighted gear as the ring starts closing (so the gear box already shows it as the ring
    /// shrinks back into it); once closed, play resumes. Keys still held from the ring don't act
    /// again in play: a cancelling Escape doesn't ask to exit, and a held Action1 doesn't use or
    /// throw the selected gear.
    /// </summary>
    private async Task OnGearRingFrameAsync(double deltaSeconds)
    {
        var previousIndex = _gearRing.SelectedIndex;
        var wasClosing = _gearRing.IsClosing;
        _gearRing.Update(_input, deltaSeconds);

        if (_gearRing.SelectedIndex != previousIndex)
        {
            soundPlayer.Play(MenuMoveSoundName);
        }

        if (_gearRing.IsClosing && !wasClosing)
        {
            var accepted = !_gearRing.Confirmed || _world.Player.TrySelectGear(_gearRing.SelectedSlot);
            soundPlayer.Play(accepted ? GearRingCloseSoundName : CannotEquipSoundName);
        }

        if (_gearRing.IsClosed)
        {
            _wasAction1KeyDown = _input.IsAction1KeyDown;
            _wasAction2KeyDown = _input.IsAction2KeyDown;
            _suppressEquipmentAction = _input.IsAction1KeyDown;
            _wasEscapeKeyDown = _input.IsEscapeKeyDown;
            _wasGearRingKeyDown = _input.IsGearRingKeyDown;
            _mode = GameMode.Playing;
            return;
        }

        var glyphs = _renderer.BuildFrame(_world, _camera, _viewportWidthCells, _viewportHeightCells);
        var worldGlyphCount = glyphs.Count;
        var backdrop = new LightingFrame();
        AddHud(glyphs, backdrop);
        _gearRingRenderer.AddRing(
            glyphs, _gearRing,
            originCol: _hudGearBox.Col + (_hudGearBox.Width / 2),
            originRow: _hudGearBox.Row + (_hudGearBox.Height / 2),
            _colors.Interface.Dark, _colors.Interface.Normal, _colors.Interface.Light,
            _colors.Interface.Normal, _colors.Background, backColor: null,
            _viewportWidthCells, _viewportHeightCells, _renderer.CellWidthPixels, _renderer.CellHeightPixels,
            backdrop, _world.InterfaceBackdrop);
        await DrawWorldAsync(glyphs, worldGlyphCount, backdrop);
    }

    /// <summary>
    /// Picks the end screen's message and tint for the current mode, including the completed world's
    /// earned medal sprite, and draws it via <see cref="EndScreenRenderer"/> on top of the world.
    /// </summary>
    private void AddEndScreenMessage(List<Glyph> glyphs, LightingFrame backdrop)
    {
        var isWorldComplete = _mode == GameMode.WorldComplete;
        var isConfirmExit = _mode == GameMode.ConfirmExit;
        IReadOnlyList<string> lines;
        var rating = WorldCompletionRating.None;
        if (isWorldComplete)
        {
            rating = _world.GetCompletionRating(_world.Player.Score);
            lines = ["World Complete!"];
        }
        else
        {
            lines = [isConfirmExit ? "Exit Game?" : _mode == GameMode.TimeUp ? "Time's Up!" : "Game Over!"];
        }

        SpriteFrame? medalFrame = null;
        if (rating != WorldCompletionRating.None)
        {
            var clip = _completionMedalClip
                ?? throw new InvalidOperationException("A completed world with a medal rating has no active medal sprite clip.");
            medalFrame = clip.Frames[_completionMedalAnimator.FrameIndex];
        }

        var tints = _mode switch
        {
            GameMode.WorldComplete => _colors.Green,
            GameMode.ConfirmExit => _colors.Amber,
            GameMode.TimeUp => _colors.Blue,
            _ => _colors.Red
        };
        _endScreenRenderer.AddMessage(
            glyphs, lines, tints.Dark, tints.Normal, tints.Light, backColor: null, _endScreenElapsedSeconds,
            _viewportWidthCells, _viewportHeightCells, _renderer.CellWidthPixels, _renderer.CellHeightPixels,
            backdrop, _world.InterfaceBackdrop,
            medalFrame is null ? null : _completionMedalSprite, medalFrame, medalFrame is null ? null : _world.Palette,
            footer: !isConfirmExit && _highScoreImproved ? "High score improved!" : null);
    }

    private void StartCompletionMedalAnimation()
    {
        _completionMedalClip = null;
        if (_mode != GameMode.WorldComplete)
        {
            return;
        }

        var rating = _world.GetCompletionRating(_world.Player.Score);
        if (rating == WorldCompletionRating.None)
        {
            return;
        }

        var clip = _completionMedalSprite.GetClip(rating.ToString().ToLowerInvariant());
        _completionMedalClip = clip;
        _completionMedalAnimator.Start(clip.DefaultFrame, clip.Frames.Count, clip.AnimationMode, clip.Reverse);
    }

    private void AdvanceCompletionMedalAnimation(double deltaSeconds)
    {
        if (_completionMedalClip is not { FrameDurationSeconds: > 0 } clip)
        {
            return;
        }

        _completionMedalAnimator.AddProgress(deltaSeconds);
        while (_completionMedalAnimator.TryStep(clip.FrameDurationSeconds.Value, clip.Frames.Count, clip.AnimationMode))
        {
        }
    }

    // ---------------------------------------------------------------------------------------
    // Drawing
    // ---------------------------------------------------------------------------------------

    private Task DrawAsync(List<Glyph> glyphs) =>
        canvasBridge.DrawFrameAsync(_viewportWidthPixels, _viewportHeightPixels, _renderer.CellWidthPixels, _renderer.CellHeightPixels, glyphs, backdropColor: _colors.Background);

    /// <summary>Draws a frame of the loaded world, filling the canvas with its <see cref="World2D.WorldBackdrop"/> first.</summary>
    private Task DrawWorldAsync(List<Glyph> glyphs, int worldGlyphCount, LightingFrame interfaceBackdrop) =>
        canvasBridge.DrawFrameAsync(_viewportWidthPixels, _viewportHeightPixels, _renderer.CellWidthPixels, _renderer.CellHeightPixels, glyphs,
            backdropColor: CanvasBackdrop,
            lighting: LightingRenderer.BuildOverlay(_world, _camera, _viewportWidthCells, _viewportHeightCells, _renderer.CellWidthPixels, _renderer.CellHeightPixels),
            worldGlyphCount: worldGlyphCount, interfaceBackdrop: interfaceBackdrop);

    /// <summary>The loaded world's canvas color:
    private string CanvasBackdrop => GlyphBuilder.ResolveColor(_world.Palette, _colors.Background, _world.WorldBackdrop)!;
}
