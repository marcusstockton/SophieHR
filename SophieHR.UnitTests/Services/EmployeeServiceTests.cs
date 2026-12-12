using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using SophieHR.Api.Data;
using SophieHR.Api.Models;
using SophieHR.Api.Models.DTOs.Address;
using SophieHR.Api.Models.DTOs.Employee;
using SophieHR.Api.Services;
using System.Security.Claims;

namespace SophieHR.UnitTests.Services
{
    [TestClass]
    public class EmployeeServiceTests
    {
        private ApplicationDbContext _context = default!;
        private EmployeeService _service = default!;
        private Mock<ILogger<EmployeeService>> _loggerMock = new Mock<ILogger<EmployeeService>>();
        private Mock<UserManager<ApplicationUser>> _userManagerMock = new Mock<UserManager<ApplicationUser>>();
        private Mock<RoleManager<IdentityRole<Guid>>> _roleManagerMock = new Mock<RoleManager<IdentityRole<Guid>>>();

        private Guid _employeeId1 = Guid.NewGuid();
        private Guid _employeeId2 = Guid.NewGuid();
        private Guid _companyId1 = Guid.NewGuid();
        private Guid _companyId2 = Guid.NewGuid();
        private Guid _departmentId1 = Guid.NewGuid();
        private Guid _departmentId2 = Guid.NewGuid();

        [TestInitialize]
        public async Task TestInitialize()
        {
            var _options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(nameof(EmployeeServiceTests))
                .Options;

            _context = new ApplicationDbContext(_options);

            _context.Database.EnsureDeleted();
            _context.Database.EnsureCreated();

            var company1 = new Company { Id = _companyId1, Name = "Test Company One", Address = new CompanyAddress { Line1 = "Line 1", Line2 = "Line 2", Postcode = "EX11EX" } };
            var company2 = new Company { Id = _companyId2, Name = "Test Company Two", Address = new CompanyAddress { Line1 = "Line 1", Line2 = "Line 2", Postcode = "EX11EX" } };
            var companies = new List<Company> { company1, company2 };
            await _context.Companies.AddRangeAsync(companies);

            var employeeList = new List<Employee>
            {
                new Employee{ Id = _employeeId1, CompanyId = company1.Id, WorkEmailAddress = "test@test.com", Email = "test@test.com", Title = Title.Mr, JobTitle = "Guinea Pig Wrangler", FirstName = "Jim", LastName = "Kim", Gender = Gender.Male, UserName = "test@test.com", DateOfBirth = new DateTime(1992, 11, 15), StartOfEmployment=new DateTime(2022, 03, 21), Address = new EmployeeAddress{ Line1 = "Line 1", Line2 = "Line 2", Postcode = "EX11EX" } },
                new Employee{ Id = _employeeId2, CompanyId = company2.Id, WorkEmailAddress = "test1@test.com", Email = "test1@test.com", Title = Title.Miss, JobTitle = "Flea Circus Master", FirstName = "Kim", LastName = "Jim", Gender = Gender.Female, UserName = "test1@test.com", DateOfBirth = new DateTime(1979, 02, 21), StartOfEmployment=new DateTime(2020, 9, 7), Address = new EmployeeAddress{ Line1 = "Line 1", Line2 = "Line 2", Postcode = "EX22EX" } },
            };

            await _context.Employees.AddRangeAsync(employeeList);
            await _context.Departments.AddRangeAsync(
                new Department { Id = _departmentId1, CompanyId = _companyId1, Name = "Department One" },
                new Department { Id = _departmentId2, CompanyId = _companyId2, Name = "Department Two" });
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                throw;
            }

            _userManagerMock = new Mock<UserManager<ApplicationUser>>(
                new Mock<IUserStore<ApplicationUser>>().Object,
                new Mock<IOptions<IdentityOptions>>().Object,
                new Mock<IPasswordHasher<ApplicationUser>>().Object,
                new IUserValidator<ApplicationUser>[0],
                new IPasswordValidator<ApplicationUser>[0],
                new Mock<ILookupNormalizer>().Object,
                new Mock<IdentityErrorDescriber>().Object,
                new Mock<IServiceProvider>().Object,
                new Mock<ILogger<UserManager<ApplicationUser>>>().Object);

            _roleManagerMock = new Mock<RoleManager<IdentityRole<Guid>>>(
                new Mock<IRoleStore<IdentityRole<Guid>>>().Object,
                new IRoleValidator<IdentityRole<Guid>>[0],
                new Mock<ILookupNormalizer>().Object,
                new Mock<IdentityErrorDescriber>().Object,
                new Mock<ILogger<RoleManager<IdentityRole<Guid>>>>().Object);

            _service = new EmployeeService(_context, _userManagerMock.Object, _roleManagerMock.Object, _loggerMock.Object, CreateTestConfiguration());
        }

        [TestMethod]
        public async Task CreateEmployee_ThrowsException_When_Existing_Username_Passed_In()
        {
            // Arrange
            var employeeDto = new EmployeeCreateDto
            {
                FirstName = "Damien",
                LastName = "Rice",
                WorkEmailAddress = "test@test.com",
                Title = Title.Mr.ToString(),
                Gender = Gender.Male.ToString(),
                ManagerId = Guid.NewGuid().ToString()
            };

            // Act
            await Assert.ThrowsAsync<ArgumentException>(() =>
            {
                return _service.CreateEmployee(employeeDto);
            });
        }

