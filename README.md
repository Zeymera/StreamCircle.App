# StreamCircle.App

## Grafana via the gateway (optional)

Set the org/repo variable `GRAFANA_APP_URL` to the public URL (for example `https://monitoring.<domain>`) and the gateway proxies that host to Grafana (`infra-grafana:3000` on `infra-net`, override with `GRAFANA_URL`). Leave it empty for no Grafana route. Needs a DNS record for that host and a certificate that covers it.

This is the route of StreamCircle's own gateway, which stays the public entry until the cut-over to the shared public gateway (see below). After the cut-over the route is no longer reachable from outside; publish Grafana through the shared gateway (its `routes.d/monitoring.json`) instead.

## Gateway trust header

StreamCircle is meant to be reached from the internet through the shared public gateway (Zeymera Gateway: TLS on 443, routing by host name). It reaches the API as `sc_streamcircle_webapi:8080` and the web app as `sc_streamcircle_webapp:8080` over `infra-net` and adds the header `X-StreamCircle-Gateway` with a shared secret to every request it forwards (a value sent by a client is removed first). Until the cut-over StreamCircle's own gateway is still the public entry; it adds the same header itself.

| | |
|---|---|
| Checked by | the API and the web app: `UseGatewayTrust`, first in their pipelines. Blazor (SignalR) and WebSocket connections are checked on the HTTP request that opens them. The old gateway has the check off in production (its callers are browsers) and adds the header instead; with the check on it would check like the others. |
| Without the right value | `403` with an empty body. A warning is logged (method and path only, never the value or the query string), at most one every 30 seconds. |
| Open without the header | `/health` and `/alive` and everything below them (container health checks and the shared gateway's probes `/health/live`, `/health/pg-health`). Nothing else, so `/healthz` is protected. |
| What counts as right | exactly one header value, not empty, equal to the secret. The comparison takes the same time for every input (both sides are hashed first). |
| `Gateway:RequireHeader` | `true` or `false`. Default `true`; `false` in the Development environment, and for the old gateway while it is the public entry (set in `docker-compose.yml`). |
| `Gateway:SharedSecret` | the secret, from the environment variable `Gateway__SharedSecret`; never in a file of the repository. With `RequireHeader` on and no secret a service refuses to start. |

**Calls between our own services.** The API and the web app are protected and the callers send the header too (simpler than leaving paths open): the web app's API clients add it (`AddGatewayTrustHeader`), the old gateway adds it towards the API and the web app and removes it towards everything else (Grafana). These clients never follow redirects, because the header would go along to the target (for example R2). The addresses in `docker-compose.yml` that carry the secret use the container names `sc_streamcircle_webapi` and `sc_streamcircle_webapp`: service names such as `webapi` also exist in other projects on `infra-net`, and the secret must only reach our own containers.

**The secret.** Create the GitHub secret `GATEWAY_SHARED_SECRET` in the `Prd` environment of this repository: at least 16 characters, no blanks or line breaks, for example `openssl rand -hex 32`. Use a different value from the other projects. The deploy workflow stops before it touches the server when the secret is missing or malformed, writes it to `.env`, and `docker-compose.yml` passes it as `Gateway__SharedSecret` to `webapi`, `webapp` and `gateway`. The shared gateway needs the same value (`GATEWAY_SECRET_STREAMCIRCLE` in its deployment). To rotate it, change both and redeploy both.

**Rollout.** (1) Create the secret and give the same value to the shared gateway. (2) Deploy this version: the API and the web app now require the header; the old gateway is still the public entry and adds it, so visitors notice nothing. (3) Cut-over, when you decide: delete the two `ports` lines of `gateway` in `docker-compose.yml` (the shared gateway needs 80 and 443) and deploy, then start the shared gateway. Between those two there is no public entry.

**Development.** The check is off in the Development environment, so `dotnet run` and the Aspire AppHost need no secret. The AppHost starts the API and the web app only (no gateway): open the web app's endpoint. Browser calls to `/api/*` that the web app does not proxy itself (for example the guest upload's `guest-presign` and `guest-confirm`) only work behind a gateway. To try the check: set `Gateway__RequireHeader=true` and `Gateway__SharedSecret=<any string>` and send the header. The tests: `dotnet test --project StreamCircle.App.Tests -c Release` (the runner is selected in `global.json`); the old gateway's tests are in `StreamCircle.App.Gateway.Tests`, which is not in the solution like the gateway itself: `dotnet test --project StreamCircle.App.Gateway.Tests -c Release`.
