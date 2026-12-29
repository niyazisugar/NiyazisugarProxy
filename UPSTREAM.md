# Source provenance

Adapted at the user's explicit request from buraakoztoprak/socksproject:
https://github.com/buraakoztoprak/socksproject

NetworkRoutes.cs follows native/NeviSocks/NetworkRoutes.cs (physical IPv4 route and Windows alias selection).
RoutingConfig.cs adapts native/NeviSocks/Core.cs and NeviSOCKS.ps1 (TUN, DNS and outbound binding). NiyazisugarProxy keeps its own updater, UI and selected client paths. The source's fixed Sezar2 destination exception is optional instead of globally enabled.

The engine remains unmodified official sing-box 1.14.2; its source and license are linked in README.md and bundled in the installer ZIP.

## Version 2.0.21 (adapted in v1.6.0)

Source state: commit 2458c858715684b81d5578190697d98593cb0fba. The interface was not taken over.

- scope/ adapts native/NeviAppScope (per-client proxy sessions, WinDivert redirection, process events, socket audit, half-close handling) and its tests. Changes: requests, metrics and logs use the standard streams, so credentials are not written to disk; web ports stay direct except towards the configured server IP; other programs are not logged; a started process is known immediately.
- ScopeBundle.cs adapts AppScopeBundle.cs. The engine is built from this repository and downloaded from this repository's own release.
- ClientTabs.cs, TrafficRates.cs and TcpComparison.cs adapt the files of the same purpose.
- NetworkRoutes, the engine self-loop guard and the TUN mode were already present.
