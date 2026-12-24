# NetWatch 0.5.4 — Windows desktop DNS monitor

NetWatch is a Windows desktop utility for observing IPv4 LAN neighbors and recording DNS query metadata sent to its local DNS listener.

## Device names

NetWatch 0.5.4 attempts best-effort hostname discovery for each observed LAN address:
1. DNS reverse lookup (PTR) using the DNS configuration active on the PC.
2. Windows NetBIOS name-table lookup for devices that answer NetBIOS name queries.

A given address is checked once per refresh. Use **Refresh devices** to retry unresolved names. NetWatch leaves the name as Unknown when a device does not publish a hostname or blocks those lookups; it does not fabricate friendly names.

Android, iPhone, printers, smart TVs and other devices may not expose NetBIOS names; many routers also do not publish DHCP hostnames through reverse DNS. The router's DHCP client/lease table is generally the authoritative place to view its configured device label.

## DNS monitoring

To collect DNS requests from other devices, those devices must be configured by the network administrator to use this PC's displayed LAN IP address as their DNS server. NetWatch forwards DNS requests to the configured upstream resolver and records requesting IP and requested domain.

DNS requests are metadata, not proof a page loaded. NetWatch does not decrypt HTTPS or collect page contents, credentials, messages, or full URLs.

## Limitations

- ARP observations are local-subnet only and can be stale.
- Device names are best-effort and depend on the client and network exposing them.
- Devices using a VPN, encrypted DNS, cached DNS answers, or another DNS path may bypass the local DNS monitor.
- No router API integration or per-device byte-accurate bandwidth accounting is included in this release.

Use only on networks you own or are authorized to administer. Coordinate active name discovery and DNS configuration with the network administrator.
