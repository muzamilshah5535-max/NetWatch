<img src="docs/netwatch.svg" width="80" alt="NetWatch shield">

# NetWatch

NetWatch is a Windows desktop app for IT administrators. Find devices on a local network, review router status, troubleshoot connectivity and export reports from one workspace.

[Stable download · 0.5.14](https://github.com/muzamilshah5535-max/NetWatch/releases/tag/v0.5.14-build.70) · [Preview source · 0.6.3](https://github.com/muzamilshah5535-max/NetWatch/tree/feature/netwatch-brand) · [Release notes](CHANGELOG.md)

## Choose a build

| Build | What to expect |
| --- | --- |
| Stable 0.5.14 | Local discovery, DNS monitoring and read-only Huawei synchronization. Confirmed on the HG8145V5. |
| Preview 0.6.3 | Dashboard, device profiles, diagnostics, usage estimates, reports, dark mode and multilingual navigation. Physical router validation is pending. |

Download the preview from [Windows build artifacts](https://github.com/muzamilshah5535-max/NetWatch/actions/runs/52321750437). GitHub requires sign-in for artifacts and retains these packages for 30 days. Extract the artifact, then run the installer or unpack the portable ZIP.

## Preview dashboard

![NetWatch dark dashboard with sample devices](docs/dashboard-dark.png)

[View the light theme](docs/dashboard-light.png). Both screenshots use simulated devices.

## Start with the local inventory

1. On Windows 10 or 11 x64 with .NET Framework 4.8, run NetWatch. Both packages use `%LOCALAPPDATA%\NetWatch`. Back up this folder before testing a preview.
2. Choose **Refresh devices**. Press **Ctrl+F** to search by name, IP or MAC. Double-click a row for its profile.
3. For compatible Huawei firmware, open **Routers** and connect. Automatic refresh is optional. Other routers can use local inventory without a login.
4. Open **Network health** to test connectivity from this PC. Use **Alerts & reports** to export CSV or print to PDF.

Use the language menu for English, Urdu, Arabic or Spanish. Some technical messages remain in English. Select **?** for help with the current page.

## Understand the data

- Local entries can be stale. Router association, a LAN response and internet access are separate signals.
- Rates depend on router firmware. Usage estimates integrate consecutive rate samples and omit gaps. They may include local traffic.
- DNS monitoring is opt-in. Only requests reaching this PC appear. VPNs, caching and encrypted DNS can limit visibility. Requests cannot prove page visits.
- Direct device blocking is unavailable. Manage access rules in the router's administration interface.

## Privacy and security

Use only on networks you are authorized to administer. Inform users before collecting DNS records. Protect exports and saved device history. The installer adds local-subnet firewall rules for DNS on port 53.

Router credentials stay in memory. Prefer HTTPS with a valid certificate. HTTP exposes credentials to interception. Never include credentials or session cookies in reports.

## Development

The Windows workflow reconstructs the verified source archive, applies the PowerShell patches in `build/`, runs regression tests and packages the WPF app. See the [preview workflow](https://github.com/muzamilshah5535-max/NetWatch/blob/feature/netwatch-brand/.github/workflows/windows-release.yml) and [roadmap](PRODUCT-ROADMAP.md).
