---
description: "Stateless SignalR relay rules for zero-cost 512MB container hosting"
applyTo: "src/SaveLink.Relay/**/*.cs"
---

# SaveLink.Relay Rules

## Stateless & Zero-Cost Constraints
- Target runtime: 512MB RAM free-tier Linux container (Alpine). Keep idle RAM < 80MB.
- FORBIDDEN: Entity Framework, databases, Redis, S3/Blob storage, or writing temporary files to disk.
- Relay acts strictly as an in-memory packet router between authenticated paired devices.

## SignalR Hub (`SyncRelayHub`)
- Configure `MaximumReceiveMessageSize = 512 * 1024` (512KB).
- Validate device pairing authorization before forwarding any envelope or stream to `targetDeviceId`.
- Never log payload contents or sensitive tokens; log only connection lifecycle and anonymous byte counters.
- Expose `GET /health` returning `200 OK` for container health checks and cold-start wake-up.