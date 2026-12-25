# NetWatch 0.5.15 — domain and traffic analytics

NetWatch is a Windows desktop network visibility utility being developed toward an all-in-one IT and network operations workspace.

## What is new in 0.5.15

- Adds domain request summaries grouped by the client IP observed by NetWatch's DNS listener and the requested domain.
- Adds device-IP, domain-search and time-range filters, a recent-request table and CSV export.
- Retains a larger local DNS event window for the activity view.
- Adds local history for router-provided per-device upload/download rate samples.
- Adds CSV export for saved traffic-rate samples.
- Adds optional serial Huawei router auto-refresh at 15, 30 or 60 seconds after a successful router connection.

## Domain activity and coverage

Domain activity contains only DNS queries received by NetWatch's optional local DNS listener. The listener records the source IP of the requesting client before forwarding the query to the configured upstream resolver.

This is DNS request metadata, not a list of websites visited. A DNS request does not prove that a page was opened and does not reveal a full URL, page path or page contents. A device may not appear when it uses another DNS resolver, encrypted DNS (DoH/DoT/DoQ), a VPN, a cached answer or a direct IP connection.

New DNS events persist the source IP and, when the current inventory has a matching record, the event-time MAC address and device name. Summaries and filters use the MAC address as the device key, so one device can retain its activity when DHCP changes its IP. Events for devices not yet present in the inventory and older four-column history records remain IP-only; their MAC is blank and the display name is not guaranteed to be historical.

## Traffic history

Traffic history stores samples only when the Huawei router supplies both per-device receive and send rate fields. The displayed values are instantaneous bytes per second, not cumulative byte totals or data usage over a billing period. NetWatch does not estimate missing per-device rates from the Windows PC's network adapter or from other devices.

A router firmware that omits per-device counters will produce no new per-device traffic sample. Whether the ISP-customized HG8145V5 supplies usable non-zero counters must be verified on the target router; automated fixture tests do not prove physical-router behavior.

## Existing Huawei integration

The Huawei integration remains read-only. The v0.5.10 persistent login flow and the v0.5.14 USERDevice field mapping are preserved:

- DevStatus: argument 6.
- PortType: argument 7.
- Connection duration (Time): argument 8.
- DeviceType: argument 12.
- Optional TrafficSendRate / TrafficRecvRate: USERDevice arguments 16 / 17 when supplied by the firmware.
- USERDeviceNew argument 16 remains the RealMacAddr fallback.

The auto-refresh timer uses the existing router synchronization path and does not permit overlapping refreshes. Router credentials, session cookies and tokens are not written to DNS or traffic history.

## Existing capabilities

- Local IPv4 device discovery with IP and MAC information.
- Best-effort hostname lookup using reverse DNS and Windows NetBIOS.
- Huawei HG8145V5 / related ONT connected-device synchronization on compatible firmware.
- Router-reported status, connection type and duration in the Huawei Router table.
- Local last-seen-online history.
- Optional local DNS listener and DNS-query metadata.
- Copyable router diagnostics that exclude passwords and session cookies.

## Limitations and security

DNS collection is opt-in and only observes traffic actually sent to NetWatch's listener. NetWatch does not decrypt HTTPS, intercept TLS or collect page contents, messages, credentials or full URLs.

Device blocking is not enabled. Router access-control changes require exact-firmware research and read-after-write validation before they can be exposed.

Use NetWatch only on networks you own or are authorized to administer.
