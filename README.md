# StreamCircle.App

## Public entry point

StreamCircle has no gateway of its own. The shared gateway (repo Gateway, container `zeymera-gateway`, deployed from the Infra repo; see `docs/gateway.md` there) is the only application on host ports 80 and 443. It reaches StreamCircle over the shared Docker network `infra-net`: `/api/*` goes to `http://sc_webapi:8080` and everything else to `http://sc_webapp:8080`. `sc_webapi` and `sc_webapp` publish no host ports.

First switch-over order: stop `sc_gateway`, deploy Infra (starts `zeymera-gateway`), then deploy StreamCircle.

The `StreamCircle.App.Gateway` project is no longer built or deployed (kept only for local Aspire runs) and can be deleted later.
## How the site is reached

StreamCircle has no gateway of its own. The shared public gateway (Zeymera Gateway: its own repository and compose project, deployed by the Infra project) is the only application on ports 80 and 443. It holds the certificates, ends TLS and routes by host name over `infra-net`, on port 8080: `/api/*` to the API, everything else to the web app. Grafana is not published by this project either; the shared gateway serves it. `webapi` and `webapp` publish no host port, so nothing outside the Docker networks reaches them directly.

The shared gateway calls them `sc_webapi` and `sc_webapp`. The containers are called `sc_streamcircle_webapi` and `sc_streamcircle_webapp`; `docker-compose.yml` gives each one the short name as a network alias. Remove an alias when the gateway's routes and health probes use the container name.

## Gateway trust header

The API and the web app answer only requests that carry the shared gateway's secret in the header `X-StreamCircle-Gateway`. The gateway adds it to every request it forwards (a value sent by a client is removed first).

| | |
|---|---|
| Checked by | the API and the web app: `UseGatewayTrust`, first in their pipelines. Blazor (SignalR) and WebSocket connections are checked on the HTTP request that opens them. |
| Without the right value | `403` with an empty body. A warning is logged (method and path only, never the value or the query string), at most one every 30 seconds. |
| Open without the header | `/health` and `/alive` and everything below them (container health checks and the gateway's probes `/health/live` and `/health/pg-health`). Nothing else, so `/healthz` is protected. |
| What counts as right | exactly one header value, not empty, equal to the secret. The comparison takes the same time for every input (both sides are hashed first). |
| `Gateway:RequireHeader` | `true` or `false`. Default `true`; `false` in the Development environment. |
| `Gateway:SharedSecret` | the secret, from the environment variable `Gateway__SharedSecret`; never in a file of the repository. With `RequireHeader` on and no secret a service refuses to start. |

**Calls between our own services.** The web app's API clients send the header too (`AddGatewayTrustHeader`), and they never follow redirects, because the header would go along to the target (for example R2). The address in `docker-compose.yml` that carries the secret, `ApiGateway__BaseUrl`, uses the container name `sc_streamcircle_webapi`: service names such as `webapi` also exist in other projects on `infra-net`, and the secret must only reach our own containers. The setting keeps its old name; it is the base address of our API.

**The secret.** Create the GitHub secret `GATEWAY_SHARED_SECRET` in the `Prd` environment of this repository: at least 16 characters, no blanks or line breaks, for example `openssl rand -hex 32`. Use a different value from the other projects. The deploy workflow stops before it touches the server when the secret is missing or malformed, writes it to `.env`, and `docker-compose.yml` passes it as `Gateway__SharedSecret` to `webapi` and `webapp`. The shared gateway needs the same value (`GATEWAY_SECRET_STREAMCIRCLE` in its deployment). To rotate it, change both and redeploy both.

## Deploy order

The deploy workflow starts `webapi` and `webapp` only. It never starts, stops or configures the shared gateway, so:

1. Create the secret and give the same value to the shared gateway.
2. The shared gateway must be running and holding 80 and 443 before StreamCircle is deployed. While it is down the site is unreachable.
3. Deploy (a push to `main`). `docker compose down --remove-orphans` also removes the `sc_gateway` container of earlier deployments.

## Health checks

The old gateway's `/health` (the whole stack in one page) is gone. The shared gateway answers `/health` itself on every host, so health is checked like this now (everything below is open without the gateway header):

| Where | What it tells |
|---|---|
| `/health` of the shared gateway | the aggregated state of its downstream probes (`Health:Downstream` in its configuration): the API's `/health/live`, PostgreSQL through the API's `/health/pg-health` and the web app's `/health/live`. The same three checks the old gateway made. |
| `/health/live` of the API and of the web app | the process answers; no dependency is checked. These are the addresses the gateway probes. |
| `/health` of the web app and of the API | each service's own page: the web app shows itself, the API and PostgreSQL; the API shows itself, PostgreSQL and the web app (`WebApp__HealthUrl`). The gateway answers `/health` itself, so these are reachable inside the Docker network only. |
| Container health checks (`docker-compose.yml`) | API: `/health`; web app: `/alive`. `docker ps` shows them, and the web app waits for a healthy API. |

A dependency that is down is reported as degraded with HTTP 200, so a container check does not restart a service because another one is down.

## Development

The trust check is off in the Development environment, so `dotnet run` and the Aspire AppHost need no secret. The AppHost starts the API and the web app only, no gateway: open the web app's endpoint. Browser calls to `/api/*` that the web app does not proxy itself (for example the guest upload's `guest-presign` and `guest-confirm`) only work behind a gateway. To try the check: set `Gateway__RequireHeader=true` and `Gateway__SharedSecret=<any string>` and send the header.

The tests: `dotnet test --project StreamCircle.App.Tests -c Release` (the runner is selected in `global.json`).
