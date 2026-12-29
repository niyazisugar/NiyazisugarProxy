# Nevi application routing mode (experimental)

This helper redirects IPv4 TCP connections of newly started processes whose full executable paths match the selected launcher or the same-directory metin2client.bin. Existing processes, other paths, UDP and IPv6 retain normal Windows networking. Close the selected game before enabling this mode.

The helper uses kernel process events to identify executable paths and the TCP owner table to attribute each initial SYN. It does not depend on OpenProcess query access, a system proxy, a TUN adapter, route changes or DNS replacement. It retains an initial SYN when identity is unavailable rather than silently opening that connection directly. PID stop events are matched by process generation; reconnects get fresh attribution and separate relay ports.

This is an optional trial, not a verified fix on the user's Windows 11 Mobile Hotspot and actual game. CI exercises three identical executables in distinct directories, four connections each, immediate first connect, denied process query, authenticated SOCKS and unchanged routes.

The original routing mode remains the default. Enable "Uygulama modu (deneme, IPv4 TCP)" before connecting to try this helper. It is downloaded and verified automatically by the native UI.

Dependencies:
- WinDivert 2.2.2, unmodified signed x64 binaries from https://github.com/basil00/WinDivert/releases/tag/v2.2.2 . Source and license: https://github.com/basil00/WinDivert . Included distribution license must accompany the binaries.
- Microsoft.Diagnostics.Tracing.TraceEvent 3.2.8: https://github.com/microsoft/perfview ; included MIT license.
- Microsoft .NET support libraries supplied through NuGet, MIT license. The helper targets the installed .NET Framework 4.8; it does not require a separate modern .NET installation.

Configuration with credentials is stored in a user-private runtime directory and removed immediately after the helper reads it. Credentials are not written to logs. UI exit and stop terminate the helper through an owned Windows job; the helper also watches its parent process.

Known scope: IPv4 TCP only. IPv6 and UDP are not redirected. Actual Wi-Fi hotspot/ICS and game anti-cheat compatibility require a user trial.
