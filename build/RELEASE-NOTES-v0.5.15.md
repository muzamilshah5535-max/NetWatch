# NetWatch 0.5.15

## Domain and traffic analytics

- Adds domain summaries grouped by observed client IP and domain, with request counts and last-request timestamps.
- Adds device, domain-search and time-range filters plus filtered DNS CSV export.
- Makes additional recent DNS records available to the activity screen.
- Adds persistent history and CSV export for complete Huawei per-device upload/download rate samples.
- Adds optional 15/30/60-second Huawei router refresh after a successful connection.

## Important interpretation

- DNS entries are requests received by NetWatch's local DNS listener. They are not proof that a page was opened and are not complete browsing history.
- New DNS entries persist the source client IP and event-time MAC/name when available, and analytics groups by MAC to survive DHCP IP changes. Older four-column DNS records and events unmatched to the inventory remain IP-only.
- Traffic values are instantaneous router-supplied bytes per second, not total data usage. Samples are stored only when both per-device rate fields are supplied.
- Per-device traffic availability on an ISP-customized Huawei HG8145V5 requires separate physical-router verification.

## Preserved behavior

- Keeps the known v0.5.14 Huawei USERDevice field mapping.
- Keeps the persistent Huawei login/token request sequence.
- Huawei integration remains read-only; no router access-control settings are changed.
