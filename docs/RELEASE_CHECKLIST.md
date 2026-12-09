# GitHub Release Checklist

1. **Verify Git Author Identity (Protect Personal Email):**
   ```powershell
   git config user.name
   git config user.email
   ```
   Ensure `user.email` is a GitHub `noreply` address (e.g. `<id>+<username>@users.noreply.github.com`) before creating release commits or tags.

2. **Run Full Test & Security Audit:**
   ```powershell
   dotnet test ProjectWall.sln
   dotnet build ProjectWall.sln -c Release
   powershell -ExecutionPolicy Bypass -File .\scripts\security-audit.ps1
   ```

3. **Build Portable Release Zip:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\package-portable.ps1 -Version 0.1.0
   ```

4. **Check `git status`:**
   Confirm `artifacts/`, `bin/`, `obj/`, `data/`, and logs are excluded by `.gitignore`.
