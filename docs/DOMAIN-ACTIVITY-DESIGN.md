# Per-device domain activity — implementation design

## Goal

Add a useful, honest per-device view of DNS domain activity without presenting DNS observations as a complete browser history. This is the next monitoring feature after the v0.5.14 router-backed inventory and status work.

## What the feature will show

For each LAN device, the Activity view should show:

- Client IP address observed by NetWatch's DNS listener.
- Domain name (normalized to lowercase IDNA ASCII for matching, with a readable display form).
- Query type (A, AAAA, HTTPS/SVCB, PTR, etc.).
- First seen, most recent query time, and query count.
- Response outcome when the DNS listener can determine it (success, no data, name error, timeout, upstream error).
- A clear source label: observed by NetWatch DNS listener, imported from another supported source, or unavailable.

The device should be joined to the inventory using IP address at event time and, where possible, the router snapshot's MAC address. Do not join solely on hostname because hostnames are not unique (the user's router has multiple devices with the same advertised name). Preserve the IP and MAC observed at the time of the event so DHCP changes do not rewrite history.

## Data model

Introduce a DNS activity record with:

- EventId
- ObservedAtUtc
- ClientIp
- ClientMac (nullable; resolved from the latest matching router inventory snapshot)
- Domain
- QueryType
- ResponseCode
- DurationMilliseconds (nullable)
- ObservationSource

Use UTC internally and convert to local time only for display. Keep raw DNS packet parsing separate from aggregation and UI code. The existing DNS packet parser and DomainEvent model should remain backward compatible.

## Attribution rules

1. Attribute a query to the source IP of the DNS packet received by the local listener. Do not infer the client from the DNS answer or from the upstream resolver.
2. If a query arrives from localhost or the NetWatch host itself, label it as Local host rather than assigning it to a router device.
3. If the source IP is not in the latest device inventory, retain the event under an Unknown/unmatched client grouping; do not discard it.
4. Resolve MAC/name from the router inventory as-of the event time when history is available. If that is not available, show the source IP and mark the device identity as unresolved.
5. Deduplicate retransmissions only when the tuple (client IP, normalized domain, query type, transaction ID, short time window) matches. Keep a raw-event count so repeated queries remain visible in aggregate counts.
6. Do not attribute queries forwarded by the local DNS listener to the upstream resolver as if the upstream resolver were the client.

## UI

Add a Domain Activity section to the main navigation, not another status-only tab. It should include:

- A summary strip: unique client devices, unique domains, total observed queries, and time window.
- A searchable/filterable event table: time, device, client IP, domain, query type, response.
- A per-device detail view with recent domains and query counts.
- Filters for device, domain substring, query type, response status, and time range.
- Export of the currently filtered records to CSV.
- A visible coverage notice explaining that only queries sent to the NetWatch listener are observed.

The UI must never label this data as "websites visited" or imply page-level browsing history. Use labels such as "DNS domains observed" and "Recent domain requests".

## Coverage and privacy

DNS logs are incomplete by design. A device may not appear when it uses another DNS resolver, encrypted DNS (DoH/DoT), a VPN, cached DNS answers, or hard-coded IP addresses. A DNS domain does not reveal the specific page path or page contents. NetWatch must not attempt TLS interception or collect page contents, credentials, messages, or full URLs.

Keep collection opt-in. Provide pause/clear controls and a configurable retention period. Do not store router credentials, session cookies, or login tokens in activity records or diagnostics. CSV export should contain only the fields visible in the activity table and should not include secrets.

## Tests required before release

- IPv4 and IPv6 client source attribution.
- Multiple devices requesting the same domain remain separate.
- Same hostname on different MAC/IP devices does not merge identities.
- DHCP address change does not rewrite prior event attribution.
- Localhost and unmatched-client handling.
- Query type and response-code parsing.
- Retransmission/deduplication behavior.
- UTC storage and local-time display.
- CSV escaping for commas, quotes, Unicode and newlines.
- Retention cleanup and pause/clear behavior.
- Existing DNS parser, router login, Huawei field mapping, device presence, installer and startup tests remain green.

## Implementation sequence

1. Inspect the existing DnsMonitor, DomainEvent and DomainEventStore implementation in the reconstructed source tree.
2. Extend the event model and persistence compatibly; add unit tests first.
3. Add the aggregation/query layer and CSV export.
4. Integrate the new navigation view and filters.
5. Run CI and install/startup checks.
6. Validate on the user's authorized LAN with a test client explicitly configured to use NetWatch as its DNS resolver. Confirm the source IP shown in NetWatch matches that test client.
7. Release only after the user confirms real-client attribution. Do not claim coverage for clients that do not send DNS to NetWatch.

## Research references

- Microsoft Learn, DNS query and lookup behavior: https://learn.microsoft.com/en-us/windows-server/networking/dns/queries-lookups
- Microsoft Sentinel DNS normalization fields (including source IP and query name): https://learn.microsoft.com/en-us/azure/sentinel/normalization-schema-dns
- Microsoft Learn, DNS logging and diagnostics: https://learn.microsoft.com/en-us/windows-server/networking/dns/dns-logging-and-diagnostics
- Windows DNS proxy reference implementation (service lifecycle and DNS forwarding considerations): https://github.com/kingfisher63/windows_dnsproxy

These references inform the event fields and DNS behavior; they do not establish that every device's DNS traffic is visible to NetWatch.
