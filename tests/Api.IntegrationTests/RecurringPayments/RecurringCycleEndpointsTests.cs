using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.IntegrationTests.Infrastructure;
using Shouldly;

namespace Api.IntegrationTests.RecurringPayments;

/// <summary>Quarterly and yearly cycles: which months an item is due in, and the cycle's validation.</summary>
public sealed class RecurringCycleEndpointsTests(ApiTestFactory factory) : IClassFixture<ApiTestFactory>
{
    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        string unique = Guid.NewGuid().ToString("N")[..12];
        string email = $"cyc-{unique}@example.test";
        HttpClient client = factory.CreateClient();
        var register = await client.PostAsJsonAsync("/users/register",
            new { email, username = $"cyc{unique}", displayName = "Cycle User", password = "password123" });
        register.StatusCode.ShouldBe(HttpStatusCode.OK);
        var login = await client.PostAsJsonAsync("/users/login", new { identifier = email, password = "password123" });
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await login.Content.ReadFromJsonAsync<LoginBody>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.Token);
        return client;
    }

    private sealed record LoginBody(string Token);
    private sealed record CreatedBody(Guid Id);
    private sealed record ItemBody(Guid Id, string Name, int DayOfMonth, bool IsActive, string? StartPeriod, string Cycle);
    private sealed record RecordBody(Guid Id, string Period);
    private sealed record ScheduleRow(ItemBody Item, string DueDate);

    private static Task<HttpResponseMessage> PostItemAsync(
        HttpClient client, string name, string? cycle, string? startPeriod, int day = 15, bool active = true) =>
        client.PostAsJsonAsync("/recurring-payments",
            new { name, amount = 1_200_000m, isVariable = false, dayOfMonth = day, isActive = active, startPeriod, cycle });

    private static async Task<Guid> CreateItemAsync(
        HttpClient client, string name, string? cycle, string? startPeriod, int day = 15, bool active = true)
    {
        var response = await PostItemAsync(client, name, cycle, startPeriod, day, active);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CreatedBody>())!.Id;
    }

    private static async Task<List<ScheduleRow>> ScheduleAsync(HttpClient client, string month) =>
        (await client.GetFromJsonAsync<List<ScheduleRow>>($"/recurring-payments/schedule?month={month}"))!;

    private static async Task<bool> InScheduleAsync(HttpClient client, string month, Guid id) =>
        (await ScheduleAsync(client, month)).Any(r => r.Item.Id == id);

    private static async Task ShouldFailWithAsync(HttpResponseMessage response, string code)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain(code);
    }

    [Fact]
    public async Task Schedule_YearlyItem_OnlyInAnchorMonthEachYear()
    {
        HttpClient client = await CreateAuthenticatedClientAsync();
        Guid id = await CreateItemAsync(client, "FPT Play", "yearly", "2026-03");

        ScheduleRow anchor = (await ScheduleAsync(client, "2026-03")).Single(r => r.Item.Id == id);
        anchor.DueDate.ShouldBe("2026-03-15");
        anchor.Item.Cycle.ShouldBe("yearly");
        (await InScheduleAsync(client, "2027-03", id)).ShouldBeTrue();
        (await InScheduleAsync(client, "2026-04", id)).ShouldBeFalse();
        (await InScheduleAsync(client, "2027-02", id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Schedule_QuarterlyItem_EveryThirdMonth()
    {
        HttpClient client = await CreateAuthenticatedClientAsync();
        Guid id = await CreateItemAsync(client, "Quarterly", "quarterly", "2026-01");

        (await InScheduleAsync(client, "2026-04", id)).ShouldBeTrue();
        (await InScheduleAsync(client, "2026-05", id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Schedule_InactiveYearly_Hidden()
    {
        HttpClient client = await CreateAuthenticatedClientAsync();
        Guid id = await CreateItemAsync(client, "Paused", "yearly", "2026-03", active: false);

        (await InScheduleAsync(client, "2026-03", id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Update_MonthlyWithRecords_ToYearly_HidesNonDueMonths()
    {
        HttpClient client = await CreateAuthenticatedClientAsync();
        Guid id = await CreateItemAsync(client, "Was monthly", "monthly", "2026-01");
        var paid = await client.PostAsJsonAsync($"/recurring-payments/{id}/records",
            new { period = "2026-02", amount = 100m, paidDate = "2026-02-15" });
        paid.StatusCode.ShouldBe(HttpStatusCode.Created);

        var update = await client.PutAsJsonAsync($"/recurring-payments/{id}",
            new { name = "Now yearly", amount = 1_200_000m, isVariable = false, dayOfMonth = 15, isActive = true,
                startPeriod = "2026-01", cycle = "yearly" });
        update.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await InScheduleAsync(client, "2026-02", id)).ShouldBeFalse();
        (await InScheduleAsync(client, "2027-01", id)).ShouldBeTrue();
        var records = await client.GetFromJsonAsync<List<RecordBody>>($"/recurring-payments/{id}/records");
        records!.ShouldContain(r => r.Period == "2026-02");
    }

    [Fact]
    public async Task Update_WithoutCycle_KeepsTheStoredCycle()
    {
        HttpClient client = await CreateAuthenticatedClientAsync();
        Guid id = await CreateItemAsync(client, "FPT Play", "yearly", "2026-03");

        // An older web build sends no cycle when editing: the item must stay yearly.
        var update = await client.PutAsJsonAsync($"/recurring-payments/{id}",
            new { name = "FPT Play 4K", amount = 1_500_000m, isVariable = false, dayOfMonth = 15, isActive = true,
                startPeriod = "2026-03" });
        update.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var items = await client.GetFromJsonAsync<List<ItemBody>>("/recurring-payments");
        items!.Single(i => i.Id == id).Cycle.ShouldBe("yearly");
        (await InScheduleAsync(client, "2026-04", id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Schedule_YearlyFebruaryDay31_ClampsToMonthEnd()
    {
        HttpClient client = await CreateAuthenticatedClientAsync();
        Guid id = await CreateItemAsync(client, "Feb renewal", "yearly", "2026-02", day: 31);

        (await ScheduleAsync(client, "2027-02")).Single(r => r.Item.Id == id).DueDate.ShouldBe("2027-02-28");
    }

    [Fact]
    public async Task Create_WithoutCycle_IsMonthly()
    {
        HttpClient client = await CreateAuthenticatedClientAsync();
        Guid id = await CreateItemAsync(client, "Old shape", cycle: null, startPeriod: null);

        var items = await client.GetFromJsonAsync<List<ItemBody>>("/recurring-payments");
        items!.Single(i => i.Id == id).Cycle.ShouldBe("monthly");
    }

    [Fact]
    public async Task Create_YearlyWithoutStart_400()
    {
        HttpClient client = await CreateAuthenticatedClientAsync();
        await ShouldFailWithAsync(await PostItemAsync(client, "No start", "yearly", null),
            "RecurringPayments.StartPeriodRequired");
    }

    [Fact]
    public async Task Create_InvalidCycle_400()
    {
        HttpClient client = await CreateAuthenticatedClientAsync();
        await ShouldFailWithAsync(await PostItemAsync(client, "Weekly", "weekly", "2026-03"),
            "RecurringPayments.InvalidCycle");
    }
}
