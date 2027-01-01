# StreamCircle.App

## Grafana via the gateway (optional)

Set the org/repo variable `GRAFANA_APP_URL` to the public URL (for example `https://monitoring.<domain>`) and the gateway proxies that host to Grafana (`infra-grafana:3000` on `infra-net`, override with `GRAFANA_URL`). Leave it empty for no Grafana route. Needs a DNS record for that host and a certificate that covers it.
