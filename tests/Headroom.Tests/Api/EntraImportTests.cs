using System.Net;
using System.Net.Http.Json;
using Headroom.Client.Api;
using Headroom.Data;
using Headroom.People;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Tests.Api;

// A HeadroomApp whose Graph calls go to a FakeGraph.
public class EntraImportApp : HeadroomApp
{
    public FakeGraph Graph { get; } = new();

    public LogCapture Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureServices(services => services.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider>(Logs)
            .AddHttpClient<EntraDirectory>().ConfigurePrimaryHttpMessageHandler(() => Graph));
}

public class EntraImportTests : IClassFixture<EntraImportApp>, IAsyncLifetime
{
    private const string Planner = "ei-planner@example.com";
    private const string Worker = "ei-worker@example.com";

    private readonly EntraImportApp _app;
    private HttpClient _planner = null!;

    public EntraImportTests(EntraImportApp app)
    {
        _app = app;
        app.Graph.Groups.Clear();
        app.Graph.Members.Clear();
        app.Graph.Photos.Clear();
        app.Graph.Requests.Clear();
        app.Graph.GroupsError = null;
        app.Provider.RefuseCode = false;
    }

    public async ValueTask InitializeAsync()
    {
        await WithDb(async db =>
        {
            if (db.People.Any()) return;
            var planner = new Person { Name = "Pat Planner", Email = Planner, IsPlanner = true };
            planner.LastChangedBy = planner.Id;
            db.InstanceSettings.Add(new InstanceSettings { CompanyName = "Acme", LastChangedBy = planner.Id });
            db.People.AddRange(planner, new Person { Name = "Wes Worker", Email = Worker });
            await db.SaveChangesAsync();
        });
        _planner = await TestLogin.SignInAsync(_app.Factory, Planner);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_login_asks_no_Graph_scope_and_a_group_search_asks_both()
    {
        Assert.DoesNotContain("graph.microsoft.com", _app.Provider.LastScope);
        Assert.Equal("form_post", _app.Provider.LastResponseMode);
        Assert.Null(_app.Provider.LastLoginHint);

        _app.Graph.Groups.Add(("g-search", "Team Search"));
        await GraphAsync("/entra-id/groups?text=Team");

        Assert.Contains("https://graph.microsoft.com/GroupMember.Read.All", _app.Provider.LastScope);
        Assert.Contains("https://graph.microsoft.com/User.ReadBasic.All", _app.Provider.LastScope);
        // A GET back from Entra ID carries the Lax login cookie. A cross-site form POST does not.
        Assert.Equal("query", _app.Provider.LastResponseMode);
        // The Planner's own account, so Entra ID does not show "Pick an account".
        Assert.Equal(Planner, _app.Provider.LastLoginHint);
        Assert.Equal("Bearer at", _app.Graph.Requests.Single().Headers.Authorization!.ToString());
    }

    [Fact]
    public async Task A_Planner_searches_and_chooses_a_group()
    {
        _app.Graph.Groups.AddRange([("g-1", "Team One"), ("g-2", "Team Two")]);
        var done = await GraphAsync("/entra-id/groups?text=Team");
        Assert.Equal("/settings#entra-group", done.Headers.Location!.OriginalString);

        var settings = await _planner.GetFromJsonAsync<EntraGroupSettingsResponse>("/api/settings/entra-group", Ct);
        Assert.Equal(["Team One", "Team Two"], settings!.Found.Select(g => g.Name));

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(_planner, HttpMethod.Put, "/api/settings/entra-group", new ChooseEntraGroupRequest("g-other"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(_planner, HttpMethod.Put, "/api/settings/entra-group", new ChooseEntraGroupRequest("g-2"))).StatusCode);

        settings = await _planner.GetFromJsonAsync<EntraGroupSettingsResponse>("/api/settings/entra-group", Ct);
        Assert.Equal(new EntraGroupResponse("EntraGroup", "g-2", "Team Two"), settings!.Chosen);
        Assert.Empty(settings.Found);
    }

    [Fact]
    public async Task Another_account_at_Entra_ID_gets_no_Graph_data()
    {
        _app.Graph.Groups.Add(("g-x", "Team X"));
        var done = await _app.Provider.LoginAsync(_planner, "/entra-id/groups?text=Team", TestLogin.Claims("someone-else@example.com"));

        Assert.Contains("entraId=failed", done.Headers.Location!.OriginalString);
        Assert.Empty(_app.Graph.Requests);
    }

    [Fact]
    public async Task A_non_Planner_cannot_start_or_use_the_import()
    {
        var worker = await TestLogin.SignInAsync(_app.Factory, Worker);

        var start = await worker.GetAsync("/entra-id/import", Ct);
        Assert.DoesNotContain("/authorize", start.Headers.Location?.OriginalString ?? "");
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.GetAsync("/api/people/import", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.GetAsync("/api/settings/entra-group", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(worker, HttpMethod.Post, "/api/people/import", new ImportRequest(new Dictionary<string, Guid>()))).StatusCode);
    }

    [Fact]
    public async Task The_import_adds_links_updates_and_flags()
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels")).DateTime);
        var (hire, sameEmail, linked, gone) = (new Person { Name = "Future Hire" }, new Person { Name = "Bo Same", Email = "bo@example.com" },
            Linked("u-linked", "Old Name", "old@example.com"), Linked("u-gone", "Gone Person", "gone@example.com"));
        await WithDb(async db =>
        {
            db.People.AddRange(hire, sameEmail, linked, gone);
            db.Contracts.Add(new Contract { PersonId = hire.Id, StartDate = today.AddDays(30), HoursMonday = 4 });
            var settings = await db.InstanceSettings.FirstAsync();
            (settings.EntraGroupId, settings.EntraGroupName) = ("g-import", "Team Import");
            await db.SaveChangesAsync();
        });
        _app.Graph.Members.AddRange([
            new("u-new", "Nia New", "nia@example.com"), new("u-hire", "Hal Hire", "hal@example.com"),
            new("g-nested", "Nested", null, "#microsoft.graph.group"), new("u-bo", "Bo Same", "BO@example.com"),
            new("u-linked", "New Name", "new@example.com"), new("u-guest", "Gil Guest", "gil_mail.com#EXT#@tenant.onmicrosoft.com")]);
        _app.Graph.Photos["u-new"] = [9, 8, 7];

        Assert.Equal("/people/import", (await GraphAsync("/entra-id/import")).Headers.Location!.OriginalString);
        Assert.Contains(_app.Graph.Requests, r => r.RequestUri!.AbsolutePath == "/v1.0/groups/g-import/members");

        var preview = await _planner.GetFromJsonAsync<ImportPreviewResponse>("/api/people/import", Ct);
        Assert.Equal("Team Import", preview!.GroupName);
        Assert.Equal(["u-new", "u-hire", "u-bo", "u-guest"], preview.NewMembers.Select(m => m.Id));
        Assert.Equal(sameEmail.Id, preview.NewMembers.Single(m => m.Id == "u-bo").LinksTo!.Id);
        Assert.Equal(1, preview.LinkedMembers);
        Assert.Contains(preview.UnlinkedPeople, p => p.Id == hire.Id);
        // The Planner and the worker logged in, so they are linked too and not in the group.
        Assert.Contains(gone.Id, preview.LeftGroup.Select(p => p.Id));
        Assert.DoesNotContain(linked.Id, preview.LeftGroup.Select(p => p.Id));

        var response = await SendAsync(_planner, HttpMethod.Post, "/api/people/import", new ImportRequest(new Dictionary<string, Guid> { ["u-hire"] = hire.Id }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ImportResultResponse>(Ct);
        Assert.Equal((2, 2, 1), (result!.Added, result.Linked, result.Updated));
        Assert.Contains(gone.Id, result.LeftGroup.Select(p => p.Id));
        // Counts only: no name or email.
        Assert.Contains($"The People import added 2, linked 2 and updated 1 People. {result.LeftGroup.Count} People left the group.", _app.Logs.Messages);

        await WithDb(async db =>
        {
            var nia = await db.People.SingleAsync(p => p.CompanyLoginSubject == "u-new");
            Assert.Equal(("Nia New", "nia@example.com", HeadroomApp.TenantId, false), (nia.Name, nia.Email, nia.CompanyLoginIssuer, nia.IsPlanner));
            var contract = await db.Contracts.SingleAsync(c => c.PersonId == nia.Id);
            Assert.Equal((today, 8m, 8m, 0m), (contract.StartDate, contract.HoursFriday, contract.HoursMonday, contract.HoursSaturday));
            Assert.Equal([9, 8, 7], (await db.PersonPhotos.SingleAsync(p => p.PersonId == nia.Id)).Bytes);

            var hal = await db.People.SingleAsync(p => p.Id == hire.Id);
            Assert.Equal(("u-hire", "Hal Hire", "hal@example.com"), (hal.CompanyLoginSubject, hal.Name, hal.Email));
            Assert.Equal(4m, (await db.Contracts.SingleAsync(c => c.PersonId == hire.Id)).HoursMonday);
            Assert.Equal("u-bo", (await db.People.SingleAsync(p => p.Id == sameEmail.Id)).CompanyLoginSubject);
            var renamed = await db.People.SingleAsync(p => p.Id == linked.Id);
            Assert.Equal(("New Name", "new@example.com"), (renamed.Name, renamed.Email));
            Assert.Null((await db.People.SingleAsync(p => p.Id == gone.Id)).EndDate);
            Assert.True(await db.People.AnyAsync(p => p.CompanyLoginSubject == "u-guest"));
            Assert.False(await db.People.AnyAsync(p => p.CompanyLoginSubject == "g-nested"));

            // The Schedule shows the photo of Nia only. Hal starts in 30 days.
            var schedule = await _planner.GetFromJsonAsync<ScheduleResponse>($"/api/schedule?from={today:yyyy-MM-dd}&to={today.AddDays(30):yyyy-MM-dd}", Ct);
            Assert.True(schedule!.People.Single(p => p.Id == nia.Id).HasPhoto);
            Assert.False(schedule.People.Single(p => p.Id == hire.Id).HasPhoto);
            var worker = await TestLogin.SignInAsync(_app.Factory, Worker);
            var photo = await worker.GetAsync($"/api/people/{nia.Id}/photo", Ct);
            Assert.Equal("image/jpeg", photo.Content.Headers.ContentType!.MediaType);
            Assert.Equal([9, 8, 7], await photo.Content.ReadAsByteArrayAsync(Ct));
            Assert.Equal(HttpStatusCode.NotFound, (await worker.GetAsync($"/api/people/{linked.Id}/photo", Ct)).StatusCode);
        });

        // An imported Person logs in by tid and oid. The login then sets the email.
        var login = await _app.Provider.LoginAsync(TestLogin.NewClient(_app.Factory), Headroom.Auth.CompanyLogin.StartPath,
            ("sub", "entra-u-new"), ("tid", HeadroomApp.TenantId), ("oid", "u-new"), ("preferred_username", "nia.new@example.com"));
        Assert.DoesNotContain("/login", login.Headers.Location!.OriginalString);
        await WithDb(async db => Assert.Equal("nia.new@example.com", (await db.People.SingleAsync(p => p.CompanyLoginSubject == "u-new")).Email));

        // The preview is used once.
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(_planner, HttpMethod.Post, "/api/people/import", new ImportRequest(new Dictionary<string, Guid>()))).StatusCode);
    }

