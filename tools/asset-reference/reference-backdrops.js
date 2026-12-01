(() => {
    "use strict";
    const choices = __BACKDROPS__;
    const selector = document.getElementById("backdrop");
    selector.replaceChildren();
    for (const [label, color] of choices) {
        const option = document.createElement("option");
        option.textContent = label;
        option.value = color;
        selector.append(option);
    }
    selector.addEventListener("change", () => {
        document.documentElement.style.setProperty("--backdrop", selector.value);
    });
})();
