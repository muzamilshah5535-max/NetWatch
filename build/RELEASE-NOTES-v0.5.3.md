# NetWatch 0.5.3

- Adds best-effort device hostname lookup using DNS PTR (reverse DNS) followed by Windows NetBIOS name-table lookup.
- Name lookups run asynchronously so unreachable devices do not freeze the interface.
- Keeps the device name as Unknown when the device does not publish a name; no names are guessed.
- Adds offline regression tests for parsing common NetBIOS name-table responses.
- Updates the Devices tab explanation to describe hostname lookup limitations.

## Notes

Some clients, particularly mobile devices and IoT devices, may not publish a hostname over PTR or NetBIOS. Their display label may still only be available in the router's DHCP lease/client list.

This remains a DNS-monitoring and LAN-neighbor observation release. It does not implement router API integration or per-device byte-accurate bandwidth measurements.
