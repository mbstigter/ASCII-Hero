using Microsoft.JSInterop;

namespace ASCII_Hero.Client.Game.Browser;

/// <summary>
/// The pixel size of one font glyph cell, as returned by the browser initializer. These are the
/// configured <c>FontWidthPixels</c>/<c>FontHeightPixels</c> echoed back; the initializer does not
/// wait for the font to load or measure it. See game-interop.js.
/// </summary>
public readonly record struct CellMetrics(double CellWidthPixels, double CellHeightPixels);

/// <summary>
/// Thin, isolated interop boundary between C# and the browser Canvas/keyboard APIs.
/// Audio and local storage have their own separate adapters.
/// </summary>
public class CanvasBridge(IJSRuntime jsRuntime) : IAsyncDisposable
{
    /// <summary>
    /// A <see cref="Rendering.LightingFrame"/>'s rectangles flattened into parallel primitive arrays
    /// (one array per field) for the JS interop call, mirroring how glyphs already cross as parallel
    /// arrays rather than a list of per-glyph objects. Serializing an object made only of flat number
    /// arrays is far cheaper than serializing one JSON object (with a nested, optional color object)
    /// per rectangle, and there can be hundreds to low thousands of rectangles in a single frame.
    /// Red/Green/Blue/Opacity use -1 to mean "no color" (the resolver only ever sets Color and
    /// Opacity together), which <c>lighting.js</c>'s <c>fill</c> treats the same as a null color.
    /// </summary>
    private readonly record struct LightingArrays(double[] Xs, double[] Ys, double[] Widths, double[] Heights,
        double[] Lightings, int[] Reds, int[] Greens, int[] Blues, double[] Opacities);

    private const string ModulePath = "./js/game-interop.js";

    private IJSObjectReference? _module;
    private DotNetObjectReference<GameLoop>? _dotNetRef;

    public async Task<CellMetrics> InitializeAsync(string canvasElementId, GameLoop gameLoop, string fontFamily, int viewportColumns, int viewportRows, int fontWidthPixels, int fontHeightPixels)
    {
        _module = await jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
        _dotNetRef = DotNetObjectReference.Create(gameLoop);
        return await _module.InvokeAsync<CellMetrics>("initialize", canvasElementId, _dotNetRef, fontFamily, viewportColumns, viewportRows, fontWidthPixels, fontHeightPixels);
    }

    public async Task ConfigureTouchControlsAsync(KeyBindingsPreset preset, TouchLayout layout)
    {
        if (_module is not null)
        {
            await _module.InvokeVoidAsync("configureTouchControls", new
            {
                MoveLeft = preset.MoveLeft.Code,
                MoveRight = preset.MoveRight.Code,
                MoveUp = preset.MoveUp.Code,
                MoveDown = preset.MoveDown.Code,
                Jump = preset.Jump.Code,
                Action1 = preset.Action1.Code,
                Action2 = preset.Action2.Code,
                GearWheel = preset.GearWheel.Code,
            }, layout.ToString());
        }
    }

    public async Task DrawFrameAsync(int width, int height, double cellWidthPixels, double cellHeightPixels, IReadOnlyList<Rendering.Glyph> glyphs, string? backdropColor,
            Rendering.LightingFrame? lighting = null, int? worldGlyphCount = null, Rendering.LightingFrame? interfaceBackdrop = null)
    {
        if (_module is null)
        {
            return;
        }

        var count = glyphs.Count;
        var characters = new char[count];
        var xs = new double[count];
        var ys = new double[count];
        var foreColors = new string[count];
        var backColors = new string?[count];
        for (var i = 0; i < count; i++)
        {
            var glyph = glyphs[i];
            characters[i] = glyph.Character;
            xs[i] = glyph.PixelX;
            ys[i] = glyph.PixelY;
            foreColors[i] = glyph.ForeColor;
            backColors[i] = glyph.BackColor;
        }

        await _module.InvokeVoidAsync("drawFrame", width, height, cellWidthPixels, cellHeightPixels, backdropColor, new string(characters), xs, ys, foreColors, backColors,
                    Flatten(lighting), worldGlyphCount ?? count, Flatten(interfaceBackdrop));
    }

    private static LightingArrays? Flatten(Rendering.LightingFrame? frame)
    {
        var rectangles = frame?.Rectangles;
        if (rectangles is not { Count: > 0 })
        {
            return null;
        }

        var count = rectangles.Count;
        var xs = new double[count];
        var ys = new double[count];
        var widths = new double[count];
        var heights = new double[count];
        var lightings = new double[count];
        var reds = new int[count];
        var greens = new int[count];
        var blues = new int[count];
        var opacities = new double[count];
        for (var i = 0; i < count; i++)
        {
            var rectangle = rectangles[i];
            xs[i] = rectangle.X;
            ys[i] = rectangle.Y;
            widths[i] = rectangle.Width;
            heights[i] = rectangle.Height;
            lightings[i] = rectangle.Lighting;
            if (rectangle.Color is { } color)
            {
                reds[i] = color.Red;
                greens[i] = color.Green;
                blues[i] = color.Blue;
                opacities[i] = rectangle.Opacity ?? -1;
            }
            else
            {
                reds[i] = greens[i] = blues[i] = -1;
                opacities[i] = -1;
            }
        }
        return new LightingArrays(xs, ys, widths, heights, lightings, reds, greens, blues, opacities);
    }

    public async ValueTask DisposeAsync()
    {
        // Stop the JS frame loop and listeners first, so no callback can reach the .NET reference
        // after it is released.
        if (_module is not null)
        {
            await _module.InvokeVoidAsync("dispose");
            await _module.DisposeAsync();
        }

        _dotNetRef?.Dispose();
        GC.SuppressFinalize(this);
    }
}
