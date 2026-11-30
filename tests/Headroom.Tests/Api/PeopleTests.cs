using System.Net;
using System.Net.Http.Json;
using Headroom.Client.Api;
using Headroom.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Tests.Api;

public class PeopleTests : IClassFixture<HeadroomApp>, IAsyncLifetime
{
    private static readonly DateOnly Jan1 = new(2026, 1, 1);
    private readonly WebApplicationFactory<Program> _factory;
    private HttpClient _planner = null!;

    public PeopleTests(HeadroomApp app)
    {
        _factory = app.Factory;
    }

    public async ValueTask InitializeAsync()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HeadroomDbContext>();
            if (!db.People.Any())
            {
                var ann = new Person { Name = "Ann Planner", Email = "ann@example.com", IsPlanner = true };
                ann.LastChangedBy = ann.Id;
                db.InstanceSettings.Add(new InstanceSettings { CompanyName = "Acme", LastChangedBy = ann.Id });
                db.People.Add(ann);
                db.People.Add(new Person { Name = "Flo Good", Email = "flo@example.com", LastChangedBy = ann.Id });
                db.Contracts.Add(new Contract { PersonId = ann.Id, StartDate = Jan1, HoursMonday = 8 });
                await db.SaveChangesAsync();
            }
            // Every test logs in again. The login rate limit would stop the later tests.
        }
        _planner = await TestLogin.SignInAsync(_factory, "ann@example.com");
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ANonPlannerGets403OnEveryEndpoint()
    {
        var flo = await TestLogin.SignInAsync(_factory, "flo@example.com");
        var id = Guid.NewGuid();
        JsonContent Body() => Json(new ContractRequest(Jan1, WeekHours.FullTime));

        Assert.Equal(HttpStatusCode.Forbidden, (await flo.GetAsync("/api/people", TestContext.Current.CancellationToken)).StatusCode);
        foreach (var response in new[]
        {
            await Send(flo, HttpMethod.Post, "/api/people", Body()),
            await Send(flo, HttpMethod.Put, $"/api/people/{id}", Body()),
            await Send(flo, HttpMethod.Post, $"/api/people/{id}/contracts", Body()),
            await Send(flo, HttpMethod.Put, $"/api/people/{id}/contracts/{id}", Body()),
            await Send(flo, HttpMethod.Delete, $"/api/people/{id}/contracts/{id}", null),
        })
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    [Fact]
    public async Task AddingAPersonCreatesTheFirstContractAndShowsInTheList()
    {
        var created = await Add("New One");

        var person = (await List()).Single(p => p.Id == created.Id);
        Assert.Equal(PersonStatus.Active, person.Status);
        Assert.Equal(40, person.HoursPerWeekNow);
        var contract = Assert.Single(person.Contracts);
        Assert.Null(contract.EndDate);
        Assert.Equal(Jan1, contract.StartDate);
    }

    [Fact]
    public async Task TwoPeopleWithoutEmailCanBeAddedAndAnEmailInTheRequestIsIgnored()
    {
        var first = await Add("No Mail One");
        var response = await Send(_planner, HttpMethod.Post, "/api/people", Raw(
            """{"name":"No Mail Two","email":"ignored@example.com","isPlanner":false,"startDate":"2026-01-01","hours":{"monday":8,"tuesday":8,"wednesday":8,"thursday":8,"friday":8,"saturday":0,"sunday":0}}"""));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var second = (await response.Content.ReadFromJsonAsync<PersonResponse>(TestContext.Current.CancellationToken))!;
        Assert.Equal((null, null, false), (first.Email, second.Email, second.IsLinked));
    }

    [Theory]
    [InlineData(25)]
    [InlineData(-1)]
    [InlineData(8.1)]
    public async Task HoursOutsideTheRulesAreRefused(double monday)
    {
        var hours = WeekHours.FullTime with { Monday = (decimal)monday };

        var response = await Send(_planner, HttpMethod.Post, "/api/people", Json(new AddPersonRequest(
            "Bad Hours", false, Jan1, hours)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AnEditChangesTheNameOfAnUnlinkedPersonAndKeepsTheEmail()
    {
        var id = await SeedAsync("Edit Me", "edit.me@example.com");

        var response = await Send(_planner, HttpMethod.Put, $"/api/people/{id}", Raw("""{"name":"Edited","email":"edited@example.com","isPlanner":false}"""));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var person = (await List()).Single(p => p.Id == id);
        Assert.Equal(("Edited", "edit.me@example.com"), (person.Name, person.Email));
    }

    [Fact]
    public async Task TheNameOfALinkedPersonIsRefusedButThePlannerRoleChanges()
    {
        var id = await SeedAsync("Linked Lou", "linked.lou@example.com", linked: true, isPlanner: true);

        var renamed = await Send(_planner, HttpMethod.Put, $"/api/people/{id}", Json(new EditPersonRequest("Other Name", true)));
        var demoted = await Send(_planner, HttpMethod.Put, $"/api/people/{id}", Json(new EditPersonRequest(" Linked Lou ", false)));

        Assert.Equal(HttpStatusCode.Conflict, renamed.StatusCode);
        Assert.Contains("comes from Entra ID", await renamed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.OK, demoted.StatusCode);
        var lou = (await List()).Single(p => p.Id == id);
        Assert.Equal(("Linked Lou", false, true), (lou.Name, lou.IsPlanner, lou.IsLinked));
    }

    [Fact]
    public async Task TheListCarriesTheLockReasonsFromTheServer()
    {
        var flo = (await List()).Single(p => p.Email == "flo@example.com");

        Assert.Null(flo.Locks.SetEndDate);
        Assert.NotNull(flo.Locks.RemoveEndDate);
        Assert.NotNull(flo.Locks.Rehire);
    }

    [Fact]
    public async Task TheLastLoginPlannerKeepsTheFlag()
    {
        // Ann is the only Planner at this point of the class. Another test adds none.
        var ann = (await List()).Single(p => p.Email == "ann@example.com");

        var response = await Send(_planner, HttpMethod.Put, $"/api/people/{ann.Id}", Json(new EditPersonRequest(ann.Name, false)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("last Planner", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AnotherLoginPlannerLetsAPlannerLoseTheFlag()
    {
        var other = await Add("Second Planner", isPlanner: true);
        var ann = (await List()).Single(p => p.Email == "ann@example.com");

        var response = await Send(_planner, HttpMethod.Put, $"/api/people/{other.Id}", Json(new EditPersonRequest(other.Name, false)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(ann.IsPlanner);
    }

    [Fact]
    public async Task ContractsCanBeAddedEditedAndDeletedWithDerivedEndDates()
    {
        var created = await Add("Contract Person");
        var url = $"/api/people/{created.Id}/contracts";
        var second = new ContractRequest(new DateOnly(2026, 7, 1), WeekHours.Presets[2].Hours);

        var add = await Send(_planner, HttpMethod.Post, url, Json(second));
        var added = (await add.Content.ReadFromJsonAsync<ContractResponse>(cancellationToken: TestContext.Current.CancellationToken))!;
        var rows = (await List()).Single(p => p.Id == created.Id).Contracts;
        Assert.Equal(new DateOnly(2026, 6, 30), rows[0].EndDate);
        Assert.Null(rows[1].EndDate);

        var edit = await Send(_planner, HttpMethod.Put, $"{url}/{added.Id}", Json(second with { Hours = WeekHours.FullTime }));
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(_planner, HttpMethod.Delete, $"{url}/{added.Id}", null)).StatusCode);
        Assert.Single((await List()).Single(p => p.Id == created.Id).Contracts);
    }

    [Fact]
    public async Task TwoContractsCannotStartOnTheSameDate()
    {
        var created = await Add("Same Date");

        var response = await Send(_planner, HttpMethod.Post, $"/api/people/{created.Id}/contracts",
            Json(new ContractRequest(Jan1, WeekHours.FullTime)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task APersonKeepsAtLeastOneContract()
    {
        var created = await Add("Only Contract");

        var response = await Send(_planner, HttpMethod.Delete,
            $"/api/people/{created.Id}/contracts/{created.Contracts.Single().Id}", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task AnEndedPersonCannotGetAContractAfterTheEndDate()
    {
        var created = await Add("Leaver");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HeadroomDbContext>();
            (await db.People.FirstAsync(p => p.Id == created.Id, cancellationToken: TestContext.Current.CancellationToken)).EndDate = new DateOnly(2026, 3, 31);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var response = await Send(_planner, HttpMethod.Post, $"/api/people/{created.Id}/contracts",
            Json(new ContractRequest(new DateOnly(2026, 4, 1), WeekHours.FullTime)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(PersonStatus.Left, (await List()).Single(p => p.Id == created.Id).Status);
    }

    [Theory]
    [InlineData(null, "2026-01-01", "2026-06-01", PersonStatus.Active)]
    [InlineData(null, "2026-06-02", "2026-06-01", PersonStatus.StartsLater)]
    [InlineData("2026-06-01", "2026-01-01", "2026-06-01", PersonStatus.Leaving)]
    [InlineData("2026-05-31", "2026-01-01", "2026-06-01", PersonStatus.Left)]
    public void StatusFollowsTheLifecycleRules(string? end, string start, string today, string expected) =>
        Assert.Equal(expected, PersonStatus.Of(
            end is null ? null : DateOnly.Parse(end), DateOnly.Parse(start), DateOnly.Parse(today)));

    private async Task<PersonResponse> Add(string name, bool isPlanner = false)
    {
        var response = await Send(_planner, HttpMethod.Post, "/api/people", Json(new AddPersonRequest(
            name, isPlanner, Jan1, WeekHours.FullTime)));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PersonResponse>())!;
    }

    [Fact]
    public async Task TheListSaysWhoHasAPhoto()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HeadroomDbContext>();
            var ann = await db.People.SingleAsync(p => p.Email == "ann@example.com", TestContext.Current.CancellationToken);
            if (!await db.PersonPhotos.AnyAsync(p => p.PersonId == ann.Id, TestContext.Current.CancellationToken))
            {
                db.PersonPhotos.Add(new PersonPhoto { PersonId = ann.Id, Bytes = [1, 2, 3], ContentType = "image/jpeg" });
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            }
        }

        var people = await List();

        Assert.True(people.Single(p => p.Name == "Ann Planner").HasPhoto);
        Assert.False(people.Single(p => p.Name == "Flo Good").HasPhoto);
    }

    private async Task<List<PersonResponse>> List() =>
        (await _planner.GetFromJsonAsync<List<PersonResponse>>("/api/people"))!;

    // A Person added straight in the database, with an email. Linked: as after a login.
    // A Planner here must lose the flag again: TheLastLoginPlannerKeepsTheFlag needs Ann as the only Planner.
    private async Task<Guid> SeedAsync(string name, string email, bool linked = false, bool isPlanner = false)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HeadroomDbContext>();
        var person = new Person { Name = name, Email = email, IsPlanner = isPlanner };
        if (linked) (person.CompanyLoginIssuer, person.CompanyLoginSubject) = (HeadroomApp.TenantId, Guid.NewGuid().ToString());
        db.People.Add(person);
        db.Contracts.Add(new Contract { PersonId = person.Id, StartDate = Jan1, HoursMonday = 8 });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return person.Id;
    }

    private static JsonContent Json<T>(T value) => JsonContent.Create(value);

    private static StringContent Raw(string json) => new(json, System.Text.Encoding.UTF8, "application/json");

    private async Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method, string url, HttpContent? body)
    {
        var request = new HttpRequestMessage(method, url) { Content = body };
        request.Headers.Add(AntiforgeryToken.HeaderName, await TestLogin.ApiTokenAsync(client));
        return await client.SendAsync(request);
    }
}
