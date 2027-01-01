using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Headroom.Auth;
using Headroom.Client.Api;
using Headroom.Data;
using Headroom.Events;
using Headroom.Telemetry;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Headroom.Tests.Api;

// Runs the real registration (a dummy connection string or OTLP endpoint switches it on) and reads what the exporters get.
// Each test has its own app: the settings differ per test, and the first run needs a database without People.
public class TelemetryTests : IAsyncLifetime
{
    private const string Name = "Zebulon Quillfeather";
    private const string Email = "telemetry-zq@example.com";
    private const string QueryValue = "q-marker-7f3a";
    private const string ClientAddress = "203.0.113.7";

    private readonly HeadroomApp _app = new();
    private readonly LockedList<Activity> _spans = new();
    private readonly LockedList<LogRecord> _logs = new();
    private readonly LockedList<Metric> _metrics = new();

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public void WithoutAConnectionStringOrAnOtlpEndpointTheAppRegistersNoTelemetry() =>
        Assert.Null(_app.Factory.Services.GetService<TracerProvider>());

    private const string AzureMonitor = "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=http://localhost:1/";
    private const string Otlp = "http://localhost:1";

    private WebApplicationFactory<Program> StartFactory(string? connectionString = AzureMonitor, string? otlpKey = null) =>
        _app.Factory.WithWebHostBuilder(builder =>
        {
            // UseSetting, not ConfigureAppConfiguration: Program reads the keys before the host builds.
            if (connectionString is not null) builder.UseSetting(HeadroomTelemetry.ConnectionStringKey, connectionString);
            if (otlpKey is not null) builder.UseSetting(otlpKey, Otlp);
            builder.ConfigureServices(services =>
            {
                // The test server has no client address, so give each request one.
                services.AddSingleton<IStartupFilter>(new ClientAddressFilter());
                services.ConfigureOpenTelemetryTracerProvider(t => t.AddInMemoryExporter(_spans));
                services.ConfigureOpenTelemetryMeterProvider(m => m.AddInMemoryExporter(_metrics));
                services.ConfigureOpenTelemetryLoggerProvider(l => l.AddInMemoryExporter(_logs));
                services.Configure<OpenTelemetryLoggerOptions>(o => o.IncludeScopes = true);
            });
        });

    [Fact]
    public async Task ALoginAndAnAllocationChangeExportNoPersonalDataAndNoSqlText()
    {
        var factory = StartFactory();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HeadroomDbContext>();
            var person = new Person { Name = Name, Email = Email, IsPlanner = true };
            db.InstanceSettings.Add(new InstanceSettings { CompanyName = "Acme", LastChangedBy = person.Id });
            db.People.Add(person);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var client = await TestLogin.SignInAsync(factory, Email);
        client.DefaultRequestHeaders.Add(AntiforgeryToken.HeaderName, await TestLogin.ApiTokenAsync(client));
        var me = (await client.GetFromJsonAsync<MeResponse>($"/api/me?x={QueryValue}", TestContext.Current.CancellationToken))!;
        var created = (await (await client.PostAsJsonAsync("/api/clients", new ClientRequest("Acme Client"), TestContext.Current.CancellationToken))
            .Content.ReadFromJsonAsync<ClientResponse>(TestContext.Current.CancellationToken))!;
        var project = (await (await client.PostAsJsonAsync($"/api/clients/{created.Id}/projects", new CreateProjectRequest("Apollo", "confirmed"), TestContext.Current.CancellationToken))
            .Content.ReadFromJsonAsync<ProjectResponse>(TestContext.Current.CancellationToken))!;
        var allocation = await client.PostAsJsonAsync("/api/allocations",
            new CreateAllocationRequest(me.Id, project.Id, new(2026, 3, 2), new(2026, 3, 6), 50), TestContext.Current.CancellationToken);
        allocation.EnsureSuccessStatusCode();
        await client.GetAsync($"/api/schedule?from=2026-03-01&to=2026-03-31&secret={QueryValue}", TestContext.Current.CancellationToken);

        await FlushAndStopAsync(factory);
        // The Person id is on the request span, as enduser.id (ADR 0016).
        Assert.Contains(_spans.Snapshot(), s => s.Kind == ActivityKind.Server && s.GetTagItem("enduser.id") as string == me.Id.ToString());
        AssertNothingLeaks(true, Email, "Zebulon", "Quillfeather", QueryValue);
    }

