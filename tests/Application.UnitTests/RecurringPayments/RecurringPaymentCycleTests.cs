using Domain.RecurringPayments;
using SharedKernel;
using Shouldly;

namespace Application.UnitTests.RecurringPayments;

public sealed class RecurringPaymentCycleTests
{
    private static Result<RecurringPayment> Make(string? startPeriod, string? cycle, int day = 15) =>
        RecurringPayment.Create(Guid.NewGuid(), "X", null, null, 100m, false, day, null, null, null, true,
            startPeriod, null, null, cycle);

    private static RecurringPayment Item(string? startPeriod, string? cycle) => Make(startPeriod, cycle).Value;

    private static DateOnly Month(string period) => DateOnly.ParseExact(period + "-01", "yyyy-MM-dd");

    [Fact]
    public void IsDueIn_Monthly_EveryMonthFromStart()
    {
        RecurringPayment item = Item("2026-03", RecurringPaymentCycles.Monthly);
        item.IsDueIn(Month("2026-03")).ShouldBeTrue();
        item.IsDueIn(Month("2026-04")).ShouldBeTrue();
        item.IsDueIn(Month("2027-01")).ShouldBeTrue();
        item.IsDueIn(Month("2026-02")).ShouldBeFalse();
    }

    [Fact]
    public void IsDueIn_Monthly_NoStart_AlwaysDue()
    {
        Item(null, null).IsDueIn(Month("2020-01")).ShouldBeTrue();
    }

    [Fact]
    public void IsDueIn_Quarterly_EveryThirdMonth()
    {
        RecurringPayment item = Item("2026-01", RecurringPaymentCycles.Quarterly);
        foreach (string due in new[] { "2026-01", "2026-04", "2026-07", "2026-10", "2027-01" })
        {
            item.IsDueIn(Month(due)).ShouldBeTrue(due);
        }

        item.IsDueIn(Month("2026-02")).ShouldBeFalse();
        item.IsDueIn(Month("2026-03")).ShouldBeFalse();
    }

    [Fact]
    public void IsDueIn_Quarterly_CrossesYear()
    {
        RecurringPayment item = Item("2026-11", RecurringPaymentCycles.Quarterly);
        item.IsDueIn(Month("2027-02")).ShouldBeTrue();
        item.IsDueIn(Month("2027-01")).ShouldBeFalse();
    }

    [Fact]
    public void IsDueIn_Yearly_SameMonthEachYear()
    {
        RecurringPayment item = Item("2026-03", RecurringPaymentCycles.Yearly);
        item.IsDueIn(Month("2026-03")).ShouldBeTrue();
        item.IsDueIn(Month("2027-03")).ShouldBeTrue();
        item.IsDueIn(Month("2027-02")).ShouldBeFalse();
        item.IsDueIn(Month("2026-02")).ShouldBeFalse();
    }

    [Theory]
    [InlineData(RecurringPaymentCycles.Quarterly)]
    [InlineData(RecurringPaymentCycles.Yearly)]
    public void Create_NonMonthlyWithoutStart_Fails(string cycle)
    {
        Make(null, cycle).Error.ShouldBe(RecurringPaymentErrors.StartPeriodRequired);
    }

    [Fact]
    public void Create_InvalidCycle_Fails()
    {
        Make("2026-03", "weekly").Error.ShouldBe(RecurringPaymentErrors.InvalidCycle);
    }

    [Fact]
    public void Create_NullCycle_IsMonthly()
    {
        Item(null, null).Cycle.ShouldBe("monthly");
    }

    [Fact]
    public void Update_ChangesCycle()
    {
        RecurringPayment item = Item(null, null);
        Result updated = item.Update("X", null, null, 100m, false, 15, null, null, null, true,
            "2026-03", null, null, RecurringPaymentCycles.Yearly);
        updated.IsSuccess.ShouldBeTrue();
        item.Cycle.ShouldBe("yearly");
    }
}
