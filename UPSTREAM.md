# Source provenance

buraakoztoprak/socksproject, tag v2.0.21, commit 2458c858715684b81d5578190697d98593cb0fba. The repository owner states that the author permits this use.

- `app/` is native/NeviSocks and `helper/` is native/NeviAppScope.
- `socks/app-scope/2.0.20/` holds the author's engine package byte for byte (ZIP SHA-256 618d8ac7569bca69585c1caecd69f905cff11efd116ea86b167e66e3493f5c87), including the licenses of WinDivert and TraceEvent.

Changes in `app/`: application name, data folder and window title; updates and engine downloads come from this repository's releases and commits; a quiet update check at startup; PreviousVersion.cs imports 1.x settings; EngineBootstrap.cs finds or downloads sing-box for installations that lack `engine/sing-box.exe`.

The TUN mode uses the unmodified official sing-box 1.14.2 (GPL): https://github.com/SagerNet/sing-box/tree/v1.14.2
