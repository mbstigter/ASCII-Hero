// Browser-only input adapter. Controls emit the active preset's physical key codes.
export function createTouchControls(canvas, keyDown, keyUp, toggleLayout) {
    if (!window.matchMedia('(pointer: coarse)').matches && navigator.maxTouchPoints <= 0
        && !('ontouchstart' in window)) {
        return null;
    }
    return new TouchControls(canvas, keyDown, keyUp, toggleLayout);
}

class TouchControls {
    constructor(canvas, keyDown, keyUp, toggleLayout) {
        this.canvas = canvas;
        this.keyDown = keyDown;
        this.keyUp = keyUp;
        this.bindings = null;
        this.controls = [];
        this.heldCodes = new Set();
        this.originalCanvasStyle = canvas.getAttribute('style');
        this.root = document.createElement('div');
        this.root.className = 'ascii-touch-overlay';
        this.root.style.cssText = 'position:fixed;z-index:10;pointer-events:none;touch-action:none;user-select:none;-webkit-user-select:none;';
        const shadow = this.root.attachShadow({ mode: 'open' });
        const style = document.createElement('style');
        style.textContent = `
            :host { --pad: 160px; --button: 64px; }
            button { position:absolute; box-sizing:border-box; pointer-events:auto;
                touch-action:none; user-select:none; -webkit-user-select:none;
                -webkit-touch-callout:none; -webkit-tap-highlight-color:transparent;
                border:1px solid #ffffff55; border-radius:50%; background:#00000018;
                color:#fff; opacity:.28; font:14px sans-serif; padding:0;
                transition:opacity .12s; }
            button.active { opacity:.7; background:#ffffff22; }
            .dpad { width:var(--pad); height:var(--pad); bottom:12px;
                background:radial-gradient(circle closest-side, transparent 32%, #00000018 33%); }
            .dpad.active {
                background:radial-gradient(circle closest-side, transparent 32%, #ffffff22 33%); }
            .dpad::after { content:''; position:absolute; inset:34%;
                border:1px solid #ffffff55; border-radius:50%; pointer-events:none; }
            .dpad span { position:absolute; transform:translate(-50%, -50%);
                font-size:calc(var(--pad) * .2); line-height:1; pointer-events:none; }
            .dpad .up { left:50%; top:15%; }
            .dpad .down { left:50%; top:85%; }
            .dpad .left { left:15%; top:50%; }
            .dpad .right { left:85%; top:50%; }
            .actions { position:absolute; bottom:12px;
                width:calc(var(--button) * 2.6); height:calc(var(--button) * 2.6); }
            .actions button { width:var(--button); height:var(--button); }
            .jump { bottom:0; left:calc(var(--button) * .8); }
            .action1 { top:calc(var(--button) * .8); right:0; }
            .action2 { top:calc(var(--button) * .8); left:0; }
            .gearWheel { top:0; left:calc(var(--button) * .8); }
            .left .dpad, .right .actions { left:12px; }
            .right .dpad, .left .actions { right:12px; }
            .pause, .flip { top:8px; width:44px; height:44px; border-radius:12px; }
            .pause { right:8px; }
            .flip { left:8px; font-size:24px; }
        `;
        shadow.append(style);
        this.panel = document.createElement('div');
        this.panel.className = 'left';
        shadow.append(this.panel);
        this.addControl(this.panel, 'dpad', '\u2194\u2195', '8-way direction pad');
        const actions = document.createElement('div');
        actions.className = 'actions';
        this.panel.append(actions);
        this.addControl(actions, 'jump', 'Jump', 'Jump');
        this.addControl(actions, 'action1', '1', 'Action 1');
        this.addControl(actions, 'action2', '2', 'Action 2');
        this.addControl(actions, 'gearWheel', 'Gear', 'Hold to choose gear');
        this.addControl(this.panel, 'pause', 'Esc', 'Pause / exit');
        const flip = document.createElement('button');
        flip.type = 'button';
        flip.className = 'flip';
        flip.textContent = '\u21c4';
        flip.setAttribute('aria-label', 'Flip touch control sides');
        flip.tabIndex = -1;
        this.panel.append(flip);
        let flipPointer = null;
        const clearFlip = () => {
            flipPointer = null;
            flip.classList.remove('active');
        };
        this.releaseFlip = (event) => {
            if (event.pointerId === flipPointer) clearFlip();
        };
        window.addEventListener('pointerup', this.releaseFlip);
        window.addEventListener('pointercancel', this.releaseFlip);
        flip.addEventListener('pointerdown', async (event) => {
            if (event.pointerType === 'mouse' || flip.disabled || flipPointer !== null) return;
            event.preventDefault();
            flipPointer = event.pointerId;
            flip.classList.add('active');
            flip.disabled = true;
            try {
                await toggleLayout();
            } catch (error) {
                console.error('Could not change touch layout:', error);
            } finally {
                flip.disabled = false;
            }
        });
        document.body.append(this.root);
        this.resize = () => this.fit();
        this.blur = () => { this.releaseAll(); clearFlip(); };
        this.visibility = () => { if (document.hidden) { this.releaseAll(); clearFlip(); } };
        window.addEventListener('resize', this.resize);
        window.addEventListener('orientationchange', this.resize);
        window.addEventListener('blur', this.blur);
        document.addEventListener('visibilitychange', this.visibility);
        window.visualViewport?.addEventListener('resize', this.resize);
        window.visualViewport?.addEventListener('scroll', this.resize);
        this.observer = new ResizeObserver(this.resize);
        this.observer.observe(canvas);
        this.fit();
    }

