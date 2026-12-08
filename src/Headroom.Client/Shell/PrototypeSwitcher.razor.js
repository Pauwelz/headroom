// PROTOTYPE: the arrow keys cycle the variants. Fields and pickers keep their arrow keys.
export function init() {
    if (window.headroomPrototypeKeys) return;
    window.headroomPrototypeKeys = true;
    document.addEventListener('keydown', e => {
        if (e.target.closest?.('input, textarea, select, [contenteditable], .mud-picker, .mud-popover')) return;
        if (e.key === 'ArrowLeft') document.getElementById('proto-prev')?.click();
        if (e.key === 'ArrowRight') document.getElementById('proto-next')?.click();
    });
}
