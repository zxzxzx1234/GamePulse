(function () {
    const root = document.documentElement;

    function setTheme(t) {
        root.setAttribute("data-bs-theme", t);
        localStorage.setItem("gp-theme", t);
        document.querySelectorAll("[data-theme-icon]").forEach(i => {
            i.className = t === "dark" ? "bi bi-sun" : "bi bi-moon-stars";
        });
        document.dispatchEvent(new CustomEvent("gp-theme", { detail: t }));
    }

    document.addEventListener("DOMContentLoaded", () => {
        setTheme(root.getAttribute("data-bs-theme") || "dark");

        document.querySelectorAll("[data-theme-toggle]").forEach(b =>
            b.addEventListener("click", () => setTheme(root.getAttribute("data-bs-theme") === "dark" ? "light" : "dark")));

        document.querySelectorAll("form").forEach(f => f.addEventListener("submit", e => {
            const btn = e.submitter || f.querySelector("button[type=submit], button:not([type])");
            if (!btn || btn.hasAttribute("data-no-loading") || !f.checkValidity()) return;
            btn.classList.add("is-loading");
            btn.setAttribute("aria-busy", "true");
            const w = btn.offsetWidth;
            btn.style.minWidth = w + "px";
            btn.innerHTML = '<span class="spinner-border spinner-border-sm" role="status" aria-hidden="true"></span>' +
                (btn.dataset.loadingText ? ' <span>' + btn.dataset.loadingText + '</span>' : '');
        }));

        document.querySelectorAll("[data-autosubmit]").forEach(el => {
            const f = el.form;
            if (el.tagName === "INPUT" && el.type === "search") {
                let t;
                el.addEventListener("input", () => {
                    clearTimeout(t);
                    t = setTimeout(() => f.requestSubmit(), 450);
                });
            } else {
                el.addEventListener("change", () => f.requestSubmit());
            }
        });

        document.querySelectorAll(".toast").forEach(t => bootstrap.Toast.getOrCreateInstance(t, { delay: 4500 }).show());

        const q = document.querySelector("input[type=search][data-autosubmit]");
        if (q && q.value) {
            q.focus();
            q.setSelectionRange(q.value.length, q.value.length);
        }
    });

    window.addEventListener("pageshow", e => {
        if (!e.persisted) return;
        document.querySelectorAll(".btn.is-loading").forEach(b => window.location.reload());
    });
})();
