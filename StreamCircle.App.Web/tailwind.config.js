/** @type {import('tailwindcss').Config} */
module.exports = {
    content: [
        "./**/*.razor",
        "./wwwroot/index.html"
    ],
    darkMode: "class",
    theme: {
        extend: {
            colors: {
                "surface-variant": "#e1e2e4",
                "primary-container": "#2563eb",
                "on-surface-variant": "#434655",
                "on-tertiary": "#ffffff",
                "tertiary": "#4d556b",
                "inverse-primary": "#b4c5ff",
                "tertiary-fixed": "#dae2fd",
                "secondary-fixed": "#eaddff",
                "on-tertiary-fixed": "#131b2e",
                "on-error-container": "#93000a",
                "on-primary-fixed-variant": "#003ea8",
                "tertiary-container": "#656d84",
                "secondary-container": "#8a4cfc",
                "tertiary-fixed-dim": "#bec6e0",
                "surface-container-lowest": "#ffffff",
                "surface-bright": "#f8f9fb",
                "on-secondary-fixed-variant": "#5a00c6",
                "on-tertiary-container": "#eef0ff",
                "surface-tint": "#0053db",
                "primary": "#004ac6",
                "on-primary": "#ffffff",
                "secondary-fixed-dim": "#d2bbff",
                "on-primary-fixed": "#00174b",
                "surface-container-low": "#f3f4f6",
                "surface-container-high": "#e7e8ea",
                "surface-dim": "#d9dadc",
                "secondary": "#712ae2",
                "inverse-surface": "#2e3132",
                "on-background": "#191c1e",
                "on-error": "#ffffff",
                "on-secondary-container": "#fffbff",
                "primary-fixed-dim": "#b4c5ff",
                "primary-fixed": "#dbe1ff",
                "outline": "#737686",
                "surface-container": "#edeef0",
                "background": "#f8f9fb",
                "error-container": "#ffdad6",
                "error": "#ba1a1a",
                "surface-container-highest": "#e1e2e4",
                "on-secondary-fixed": "#25005a",
                "surface": "#f8f9fb",
                "on-surface": "#191c1e",
                "on-tertiary-fixed-variant": "#3f465c",
                "on-primary-container": "#eeefff",
                "outline-variant": "#c3c6d7",
                "inverse-on-surface": "#f0f1f3",
                "on-secondary": "#ffffff"
            },
            borderRadius: {
                DEFAULT: "0.25rem",
                lg: "0.5rem",
                xl: "0.75rem",
                full: "9999px"
            },
            spacing: {
                "container-max": "1280px",
                "gutter-mobile": "16px",
                "margin-desktop": "40px",
                "gutter-desktop": "24px",
                "margin-mobile": "20px",
                "unit": "4px"
            },
            fontFamily: {
                "caption": ["Inter"],
                "body-lg": ["Inter"],
                "headline-lg": ["Plus Jakarta Sans"],
                "headline-lg-mobile": ["Plus Jakarta Sans"],
                "headline-md": ["Plus Jakarta Sans"],
                "display-lg": ["Plus Jakarta Sans"],
                "body-md": ["Inter"],
                "label-md": ["Inter"]
            },
            fontSize: {
                "caption": ["12px", { lineHeight: "1.4", fontWeight: "400" }],
                "body-lg": ["18px", { lineHeight: "1.6", fontWeight: "400" }],
                "headline-lg": ["32px", { lineHeight: "1.2", letterSpacing: "-0.01em", fontWeight: "700" }],
                "headline-lg-mobile": ["24px", { lineHeight: "1.2", fontWeight: "700" }],
                "headline-md": ["24px", { lineHeight: "1.3", fontWeight: "600" }],
                "display-lg": ["48px", { lineHeight: "1.1", letterSpacing: "-0.02em", fontWeight: "800" }],
                "body-md": ["16px", { lineHeight: "1.5", fontWeight: "400" }],
                "label-md": ["14px", { lineHeight: "1.2", letterSpacing: "0.05em", fontWeight: "600" }]
            }
        }
    },
    plugins: [
        require("@tailwindcss/forms"),
        require("@tailwindcss/container-queries")
    ]
};
