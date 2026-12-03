// Keyboard and focus for a row's ⋯ menu (Board/RowMenu.razor): arrow keys, Home and End move between the items, and
// the menu closes when focus leaves it, such as tabbing past the last item.
export function attach(list, owner) {
    const items = () => [...list.querySelectorAll('[role="menuitem"], [role="menuitemcheckbox"], [role="menuitemradio"]')];
    list.addEventListener("keydown", (e) => {
        const all = items();
        if (all.length === 0) return;
        const at = all.indexOf(document.activeElement);
        const next =
            e.key === "ArrowDown" ? all[(at + 1) % all.length] :
            e.key === "ArrowUp" ? all[(at - 1 + all.length) % all.length] :
            e.key === "Home" ? all[0] :
            e.key === "End" ? all[all.length - 1] : null;
        if (next) {
            e.preventDefault();
            next.focus();
        }
    });
    list.addEventListener("focusout", (e) => {
        // Focus moving to another item, or to the ⋯ button (which toggles the menu itself), keeps it as it is. A click
        // on the clear backdrop isn't a focus move: the backdrop closes the menu.
        const to = e.relatedTarget;
        if (to && list.parentElement && list.parentElement.contains(to)) return;
        if (!to) return;
        owner.invokeMethodAsync("Dismiss");
    });
    const first = items()[0];
    (first || list).focus();
}
