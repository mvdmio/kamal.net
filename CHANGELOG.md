# Changelog

All notable changes to Kamal.NET are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

Versions track the upstream [Kamal](https://github.com/basecamp/kamal) release
this port is faithful to (`2.12.x` ports Kamal 2.12), with the patch component
reserved for changes to the port itself.

## [Unreleased]

## [2.12.4] - 2026-12-28

### Fixed

- **`--raw` on `app`/`accessory`/`server exec`** — stdout now holds only the
  bytes the remote command wrote, so a piped file or archive arrives intact.
  Kamal's own lines (`kamal.phase=…`, `kamal.failure_class=…`, SSH retry notices
  and errors) go to stderr with `--raw`; a script that reads them from stdout
  must read stderr instead. Exit codes and output without `--raw` are unchanged.
- **Local registry** — a deploy no longer stalls on `docker pull` and fails with
  `timeout awaiting response headers` when `localhost` on the deploying machine
  resolves to `::1` before `127.0.0.1`. The SSH tunnel now leads to `127.0.0.1`,
  the address the `kamal-docker-registry` container is published on.
- **Deploying to several hosts** — a deploy to two or more hosts no longer
  aborts now and then with `Operations that change non-concurrent collections
  must have exclusive access`. Hosts run in parallel and share two caches that
  were not safe for that. The same fault could start a container with another
  host's `env.tags` values in a deploy that reported success.
- **Long remote commands** — Kamal no longer hangs, with the deploy lock held if
  it is deploying, when a remote command runs longer than
  `sshkit.pool_idle_timeout` (900 seconds by default). A connection now counts as
  idle only while nothing uses it. An upload through a jump host (`ssh.proxy`)
  that takes longer than the timeout no longer fails with `An established
  connection was aborted by the server`.

## [2.12.3] - 2026-12-28

### Changed

