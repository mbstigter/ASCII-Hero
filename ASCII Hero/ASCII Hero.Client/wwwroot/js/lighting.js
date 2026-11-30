// Rasterizes signed lighting separately from the world; never reads back or changes world pixels.
export class LightingMask {
    constructor() {
        this.width = 0;
        this.height = 0;
        this.darkness = new Float32Array(0);
        this.light = new Float32Array(0);
        this.pixels = new Uint8ClampedArray(0);
        this.bounds = null;
    }

    update(width, height, areas, lights) {
        if (width !== this.width || height !== this.height) {
            this.width = width;
            this.height = height;
            this.darkness = new Float32Array(width * height);
            this.light = new Float32Array(width * height);
            this.pixels = new Uint8ClampedArray(width * height * 4);
        } else {
            this.darkness.fill(0);
            this.light.fill(0);
            this.pixels.fill(0);
        }
        this.bounds = null;

        for (const area of areas) {
            this.fill(area, false);
        }
        for (const source of lights) {
            this.fill(source, true);
        }

        if (this.bounds) {
            const { left, top, right, bottom } = this.bounds;
            for (let y = top; y < bottom; y++) {
                for (let x = left; x < right; x++) {
                    const i = y * width + x;
                    // Clamp only the combined result: two lights may together exceed a room's darkness.
                    const value = Math.max(-100, Math.min(100, this.darkness[i] + this.light[i]));
                    const color = value < 0 ? 255 : 0;
                    const pixel = i * 4;
                    this.pixels[pixel] = color;
                    this.pixels[pixel + 1] = color;
                    this.pixels[pixel + 2] = color;
                    this.pixels[pixel + 3] = Math.round(Math.abs(value) * 255 / 100);
                }
            }
        }
        return this.pixels;
    }

    fill(rectangle, additive) {
        const left = Math.max(0, Math.round(rectangle.x));
        const top = Math.max(0, Math.round(rectangle.y));
        const right = Math.min(this.width, Math.round(rectangle.x + rectangle.width));
        const bottom = Math.min(this.height, Math.round(rectangle.y + rectangle.height));
        const value = rectangle.lighting;
        if (right <= left || bottom <= top || value === 0) {
            return;
        }
        this.bounds = this.bounds ? {
            left: Math.min(this.bounds.left, left), top: Math.min(this.bounds.top, top),
            right: Math.max(this.bounds.right, right), bottom: Math.max(this.bounds.bottom, bottom),
        } : { left, top, right, bottom };
        const target = additive || value < 0 ? this.light : this.darkness;
        for (let y = top; y < bottom; y++) {
            for (let x = left; x < right; x++) {
                const i = y * this.width + x;
                target[i] = additive ? target[i] + value
                    : value < 0 ? Math.min(target[i], value) : Math.max(target[i], value);
            }
        }
    }
}
