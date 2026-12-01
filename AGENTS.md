# WebSdrCatSync — contributor instructions

- Work incrementally and inspect the existing implementation before changing it.
- Keep C# functions small and use English comments for non-obvious behavior.
- Preserve the separation between browser, WebSDR adapters, synchronization, and OmniRig access.
- Never add PTT, transmit commands, raw CAT commands, or direct serial-port access.
- Treat remote pages as untrusted. Do not expose COM, filesystem access, secrets, or unrestricted native commands to a page.
- Preserve `win-x86` unless a tested OmniRig deployment justifies a platform change.
- Do not commit build output, local settings, diagnostics, credentials, or machine-specific configuration.
- Update README, requirements, roadmap, and changelog when a user-visible capability changes.
- Record observed build commands, warnings, artifact paths, and manual-test status. Build success is not functional validation.
- Do not publish, push, create a release, or change licensing without explicit maintainer approval.