        [TestMethod]
        public async Task CreateEmployee_Creates_New_Employee_When_Valid_Username_Passed_In()
        {
            // Arrange
            EmployeeCreateDto employeeDto = new EmployeeCreateDto
            {
                FirstName = "Damien",
                LastName = "Rice",
                WorkEmailAddress = "test2@test.com",
                Address = new AddressCreateDto { Line1 = "Line 1", Line2 = "Line 2", Postcode = "EX11EX" },
                Title = Title.Mr.ToString(),
                Gender = Gender.Male.ToString(),
                ManagerId = _employeeId1.ToString(),
                CompanyId = _companyId1,
            };

            _userManagerMock.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>())).ReturnsAsync(IdentityResult.Success);
            _userManagerMock.Setup(x => x.AddToRoleAsync(It.IsAny<ApplicationUser>(), "Manager")).ReturnsAsync(IdentityResult.Success);
            _roleManagerMock.Setup(x => x.FindByNameAsync("Manager")).ReturnsAsync(new IdentityRole<Guid> { Name = "Manager" });

            _service = new EmployeeService(_context, _userManagerMock.Object, _roleManagerMock.Object, _loggerMock.Object, CreateTestConfiguration());
            // Act
            var result = await _service.CreateEmployee(employeeDto, "Manager");

            // Assert
            Assert.IsNotNull(result);
            Assert.AreEqual("test2@test.com", result.WorkEmailAddress);
        }

        private static IConfiguration CreateTestConfiguration() => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["EmployeeAccounts:InitialPassword"] = "TestOnly-Password-123!"
            })
            .Build();

        [TestMethod]
        public async Task CreateEmployee_RejectsManagerFromAnotherCompanyBeforeCreatingAccount()
        {
            var employeeDto = CreateEmployeeDto("new-manager-check@test.com");
            employeeDto.ManagerId = _employeeId2.ToString();

            var exception = await Assert.ThrowsAsync<ArgumentException>(() => _service.CreateEmployee(employeeDto, "Manager"));

            Assert.AreEqual("managerId", exception.ParamName);
            _userManagerMock.Verify(x => x.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
        }

        [TestMethod]
        public async Task CreateEmployee_RejectsDepartmentFromAnotherCompanyBeforeCreatingAccount()
        {
            var employeeDto = CreateEmployeeDto("new-department-check@test.com");
            employeeDto.ManagerId = _employeeId1.ToString();
            employeeDto.DepartmentId = _departmentId2;

            var exception = await Assert.ThrowsAsync<ArgumentException>(() => _service.CreateEmployee(employeeDto, "Manager"));

            Assert.AreEqual("departmentId", exception.ParamName);
            _userManagerMock.Verify(x => x.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
        }

        private EmployeeCreateDto CreateEmployeeDto(string email) => new()
        {
            Username = email,
            FirstName = "New",
            LastName = "Employee",
            WorkEmailAddress = email,
            Title = Title.Mr.ToString(),
            Gender = Gender.Male.ToString(),
            Address = new AddressCreateDto { Line1 = "1 Test Street", Postcode = "EX11EX" },
            ManagerId = _employeeId1.ToString(),
            CompanyId = _companyId1,
            JobTitle = "Tester"
        };

        [TestMethod]
        public async Task DeleteEmployee_StateUnderTest_ExpectedBehavior()
        {
            // Arrange
            Guid employeeId = _employeeId1;

            // Act
            var before = await _service.GetEmployeesForCompanyId(_companyId1);
            Assert.AreEqual(1, before.Count);

            await _service.DeleteEmployee(employeeId);

            // Assert
            var after = await _service.GetEmployeesForCompanyId(_companyId1);
            Assert.AreEqual(0, after.Count);
        }

        [TestMethod]
        public async Task GetEmployeeById_As_Manager_Returns_Correct_Employee()
        {
            // Arrange
            Guid employeeId = _employeeId1;

            var mockPrincipal = new Mock<ClaimsPrincipal>();
            mockPrincipal.Setup(x => x.IsInRole(It.IsAny<string>())).Returns(false);
            ClaimsPrincipal user = mockPrincipal.Object;

            // Act
            var result = await _service.GetEmployeeById(
                employeeId,
                user);

            // Assert
            Assert.AreEqual("test@test.com", result.UserName);
        }

        [TestMethod]
        public async Task GetEmployeeById_As_User_Returns_User_Record()
        {
            // Arrange
            Guid employeeId = _employeeId1;

            var mockPrincipal = new Mock<ClaimsPrincipal>();
            mockPrincipal.Setup(x => x.Identity.Name).Returns("test1@test.com");
            mockPrincipal.Setup(x => x.IsInRole(It.IsAny<string>())).Returns(true);
            ClaimsPrincipal user = mockPrincipal.Object;

            // Act
            var result = await _service.GetEmployeeById(
                employeeId,
                user);

            // Assert
            Assert.AreEqual("test1@test.com", result.UserName);
        }
    }
}