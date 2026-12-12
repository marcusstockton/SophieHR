using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SophieHR.Api.Data;
using SophieHR.Api.Models;
using SophieHR.Api.Services;

namespace SophieHR.UnitTests.Services;

[TestClass]
public class CompanyAccessServiceTests
{
    private ApplicationDbContext _context = null!;
    private CompanyAccessService _service = null!;
    private Guid _companyOneId;
    private Guid _companyTwoId;
    private Guid _companyAdminId;
    private Guid _employeeId;
    private Guid _coworkerId;
    private Guid _otherCompanyEmployeeId;
    private Guid _departmentOneId;
    private Guid _departmentTwoId;
    private Guid _configOneId;
    private Guid _configTwoId;
    private Guid _noteOneId;
    private Guid _noteTwoId;
    private Guid _leaveRequestOneId;
    private Guid _leaveRequestTwoId;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _context = new ApplicationDbContext(options);
        _service = new CompanyAccessService(_context);

        _companyOneId = Guid.NewGuid();
        _companyTwoId = Guid.NewGuid();
        _companyAdminId = Guid.NewGuid();
        _employeeId = Guid.NewGuid();
        _coworkerId = Guid.NewGuid();
        _otherCompanyEmployeeId = Guid.NewGuid();
        _departmentOneId = Guid.NewGuid();
        _departmentTwoId = Guid.NewGuid();
        _configOneId = Guid.NewGuid();
        _configTwoId = Guid.NewGuid();
        _noteOneId = Guid.NewGuid();
        _noteTwoId = Guid.NewGuid();
        _leaveRequestOneId = Guid.NewGuid();
        _leaveRequestTwoId = Guid.NewGuid();

