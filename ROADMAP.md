# Roadmap — WebSdrCatSync

## Release preparation

| Item | Status |
|---|---|
| Pardinho, classic WebSDR, FT-891/OmniRig, Sync, and Mute on TX | PASS — manual validation reported by the maintainer |
| Display scaling at 100% and 125% | PASS — manual validation reported by the maintainer |
| Code review, documentation, license, Git repository | In progress |
| GitHub release `v0.3.2` | Published with the unsigned Inno Setup installer and self-contained `win-x86` ZIP package; manual UI validation pending |
| Release discoverability | PASS — top-level `Release/` folder links to the current GitHub Release without tracking generated binaries |
| Favorite editor | Build verification PASS; manual validation pending |
| Initial Sync direction | Build and installer verification PASS; manual validation pending |

## Future work

- Broader compatibility validation for WebSDR, KiwiSDR, OpenWebRX, and OpenWebRX+.
- Receiver-specific adapters only when a compatible public API is confirmed.
- Configurable synchronization direction and supported-field selection, if required by real operating use.
- Optional bandwidth and CW-offset handling after capability validation.
- Regression tests for adapters and synchronization timing.

## Explicitly out of scope

- PTT or any automatic transmit command.
- Raw serial CAT access outside OmniRig.
- TX VFO, split, RIT, XIT, and automatic band-plan enforcement.
