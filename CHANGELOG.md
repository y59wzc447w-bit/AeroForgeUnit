# AeroForge changelog

## v0.2.0 — 2026-11-27

- Fixed runtime materials: aircraft, runway, editor primitives and multiplayer visuals now use a bundled material from Resources.
- Added a dedicated Built-in Render Pipeline shader asset so the runtime material is included in Windows builds.
- Fixed undefined GUI styles in the public lobby list that previously stopped Unity compilation.
- Kept the multiplayer back button visible at the top of the lobby browser.
- Added a single VERSION file shared by the Windows player and GitHub Release workflow.
- Windows player now receives its bundle version from VERSION.
