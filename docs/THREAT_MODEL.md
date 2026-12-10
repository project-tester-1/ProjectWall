# ProjectWall — Privacy & Security Threat Model

> **Scope:** Local wallpaper import, validation, antivirus scanning, IPC, rendering, and storage.  
> **Trust Assumption:** Every imported file is treated as **untrusted input**, regardless of source.

---

## 1. Trust Boundaries

1. **Untrusted External Files** (Downloads folder, USB drives, drag-and-drop, watched folders) → **Import & Validation Gate**.
2. **Import & Validation Gate** → **Local Library Store** (`library/`) or **Quarantine** (`quarantine/`).
3. **ProjectWall.UI** ↔ **ProjectWall.Renderer** via Named Pipe (`\\.\pipe\ProjectWall.IPC.<SID>`).
4. **ProjectWall.Renderer** ↔ **Windows Desktop (`Progman`/`WorkerW`/`explorer.exe`)**.

---

## 2. Local Wallpaper Import & Malware-Scanning Pipeline

Every file imported via file picker, drag-and-drop, or folder watcher passes through this sequential gate **before** the renderer or thumbnailer touches it:

1. **Path & Filesystem Canonicalization:**
   - Resolve full canonical path; reject `..` traversal, NTFS Alternate Data Streams (`:`), and reparse points / symbolic links / junctions.
   - Verify file exists on a local or removable drive (reject remote UNC shares unless explicitly mapped/permitted, and never fetch URLs).
2. **Allowlist & Dangerous-Type Rejection:**
   - Immediately reject executables, scripts, and active formats: `.exe`, `.dll`, `.scr`, `.bat`, `.cmd`, `.ps1`, `.vbs`, `.js`, `.jse`, `.wsf`, `.hta`, `.lnk`, `.msi`, `.reg`, `.svg` (script-capable), `.html`/`.htm`.
   - Allowlist only supported static image extensions (`.png`, `.jpg`, `.jpeg`, `.bmp`, `.webp`) and video extensions (`.mp4`, `.m4v`, `.mov`, `.wmv` — matching Media Foundation support).
3. **Magic-Byte & Structural Pre-Validation:**
   - Inspect file header bytes (PNG, JPEG, BMP, RIFF/WEBP, ISO BMFF `ftyp` for MP4/MOV, ASF for WMV) and verify extension matches actual container signature.
   - Enforce sensible bounds: max file size (configurable, e.g., 512 MB), max image dimensions (e.g., 16384×16384), and safe container box/header bounds.
4. **Local Antivirus Scan (Windows Defender / AMSI):**
   - Invoke local Windows Defender CLI (`%ProgramFiles%\Windows Defender\MpCmdRun.exe -Scan -ScanType 3 -File "<canonicalPath>"`) and/or Windows AMSI (`AmsiScanBuffer`) for supported buffers.
   - **If threat detected:** Move/copy to `<DataRoot>\quarantine\<sha256>.quarantine`, log event locally, block import, and notify user.
   - **If AV scanner is unavailable/disabled:** Log warning, clearly inform the user that **no antivirus scan was performed** (local structural validation is never presented as proof the file is malware-free), and require explicit user confirmation or block based on strictness setting.
5. **Staged Promotion & Safe Storage:**
   - Source bytes are copied once into `<DataRoot>\staging\<guid>.tmp`; validation, SHA-256 hashing, Defender scanning, quarantine, and atomic `File.Move` promotion into `<DataRoot>\library\` all run on the staged file (eliminating TOCTOU source replacement while preserving the original user file).
   - Cross-process `Mutex` + atomic temp-file writes protect `library.json` across `ProjectWall.UI` and `ProjectWall.Renderer`.
   - `ScannerUnavailable` blocks import by default unless the user explicitly enables `AllowUnscannedImports` in **System & Security**.

---

## 3. STRIDE Threat Matrix

| Category | Threat | Mitigation |
|---|---|---|
| **Spoofing** | Malicious local process connects to Renderer Named Pipe | Restrict pipe ACL via `PipeSecurity` to `CurrentUser` SID only; reject unknown message types and invalid paths. |
| **Tampering** | Polyglot file (`.png` containing embedded script/EXE) or path traversal | Magic-byte + header validation, strict extension allowlist, canonical path checks, non-executable storage. |
| **Repudiation** | Silent import/AV bypass without user awareness | Local security audit log (`logs/security.log`) records import hash, AV scan outcome, and quarantine actions. |
| **Information Disclosure** | Telemetry, crash-dump upload, or network leak | Zero network APIs in codebase; crash dumps disabled or kept strictly local; no PII in logs/configs. |
| **Denial of Service** | Corrupted video/image causes OOM or crash loop | File-size/dimension caps, 500 MB RAM watchdog, CPU/GPU sustained-load pause, 2-crashes-in-15s static fallback. |
| **Elevation of Privilege** | Exploiting UI/Renderer to run arbitrary commands | Standard user (`asInvoker`), zero `ShellExecute`/`Process.Start` on media metadata, no admin privileges required. |

---

## 4. Strict Offline & Privacy Guarantees

- **No outbound connections** under any circumstance (no update checks, no crash reporting, no online malware lookup).
- **No personal data** (usernames, emails, absolute home paths) stored in source, build artifacts, or exported configs.
