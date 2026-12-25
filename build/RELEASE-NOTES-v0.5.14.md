# NetWatch 0.5.14 — correct Huawei device status fields

- Corrects the Huawei USERDevice field positions using the documented schema.
- Reads DevStatus from argument 6, PortType from argument 7, and connection Time from argument 8.
- Reads DeviceType from argument 12 instead of the IPv6Enabled flag at argument 11.
- Retains DevType, alias and user-selected device type separately.
- Parses optional per-device send/receive byte counters when present in USERDevice.
- Supports USERDeviceNew RealMacAddr fallback.
- Keeps status, connection duration and link type in the existing Huawei Router table.
- Adds regression tests for Online/Offline, WIFI/ETH, duration, correct device type, USERDeviceNew MAC fallback and optional rate counters.

## Verification boundary

CI tests the positional parser and tracker using controlled Huawei response fixtures, plus the DNS/device-name/network parser tests, WPF build, startup smoke test, installer generation and silent installation/uninstallation.

The user confirmed that the Huawei router connection works on v0.5.10. v0.5.14 corrects the field positions using independent Huawei ONT implementations, but the final Online/Offline display and the availability of per-device rates still need confirmation on the user's ISP-customized HG8145V5.

The Huawei integration remains read-only. No router block/unblock operations are added in this release.
