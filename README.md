# NetWatch

Windows desktop DNS metadata monitor. The Windows build workflow compiles the WPF app, runs parser regression tests, smoke-tests application startup, creates a Windows installer and portable ZIP, and publishes both in a GitHub Release.

See the latest successful release for `NetWatch-Setup.exe`.

This application records DNS lookup metadata only. It does not inspect HTTPS page contents, messages, credentials, or full URLs. It does not import router client tables or measure per-device bandwidth. Use it only on networks you are authorized to monitor.
