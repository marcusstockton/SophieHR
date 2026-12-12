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

        await _context.Companies.AddRangeAsync(
            CreateCompany(_companyOneId, "Company One"),
            CreateCompany(_companyTwoId, "Company Two"));
        await _context.Employees.AddRangeAsync(
            CreateEmployee(_companyAdminId, _companyOneId, "admin@one.example"),
            CreateEmployee(_employeeId, _companyOneId, "employee@one.example"),
            CreateEmployee(_coworkerId, _companyOneId, "coworker@one.example"));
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
