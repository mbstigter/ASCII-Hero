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
/// Audio has its own separate adapter; no other game code talks to JavaScript.
/// </summary>
public class CanvasBridge(IJSRuntime jsRuntime) : IAsyncDisposable
{
    private const string ModulePath = "./js/game-interop.js";

    private IJSObjectReference? _module;
    private DotNetObjectReference<GameLoop>? _dotNetRef;

    public async Task<CellMetrics> InitializeAsync(string canvasElementId, GameLoop gameLoop, string fontFamily, int viewportColumns, int viewportRows, int fontWidthPixels, int fontHeightPixels)
    {
        _module = await jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
        _dotNetRef = DotNetObjectReference.Create(gameLoop);
        return await _module.InvokeAsync<CellMetrics>("initialize", canvasElementId, _dotNetRef, fontFamily, viewportColumns, viewportRows, fontWidthPixels, fontHeightPixels);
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
                    lighting, worldGlyphCount ?? count, interfaceBackdrop);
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
