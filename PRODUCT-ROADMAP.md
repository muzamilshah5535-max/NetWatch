# NetWatch product roadmap

NetWatch is intended to become an all-in-one desktop IT and network operations tool.

## Available in the current development line

- Local IPv4 device discovery with IP and MAC information.
- Best-effort device names from reverse DNS and Windows NetBIOS.
- Huawei router connected-device synchronization on firmware variants compatible with the implemented login profile.
- Device Status view using the latest successful router snapshot.
- Local last-seen inventory that is marked Not checked after application restart until synchronization succeeds.
- Optional local DNS listener and DNS query metadata.

## Next implementation stages

### 1. Device status and inventory
- Add periodic router refresh with a user-configurable interval.
- Distinguish router-reported presence from basic IP reachability.
- Add device labels, notes, groups, and vendor lookup.
- Add new-device and device-disappeared alerts.

### 2. Domain activity
- Attribute DNS records to the requesting LAN IP when the local listener receives the queries.
- Add per-device domain timelines, query counts, filters, and export.
- Clearly indicate when a device uses a different resolver, encrypted DNS, VPN, or cached data. Do not present DNS metadata as a complete browsing history.

### 3. Network health and diagnostics
- Gateway and internet reachability checks.
- Latency, packet loss, DNS lookup tests, traceroute, and subnet diagnostics.
- WAN/router status and event history where the firmware exposes reliable read-only data.

### 4. Bandwidth and usage
- Parse optional per-client TrafficSendRate / TrafficRecvRate byte-per-second counters from Huawei USERDevice records where the firmware exposes them.
- Validate whether the exact ISP-customized HG8145V5 returns non-zero per-device counters on the user's devices.
- If gateway per-client counters are unavailable, clearly label any alternative measurement as host-only or interface-wide rather than inventing per-device values.
- Display live upload/download rates when router counters are present; add rate history and time-range summaries only after validating update frequency and stability.

### 5. Device access management
- Research MAC-filter and per-SSID access-control pages for the exact router firmware.
- Implement block/unblock only after endpoint, token, account permission, and read-after-write behavior are verified on the target firmware.
- Require explicit confirmation, show the exact device/MAC being changed, log each action, provide rollback, and prevent blocking the router or the administrator's active management device.
- Do not make this feature available on unsupported firmware.

### 6. IT workspace and reporting
- Unified overview dashboard.
- Network topology view.
- Device inventory exports and scheduled reports.
- Searchable event and alert history.
- Additional diagnostics and system health tools.

## Engineering constraints

- Preserve the working v0.5.10 Huawei login sequence.
- Keep router credentials, cookies and tokens out of logs and local history.
- Separate read-only monitoring from router write operations.
- Do not claim per-device bandwidth without per-device counters.
- Do not claim complete websites/browsing history from DNS queries.
- Build and test an installable Windows application for every release.
- Use controlled fixtures in CI, then separately verify new router-specific behavior on the real target firmware.
