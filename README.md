# NiyaziSUGAR Proxy

Windows app that opens game clients through SOCKS5 proxies, with a separate proxy for every client tab.

Since 2.1.0 this is [buraakoztoprak/socksproject](https://github.com/buraakoztoprak/socksproject) 2.0.21 with the author's permission as reported by the repository owner. Behaviour and interface are unchanged; the name, update source and take-over of 1.x settings differ. See UPSTREAM.md. The earlier 1.x app is available at tag `v1.6.0`.

## Installation

Download `NiyazisugarProxy-Windows-x64.zip` from [Releases](../../releases/latest), extract it and run `NiyazisugarProxy.exe`. Versions 1.x update from inside the app; their proxy list, game file and client tabs are taken over and the old files are kept.

## Use

1. **Bağlan** starts the engine. The first start downloads it from this repository and verifies its SHA-256.
2. Pick a proxy and a game file in a client tab, then **Client aç**. Repeat in other tabs for other proxies.

Only clients opened from the app use a proxy. The per-client mode covers IPv4 TCP; UDP and IPv6 use the normal connection. Clearing the checkbox selects the older TUN mode with sing-box. The per-client engine uses the signed WinDivert 2.2.2 driver, which antivirus or anti-cheat software may reject.

## Layout

- `app/` application source, `app/build.ps1` compiles it
- `helper/` source of the per-client engine (NeviAppScope)
- `socks/app-scope/2.0.20/` the published engine package, downloaded by commit
- `tests/` test client

## Publishing

Change the version in `app/Main.cs` (three places) and `app/build.ps1`, then push to `main`. GitHub Actions tests on Windows and publishes the release with `update.json`, which the app reads for updates.
