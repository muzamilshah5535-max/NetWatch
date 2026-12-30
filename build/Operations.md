# NetWatch 0.6.6 • Windows preview

Install with NetWatch-Setup.exe or extract the portable ZIP and run NetWatch.exe on Windows with .NET Framework 4.8. Back up %LOCALAPPDATA%\NetWatch before testing. Both packages share that folder.

1. Connect under Routers using your own router credentials. Router access is read-only. Double-click a row to check LAN response, edit local labels and see recent observations. Use the router's own admin page for access rules. ICMP silence is inconclusive. Device internet status remains unknown.
2. Enable automatic refresh. Usage begins after consecutive rate samples for an online device with a valid MAC. Each interval uses the mean of the two endpoint rates. Long gaps are skipped. Estimates can include local traffic and miss bursts. Missing samples cannot establish zero usage.
3. The dashboard shows last sync time, summed reported rates, recent changes and saved inventory. Data usage shows local calendar periods. Connection history and annotations use MAC identity and can split when a MAC rotates.
4. Network health runs only on request from this computer. It contacts the gateway, example.com and 1.1.1.1. Topology groups router-reported links.
5. DNS monitor is opt-in. Use only on an authorized network with appropriate notice. Only clients using this listener appear. Cached, encrypted and VPN traffic can be absent. DNS requests do not prove page visits. Stop the listener before changing DNS settings or clearing saved history.
6. Alerts & reports exports local CSV and printable reports. Choose Microsoft Print to PDF to save a PDF. Protect these files. Activity log keeps 1,000 entries. Rates, usage and DNS files persist locally across uninstall. Close NetWatch before archiving or removing saved data.

This is a preview. The Huawei login and device parser are retained from the earlier release. Verify with your router before relying on the measurements.

Use DNS history for a custom local date range or to clear old requests after stopping collection. Standard filters use the latest 5,000 records. The dashboard flags duplicate active IP addresses from router snapshots. Vendor is a manual label.

Version 0.6.2 adds a language menu, right-to-left navigation, light and dark appearance and a circular help button for the active section. Local network mode works without router credentials. It combines LAN observations with saved router records and cannot validate device status or traffic. Huawei is the only live router integration. Technical messages and some controls remain in English.
Version 0.6.2 introduces a scrollable navigation rail, local inventory summary, improved grid contrast and device search feedback.

Version 0.6.3 adds the new shield icon, dashboard shortcuts and Ctrl+F for device search.

Apps on this PC shows established non-loopback TCP connections per local process. Optional refresh stops when leaving. Only manual CSV export saves these observations.
DNS Stop now leaves router synchronization running. Dashboard separates local-only and unverified router records and explains missing rate samples. Failed refreshes interrupt usage estimates.
Bandwidth shows live rates for one local Windows adapter every two seconds while open. Copy summary provides counts and parser diagnostics only. No other device traffic is inferred.