    // No setting turns these two tags off (ADR 0024).
    [Fact]
    public async Task TheRequestSpanCarriesThePersonIdAndTheClientAddress()
    {
        var factory = StartFactory();
        var person = new Person { Name = Name, Email = Email, IsPlanner = true };
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HeadroomDbContext>();
            db.InstanceSettings.Add(new InstanceSettings { CompanyName = "Acme", LastChangedBy = person.Id });
            db.People.Add(person);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var client = await TestLogin.SignInAsync(factory, Email);
        // Other test hosts in this process also make /api/people spans. The own trace id picks this request.
        var traceId = ActivityTraceId.CreateRandom();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/people");
        request.Headers.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");
        await client.SendAsync(request, TestContext.Current.CancellationToken);

        await FlushAndStopAsync(factory);
        var span = _spans.Snapshot().Single(s => s.Kind == ActivityKind.Server && s.TraceId == traceId);
        Assert.Equal(person.Id.ToString(), span.GetTagItem("enduser.id"));
        Assert.Equal(ClientAddress, span.GetTagItem("client.address"));
    }

    // Authorization ends these requests early. Their spans carry the tags too.
    [Fact]
    public async Task ARefusedRequestCarriesTheClientTags()
    {
        var factory = StartFactory();
        var person = new Person { Name = Name, Email = Email };
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HeadroomDbContext>();
            db.InstanceSettings.Add(new InstanceSettings { CompanyName = "Acme", LastChangedBy = person.Id });
            db.People.Add(person);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        async Task<ActivityTraceId> SendAsync(HttpClient client, System.Net.HttpStatusCode expected)
        {
            var traceId = ActivityTraceId.CreateRandom();
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/settings/webhooks");
            request.Headers.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");
            Assert.Equal(expected, (await client.SendAsync(request, TestContext.Current.CancellationToken)).StatusCode);
            return traceId;
        }
        var anonymous = await SendAsync(TestLogin.NewClient(factory), System.Net.HttpStatusCode.Unauthorized);
        var forbidden = await SendAsync(await TestLogin.SignInAsync(factory, Email), System.Net.HttpStatusCode.Forbidden);

        await FlushAndStopAsync(factory);
        Activity Span(ActivityTraceId id) => _spans.Snapshot().Single(s => s.Kind == ActivityKind.Server && s.TraceId == id);
        Assert.Equal(ClientAddress, Span(anonymous).GetTagItem("client.address"));
        Assert.Null(Span(anonymous).GetTagItem("enduser.id"));
        Assert.Equal(ClientAddress, Span(forbidden).GetTagItem("client.address"));
        Assert.Equal(person.Id.ToString(), Span(forbidden).GetTagItem("enduser.id"));
    }

