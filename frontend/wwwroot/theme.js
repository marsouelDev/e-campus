(function () {
  const saved = localStorage.getItem("theme");
  const dark = saved
    ? saved === "dark"
    : matchMedia("(prefers-color-scheme: dark)").matches;
  apply(dark);

  function apply(isDark) {
    const root = document.documentElement;
    root.classList.toggle("dark", isDark);
    root.setAttribute("data-bs-theme", isDark ? "dark" : "light");
  }

  window.appTheme = {
    isDark: () => document.documentElement.classList.contains("dark"),
    set: (isDark) => {
      apply(isDark);
      localStorage.setItem("theme", isDark ? "dark" : "light");
    },
  };
})();
