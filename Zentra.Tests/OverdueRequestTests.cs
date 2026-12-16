using Xunit;
using Zentra.Web.Models;

namespace Zentra.Tests;

public class OverdueRequestTests
{
    private static readonly DateTime Today = new(2026, 12, 16);

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void OnlyPastDatesAreOverdue(int offset, bool expected)
    {
        var date = Today.AddDays(offset);
        WorkforceRequest[] requests =
        [
            new() { Leave = new LeaveRequest { StartDate = Today.AddDays(-3), EndDate = date } },
            new() { Overtime = new OvertimeRequest { WorkDate = date } },
            new() { Undertime = new UndertimeRequest { WorkDate = date } }
        ];

        foreach (var request in requests)
        {
            Assert.Equal(expected, request.IsOverdue(Today));
            Assert.Equal(expected, request.IsOverdue(Today.AddHours(23)));
            Assert.Equal(States.Pending, request.Status);
        }
    }

    [Theory]
    [InlineData(States.Approved)]
    [InlineData(States.Rejected)]
    [InlineData(States.Cancelled)]
    public void ProcessedRequestsAreNeverOverdue(string status)
    {
        var request = new WorkforceRequest
        {
            Status = status,
            Overtime = new OvertimeRequest { WorkDate = Today.AddDays(-1) }
        };
        Assert.False(request.IsOverdue(Today));
    }

    [Fact]
    public void MissingDetailsAreNotOverdue()
    {
        Assert.False(new WorkforceRequest().IsOverdue(Today));
    }
}