    configure(bindings, layout) {
        const side = layout === 'Right' ? 'right' : 'left';
        if (this.panel.className !== side) {
            this.releaseAll();
        }
        this.bindings = bindings;
        this.panel.className = side;
    }

    addControl(parent, name, label, description) {
        const element = document.createElement('button');
        element.type = 'button';
        element.tabIndex = -1;
        element.className = name;
        element.setAttribute('aria-label', description);
        if (name === 'dpad') {
            for (const [direction, arrow] of [['up', '\u2191'], ['down', '\u2193'], ['left', '\u2190'], ['right', '\u2192']]) {
                const art = document.createElement('span');
                art.className = direction;
                art.textContent = arrow;
                art.setAttribute('aria-hidden', 'true');
                element.append(art);
            }
        } else {
            element.textContent = label;
        }
        parent.append(element);
        const control = { element, name, pointerId: null, bindings: null, codes: new Set() };
        this.controls.push(control);
        element.addEventListener('pointerdown', (event) => {
            if (event.pointerType === 'mouse' || control.pointerId !== null || !this.bindings) return;
            event.preventDefault();
            control.pointerId = event.pointerId;
            // A touch keeps its original codes until release, avoiding new key presses during a preset change.
            control.bindings = this.bindings;
            element.setPointerCapture(event.pointerId);
            element.classList.add('active');
            this.update(control, event);
        });
        element.addEventListener('pointermove', (event) => {
            if (control.pointerId !== event.pointerId) return;
            event.preventDefault();
            this.update(control, event);
        });
        const release = (event) => {
            if (control.pointerId !== event.pointerId) return;
            event.preventDefault();
            this.release(control);
            this.syncKeys();
        };
        element.addEventListener('pointerup', release);
        element.addEventListener('pointercancel', release);
        element.addEventListener('lostpointercapture', release);
        element.addEventListener('contextmenu', (event) => event.preventDefault());
    }