    [Fact]
    public async Task AnMcpToolCallExportsTheToolNameAndThePersonId()
    {
        const string secret = "hr_telemetry-mcp-secret";
        var factory = StartFactory();
        var person = new Person { Name = Name, Email = Email, IsPlanner = true };
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HeadroomDbContext>();
            db.InstanceSettings.Add(new InstanceSettings { CompanyName = "Acme", LastChangedBy = person.Id });
            db.People.Add(person);
            db.AccessTokens.Add(new AccessToken { Name = "Claude", PersonId = person.Id, CanChange = true, TokenHash = AccessTokenAuth.Hash(secret), LastChangedBy = person.Id });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var http = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        var transport = new HttpClientTransport(new HttpClientTransportOptions { Endpoint = new Uri("https://localhost/mcp") }, http, ownsHttpClient: true);
        await using (var mcp = await McpClient.CreateAsync(transport, McpTests.ClientOptions(), cancellationToken: TestContext.Current.CancellationToken))
        {
            await mcp.CallToolAsync("get_me", cancellationToken: TestContext.Current.CancellationToken);
            // A refused call (bad hours) sends a name and an email as arguments. Neither may reach a span, also on the error path.
            var refused = await mcp.CallToolAsync("add_person", new Dictionary<string, object?>
            {
                ["name"] = Name, ["email"] = Email, ["isPlanner"] = false, ["startDate"] = "2026-03-01",
                ["hours"] = new Dictionary<string, object?> { ["monday"] = 25 },
            }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.True(refused.IsError);
        }

        await FlushAndStopAsync(factory);
        var spans = _spans.Snapshot();
        // The in-process test client emits client spans on the same source, so only server spans count.
        Assert.Contains(spans, s => s.Kind == ActivityKind.Server && s.GetTagItem("gen_ai.tool.name") as string == "get_me");
        Assert.Contains(spans, s => s.Kind == ActivityKind.Server && s.GetTagItem("enduser.id") as string == person.Id.ToString());
        AssertNothingLeaks(true, Email, "Zebulon", "Quillfeather", secret);
    }

    [Theory]
    [InlineData("/health", false)]
    [InlineData("/alive", false)]
    [InlineData("/_framework/blazor.web.js", false)]
    [InlineData("/fonts/barlow-latin-400-normal.woff2", false)]
    [InlineData("/favicon.ico", false)]
    [InlineData("/", true)]
    [InlineData("/api/schedule", true)]
    [InlineData("/mcp/", true)]
    public void ProbesAndStaticFilesAreNotTraced(string path, bool traced) =>
        Assert.Equal(traced, HeadroomTelemetry.Traced(new Microsoft.AspNetCore.Http.DefaultHttpContext { Request = { Path = path } }));

    // A probe and an idle Event poll export no span, and no query exports the first-response event.
    [Theory]
    [InlineData("/health")]
    [InlineData("/alive")]
    public async Task AProbeAndAnIdlePollExportNoSpans(string path)
    {
        var factory = StartFactory();
        var client = factory.CreateClient();
        var probeTrace = ActivityTraceId.CreateRandom();
        using (var probe = new HttpRequestMessage(HttpMethod.Get, path))
        {
            probe.Headers.Add("traceparent", $"00-{probeTrace}-{ActivitySpanId.CreateRandom()}-01");
            (await client.SendAsync(probe, TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();
        }
        var traced = ActivityTraceId.CreateRandom();
        using (var request = new HttpRequestMessage(HttpMethod.Get, "/login"))
        {
            request.Headers.Add("traceparent", $"00-{traced}-{ActivitySpanId.CreateRandom()}-01");
            await client.SendAsync(request, TestContext.Current.CancellationToken);
        }
        using var source = new ActivitySource(HeadroomTelemetry.Name);
        ActivityTraceId pollTrace;
        using (var poll = source.StartActivity("poll")!)
        {
            pollTrace = poll.TraceId;
            using var scope = factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<Headroom.Events.EventSender>().SendPendingAsync(TestContext.Current.CancellationToken);
        }

        await FlushAndStopAsync(factory);
        var spans = _spans.Snapshot();
        Assert.DoesNotContain(spans, s => s.TraceId == probeTrace);
        Assert.Single(spans, s => s.TraceId == pollTrace); // the test's own span, not the query
        Assert.Contains(spans, s => s.TraceId == traced && s.Kind == ActivityKind.Server);
        // Only the own trace: the listener also sees queries of other hosts and fixtures in this process.
        var queries = spans.Where(s => s.TraceId == traced && s.Source.Name == "Npgsql").ToArray();
        Assert.NotEmpty(queries); // a traced request still makes query spans
        Assert.DoesNotContain(queries, s => s.Events.Any(e => e.Name == "received-first-response"));
    }

    // The first login on an empty Instance creates the first Planner from the name and the preferred_username.
    // OTLP alone, and OTLP next to Azure Monitor, use the same filter. Each OTLP endpoint key switches it on.
    [Theory]
    [InlineData(AzureMonitor, null)]
    [InlineData(null, "OTEL_EXPORTER_OTLP_ENDPOINT")]
    [InlineData(AzureMonitor, "OTEL_EXPORTER_OTLP_ENDPOINT")]
    [InlineData(null, "OTEL_EXPORTER_OTLP_TRACES_ENDPOINT")]
    public async Task TheFirstLoginExportsNoPersonalData(string? connectionString, string? otlpKey)
    {
        var factory = StartFactory(connectionString, otlpKey);
        await FirstLoginAsync(factory);
        var id = PersonId(factory);
        await FlushAndStopAsync(factory);
        AssertNothingLeaks(expectSqlSpans: connectionString is not null, // only the Azure Monitor distro adds the SQL spans
            id, "first-login-ob@example.com", "Zebulon", "Quillfeather");
    }

    // Faults and rare work write log lines with ids and counts. No line holds a Person id, a name, an email or the webhook URL.
    [Fact]
    public async Task FaultsAndRareWorkExportLogLinesWithoutPersonalData()
    {
        const string token = "wh-token-91c2";
        const string endedEmail = "telemetry-ended@example.com";
        const string unknownEmail = "telemetry-unknown@example.com";
        var receiver = new FailingReceiver($"Connection to https://receiver.example.com/hook/{token}?token={token} failed.");
        var factory = StartFactory().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            // The test sends the Events by hand.
            services.Remove(services.Single(d => d.ImplementationType == typeof(EventSenderService)));
            services.AddHttpClient(EventSender.ClientName).ConfigurePrimaryHttpMessageHandler(() => receiver);
        }));
        var planner = new Person { Name = Name, Email = Email, IsPlanner = true };
        var ended = new Person { Name = Name, Email = endedEmail, EndDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2) };
        var hook = new Webhook { Name = "Flow", Url = $"https://receiver.example.com/hook/{token}?token={token}", Secret = EventSender.NewSecret() };
        var now = DateTimeOffset.UtcNow;
        Event answered500 = new() { WebhookId = hook.Id, Type = "t", Payload = "{}", DateCreated = now.AddSeconds(-2) },
            threw = new() { WebhookId = hook.Id, Type = "t", Payload = "{}", DateCreated = now.AddSeconds(-1) };
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HeadroomDbContext>();
            db.InstanceSettings.Add(new InstanceSettings { CompanyName = "Acme", LastChangedBy = planner.Id });
            db.People.AddRange(planner, ended);
            db.Webhooks.Add(hook);
            db.Events.AddRange(answered500, threw);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            await scope.ServiceProvider.GetRequiredService<EventSender>().SendPendingAsync(TestContext.Current.CancellationToken);
        }
        var provider = factory.Services.GetRequiredService<FakeProvider>();
        (string Tenant, string Email)[] refusals =
            [("22222222-2222-2222-2222-222222222222", Email), (HeadroomApp.TenantId, unknownEmail), (HeadroomApp.TenantId, endedEmail)];
        foreach (var (tenant, email) in refusals)
        {
            var refused = await provider.LoginAsync(TestLogin.NewClient(factory), "/login/company",
                ("sub", "s-" + email), ("tid", tenant), ("oid", "o-" + email), ("preferred_username", email), ("name", Name));
            Assert.Equal("/login?companyLogin=refused", refused.Headers.Location!.OriginalString);
        }
        // Entra ID refuses the code with a message that holds an email (FakeProvider).
        provider.RefuseCode = true;
        var failed = await provider.LoginAsync(TestLogin.NewClient(factory), "/login/company", TestLogin.Claims(Email, Name));
        Assert.Equal("/login?companyLogin=provider", failed.Headers.Location!.OriginalString);

        await FlushAndStopAsync(factory);
        var logs = _logs.Snapshot();
        static object? Value(LogRecord log, string key) => log.Attributes!.Single(a => a.Key == key).Value;
        LogRecord Line(string text, LogLevel level) => Assert.Single(logs, l => l.Body?.Contains(text) == true && l.LogLevel == level);

        var status = Line("the receiver answered {Status}", LogLevel.Warning);
        Assert.Equal((hook.Id, answered500.Id, 500), (Value(status, "WebhookId"), Value(status, "EventId"), Value(status, "Status")));
        var exception = Line("{ExceptionType}", LogLevel.Warning);
        Assert.Equal((hook.Id, threw.Id, "HttpRequestException"), (Value(exception, "WebhookId"), Value(exception, "EventId"), Value(exception, "ExceptionType")));
        Assert.Equal(["the Person cannot log in", "unknown identity", "wrong tenant"],
            logs.Where(l => l.Body?.StartsWith("Company login refused") == true && l.LogLevel == LogLevel.Information).Select(l => (string)Value(l, "Reason")!).Order());
        var start = Line("started. Azure Monitor", LogLevel.Information);
        Assert.Equal(("on", "off"), (Value(start, "AzureMonitor"), Value(start, "Otlp")));
        var delete = Line("The daily delete", LogLevel.Information);
        Assert.Equal((0, 0), (Value(delete, "People"), Value(delete, "Events")));
        AssertNothingLeaks(true, Email, endedEmail, unknownEmail, "Zebulon", "Quillfeather", planner.Id.ToString(), ended.Id.ToString(), token, "refused@example.com");
    }

    // Answers the first send with 500 and throws on the next, with the URL in the message.
    private sealed class FailingReceiver(string message) : HttpMessageHandler
    {
        private int _sends;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Interlocked.Increment(ref _sends) == 1
                ? Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.InternalServerError))
                : throw new HttpRequestException(message);
    }

    private static async Task FirstLoginAsync(WebApplicationFactory<Program> factory)
    {
        var done = await factory.Services.GetRequiredService<FakeProvider>().LoginAsync(
            TestLogin.NewClient(factory), "/login/company", TestLogin.Claims("first-login-ob@example.com", Name));
        Assert.Equal("/", done.Headers.Location!.OriginalString);
    }

    private static string PersonId(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<HeadroomDbContext>().People.Single().Id.ToString();
    }

    private async Task FlushAndStopAsync(WebApplicationFactory<Program> factory)
    {
        factory.Services.GetRequiredService<TracerProvider>().ForceFlush();
        factory.Services.GetRequiredService<MeterProvider>().ForceFlush();
        factory.Services.GetRequiredService<LoggerProvider>().ForceFlush();

        await factory.DisposeAsync(); // stops the background services, so nothing adds to the lists while the test reads them
    }

    private void AssertNothingLeaks(bool expectSqlSpans, params string[] secrets)
    {
        var (spans, logs, metrics) = (_spans.Snapshot(), _logs.Snapshot(), _metrics.Snapshot());
        Assert.Contains(spans, s => s.GetTagItem("http.route") is not null);
        if (expectSqlSpans)
            Assert.Contains(spans, s => s.GetTagItem("db.system.name") is not null || s.GetTagItem("db.system") is not null);
        var texts = new List<string>();
        foreach (var span in spans)
        {
            texts.Add(span.DisplayName);
            texts.AddRange(span.TagObjects.SelectMany(t => new[] { t.Key, t.Value?.ToString() ?? "" }));
            texts.AddRange(span.Events.SelectMany(e => e.Tags.SelectMany(t => new[] { t.Key, t.Value?.ToString() ?? "" })));
            Assert.Null(span.GetTagItem("url.query"));
            Assert.Null(span.GetTagItem("url.full"));
            Assert.Null(span.GetTagItem("db.statement"));
            Assert.Null(span.GetTagItem("db.query.text"));
        }
        foreach (var log in logs)
        {
            texts.Add(log.FormattedMessage ?? "");
            texts.Add(log.Body ?? "");
            texts.AddRange(log.Attributes?.Select(a => $"{a.Key}={a.Value}") ?? []);
            log.ForEachScope((scope, list) => { foreach (var a in scope) list.Add($"{a.Key}={a.Value}"); }, texts);
        }
        foreach (var metric in metrics)
        {
            texts.Add(metric.Name);
            foreach (var point in metric.GetMetricPoints())
                foreach (var tag in point.Tags) texts.Add($"{tag.Key}={tag.Value}");
        }

        var everything = string.Join('\n', texts);
        Assert.NotEmpty(logs);
        foreach (var secret in secrets.Concat(["SELECT ", "INSERT ", "UPDATE ", "FROM ["]))
            Assert.DoesNotContain(secret, everything, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class ClientAddressFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((http, nextMiddleware) =>
            {
                http.Connection.RemoteIpAddress = System.Net.IPAddress.Parse(ClientAddress);
                return nextMiddleware(http);
            });
            next(app);
        };
    }

    // The exporters add from background threads, also while the test reads. A lock on add and read keeps the read safe.
    private sealed class LockedList<T> : Collection<T>
    {
        private readonly Lock _gate = new();

        protected override void InsertItem(int index, T item)
        {
            lock (_gate) base.InsertItem(index, item);
        }

        protected override void ClearItems()
        {
            lock (_gate) base.ClearItems();
        }

        public T[] Snapshot()
        {
            lock (_gate) return [.. Items];
        }
    }
}
