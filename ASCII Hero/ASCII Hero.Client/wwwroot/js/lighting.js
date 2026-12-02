// Rasterizes C#-resolved, non-overlapping lighting rectangles; never reads world pixels.

export class LightingMask {
    constructor() {
        this.width = 0;
        this.height = 0;
        this.pixels = new Uint8ClampedArray(0);
        this.bounds = null;
    }

    update(width, height, rectangles) {
        if (width !== this.width || height !== this.height) {
            this.width = width;
            this.height = height;
            this.pixels = new Uint8ClampedArray(width * height * 4);
        } else {
            this.pixels.fill(0);
        }
        this.bounds = null;

        for (const rectangle of rectangles) {
            this.fill(rectangle);
        }
        return this.pixels;
    }

    fill(rectangle) {
        const left = Math.max(0, Math.round(rectangle.x));
        const top = Math.max(0, Math.round(rectangle.y));
        const right = Math.min(this.width, Math.round(rectangle.x + rectangle.width));
        const bottom = Math.min(this.height, Math.round(rectangle.y + rectangle.height));
        const value = rectangle.lighting;
        if (right <= left || bottom <= top || (value === 0 && !rectangle.opacity)) {
            return;
        }
        this.bounds = this.bounds ? {
            left: Math.min(this.bounds.left, left), top: Math.min(this.bounds.top, top),
            right: Math.max(this.bounds.right, right), bottom: Math.max(this.bounds.bottom, bottom),
        } : { left, top, right, bottom };
        const fallback = value < 0 ? 255 : 0;
        const color = rectangle.color;
        const alpha = Math.round((rectangle.opacity ?? Math.abs(value) / 100) * 255);
        for (let y = top; y < bottom; y++) {
            for (let x = left; x < right; x++) {
                const pixel = (y * this.width + x) * 4;
                this.pixels[pixel] = color?.red ?? fallback;
                this.pixels[pixel + 1] = color?.green ?? fallback;
                this.pixels[pixel + 2] = color?.blue ?? fallback;
                this.pixels[pixel + 3] = alpha;
            }
        }
    }
}
