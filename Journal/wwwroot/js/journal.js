window.journal = {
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
