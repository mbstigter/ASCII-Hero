// Minimal Canvas + keyboard interop for the ASCII game.
// This module intentionally contains no game logic: it only forwards keyboard events
// to C#, drives the requestAnimationFrame loop, and draws glyphs onto the canvas.
import { LightingMask } from './lighting.js';

let lightingMask = new LightingMask();
let lightingCanvas = null;
let lightingContext = null;
let lightingImage = null;
let ctx = null;
let font = null;
// Pre-rendered glyph images: color -> (character -> canvas). Rendering text is far more expensive
// than copying an image, and a frame repeats the same character/color combinations many times,
// so each combination is rendered once and then copied. Each image is exactly one cell, so any
// part of a glyph drawn outside its cell is clipped - check this if the font changes. Cleared
// whenever the font or cell size changes (see applyFontToContext).
const glyphCache = new Map();
let cacheCellWidth = 0;
let cacheCellHeight = 0;
let dotNetRef = null;
let rafHandle = null;
let lastTimestamp = null;
// Window listeners are stored (rather than passed as inline arrow functions) so dispose()
// can remove the exact same function instances that were added - removeEventListener is a no-op
// unless given a reference equal to the one originally passed to addEventListener.
let keydownHandler = null;
let keyupHandler = null;
let pointerdownHandler = null;
// Glyphs cached before the web font finished loading were rendered in a fallback font.
const fontsLoadedHandler = () => glyphCache.clear();

export async function initialize(canvasElementId, dotNetObjectRef, fontFamily, viewportColumns, viewportRows, fontWidthPixels, fontHeightPixels) {
    const canvas = document.getElementById(canvasElementId);
    ctx = canvas.getContext('2d');

    dotNetRef = dotNetObjectRef;

    // Game controls must not also move focus or scroll the browser page.
    keydownHandler = (e) => {
        if (e.code === 'Tab' || e.code === 'PageUp' || e.code === 'PageDown') {
            e.preventDefault();
        }
        dotNetRef.invokeMethodAsync('OnKeyDown', e.code, e.key, e.repeat);
    };
    keyupHandler = (e) => dotNetRef.invokeMethodAsync('OnKeyUp', e.code);
    window.addEventListener('keydown', keydownHandler);
    window.addEventListener('keyup', keyupHandler);

    // The keyboard listeners above are on window, which only receives key events
    // once the window/document has focus. The canvas is focusable (tabIndex = -1
    // keeps it out of normal tab order) and the pointerdown listener re-focuses it
    // whenever the player clicks anywhere on the page.
    canvas.tabIndex = -1;
    canvas.focus();
    pointerdownHandler = () => canvas.focus();
    window.addEventListener('pointerdown', pointerdownHandler);
    document.fonts.addEventListener('loadingdone', fontsLoadedHandler);

    lastTimestamp = null;
    rafHandle = window.requestAnimationFrame(onAnimationFrame);

    // fontWidthPixels/fontHeightPixels (Global/Settings.ini's [Render] FontWidthPixels/
    // FontHeightPixels) are already the final on-screen cell size (see RenderConstants.cs's own
    // doc comment), so they're used directly to resize the canvas element to fit the viewport
    // (columns/rows times that cell size), and returned as-is to C# (camelCase property names
    // match System.Text.Json's default naming policy, mapping onto
    // CellMetrics.CellWidthPixels/CellHeightPixels).
    //
    // Resizing a canvas element resets its 2D context state (font/fillStyle/
    // textBaseline all revert to defaults), so the canvas must be resized
    // *before* the font is applied to the context - otherwise the canvas ends
    // up drawing with the tiny default font instead.
    canvas.width = fontWidthPixels * viewportColumns;
    canvas.height = fontHeightPixels * viewportRows;
    applyFontToContext(fontFamily, fontHeightPixels);
    return { cellWidthPixels: fontWidthPixels, cellHeightPixels: fontHeightPixels };
}

// Applies the configured font (and the textBaseline drawing glyphs rely on) to the
// canvas context. Must run *after* the canvas element's width/height are set, since resizing a
// canvas resets its 2D context state.
function applyFontToContext(fontFamily, cellHeightPixels) {
    // A font-size in px directly corresponds to one cell's height in px, so the configured cell
    // height is used as the font-size verbatim - no further scaling/derivation needed.
    ctx.font = `${cellHeightPixels}px ${fontFamily}`;
    ctx.textBaseline = 'top';
    font = ctx.font;
    glyphCache.clear();
}

