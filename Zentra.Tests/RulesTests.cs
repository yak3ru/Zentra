using Xunit;
using Zentra.Web.Models;
using Zentra.Web.Services;

namespace Zentra.Tests;

public class RulesTests
{
    [Fact]
    public void InclusiveWeekdays()
    {
        Assert.Equal(2, Rules.Workdays(new(2026, 12, 7), new(2026, 12, 8)));
    }

    [Fact]
    public void WeekendExcluded()
    {
        Assert.Equal(2, Rules.Workdays(new(2026, 12, 4), new(2026, 12, 7)));
    }

    [Fact]
    public void WeekendOnlyRejected()
        => Assert.Throws<RuleException>(() => Rules.Workdays(new(2026, 12, 5), new(2026, 12, 6)));

    [Fact]
    public void ReversedDatesRejected()
        => Assert.Throws<RuleException>(() => Rules.Workdays(new(2026, 12, 8), new(2026, 12, 7)));

    [Fact]
    public void CrossYearRejected()
        => Assert.Throws<RuleException>(() => Rules.Workdays(new(2026, 12, 31), new(2027, 1, 1)));

    [Theory]
    [InlineData("17:00", "19:00", 120)]
    [InlineData("15:00", "17:00", 120)]
    [InlineData("16:00", "17:00", 60)]
    public void PositiveMinutes(string a, string b, int expected)
        => Assert.Equal(expected, Rules.Minutes(Rules.ParseTime(a), Rules.ParseTime(b)));

    [Theory]
    [InlineData("17:00", "17:00")]
    [InlineData("18:00", "17:00")]
    [InlineData("23:30", "00:30")]
    public void InvalidMinutes(string a, string b)
        => Assert.Throws<RuleException>(() => Rules.Minutes(Rules.ParseTime(a), Rules.ParseTime(b)));

    [Theory]
    [InlineData("2026-02-30")]
    [InlineData("2026-13-01")]
    [InlineData("01/01/2026")]
    [InlineData("0001-01-01")]
    public void InvalidDates(string value)
        => Assert.Throws<RuleException>(() => Rules.ParseDate(value));

    [Fact]
    public void InvalidTime()
        => Assert.Throws<RuleException>(() => Rules.ParseTime("24:00"));

    [Fact]
    public void PendingVersionMatches()
        => Rules.Pending(new WorkforceRequest { Status = States.Pending, Version = 3 }, 3);

    [Fact]
    public void StaleVersionRejected()
        => Assert.Throws<RuleException>(() => Rules.Pending(new WorkforceRequest { Status = States.Pending, Version = 3 }, 2));

    [Theory]
    [InlineData(States.Approved)]
    [InlineData(States.Rejected)]
    [InlineData(States.Cancelled)]
    public void TerminalImmutable(string status)
        => Assert.Throws<RuleException>(() => Rules.Pending(new WorkforceRequest { Status = status, Version = 1 }, 1));

    [Fact]
    public void InclusiveOverlap()
        => Assert.True(Rules.Overlap(new DateTime(2026, 12, 7), new DateTime(2026, 12, 8), new DateTime(2026, 12, 8), new DateTime(2026, 12, 9)));

    [Fact]
    public void AdjacentTimeDoesNotOverlap()
        => Assert.False(Rules.Overlap(TimeSpan.FromHours(15), TimeSpan.FromHours(17), TimeSpan.FromHours(17), TimeSpan.FromHours(19)));

    [Fact]
    public void OverlappingTimeRejectedByPredicate()
        => Assert.True(Rules.Overlap(TimeSpan.FromHours(15), TimeSpan.FromHours(17), TimeSpan.FromHours(16), TimeSpan.FromHours(19)));

    [Fact]
    public void ValidBalance()
        => Rules.Balance(10, -2, 8);

    [Fact]
    public void NegativeBalanceRejected()
        => Assert.Throws<RuleException>(() => Rules.Balance(10, -3, 8));

    [Fact]
    public void NegativeEntitlementRejected()
        => Assert.Throws<RuleException>(() => Rules.Balance(-1, 5, 0));

    [Fact]
    public void DecimalScaleRejected()
        => Assert.Throws<RuleException>(() => Rules.Balance(10, 0.005m, 0));

    [Theory]
    [InlineData(Roles.Employee, "EMP001", "EMP002")]
    [InlineData(Roles.Manager, "MGR009", "MGR010")]
    [InlineData(Roles.Admin, "ADM999", "ADM1000")]
    public void NextIdUsesRoleAndHighestSuffix(string role, string current, string expected)
        => Assert.Equal(expected, Rules.NextPersonnelId(role, new[] { current, "OTHER999" }));