    [Fact]
    public async Task A_link_to_a_linked_Person_changes_nothing()
    {
        var taken = Linked("u-taken", "Tak En", "taken@example.com");
        await WithDb(async db =>
        {
            db.People.Add(taken);
            (await db.InstanceSettings.FirstAsync()).EntraGroupId = "g-refuse";
            await db.SaveChangesAsync();
        });
        _app.Graph.Members.AddRange([new("u-first", "Fay First", "fay@example.com"), new("u-second", "Sam Second", "sam@example.com")]);
        await GraphAsync("/entra-id/import");

        var response = await SendAsync(_planner, HttpMethod.Post, "/api/people/import", new ImportRequest(new Dictionary<string, Guid> { ["u-second"] = taken.Id }));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await WithDb(async db => Assert.False(await db.People.AnyAsync(p => p.CompanyLoginSubject == "u-first" || p.CompanyLoginSubject == "u-second")));
    }

    [Fact]
    public async Task A_Graph_error_logs_the_status_and_not_the_answer()
    {
        _app.Graph.GroupsError = """{"error":{"code":"Authorization_RequestDenied","message":"Denied for leaky@example.com"}}""";

        var done = await GraphAsync("/entra-id/groups?text=Team");

        Assert.Contains("entraId=failed", done.Headers.Location!.OriginalString);
        Assert.Contains("Microsoft Graph failed on the groups request: HttpRequestException Forbidden", _app.Logs.Messages);
        Assert.DoesNotContain(_app.Logs.Messages, m => m.Contains("leaky@example.com"));
    }