    update(control, event) {
        const codes = new Set();
        if (control.name === 'dpad') {
            const rect = control.element.getBoundingClientRect();
            const x = event.clientX - (rect.left + rect.width / 2);
            const y = event.clientY - (rect.top + rect.height / 2);
            if (Math.hypot(x, y) > Math.min(rect.width, rect.height) * .16) {
                const sector = (Math.round(Math.atan2(y, x) / (Math.PI / 4)) + 8) % 8;
                if (sector === 0 || sector === 1 || sector === 7) codes.add(control.bindings.moveRight);
                if (sector === 1 || sector === 2 || sector === 3) codes.add(control.bindings.moveDown);
                if (sector === 3 || sector === 4 || sector === 5) codes.add(control.bindings.moveLeft);
                if (sector === 5 || sector === 6 || sector === 7) codes.add(control.bindings.moveUp);
            }
        } else {
            codes.add(control.name === 'pause' ? 'Escape' : control.bindings[control.name]);
        }
        control.codes = codes;
        this.syncKeys();
    }

    syncKeys() {
        const next = new Set(this.controls.flatMap(control => [...control.codes]));
        for (const code of this.heldCodes) {
            if (!next.has(code)) this.keyUp(code);
        }
        for (const code of next) {
            if (!this.heldCodes.has(code)) this.keyDown(code);
        }
        this.heldCodes = next;
    }

    release(control) {
        const pointerId = control.pointerId;
        control.pointerId = null;
        control.bindings = null;
        control.codes.clear();
        control.element.classList.remove('active');
        if (pointerId !== null && control.element.hasPointerCapture(pointerId)) {
            control.element.releasePointerCapture(pointerId);
        }
    }

    releaseAll() {
        for (const control of this.controls) this.release(control);
        this.syncKeys();
    }

    fit() {
        // Fit only touch devices; the intrinsic drawing resolution and desktop sizing stay intact.
        const viewport = window.visualViewport;
        const width = viewport?.width ?? window.innerWidth;
        const height = viewport?.height ?? window.innerHeight;
        const scale = Math.min(width / this.canvas.width, height / this.canvas.height);
        const canvasWidth = this.canvas.width * scale;
        const canvasHeight = this.canvas.height * scale;
        this.canvas.style.position = 'fixed';
        this.canvas.style.margin = '0';
        this.canvas.style.touchAction = 'none';
        this.canvas.style.userSelect = 'none';
        this.canvas.style.webkitUserSelect = 'none';
        this.canvas.style.webkitTouchCallout = 'none';
        this.canvas.style.left = `${(viewport?.offsetLeft ?? 0) + (width - canvasWidth) / 2}px`;
        this.canvas.style.top = `${(viewport?.offsetTop ?? 0) + (height - canvasHeight) / 2}px`;
        this.canvas.style.width = `${canvasWidth}px`;
        this.canvas.style.height = `${canvasHeight}px`;
        const rect = this.canvas.getBoundingClientRect();
        this.root.style.left = `${rect.left}px`;
        this.root.style.top = `${rect.top}px`;
        this.root.style.width = `${rect.width}px`;
        this.root.style.height = `${rect.height}px`;
        this.root.style.setProperty('--pad', `${Math.min(rect.width * .3, rect.height * .55, 190)}px`);
        this.root.style.setProperty('--button', `${Math.min(rect.width * .115, rect.height * .23, 76)}px`);
        this.releaseAll();
    }

    dispose() {
        this.releaseAll();
        this.observer.disconnect();
        window.removeEventListener('resize', this.resize);
        window.removeEventListener('orientationchange', this.resize);
        window.removeEventListener('blur', this.blur);
        window.removeEventListener('pointerup', this.releaseFlip);
        window.removeEventListener('pointercancel', this.releaseFlip);
        document.removeEventListener('visibilitychange', this.visibility);
        window.visualViewport?.removeEventListener('resize', this.resize);
        window.visualViewport?.removeEventListener('scroll', this.resize);
        this.root.remove();
        if (this.originalCanvasStyle === null) this.canvas.removeAttribute('style');
        else this.canvas.setAttribute('style', this.originalCanvasStyle);
    }
}