        await _context.Companies.AddRangeAsync(
            CreateCompany(_companyOneId, "Company One"),
            CreateCompany(_companyTwoId, "Company Two"));
        await _context.Employees.AddRangeAsync(
            CreateEmployee(_companyAdminId, _companyOneId, "admin@one.example"),
            CreateEmployee(_employeeId, _companyOneId, "employee@one.example"),
            CreateEmployee(_coworkerId, _companyOneId, "coworker@one.example"),
            CreateEmployee(_otherCompanyEmployeeId, _companyTwoId, "employee@two.example"));
        await _context.Departments.AddRangeAsync(
            new Department { Id = _departmentOneId, CompanyId = _companyOneId, Name = "One Department" },
            new Department { Id = _departmentTwoId, CompanyId = _companyTwoId, Name = "Two Department" });
        await _context.CompanyConfigs.AddRangeAsync(
            new CompanyConfig { Id = _configOneId, CompanyId = _companyOneId },
            new CompanyConfig { Id = _configTwoId, CompanyId = _companyTwoId });
        await _context.Notes.AddRangeAsync(
            new Note { Id = _noteOneId, EmployeeId = _employeeId, Title = "Own note" },
            new Note { Id = _noteTwoId, EmployeeId = _otherCompanyEmployeeId, Title = "Other company note" });
        await _context.LeaveRequests.AddRangeAsync(
            new LeaveRequest { Id = _leaveRequestOneId, EmployeeId = _employeeId },
            new LeaveRequest { Id = _leaveRequestTwoId, EmployeeId = _otherCompanyEmployeeId });
        await _context.SaveChangesAsync();
    }

    [TestCleanup]
    public void Cleanup() => _context.Dispose();

    [TestMethod]
    public async Task CompanyAdmin_CanAccessOwnCompanyButNotAnotherCompany()
    {
        var principal = CreatePrincipal(_companyAdminId, "CompanyAdmin");

        Assert.IsTrue(await _service.CanAccessCompanyAsync(principal, _companyOneId));
        Assert.IsFalse(await _service.CanAccessCompanyAsync(principal, _companyTwoId));
    }

    [TestMethod]
    public async Task GlobalAdmin_CanAccessEveryCompany()
    {
        var principal = CreatePrincipal(Guid.NewGuid(), "Admin");

        Assert.IsTrue(await _service.CanAccessCompanyAsync(principal, _companyOneId));
        Assert.IsTrue(await _service.CanAccessCompanyAsync(principal, _companyTwoId));
    }

    [TestMethod]
    public async Task Employee_CanAccessOwnRecordButNotCoworkerRecord()
    {
        var principal = CreatePrincipal(_employeeId, "User");

        Assert.IsTrue(await _service.CanAccessEmployeeAsync(principal, _employeeId));
        Assert.IsFalse(await _service.CanAccessEmployeeAsync(principal, _coworkerId));
    }

    [TestMethod]
    public async Task CompanyScopedManagementRoles_CanAccessOnlyTheirCompany()
    {
        foreach (var role in new[] { "CompanyAdmin", "HRManager", "Manager" })
        {
            var principal = CreatePrincipal(_companyAdminId, role);
            Assert.IsTrue(await _service.CanAccessCompanyAsync(principal, _companyOneId), role);
            Assert.IsFalse(await _service.CanAccessCompanyAsync(principal, _companyTwoId), role);
        }
    }

    [TestMethod]
    public async Task UserWithoutCompanyScopedRole_CannotAccessCompanyResources()
    {
        var principal = CreatePrincipal(_employeeId, "User");

        Assert.IsFalse(await _service.CanAccessCompanyAsync(principal, _companyOneId));
        Assert.IsFalse(await _service.CanAccessDepartmentAsync(principal, _departmentOneId));
        Assert.IsFalse(await _service.CanAccessCompanyConfigAsync(principal, _configOneId));
    }

    [TestMethod]
    public async Task CompanyScopedManager_CanAccessOwnCompanyResourcesButNotAnotherCompany()
    {
        var principal = CreatePrincipal(_companyAdminId, "HRManager");

        Assert.IsTrue(await _service.CanAccessDepartmentAsync(principal, _departmentOneId));
        Assert.IsFalse(await _service.CanAccessDepartmentAsync(principal, _departmentTwoId));
        Assert.IsTrue(await _service.CanAccessCompanyConfigAsync(principal, _configOneId));
        Assert.IsFalse(await _service.CanAccessCompanyConfigAsync(principal, _configTwoId));
    }

    [TestMethod]
    public async Task User_CanAccessOwnNoteAndLeaveRequestButNotOtherCompanyRecords()
    {
        var principal = CreatePrincipal(_employeeId, "User");

        Assert.IsTrue(await _service.CanAccessNoteAsync(principal, _noteOneId));
        Assert.IsFalse(await _service.CanAccessNoteAsync(principal, _noteTwoId));
        Assert.IsTrue(await _service.CanAccessLeaveRequestAsync(principal, _leaveRequestOneId));
        Assert.IsFalse(await _service.CanAccessLeaveRequestAsync(principal, _leaveRequestTwoId));
    }

    [TestMethod]
    public async Task CompanyScopedManager_CanAccessCoworkerRecordsButNotOtherCompanyRecords()
    {
        var principal = CreatePrincipal(_companyAdminId, "Manager");

        Assert.IsTrue(await _service.CanAccessEmployeeAsync(principal, _coworkerId));
        Assert.IsTrue(await _service.CanAccessNoteAsync(principal, _noteOneId));
        Assert.IsTrue(await _service.CanAccessLeaveRequestAsync(principal, _leaveRequestOneId));
        Assert.IsFalse(await _service.CanAccessEmployeeAsync(principal, _otherCompanyEmployeeId));
        Assert.IsFalse(await _service.CanAccessNoteAsync(principal, _noteTwoId));
        Assert.IsFalse(await _service.CanAccessLeaveRequestAsync(principal, _leaveRequestTwoId));
    }

    [TestMethod]
    public async Task UnknownOrMalformedUserIdentity_DoesNotGrantCompanyAccess()
    {
        var unknownUser = CreatePrincipal(Guid.NewGuid(), "CompanyAdmin");
        var malformedIdentity = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "not-a-guid"),
            new Claim(ClaimTypes.Role, "CompanyAdmin")
        ], "test"));

        Assert.IsNull(await _service.GetUserCompanyIdAsync(malformedIdentity));
        Assert.IsFalse(await _service.CanAccessCompanyAsync(unknownUser, _companyOneId));
        Assert.IsFalse(await _service.CanAccessCompanyAsync(malformedIdentity, _companyOneId));
    }

    private static Company CreateCompany(Guid id, string name) => new()
    {
        Id = id,
        Name = name,
        Address = new CompanyAddress { Line1 = "1 Test Street", Postcode = "EX11EX" }
    };

    private static Employee CreateEmployee(Guid id, Guid companyId, string email) => new()
    {
        Id = id,
        CompanyId = companyId,
        UserName = email,
        Email = email,
        WorkEmailAddress = email,
        WorkPhoneNumber = "0123456789",
        JobTitle = "Test",
        HolidayAllowance = 25,
        DateOfBirth = new DateTime(1990, 1, 1),
        StartOfEmployment = new DateTime(2020, 1, 1),
        PassportNumber = "1234567890GBR1234567U123456789",
        NationalInsuranceNumber = "AB123456C"
    };

    private static ClaimsPrincipal CreatePrincipal(Guid id, string role) => new(
        new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, id.ToString()),
            new Claim(ClaimTypes.Role, role)
        ], "test"));
}
