// Rasterizes C#-resolved, non-overlapping lighting rectangles; never reads world pixels.

const littleEndian = new Uint8Array(new Uint32Array([1]).buffer)[0] === 1;

export class LightingMask {
    constructor() {
        this.width = 0;
        this.height = 0;
        this.pixels = new Uint8ClampedArray(0);
        this.packedPixels = new Uint32Array(this.pixels.buffer);
        this.bounds = null;
    }

    // xs/ys/widths/heights/lightings/reds/greens/blues/opacities are parallel arrays (one entry per
    // rectangle) rather than an array of rectangle objects - see CanvasBridge.LightingArrays for why.
    update(width, height, xs, ys, widths, heights, lightings, reds, greens, blues, opacities) {
        if (width !== this.width || height !== this.height) {
            this.width = width;
            this.height = height;
            this.pixels = new Uint8ClampedArray(width * height * 4);
            this.packedPixels = new Uint32Array(this.pixels.buffer);
        } else if (this.bounds) {
            const { left, top, right, bottom } = this.bounds;
            for (let y = top; y < bottom; y++) {
                this.packedPixels.fill(0, y * width + left, y * width + right);
            }
        }
        this.bounds = null;

        for (let i = 0; i < xs.length; i++) {
            this.fill(xs[i], ys[i], widths[i], heights[i], lightings[i], reds[i], greens[i], blues[i], opacities[i]);
        }
    }

    copyTo(destination) {
        if (!this.bounds) {
            return;
        }
        const { left, top, right, bottom } = this.bounds;
        for (let y = top; y < bottom; y++) {
            const start = (y * this.width + left) * 4;
            const end = (y * this.width + right) * 4;
            destination.set(this.pixels.subarray(start, end), start);
        }
    }

    // red/green/blue/opacity are -1 when the rectangle has no color (see CanvasBridge.LightingArrays).
    fill(x, y, width, height, value, red, green, blue, opacity) {
        const left = Math.max(0, Math.round(x));
        const top = Math.max(0, Math.round(y));
        const right = Math.min(this.width, Math.round(x + width));
        const bottom = Math.min(this.height, Math.round(y + height));
        if (right <= left || bottom <= top || (value === 0 && opacity <= 0)) {
            return;
        }
        this.bounds = this.bounds ? {
            left: Math.min(this.bounds.left, left), top: Math.min(this.bounds.top, top),
            right: Math.max(this.bounds.right, right), bottom: Math.max(this.bounds.bottom, bottom),
        } : { left, top, right, bottom };
        const fallback = value < 0 ? 255 : 0;
        const hasColor = red >= 0;
        const alpha = Math.round((opacity >= 0 ? opacity : Math.abs(value) / 100) * 255);
        // Pack RGBA according to the host byte order so the byte view remains suitable for ImageData.
        const pixel = littleEndian
            ? (hasColor ? red : fallback) | ((hasColor ? green : fallback) << 8) | ((hasColor ? blue : fallback) << 16) | (alpha << 24)
            : ((hasColor ? red : fallback) << 24) | ((hasColor ? green : fallback) << 16) | ((hasColor ? blue : fallback) << 8) | alpha;
        for (let y = top; y < bottom; y++) {
            this.packedPixels.fill(pixel, y * this.width + left, y * this.width + right);
        }
    }
}
