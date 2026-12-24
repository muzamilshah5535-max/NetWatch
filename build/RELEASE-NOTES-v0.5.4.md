# NetWatch 0.5.4

- Adds best-effort device hostname lookup using DNS PTR (reverse DNS) followed by Windows NetBIOS name-table lookup.
- Name lookups run in the background so unreachable devices do not freeze the interface.
- Limits hostname attempts to once per address until the user refreshes the device list; Refresh devices retries unresolved names.
- Keeps the name as Unknown when the device does not publish a name; no names are guessed.
- Includes offline regression tests for common NetBIOS name-table responses.

## Notes

Some clients, particularly mobile devices and IoT devices, may not publish a hostname over PTR or NetBIOS. Their display label may still only be available in the router's DHCP lease/client list.

This remains a DNS-monitoring and LAN-neighbor observation release. It does not implement router API integration or per-device byte-accurate bandwidth measurements.
