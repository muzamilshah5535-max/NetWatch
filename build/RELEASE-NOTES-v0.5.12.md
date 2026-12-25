# NetWatch 0.5.12 — device presence and last-seen history

- Adds a dedicated Device Status tab with Online, Offline, and Not checked states.
- Derives status from the latest successful Huawei connected-device snapshot.
- Retains last-seen time and device inventory locally for the current Windows user.
- Marks stored devices Not checked after application restart until a new successful router snapshot arrives.
- Does not change presence state when a router refresh fails.
- Adds regression tests for online/offline transitions, last-seen retention, and persistence.
- Keeps Huawei integration read-only and preserves the v0.5.10 persistent login connection.

## Verification boundary

CI tests the presence tracker using controlled router-device fixtures and tests the application build, startup, installer, and uninstaller. The user has separately confirmed that v0.5.10 synchronizes with their physical Huawei router and displays device names. The new presence-history feature still requires a check on that router after installing this release.

Per-device bandwidth and device blocking are not enabled in this release. Their implementation depends on router-specific telemetry and access-control endpoints, which must be verified on the ISP-customized firmware before making changes to a live network.
