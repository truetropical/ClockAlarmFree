using System;
using System.Threading.Tasks;

#if WINDOWS_STORE
using Windows.Services.Store;
#endif

namespace ClockAlarmWidget.App
{
    /// <summary>
    /// Manages the Pro licence state.
    ///
    /// LIFETIME MODEL
    /// ──────────────
    /// Pro is purchased once and never revoked. The flag HasEverBeenPro in
    /// settings.json is the persistent record. On startup, SettingsService.Load
    /// calls GrantLifetimePro() when it sees that flag, which sets _isPro = true
    /// before any Store check happens. Store checks can only add to this — they
    /// can never subtract.
    /// </summary>
    public static class LicenceService
    {
        private const string ProAddonId = "ProUpgrade";

        // ── Internal state ────────────────────────────────────────────
        private static bool _isPro = false;

        // ── Simulate Pro in dev builds (remove before publishing) ─────
#if DEBUG
        private static bool _simulatePro = false;
#endif

        // ── Public read accessor ──────────────────────────────────────
        public static bool IsPro
        {
            get
            {
#if DEBUG
                if (_simulatePro) return true;
#endif
                return _isPro;
            }
        }

        /// <summary>
        /// Fired whenever the Pro status transitions from false → true.
        /// (It never transitions the other way — Pro is lifetime.)
        /// </summary>
        public static event EventHandler? ProStatusChanged;

        // ════════════════════════════════════════════════════════════════
        // Called by SettingsService.Load when HasEverBeenPro == true.
        // Permanently unlocks Pro without requiring a Store call.
        // ════════════════════════════════════════════════════════════════
        public static void GrantLifetimePro()
        {
            if (_isPro) return;   // already unlocked, no-op
            _isPro = true;
            // Note: we do NOT fire ProStatusChanged here because this is
            // called during settings load before the UI exists. MainWindow
            // calls ShowProMenuItems() after load anyway.
        }

        // ════════════════════════════════════════════════════════════════
        // Store purchase flow
        // ════════════════════════════════════════════════════════════════
        public static async Task<bool> PurchaseProAsync()
        {
#if WINDOWS_STORE
            try
            {
                var context = StoreContext.GetDefault();
                var result  = await context.RequestPurchaseAsync(ProAddonId);

                if (result.Status == StorePurchaseStatus.Succeeded ||
                    result.Status == StorePurchaseStatus.AlreadyPurchased)
                {
                    SetPro();
                    return true;
                }
                return false;
            }
            catch
            {
                return false;
            }
#else
            // Non-Store dev path — simulate a successful purchase
            await Task.Delay(500);
            SetPro();
            return true;
#endif
        }

        // ════════════════════════════════════════════════════════════════
        // Check licence against the Store (called on app start if needed)
        // ════════════════════════════════════════════════════════════════
        public static async Task CheckLicenceAsync()
        {
            // If already Pro (from persisted lifetime flag), nothing to do.
            if (IsPro) return;

#if WINDOWS_STORE
            try
            {
                var context  = StoreContext.GetDefault();
                var appLicence = await context.GetAppLicenseAsync();

                if (appLicence.AddOnLicenses.TryGetValue(ProAddonId, out var addonLicence)
                    && addonLicence.IsActive)
                {
                    SetPro();
                }
            }
            catch { /* Store unavailable — rely on persisted HasEverBeenPro */ }
#else
            await Task.CompletedTask;
#endif
        }

        // ════════════════════════════════════════════════════════════════
        // Dev helper — remove before publishing
        // ════════════════════════════════════════════════════════════════
#if DEBUG
        public static void SimulatePro(bool value)
        {
            _simulatePro = value;
            if (value) ProStatusChanged?.Invoke(null, EventArgs.Empty);
        }
#endif

        // ════════════════════════════════════════════════════════════════
        // Private helpers
        // ════════════════════════════════════════════════════════════════
        private static void SetPro()
        {
            if (_isPro) return;
            _isPro = true;
            ProStatusChanged?.Invoke(null, EventArgs.Empty);
        }
    }
}
