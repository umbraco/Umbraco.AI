/** Calls back while the user is at the page. Returns the call that stops it. */
export function uaiWatchActivity(onActivity: () => void): () => void {
    const events = ["pointerdown", "pointermove", "keydown", "wheel", "touchstart", "focus"] as const;
    const onVisibility = () => {
        if (document.visibilityState === "visible") onActivity();
    };
    events.forEach((name) => window.addEventListener(name, onActivity, { passive: true }));
    document.addEventListener("visibilitychange", onVisibility);
    return () => {
        events.forEach((name) => window.removeEventListener(name, onActivity));
        document.removeEventListener("visibilitychange", onVisibility);
    };
}
