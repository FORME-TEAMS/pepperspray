# Pepperspray — Test Results Log

Record every build, startup, protocol, and feature test here. Do not mark a test as passed without evidence.

## Test report template

### YYYY-MM-DD — Test name

- **Branch/commit:**
- **Machine:** Windows edition/build, CPU, RAM
- **Toolchain:** Visual Studio/MSBuild, .NET Framework targeting/runtime, Node/npm
- **Component:**
- **Test type:** static / restore / build / startup / integration / load / security
- **Preconditions:**
- **Steps:**
  1.
  2.
  3.
- **Expected result:**
- **Actual result:**
- **Result:** NOT RUN / PASS / FAIL / BLOCKED
- **Logs/artifacts:** link or local path; secrets must be redacted
- **Related issue/PR:**
- **Follow-up:**

---

## Initial baseline

### 2026-12-14 — Repository source inspection

- **Branch/commit:** `master` / `e6afef4a49666d6c45630d3844a96dbb2328d414`
- **Machine:** GitHub source inspection; no Windows build host used
- **Component:** solution and project manifests
- **Test type:** static
- **Expected result:** identify project layout and declared build dependencies
- **Actual result:** three projects identified; main server targets .NET Framework 4.6.1, plugin targets .NET Framework 4.0, proxy manifest declares Express/Socket.IO/Winston
- **Result:** PASS for static inventory only
- **Limitations:** no NuGet restore, compilation, server startup, or client connection was performed

No build or runtime test has passed yet.


### 2026-12-14 — Windows recovery CI validation

- **Branch/commit:** `recovery/phase-0-foundation` / `3bf7502b1fb0e134288b4822d31a9481aed59c0c`
- **Machine:** GitHub-hosted `windows-latest` runner
- **Toolchain:** GitHub Actions Windows runner; Node.js 20
- **Component:** PowerShell recovery scripts, runtime XML initializer, Socket.IO proxy entry point
- **Test type:** syntax / configuration validation
- **Steps:**
  1. Parse every `.ps1` recovery script with the PowerShell language parser.
  2. Run `Initialize-PeppersprayData.ps1`.
  3. Parse the generated XML; verify a 64-character hexadecimal token salt, loopback-only main listeners, disabled public sign-up, and creation of the SQLite parent directory.
  4. Run `node --check pepperspraySocketIOProxy/app.js`.
- **Expected result:** all PowerShell scripts parse; initializer creates a valid local-only config and database directory; proxy JavaScript parses.
- **Actual result:** all workflow steps completed successfully.
- **Result:** PASS
- **Logs/artifacts:** [GitHub Actions run #7](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49284514519)
- **Limitations:** this workflow does not restore NuGet/npm dependencies, compile the legacy .NET Framework server, create the SQLite database file, start the services, or test a client connection.


### 2026-12-14 — Windows CI security-log regression checks

- **Branch/commit:** `recovery/phase-0-foundation` / `2ef8ee411c4076174b09d1b3a05a3c8481b5272b`
- **Machine:** GitHub-hosted `windows-latest` runner
- **Toolchain:** PowerShell, Node.js 20
- **Component:** LoginService and Socket.IO proxy logging
- **Test type:** static security regression check
- **Steps:**
  1. Scan LoginService log statements for password hashes, new password hashes or session-token interpolation.
  2. Scan the proxy for raw argument-payload logging and console output.
  3. Re-run PowerShell syntax, runtime configuration generation/validation and Node syntax checks.
- **Expected result:** no sensitive login/proxy payload logging patterns; all Windows recovery checks pass.
- **Actual result:** all checks completed successfully.
- **Result:** PASS
- **Logs/artifacts:** [GitHub Actions run #15](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49285130712)
- **Limitations:** static pattern checks are not a full security audit and do not replace runtime log review or authentication redesign.


### 2026-12-14 — Windows CI idempotence and Git-ignore checks

- **Branch/commit:** `recovery/phase-0-foundation` / `82ff3669e9ea2aa1a43901ad33ea2ab5bc00c56a`
- **Machine:** GitHub-hosted `windows-latest` runner
- **Toolchain:** PowerShell, Node.js 20, Git
- **Component:** Windows runtime-data initializer and repository ignore rules
- **Test type:** integration / configuration safety
- **Steps:**
  1. Initialize the local runtime configuration.
  2. Hash the generated configuration, run the initializer again, and verify the existing file is unchanged.
  3. Verify Git ignores the generated configuration and SQLite database paths.
  4. Re-run PowerShell syntax, XML configuration, secret-log regression and Node syntax checks.
- **Expected result:** initializer is idempotent and Git excludes local runtime data.
- **Actual result:** all workflow steps completed successfully.
- **Result:** PASS
- **Logs/artifacts:** [GitHub Actions run #22](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49285535678)
- **Limitations:** no legacy .NET build or server process was started.
