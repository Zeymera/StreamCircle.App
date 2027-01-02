# StreamCircle.App

## Public entry point

StreamCircle has no gateway of its own. The shared gateway (repo Gateway, container `zeymera-gateway`, deployed from the Infra repo; see `docs/gateway.md` there) is the only application on host ports 80 and 443. It reaches StreamCircle over the shared Docker network `infra-net`: `/api/*` goes to `http://sc_webapi:8080` and everything else to `http://sc_webapp:8080`. `sc_webapi` and `sc_webapp` publish no host ports.

First switch-over order: stop `sc_gateway`, deploy Infra (starts `zeymera-gateway`), then deploy StreamCircle.

The `StreamCircle.App.Gateway` project is no longer built or deployed (kept only for local Aspire runs) and can be deleted later.
