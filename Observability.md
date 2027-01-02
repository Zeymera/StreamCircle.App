# Observability (OpenTelemetry)

The two services (`webapi` and `webapp`) send logs, traces and metrics with OpenTelemetry (OTLP) and **only** that.
It is set up once, in `StreamCircle.App.ServiceDefaults/Extensions.cs` (`AddServiceDefaults` -> `ConfigureOpenTelemetry`), so a
service that calls `builder.AddServiceDefaults()` gets all of it. This is the same design as the Aero project.

```
StreamCircle services --OTLP--> OpenTelemetry collector --> Loki        (logs)
                                (Infra project)         --> Tempo       (traces)
                                                        --> Prometheus  (metrics)
                                                               Grafana shows all three and links them
```

- The apps do not know Loki, Tempo, Prometheus or Grafana, and the code does not know the address of the collector.
- The collector and the stack behind it are deployed by the **Infra project**. Which labels Loki and Prometheus get, which traces
  are kept and the retention (3 days) are decided there.
- The services are on the shared external Docker network of the Infra stack (network `infra` in `docker-compose.yml`, named by
  `INFRA_NETWORK_NAME`, default `infra-net`), the network the collector is on.

## Settings

The code reads only the standard OpenTelemetry variables. Nothing is in `appsettings.json`.

| Variable | Meaning |
|---|---|
| `OTEL_EXPORTER_OTLP_ENDPOINT` | the collector, for example `http://otel-collector:4317`. **Empty or not set: nothing is exported.** A value that is not an absolute http(s) URL is not used either: the service starts, logs one warning and exports nothing. |
| `OTEL_EXPORTER_OTLP_PROTOCOL` | `grpc` (default, port 4317) or `http/protobuf` (port 4318). Another value: one warning, gRPC is used. |
| `OTEL_SERVICE_NAME` | the `service.name`; `docker-compose.yml` sets `webapi` and `webapp` |
| `OTEL_RESOURCE_ATTRIBUTES` | `key=value,key=value`; wins over every default below |

`docker-compose.yml` passes `OTEL_EXPORTER_OTLP_ENDPOINT`, `OTEL_EXPORTER_OTLP_PROTOCOL` and `OTEL_RESOURCE_ATTRIBUTES` to every
service (empty by default). The deploy workflow writes them to `/opt/streamcircle/.env` from the **optional** GitHub variables of
the same names. Until the endpoint variable exists, nothing is exported. The Aspire AppHost sets its own `OTEL_*` values for development.

The endpoint comes in two variables, and the workflow joins them into the one full URL that is written as `OTEL_EXPORTER_OTLP_ENDPOINT`
(the apps and compose keep reading a single URL): `OTEL_EXPORTER_OTLP_ENDPOINT` (for example `http://otel-collector`, no port) and
`OTEL_EXPORTER_OTLP_ENDPOINT_PORT` (for example `4317`). Endpoint empty: nothing is written and nothing is exported. Port empty, or the
endpoint already ends with `:digits`: the endpoint as it is (the port is never added twice). Blanks are dropped, a port that is not a
number is ignored with a warning. Port 4317 is gRPC, the default; for 4318 also set `OTEL_EXPORTER_OTLP_PROTOCOL` to `http/protobuf`.

**If the collector is down the apps keep working.** Export runs on background threads, in bounded queues; what cannot be sent is
dropped (no disk buffer), memory stays flat and requests do not slow down. With `http/protobuf` the exporter takes its `HttpClient`
from `IHttpClientFactory`; the standard resilience handler is removed from those three named clients (`AddOpenTelemetryExporters`),
otherwise every failed export would be retried and logged with a stack trace, through the logger that feeds the exporter.

## What is covered

