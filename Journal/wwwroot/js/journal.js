window.journal = {
    // Calls AutoLock after this many minutes without input. 0 turns it off.
    setAutoLock(app, minutes) {
        clearInterval(this.lockTimer);
        this.lockEvents?.abort();
        if (!minutes) return;

        let last = Date.now();
        const check = () => {
            if (Date.now() - last < minutes * 60000) return;
            last = Date.now();
            app.invokeMethodAsync("AutoLock");
        };
        // Checks before counting new input: after the computer slept, moving the mouse must not cancel the lock.
        const active = () => { check(); last = Date.now(); };
        this.lockEvents = new AbortController();
        for (const name of ["pointerdown", "pointermove", "keydown", "wheel"])
            addEventListener(name, active, { capture: true, passive: true, signal: this.lockEvents.signal });
        this.lockTimer = setInterval(check, 5000);
    },

    setTheme(theme) {
        document.documentElement.dataset.theme = theme;
    },

    // Wraps the selected text, or inserts the placeholder and selects it.
    // The input event lets Blazor pick up the change.
    wrap(area, before, after, placeholder) {
        const { selectionStart: start, selectionEnd: end, value } = area;
        const text = value.slice(start, end) || placeholder;
        // Block formats ("\n# ") don't need the line break when already at the start of a line.
        const prefix = before.startsWith("\n") && (start === 0 || value[start - 1] === "\n")
            ? before.slice(1)
            : before;
        area.setRangeText(prefix + text + after, start, end, "end");
        area.focus();
        area.setSelectionRange(start + prefix.length, start + prefix.length + text.length);
        area.dispatchEvent(new Event("input", { bubbles: true }));
    }
};