// Returns the cached image of one character in one color, rendering it on first use.
function getGlyphImage(character, color, cellWidthPixels, cellHeightPixels) {
    if (cellWidthPixels !== cacheCellWidth || cellHeightPixels !== cacheCellHeight) {
        glyphCache.clear();
        cacheCellWidth = cellWidthPixels;
        cacheCellHeight = cellHeightPixels;
    }

    let images = glyphCache.get(color);
    if (!images) {
        images = new Map();
        glyphCache.set(color, images);
    }

    let image = images.get(character);
    if (!image) {
        image = document.createElement('canvas');
        image.width = Math.ceil(cellWidthPixels);
        image.height = Math.ceil(cellHeightPixels);
        const imageCtx = image.getContext('2d');
        imageCtx.font = font;
        imageCtx.textBaseline = 'top';
        imageCtx.fillStyle = color;
        imageCtx.fillText(character, 0, 0);
        images.set(character, image);
    }

    return image;
}

function onAnimationFrame(timestamp) {
    if (lastTimestamp === null) {
        lastTimestamp = timestamp;
    }
    const deltaSeconds = (timestamp - lastTimestamp) / 1000;
    lastTimestamp = timestamp;

    dotNetRef.invokeMethodAsync('OnFrame', deltaSeconds, timestamp);

    rafHandle = window.requestAnimationFrame(onAnimationFrame);
}

// Each glyph has a foreground color and an optional background color (null = none). A background
// is a plain cell-sized rectangle; a character is copied from its cached image (see getGlyphImage).
// backdropColor (null = none, leaving the canvas black) fills the whole canvas first.
export function drawFrame(width, height, cellWidthPixels, cellHeightPixels, backdropColor, characters, xs, ys, foreColors, backColors, lighting = null, worldGlyphCount = characters.length, interfaceBackdrop = null) {
    if (!ctx) {
        return;
    }

    ctx.clearRect(0, 0, width, height);
    if (backdropColor) {
        ctx.fillStyle = backdropColor;
        ctx.fillRect(0, 0, width, height);
    }

    for (let i = 0; i <= characters.length; i++) {
        if (i === worldGlyphCount) {
            drawLighting(width, height, lighting);
            drawLighting(width, height, interfaceBackdrop);
        }
        if (i === characters.length) {
            break;
        }
        const x = xs[i];
        const y = ys[i];

        const backColor = backColors[i];
        if (backColor) {
            ctx.fillStyle = backColor;
            ctx.fillRect(x, y, cellWidthPixels, cellHeightPixels);
        }

        const image = getGlyphImage(characters[i], foreColors[i], cellWidthPixels, cellHeightPixels);
        ctx.drawImage(image, x, y);
    }
}

function drawLighting(width, height, lighting) {
    if (!lighting || lighting.xs.length === 0) {
        return;
    }
    if (!lightingCanvas) {
        lightingCanvas = document.createElement('canvas');
        lightingContext = lightingCanvas.getContext('2d');
    }
    if (!lightingImage || lightingCanvas.width !== width || lightingCanvas.height !== height) {
        lightingCanvas.width = width;
        lightingCanvas.height = height;
        lightingImage = lightingContext.createImageData(width, height);
    }
    lightingMask.update(width, height, lighting.xs, lighting.ys, lighting.widths, lighting.heights,
        lighting.lightings, lighting.reds, lighting.greens, lighting.blues, lighting.opacities);
    if (lightingMask.bounds) {
        const { left, top, right, bottom } = lightingMask.bounds;
        const maskWidth = right - left;
        const maskHeight = bottom - top;
        lightingMask.copyTo(lightingImage.data);
        lightingContext.putImageData(lightingImage, 0, 0, left, top, maskWidth, maskHeight);
        ctx.drawImage(lightingCanvas, left, top, maskWidth, maskHeight, left, top, maskWidth, maskHeight);
    }
}

export function dispose() {
    lightingCanvas = null;
    lightingContext = null;
    lightingImage = null;
    lightingMask = new LightingMask();
    if (rafHandle !== null) {
        window.cancelAnimationFrame(rafHandle);
        rafHandle = null;
    }
    if (keydownHandler) {
        window.removeEventListener('keydown', keydownHandler);
        keydownHandler = null;
    }
    if (keyupHandler) {
        window.removeEventListener('keyup', keyupHandler);
        keyupHandler = null;
    }
    if (pointerdownHandler) {
        window.removeEventListener('pointerdown', pointerdownHandler);
        pointerdownHandler = null;
    }
    document.fonts.removeEventListener('loadingdone', fontsLoadedHandler);
    ctx = null;
    glyphCache.clear();
    dotNetRef = null;
}