| Source | Signal |
|---|---|
| ASP.NET Core requests (`/health` and `/alive` left out of traces) | traces, metrics |
| `HttpClient` (the web app's calls to the API, the health probes) | traces, metrics |
| .NET runtime | metrics |
| EF Core commands (`OpenTelemetry.Instrumentation.EntityFrameworkCore`, only a beta exists) and its meter | traces, metrics |
| PostgreSQL (`Npgsql.OpenTelemetry`: one span per command and connection, pool metrics) | traces, metrics |
| Our own code: any `ActivitySource` or `Meter` whose name starts with `StreamCircle.` | traces, metrics |
| Logs (`ILogger`); the console and file logs stay as they are | logs |

There is no message broker. Work that leaves a request goes through the database outbox (`OutboxEmails`) or the in-memory
thumbnail queue, and both carry the trace (below).

## The trace id links the three signals

The trace id is the W3C trace id (32 hexadecimal characters).

- **Log line -> trace.** Every log record written inside a request, a job run or a handled queue item carries `TraceId` and `SpanId`.
  Startup logs (no activity yet) have none.
- **Metric -> trace (exemplar).** The exemplar filter is `TraceBased`: a measurement taken inside a trace keeps the trace id as an
  exemplar. It is not a label. The metrics of the instrumentations use low-cardinality tags (route template, method, status code);
  our own code adds none. Ids (`outbox.email.id`, `thumbnail.file_id`) are tags of spans only.
- **Trace -> logs.** By trace id, service name and time.

### Where a trace starts

| Work | Trace |
|---|---|
| HTTP request (webapp, webapi) | ASP.NET Core starts it, or continues the `traceparent` of the caller (the shared public gateway in front, or the web app calling the API) |
| Background job run: `event activation` (hourly), `archive reminder` (every 12 h), `email outbox batch` (every 30 s), `thumbnail backfill` (at start) | one new trace per run (`AppTelemetry.StartJob`), so the logs of one run share one trace id |
| E-mail send from the outbox | `email outbox send` (consumer span) continues the trace of the request that queued the e-mail and links to the batch run |
| Thumbnail job from the upload | `thumbnail job` (consumer span) continues the trace of the upload request |

The request that queues an e-mail stores its `traceparent` in `OutboxEmails.TraceParent` (`OutboxEmailService`, migration
`AddOutboxEmailTraceParent`); rows without it (older rows, rows written outside a request) send in the trace of the batch run.
`ThumbnailJobQueue.Enqueue` does the same with `ThumbnailJob.TraceParent`; the queue is in memory, so the context is lost with it on a restart.

## Resource attributes

Every signal of every service carries:

| Attribute | Value |
|---|---|
| `service.name` | `OTEL_SERVICE_NAME`, else the application name |
| `service.namespace` | `streamcircle` |
| `service.version` | `1.0.0+<commit>`: the Dockerfiles take the commit from the build argument `SOURCE_REVISION_ID`, which the deploy workflow sets to `github.sha` (an image built by hand has `1.0.0`) |
| `service.instance.id` | a new GUID for every process start |
| `deployment.environment.name` | the ASP.NET Core environment in lower case (`production`) |

## Privacy rules

- **Parameter values are never recorded** (SQL parameters, request bodies, headers). `EnableSensitiveDataLogging` exists only in Debug builds.
- **Spans** (`TelemetryPrivacyProcessor`): SQL text (`db.query.text`, `db.statement`) is removed outside Development; query strings
  are removed (`url.query`, and the part after `?` of `url.full`); the IP address of the caller is removed from server spans; the
  database connection tags (`db.npgsql.data_source`, `db.connection_string`, `db.user`) are removed.
- **Logs** (`LogPrivacyProcessor`, before the exporter, in every environment): query strings of URLs and paths are cut off,
  the values after `access_token=`, `token`, `password`, `secret`, `api_key`, `authorization`, `cookie`, `Bearer` and `Basic` become
  `[redacted]`, secret-named attributes are redacted, the exception object is exported as three scrubbed attributes, and e-mail
  addresses that are not masked already become `[email]`. Console and file logs are not touched. Redaction is pattern based; it
  cannot find a secret with no name in front of it, and log scopes are not rewritten.
- **In the code**: e-mail addresses are logged masked (`MaskEmail()`, `j***@host`), never the IP address of a caller or the subject of an
  e-mail (it holds event names and the contact topic). Do not add names, phone numbers or tokens to tags or log messages. Use ids.
- **Known gaps**: (1) Npgsql labels its metrics with `db.client.connection.pool.name`, the connection string without the password
  (host, port, database, user). A View cannot remove it without leaving it in the exemplars, so the collector should delete that
  attribute. (2) The upload log lines still contain the original file name. (3) The two services continue the `traceparent` of whoever
  calls them, so whether a client can choose the trace id of its own request depends on the shared public gateway in front (its
  setting `Telemetry:IgnoreIncomingTrace`), which is not part of this project.

## For the Infra project

- Receive OTLP on 4317 (gRPC) and, if wanted, 4318 (HTTP). The apps send to the address in `OTEL_EXPORTER_OTLP_ENDPOINT`.
- Resource attributes to use as labels: `service.name` (`webapi`, `webapp`), `service.namespace`, `service.version`,
  `service.instance.id` (per process start; not a metric label), `deployment.environment.name`.
- Prometheus does not scrape these services and they open no metrics port; their metrics reach it only through the collector. A scrape
  target for them in the Infra project (`prometheus/targets/streamcircle.yml`) is not needed and can be deleted.
- Order of the rollout: collector first, then the GitHub variables `OTEL_EXPORTER_OTLP_ENDPOINT` and `OTEL_EXPORTER_OTLP_ENDPOINT_PORT`
  (and optionally the protocol and resource attributes), then the deploy of this project.
- The deploy applies one migration (`OutboxEmails.TraceParent`, a nullable column) when the WebApi starts.

## Add a source

- A library with an `ActivitySource` or `Meter`: add `.AddSource("Name")` or `.AddMeter("Name")` in `ConfigureOpenTelemetry`.
- Own spans: `static readonly ActivitySource Source = new("StreamCircle.App.WebApi");`, then `Source.StartActivity("name")`. The name
  starts with `StreamCircle.`, so it is picked up. Background work starts its trace with `AppTelemetry.StartJob(name)`, and work that
  leaves a request keeps `AppTelemetry.CurrentTraceParent()` and continues it with `AppTelemetry.StartConsumer(name, traceParent)`.
- A package: add it to `Directory.Packages.props` (pinned version, stable if there is one) and to `StreamCircle.App.ServiceDefaults.csproj`.
