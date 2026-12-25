# NetWatch 0.5.13 — accurate router-reported device status

- Adds the Huawei router's explicit per-device Online / Offline status to the existing Huawei Router table.
- Parses the router's DevStatus and connection-duration fields.
- Shows the last time NetWatch observed a device as Online.
- Keeps absent rows as Not listed instead of inferring they are Offline.
- Displays Not reported for unknown status values instead of guessing.
- Removes the redundant separate Device Status tab; status is integrated with the router's device list.
- Adds parser and tracker regression tests for Online, Offline, unknown, Not listed, connection duration, and last-seen behavior.
- Preserves the working v0.5.10 persistent Huawei login implementation.

## Verification boundary

CI tests parsing and state handling with controlled fixtures, plus application build, startup, installer and uninstaller. The user has confirmed the existing router connection works on their HG8145V5. The corrected field mapping and visible statuses still need confirmation against that exact ISP-customized firmware after installation.

This release does not add router write operations or claim per-device bandwidth data.
