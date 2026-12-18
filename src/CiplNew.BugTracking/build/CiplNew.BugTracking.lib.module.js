export function afterStarted() {
  const report = (message, stack) => {
    DotNet.invokeMethodAsync("CiplNew.BugTracking", "NotifyBrowserError", message || "Browser error", stack || "");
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
