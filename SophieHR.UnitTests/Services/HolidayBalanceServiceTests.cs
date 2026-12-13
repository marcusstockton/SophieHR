using Microsoft.EntityFrameworkCore;
using SophieHR.Api.Data;
using SophieHR.Api.Models;
using SophieHR.Api.Services;

namespace SophieHR.UnitTests.Services;

[TestClass]
public class HolidayBalanceServiceTests
{
    [TestMethod]
    public async Task GetBalanceAsync_UsesYearEndAndCountsApprovedHolidayOnly()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new ApplicationDbContext(options);
        var employeeId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        var config = new CompanyConfig { Id = Guid.NewGuid(), CompanyId = companyId, YearEnd = 3103 };
        var company = new Company
        {
            Id = companyId,
            Name = "Test Company",
            Address = new CompanyAddress { Id = Guid.NewGuid(), Line1 = "1 Test Street", Postcode = "AB1 2CD" },
            CompanyConfig = config,
            Employees = new List<Employee>()
        };
        config.Company = company;
        var employeeAddress = new EmployeeAddress
        {
            Id = Guid.NewGuid(),
            Line1 = "2 Test Street",
            Postcode = "AB1 2CD"
        };
        var employee = new Employee
        {
            Id = employeeId,
            CompanyId = companyId,
            Company = company,
            HolidayAllowance = 25,
            StartOfEmployment = new DateTime(2020, 1, 1),
            DateOfBirth = new DateTime(1990, 1, 1),
            JobTitle = "Employee",
            WorkEmailAddress = "employee@example.test",
            WorkPhoneNumber = "0123456789",
            PassportNumber = "123456789",
            NationalInsuranceNumber = "AB123456C",
            AddressId = employeeAddress.Id,
            Address = employeeAddress
        };
        company.Employees.Add(employee);

        await context.Companies.AddAsync(company);
        await context.Employees.AddAsync(employee);
        await context.LeaveRequests.AddRangeAsync(
            CreateLeave(employeeId, new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), 16, 8, true, LeaveType.Holiday),
            CreateLeave(employeeId, new DateTimeOffset(2027, 3, 10, 0, 0, 0, TimeSpan.Zero), 4, 8, true, LeaveType.Holiday),
            CreateLeave(employeeId, new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), 8, 8, false, LeaveType.Holiday),
            CreateLeave(employeeId, new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), 8, 8, true, LeaveType.Sickness),
            CreateLeave(employeeId, new DateTimeOffset(2026, 3, 31, 0, 0, 0, TimeSpan.Zero), 8, 8, true, LeaveType.Holiday));
        await context.SaveChangesAsync();

        var service = new HolidayBalanceService(context);
        var balance = await service.GetBalanceAsync(employeeId, new DateOnly(2026, 12, 13));

        Assert.AreEqual(new DateOnly(2026, 4, 1), balance.YearStart);
        Assert.AreEqual(new DateOnly(2027, 3, 31), balance.YearEnd);
        Assert.AreEqual(25m, balance.AnnualAllowanceDays);
        Assert.AreEqual(2.5m, balance.UsedDays);
        Assert.AreEqual(22.5m, balance.RemainingDays);
    }

    [TestMethod]
    public void HolidayYearPeriod_ForDate_UsesCalendarYearForDecemberYearEnd()
    {
        var period = HolidayYearPeriod.ForDate(new DateOnly(2026, 12, 13), 3112);

        Assert.AreEqual(new DateOnly(2026, 1, 1), period.StartDate);
        Assert.AreEqual(new DateOnly(2026, 12, 31), period.EndDate);
    }

    private static LeaveRequest CreateLeave(Guid employeeId, DateTimeOffset startDate, int hours, int normalHoursPerDay, bool approved, LeaveType leaveType) => new()
    {
        Id = Guid.NewGuid(),
        EmployeeId = employeeId,
        StartDate = startDate,
        EndDate = startDate.AddDays(1),
        Hours = hours,
        NormalHoursPerDay = normalHoursPerDay,
        Approved = approved,
        LeaveType = leaveType
    };
}
