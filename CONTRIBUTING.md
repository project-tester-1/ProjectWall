# Contributing to ProjectWall

Thank you for contributing! Please follow these strict project rules:

1. **Offline & Zero Telemetry:** Never introduce network APIs (`HttpClient`, `Sockets`, `WebView2`), telemetry, analytics, or remote asset fetching.
2. **Privacy Hygiene:** Never commit personal paths, usernames, emails, or secrets. Run `.\scripts\security-audit.ps1` before opening a PR.
3. **Clean-Room Open Source:** All contributions must be original work compatible with `Apache-2.0`. Never copy proprietary code or assets.
4. **Tests:** Add unit tests in `tests/ProjectWall.Tests` for any new `ProjectWall.Core` logic and verify `dotnet test ProjectWall.sln` passes.