- **Dependencies with known vulnerabilities** — SSH.NET moves from 2025.1.0 to
  2026.0.1 and YamlDotNet from 18.0.0 to 18.1.2, so installing the tool no
  longer brings in versions with a high severity advisory
  ([GHSA-q939-rpr3-3284](https://github.com/advisories/GHSA-q939-rpr3-3284),
  [GHSA-mggc-4xg6-vcxf](https://github.com/advisories/GHSA-mggc-4xg6-vcxf),
  [GHSA-r5w3-c3gf-w53h](https://github.com/advisories/GHSA-r5w3-c3gf-w53h)).
  Kamal.NET never uses SSH.NET's SCP client, and it reads YAML only from the
  operator's own config files. SshNet.Agent moves to 2026.0.0, the first
  version that accepts SSH.NET 2026.

### Fixed

- **Custom error pages** — a deploy with `error_pages_path` no longer fails with
  `Error: unable to load error pages`. The pages were uploaded readable only by
  the SSH user, so kamal-proxy, which runs as its own user, could not open them.

## [2.12.2] - 2026-11-18

### Added

- **.NET 11** — the tool now targets `net10.0` and `net11.0`, and the test suite
  runs on `net11.0`. The setup and deploy Actions default `dotnet-version` to
  `11.0.x`; the input is unchanged.

## [2.12.1] - 2026-10-10

### Fixed

- **Local registry** — a deploy no longer fails with `Failed to establish port
  forward` when the build machine is also a deploy host. `kamal build pull`
  skips the SSH tunnel to a host that already runs the `kamal-docker-registry`
  container, and that host pulls from its own registry
  ([#3](https://github.com/mvdmio/kamal.net/issues/3)).
- **`accessory stop` / `accessory remove`** — remove the kamal-proxy route of
  an accessory with a `proxy:` block when its container was running, so
  kamal-proxy no longer sends traffic to a stopped or removed container
  ([#2](https://github.com/mvdmio/kamal.net/issues/2)).

## [2.12.0] - 2026-08-13

Faithful to [Kamal 2.12.0](https://github.com/basecamp/kamal/releases/tag/v2.12.0).

### Added

- **`stop_timeout`** — how long to wait for a container to stop after SIGTERM.
  Defaults to `drain_timeout` for non-proxied roles and Docker's 10s for
  proxied roles. Set globally or per role.
- **Custom Docker restart policy** — `options.restart` may be `no`, `always`,
  `unless-stopped`, `on-failure`, or `on-failure:N`. The policy is used as
  `--restart` on `docker run` and is not passed through as a generic option.
- **`--raw` on `app`/`accessory`/`server exec`** — write unmodified stdout
  (for piping). Incompatible with `--interactive`.
- **`--lock-wait`** — poll an automatic deploy lock instead of failing
  immediately. `--lock-wait-timeout` (default 900s) and
  `--lock-wait-interval` (default 15s) control the wait. A lock held
  manually still fails immediately.
- **`ssh.forward_agent`** — accepted for `deploy.yml` compatibility. SSH.NET
  sessions do not request agent forwarding.

### Fixed

- **`--container-id` logs** — wrap `echo ID` in `sh -c` so `xargs docker logs`
  produces output.
- **Local registry + remote/hybrid builder** — start the local registry even
  when local `docker login` is skipped.
- **Passbolt** — request name and password columns when listing resources.
- **AWS Secrets Manager** — stringify non-string JSON values; a bare JSON
  primitive (number, bool, quoted string, null) becomes the secret value.
- **`git gc --auto`** in clone-reset, to bound pack growth.
- **Proxy run equality** — identical inherited `proxy.run` configs on one
  host no longer conflict.

## [2.11.3] - 2026-08-11

### Added

- **SSH connect retry** — when opening an SSH session fails with a connect
  failure (timeout, refused, reset, unreachable), automatically try again for
  that host up to three times with a short backoff (1s then 2s). Always prints
  the host and attempt on each retry. Never retries auth failures. No new
  config or flags. Optional `kamal deploy --retry` remains the outer opt-in
  for a full redeploy after session open still fails.

## [2.11.2] - 2026-08-08

### Added

- **SSH credential sources for CI** — authenticate via ssh-agent, the
  `KAMAL_SSH_PRIVATE_KEY` environment variable (PEM), or existing `ssh.keys` /
  `ssh.key_data`. Priority is explicit config first, then the env key, then the
  agent, then default `~/.ssh/id_*` files. When `ssh.keys` / `ssh.key_data` are
  configured, missing or unreadable keys fail closed as auth (no silent fall-
  through to lower sources).
- **Passphrase-protected private keys** — load encrypted keys with
  `KAMAL_SSH_PASSPHRASE`, `ssh.passphrase` (secret name or value), or an
  interactive TTY prompt. Non-interactive runs without a passphrase fail as
  **auth** (exit 11) instead of hanging or classifying as generic.
- **Opt-in strict host-key checking** — `ssh.strict_host_key_checking` verifies
  remotes against OpenSSH `known_hosts` (optional `ssh.known_hosts` paths).
  Default remains permissive.
- **Config expansion** — after YAML load (base + destination merge), expand
  `${ENV_VAR}` and `${ENV_VAR:-default}` in every string scalar from the process
  environment. Bare `${VAR}` with `VAR` unset is a config load error. Not full
  ERB; secrets stay name-references.
- **Failure classes and exit codes** — stable process exits and greppable
  markers: generic (1), connect (10), auth (11), build (20), healthcheck (30),
  lock (40), plus separate deploy phase markers (`kamal.phase=…`).
- **Connect-only deploy retry** — `kamal deploy --retry [N]` (default N=3 when
  the flag is present). Retries only connect-class failures by re-running the
  full deploy body; never auth, build, healthcheck, or lock. Off by default;
  not offered on `setup`.
- **GitHub Actions** — `actions/setup` (install pin-able tool + optional SSH)
  and `actions/deploy` (same setup scripts, then `kamal deploy` with
  destination, retry, and working-directory). See `kamal docs ci`.
- **`accessory exec` end-of-options** — flags after `--` go to the remote
  command with argv preserved (e.g. guest `-c`).

### Changed

- **SSH / CI docs** — `kamal docs ci` and `kamal docs ssh` cover credential
  order, expansion and ERB migration, failure codes, retry, and Action usage.

## [2.11.1] - 2026-08-02

### Fixed

- **SSH uploads with a permission mode no longer crash or apply the wrong
  permissions** — `SshBackend` was converting the mode string (`"0600"`,
  `"0644"`, `"0700"`) into a POSIX bitmask before handing it to SSH.NET's
  `SftpClient.ChangePermissions`, which expects the octal digits read as a
  decimal number instead. `"0600"` and `"0700"` threw
  `ArgumentOutOfRangeException (Parameter 'mode')`, aborting `kamal accessory
  boot`, `kamal deploy` and `kamal app boot` right after the secrets upload;
  `"0644"` silently applied `0420` instead, corrupting the proxy's TLS
  certificate and private key permissions. Both the single-file and recursive
  directory upload paths now go through the shared `UploadMode` parse and pass
  SSH.NET's octal-digit form.
- **Local recursive uploads now apply the mode to the whole tree** —
  `LocalBackend` parsed the mode for a recursive upload and then discarded it,
  because it only applied permissions to paths that were files. The copied
  directory and everything beneath it now get the requested mode, matching the
  SSH backend.
- **An invalid upload mode no longer leaves a file behind** — both backends
  transferred the file first and validated the mode second, so a bad mode wrote
  a secrets file at the default umask before failing. The mode is now parsed
  before anything is transferred.

## [2.11.0] - 2026-08-02

First release. A complete C# port of Kamal 2.11, distributed as a dotnet tool —
no Ruby runtime required.

```bash
dotnet tool install -g mvdmio.Kamal
```

### Added

- **Full Kamal 2.11 command surface** — `setup`, `deploy`, `redeploy`, `rollback`,
  `details`, `audit`, `config`, `docs`, `init`, `remove`, `upgrade`, `version`,
  plus the `app`, `accessory`, `build`, `proxy`, `prune`, `registry`, `server`,
  `lock` and `secrets` command groups.
- **Existing `config/deploy.yml` files work as-is** — the YAML configuration
  model, validators and offline docs (`kamal docs [section]`) are ported from
  upstream, including destinations (`-d staging`), roles, tagged hosts, per-role
  env, accessories, aliases, deploy locks and audit logging.
- **Deploy orchestration** mirroring `kamal/cli/main.rb`: lock → hooks → proxy
  boot → stale container detection → app boot behind a healthcheck barrier →
  prune. Hooks (`pre-connect`, `pre-build`, `pre-deploy`, `post-deploy`, …) run
  at the same points as upstream.
- **Secrets** — `.kamal/secrets` with dotenv parsing and `$(command)`
  substitution, and ten secret-manager adapters: 1Password, LastPass, Bitwarden,
  Bitwarden Secrets Manager, Doppler, Enpass, GCP Secret Manager, AWS Secrets
  Manager and Passbolt.
- **SSH execution layer** built on SSH.NET with connection pooling, replacing
  SSHKit.
- **750+ ported tests**, most asserting byte-identical docker/shell command
  strings against the same expectations as the Ruby suite.
- **Source Link and `.snupkg` symbols** in the published package, so stack
  traces map back to sources.

### Known deviations from Ruby Kamal

- **No ERB in `deploy.yml`** — config files are parsed as plain YAML. Move
  dynamic values to env or secrets.
- **SSH auth** uses key files (`ssh.keys`, `key_data`, or a default
  `~/.ssh/id_*`); ssh-agent and password auth are not supported yet.
- **`ssh.proxy`** supports a single jump host (`user@bastion`); `proxy_command`
  and chained jump hosts are not supported.
- **OpenTelemetry audit log shipping** is not ported; file-based audit logging
  works.
- `kamal init --bundle` (Gemfile binstubs) is not applicable to .NET and prints
  a note.
- `-h` is `--hosts` (as upstream); use `--help` or `-?` for help.

[Unreleased]: https://github.com/mvdmio/kamal.net/compare/v2.12.4...HEAD
[2.12.4]: https://github.com/mvdmio/kamal.net/compare/v2.12.3...v2.12.4
[2.12.3]: https://github.com/mvdmio/kamal.net/compare/v2.12.2...v2.12.3
[2.12.2]: https://github.com/mvdmio/kamal.net/compare/v2.12.1...v2.12.2
[2.12.1]: https://github.com/mvdmio/kamal.net/compare/v2.12.0...v2.12.1
[2.12.0]: https://github.com/mvdmio/kamal.net/compare/v2.11.3...v2.12.0
[2.11.3]: https://github.com/mvdmio/kamal.net/compare/v2.11.2...v2.11.3
[2.11.2]: https://github.com/mvdmio/kamal.net/compare/v2.11.1...v2.11.2
[2.11.1]: https://github.com/mvdmio/kamal.net/compare/v2.11.0...v2.11.1
[2.11.0]: https://github.com/mvdmio/kamal.net/releases/tag/v2.11.0
