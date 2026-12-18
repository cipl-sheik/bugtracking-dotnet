export function afterStarted() {
  const report = (message, stack) => {
    DotNet.invokeMethodAsync("CiplNew.BugTracking", "NotifyBrowserError", message || "Browser error", stack || "");
  };

  const originalError = console.error.bind(console);
  console.error = (...args) => {
    try {
      const text = args.map((value) => {
        if (value == null) return "";
        if (value.stack) return String(value.stack);
        if (value.message) return String(value.message);
        return String(value);
      }).join("\n");
      if (text && /Exception|Error:/i.test(text))
        report(text, "");
    } catch (ignored) {
    }
    originalError(...args);
  };

  window.addEventListener("error", (event) => {
    const error = event.error;
    report(event.message, error && error.stack);
  });

  window.addEventListener("unhandledrejection", (event) => {
    const reason = event.reason;
    const message = reason && reason.message ? reason.message : String(reason);
    report(message, reason && reason.stack);
  });
}