    [Theory]
    [InlineData(Roles.Employee, "EMP001")]
    [InlineData(Roles.Manager, "MGR001")]
    [InlineData(Roles.Admin, "ADM001")]
    public void FirstIdForEachRole(string role, string expected)
        => Assert.Equal(expected, Rules.NextPersonnelId(role, Array.Empty<string>()));

    [Fact]
    public void IdGenerationSkipsGapsAndIgnoresOtherRoles()
        => Assert.Equal("EMP006", Rules.NextPersonnelId(Roles.Employee,
            new[] { "EMP001", "EMP005", "MGR999", "EMP-999", "EMPOTHER" }));

    [Theory]
    [InlineData("EMP001", "#ZentraEMP001")]
    [InlineData("MGR001", "#ZentraMGR001")]
    [InlineData("ADM001", "#ZentraADM001")]
    public void TemporaryPasswordUsesPersonnelId(string id, string expected)
    {
        var password = Rules.TemporaryPassword(id);
        Assert.Equal(expected, password);
        Rules.Password(password, password);
    }

    [Fact]
    public void PreserveLeadingZeros()
        => Assert.Equal("000012", Rules.PersonnelId(" 000012 "));

    [Fact]
    public void ValidPersonnelId()
        => Assert.Equal("EMP-001", Rules.PersonnelId(" emp-001 "));

    [Theory]
    [InlineData("emp 001")]
    [InlineData("emp@001")]
    [InlineData("")]
    public void InvalidPersonnelId(string input)
        => Assert.Throws<RuleException>(() => Rules.PersonnelId(input));

    [Fact]
    public void RejectBlankReason()
        => Assert.Throws<RuleException>(() => Rules.Clean("    ", 500, "Reason"));

    [Fact]
    public void RejectLongReason()
        => Assert.Throws<RuleException>(() => Rules.Clean(new string('x', 501), 500, "Reason"));

    [Fact]
    public void PasswordMismatch()
        => Assert.Throws<RuleException>(() => Rules.Password("Example1!", "Example2!"));

    [Theory]
    [InlineData("abcde1!")]
    [InlineData("abcdefgh!")]
    [InlineData("abcdefg1")]
    [InlineData("abcdef1 ")]
    public void InvalidPasswordRejected(string password)
        => Assert.Throws<RuleException>(() => Rules.Password(password, password));

    [Theory]
    [InlineData("abcdef1!")]
    [InlineData("ABCDEF1!")]
    [InlineData("1234567!")]
    public void ValidPasswordAccepted(string password)
        => Rules.Password(password, password);

    [Fact]
    public void PasswordMaximumLengthAccepted()
    {
        var password = new string('a', 126) + "1!";
        Rules.Password(password, password);
    }

    [Fact]
    public void PasswordTooLongRejected()
    {
        var password = new string('a', 127) + "1!";
        Assert.Throws<RuleException>(() => Rules.Password(password, password));
    }

    [Theory]
    [InlineData("Vacation Leave", 15)]
    [InlineData("Sick Leave", 10)]
    [InlineData("Emergency Leave", 3)]
    [InlineData("Bereavement Leave", 3)]
    [InlineData("other limited leave", 10)]
    public void AutomaticAnnualEntitlements(string name, int days)
        => Assert.Equal((decimal)days, LeaveBalanceProvisioner.DefaultDays(name));

    [Theory]
    [InlineData(Roles.Admin, 1, 2, true, States.Pending, true)]
    [InlineData(Roles.Admin, 1, 0, true, States.Pending, true)]
    [InlineData(Roles.Manager, 2, 2, true, States.Pending, true)]
    [InlineData(Roles.Manager, 3, 2, true, States.Pending, false)]
    [InlineData(Roles.Manager, 2, 2, false, States.Pending, false)]
    [InlineData(Roles.Employee, 4, 2, true, States.Pending, false)]
    [InlineData(Roles.Admin, 4, 2, true, States.Pending, false)]
    [InlineData(Roles.Admin, 1, 2, true, States.Approved, false)]
    public void RequestReviewPermission(string role, int actor, int manager, bool active, string status, bool allowed)
    {
        var request = new WorkforceRequest
        {
            Status = status,
            Employee = new Employee
            {
                UserId = 4,
                Department = new Department
                {
                    ManagerUserId = manager == 0 ? null : manager,
                    IsActive = active
                }
            }
        };
        Assert.Equal(allowed, RequestService.CanReview(role, actor, request));
    }
}
