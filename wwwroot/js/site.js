(function () {
    const storageKey = "sr-theme";
    const root = document.documentElement;
    const toggle = document.getElementById("themeToggle");

    const setTheme = (theme) => {
        root.setAttribute("data-theme", theme);
        if (toggle) {
            toggle.textContent = theme === "dark" ? "☀️" : "🌙";
            toggle.setAttribute("aria-label", theme === "dark" ? "Switch to light mode" : "Switch to dark mode");
        }
    };

    const preferred = window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
    const saved = localStorage.getItem(storageKey);
    setTheme(saved || preferred);

    if (toggle) {
        toggle.addEventListener("click", () => {
            const current = root.getAttribute("data-theme") === "dark" ? "dark" : "light";
            const next = current === "dark" ? "light" : "dark";
            localStorage.setItem(storageKey, next);
            setTheme(next);
        });
    }

    const normalizePath = (path) => {
        if (!path) return "/";
        let value = path.toLowerCase();
        if (!value.startsWith("/")) value = `/${value}`;
        if (value.length > 1 && value.endsWith("/")) value = value.slice(0, -1);
        return value;
    };

    const currentPath = normalizePath(window.location.pathname);
    const navLinks = document.querySelectorAll(".nav-link[asp-page], .sr-mobile-nav-link[asp-page], .nav-link[href], .sr-mobile-nav-link[href]");

    navLinks.forEach((link) => {
        const href = link.getAttribute("href");
        if (!href || href.startsWith("#") || href.startsWith("http")) {
            return;
        }

        const linkPath = normalizePath(href.split("?")[0].split("#")[0]);
        const isExact = currentPath === linkPath;
        const isSection = linkPath !== "/" && currentPath.startsWith(`${linkPath}/`);

        if (isExact || isSection) {
            link.classList.add("active");
            link.setAttribute("aria-current", "page");
        }
    });
})();