    [Fact]
    public async Task A_refused_Graph_sign_in_logs_the_AADSTS_code_only()
    {
        _app.Provider.RefuseCode = true;

        var done = await GraphAsync("/entra-id/groups?text=Team");

        Assert.Contains("entraId=failed", done.Headers.Location!.OriginalString);
        // The whole Headroom line is the code. The OpenID Connect handler still logs the full message itself.
        Assert.Contains("Entra ID refused the Graph sign-in: AADSTS65001", _app.Logs.Messages);
    }

    private static Person Linked(string oid, string name, string email) =>
        new() { Name = name, Email = email, CompanyLoginIssuer = HeadroomApp.TenantId, CompanyLoginSubject = oid };

    // Runs a Graph step as the Planner: Entra ID sends the Planner back with the same account.
    private async Task<HttpResponseMessage> GraphAsync(string startUrl)
    {
        var done = await _app.Provider.LoginAsync(_planner, startUrl, TestLogin.Claims(Planner));
        Assert.Equal(HttpStatusCode.Redirect, done.StatusCode);
        return done;
    }

    private async Task WithDb(Func<HeadroomDbContext, Task> action)
    {
        using var scope = _app.Factory.Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<HeadroomDbContext>());
    }

    private static async Task<HttpResponseMessage> SendAsync<T>(HttpClient client, HttpMethod method, string url, T body)
    {
        var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
        request.Headers.Add(AntiforgeryToken.HeaderName, await TestLogin.ApiTokenAsync(client));
        return await client.SendAsync(request);
    }
}
